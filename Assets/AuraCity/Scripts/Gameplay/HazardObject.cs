using UnityEngine;

namespace AuraCity.Gameplay
{
    public enum HazardType
    {
        Crate = 0,
        Puddle = 1,
        SlowCart = 2
    }

    /// <summary>
    /// Mohalla road hazard with per-object cooldown guards so parking beside
    /// or repeatedly tapping an obstacle cannot farm Aura or spam collision events.
    /// </summary>
    public class HazardObject : MonoBehaviour
    {
        public HazardType hazardType = HazardType.Crate;
        public float nearMissCooldownSeconds = 6.0f;
        public float collisionCooldownSeconds = 1.5f;

        [Header("Optional Slow Cart Patrol")]
        public bool patrolEnabled = false;
        public Vector3 patrolOffset = new Vector3(0f, 0f, 8f);
        public float patrolSpeed = 2.2f;

        private float _lastNearMissTime = -999f;
        private float _lastCollisionTime = -999f;
        private Vector3 _originPos;
        private bool _originCached;

        private void Awake()
        {
            _originPos = transform.position;
            _originCached = true;
        }

        public void ResetHazard()
        {
            _lastNearMissTime = -999f;
            _lastCollisionTime = -999f;
            if (_originCached)
                transform.position = _originPos;
        }

        public bool CanAwardNearMiss()
        {
            return (Time.time - _lastNearMissTime) >= nearMissCooldownSeconds;
        }

        public void MarkNearMissAwarded()
        {
            _lastNearMissTime = Time.time;
        }

        public bool CanTriggerCollisionPenalty()
        {
            return (Time.time - _lastCollisionTime) >= collisionCooldownSeconds;
        }

        public void MarkCollisionTriggered()
        {
            _lastCollisionTime = Time.time;
        }

        private void Update()
        {
            if (patrolEnabled && hazardType == HazardType.SlowCart && _originCached)
            {
                float t = Mathf.PingPong(Time.time * (patrolSpeed / Mathf.Max(0.5f, patrolOffset.magnitude)), 1f);
                transform.position = Vector3.Lerp(_originPos, _originPos + patrolOffset, t);
            }
        }
    }
}
