using UnityEngine;
using AuraCity.Core;

namespace AuraCity.Gameplay
{
    /// <summary>
    /// On-foot controller for Sheru Bhai inside the Garage courtyard.
    /// Features his signature dramatic swagger walk bob and proximity interaction with the pink scooty.
    /// </summary>
    public class SheruCharacterController : MonoBehaviour
    {
        [Header("Movement")]
        public float walkSpeed = 4.6f;
        public float turnSpeed = 10f;
        public float swaggerBobFrequency = 8.5f;
        public float swaggerBobHeight = 0.08f;
        public float swaggerTiltAngle = 5.5f;
        public float courtyardRadius = 11.5f;

        [Header("References")]
        public Transform visualRoot;
        public Transform scootyTarget;
        public Transform courtyardCenter;
        public float interactDistance = 3.8f;

        public bool IsNearScooty { get; private set; }
        public bool ControlEnabled { get; set; } = true;

        private float _walkCycle;
        private Vector3 _baseVisualLocalPos;
        private float _poseTimer;
        private bool _playingMountPose;

        private void Start()
        {
            if (visualRoot != null)
                _baseVisualLocalPos = visualRoot.localPosition;
        }

        public void ResetToSpawn(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            _playingMountPose = false;
            _poseTimer = 0f;
            _walkCycle = 0f;
            if (visualRoot != null)
            {
                visualRoot.localPosition = _baseVisualLocalPos;
                visualRoot.localRotation = Quaternion.identity;
            }
            gameObject.SetActive(true);
        }

        public void PlayMountPose(float duration)
        {
            _playingMountPose = true;
            _poseTimer = duration;
        }

        private void Update()
        {
            if (scootyTarget != null)
            {
                float dist = Vector3.Distance(transform.position, scootyTarget.position);
                IsNearScooty = dist <= interactDistance;
            }
            else
            {
                IsNearScooty = false;
            }

            if (_playingMountPose)
            {
                _poseTimer -= Time.deltaTime;
                if (visualRoot != null)
                {
                    float bounce = Mathf.Sin(_poseTimer * 18f) * 0.14f;
                    visualRoot.localPosition = _baseVisualLocalPos + Vector3.up * Mathf.Abs(bounce);
                    visualRoot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_poseTimer * 12f) * 18f, 0f);
                }
                if (_poseTimer <= 0f) _playingMountPose = false;
                return;
            }

            if (!ControlEnabled || AuraCityInputReader.Instance == null)
                return;

            float h = AuraCityInputReader.Instance.Steer;
            float v = AuraCityInputReader.Instance.MoveVertical;
            Vector3 inputDir = new Vector3(h, 0f, v);

            if (Camera.main != null && inputDir.sqrMagnitude > 0.01f)
            {
                Vector3 camFwd = Camera.main.transform.forward;
                camFwd.y = 0f;
                camFwd.Normalize();
                Vector3 camRight = Camera.main.transform.right;
                camRight.y = 0f;
                camRight.Normalize();
                inputDir = (camFwd * v + camRight * h);
            }

            if (inputDir.sqrMagnitude > 0.02f)
            {
                Vector3 moveDir = inputDir.normalized;
                Vector3 nextPos = transform.position + moveDir * (walkSpeed * Time.deltaTime);

                // Keep Sheru cleanly inside the garage courtyard bounds
                if (courtyardCenter != null)
                {
                    Vector3 offset = nextPos - courtyardCenter.position;
                    offset.y = 0f;
                    if (offset.magnitude > courtyardRadius)
                    {
                        offset = offset.normalized * courtyardRadius;
                        nextPos = new Vector3(courtyardCenter.position.x + offset.x, nextPos.y, courtyardCenter.position.z + offset.z);
                    }
                }

                transform.position = nextPos;
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);

                _walkCycle += Time.deltaTime * swaggerBobFrequency;
                if (visualRoot != null)
                {
                    float bob = Mathf.Abs(Mathf.Sin(_walkCycle)) * swaggerBobHeight;
                    float sway = Mathf.Sin(_walkCycle) * swaggerTiltAngle;
                    visualRoot.localPosition = _baseVisualLocalPos + new Vector3(0f, bob, 0f);
                    visualRoot.localRotation = Quaternion.Euler(0f, 0f, sway);
                }
            }
            else if (visualRoot != null)
            {
                visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, _baseVisualLocalPos, 10f * Time.deltaTime);
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.identity, 10f * Time.deltaTime);
            }
        }
    }
}
