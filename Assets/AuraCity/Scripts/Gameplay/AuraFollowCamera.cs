using UnityEngine;
using AuraCity.Core;

namespace AuraCity.Gameplay
{
    /// <summary>
    /// Smooth third-person follow camera supporting Garage on-foot mode and Chase scooty mode,
    /// modest speed-based FOV, SphereCast collision handling for tight turns/shortcut alley,
    /// and subtle shake with persistent enable/disable toggle.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class AuraFollowCamera : MonoBehaviour
    {
        [Header("Targets")]
        public Transform onFootTarget;
        public Transform scootyTarget;
        public ScootyController scootyController;

        [Header("Offsets")]
        public Vector3 onFootOffset = new Vector3(0f, 2.7f, -4.6f);
        public Vector3 chaseOffset = new Vector3(0f, 3.2f, -6.4f);
        public float lookAheadHeight = 1.35f;

        [Header("Smoothing & FOV")]
        public float positionSmooth = 8.5f;
        public float rotationSmooth = 9.0f;
        public float baseFov = 60f;
        public float maxSpeedFovBoost = 11f;
        public float fovSmooth = 5.5f;

        [Header("Collision")]
        public float collisionRadius = 0.35f;
        public float minDistance = 2.0f;
        public LayerMask collisionMask = ~0;

        private Camera _cam;
        private bool _chaseMode;
        private float _shakeTimer;
        private float _shakeMagnitude;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
        }

        public void SetChaseMode(bool chase)
        {
            _chaseMode = chase;
        }

        public void TriggerShake(float magnitude = 0.16f, float duration = 0.22f)
        {
            if (!SaveManager.Data.cameraShakeEnabled) return;
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, magnitude);
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
        }

        private void LateUpdate()
        {
            Transform target = _chaseMode ? scootyTarget : onFootTarget;
            if (target == null) return;

            Vector3 offset = _chaseMode ? chaseOffset : onFootOffset;
            Vector3 pivot = target.position + Vector3.up * lookAheadHeight;
            Vector3 desiredPos = target.position + target.TransformDirection(offset);

            // Prevent camera clipping in tight turns and the shortcut alley
            Vector3 dir = desiredPos - pivot;
            float dist = dir.magnitude;
            if (dist > 0.1f)
            {
                Vector3 dirNorm = dir / dist;
                if (Physics.SphereCast(pivot, collisionRadius, dirNorm, out RaycastHit hit, dist, collisionMask, QueryTriggerInteraction.Ignore))
                {
                    if (!hit.collider.transform.IsChildOf(target))
                    {
                        float clamped = Mathf.Max(minDistance, hit.distance - 0.2f);
                        desiredPos = pivot + dirNorm * clamped;
                    }
                }
            }

            transform.position = Vector3.Lerp(transform.position, desiredPos, positionSmooth * Time.deltaTime);

            Vector3 lookTarget = pivot + target.forward * (_chaseMode ? 4.5f : 1.2f);
            Quaternion desiredRot = Quaternion.LookRotation((lookTarget - transform.position).normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, rotationSmooth * Time.deltaTime);

            // Modest speed-based FOV
            float speedNorm = (_chaseMode && scootyController != null) ? scootyController.NormalizedSpeed : 0f;
            float targetFov = baseFov + speedNorm * maxSpeedFovBoost;
            if (_cam != null)
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, fovSmooth * Time.deltaTime);

            // Optional brief subtle shake
            if (_shakeTimer > 0f && SaveManager.Data.cameraShakeEnabled)
            {
                _shakeTimer -= Time.deltaTime;
                Vector3 jitter = Random.insideUnitSphere * _shakeMagnitude * (_shakeTimer > 0f ? 1f : 0f);
                transform.position += jitter;
                if (_shakeTimer <= 0f) _shakeMagnitude = 0f;
            }
            else
            {
                _shakeTimer = 0f;
                _shakeMagnitude = 0f;
            }
        }
    }
}
