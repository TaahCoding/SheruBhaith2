using UnityEngine;

namespace AuraCity.Gameplay
{
    /// <summary>
    /// Neighborhood NPC spectator that cheers and jumps when Sheru pulls off a clean combo
    /// or finishes a samosa delivery.
    /// </summary>
    public class NpcCrowdReactor : MonoBehaviour
    {
        public Transform bodyVisual;
        public float cheerDuration = 1.8f;

        private float _cheerTimer;
        private Vector3 _baseLocalPos;

        private void Start()
        {
            if (bodyVisual == null) bodyVisual = transform;
            _baseLocalPos = bodyVisual.localPosition;
        }

        public void TriggerCheer()
        {
            _cheerTimer = cheerDuration;
        }

        private void Update()
        {
            if (_cheerTimer > 0f)
            {
                _cheerTimer -= Time.deltaTime;
                float jump = Mathf.Abs(Mathf.Sin(Time.time * 13f)) * 0.42f;
                bodyVisual.localPosition = _baseLocalPos + Vector3.up * jump;
                bodyVisual.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 10f) * 20f, 0f);
            }
            else
            {
                bodyVisual.localPosition = Vector3.Lerp(bodyVisual.localPosition, _baseLocalPos, 8f * Time.deltaTime);
                bodyVisual.localRotation = Quaternion.Slerp(bodyVisual.localRotation, Quaternion.identity, 8f * Time.deltaTime);
            }
        }
    }
}
