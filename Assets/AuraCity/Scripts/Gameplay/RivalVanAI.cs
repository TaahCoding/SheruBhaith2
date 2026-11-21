using System.Collections.Generic;
using UnityEngine;
using AuraCity.Data;

namespace AuraCity.Gameplay
{
    /// <summary>
    /// Deterministic waypoint-based AI for the monkey's stolen-samosa delivery van.
    /// Supports configurable segment speeds, corner slowdown, Tadban slowdown/wobble,
    /// and marked tiffin/spoon attachment points.
    /// </summary>
    public class RivalVanAI : MonoBehaviour
    {
        [Header("Route")]
        public List<Transform> waypoints = new List<Transform>();
        public MissionConfig missionConfig;

        [Header("Visuals & Attachment Points")]
        public Transform chassisVisual;
        public Transform monkeyDriverVisual;
        public GameObject stolenCrateVisual;
        public List<Transform> tiffinAttachPoints = new List<Transform>();
        public Transform spoonBumperPoint;

        public bool IsMoving { get; set; }
        public float CurrentSpeed { get; private set; }
        public bool HasCrate { get; private set; } = true;
        public bool IsSlowedByTadban => _tadbanSlowTimer > 0f;

        private int _currentWaypointIndex;
        private float _tadbanSlowTimer;
        private float _tadbanSlowMultiplier = 1f;
        private bool _reactedToCurrentTadban;
        private float _wobblePhase;
        private Vector3 _spawnPos;
        private Quaternion _spawnRot;
        private bool _spawnCached;

        private void Awake()
        {
            CacheSpawn();
        }

        private void CacheSpawn()
        {
            if (_spawnCached) return;
            _spawnPos = transform.position;
            _spawnRot = transform.rotation;
            _spawnCached = true;
        }

        public void ResetVan()
        {
            CacheSpawn();
            transform.SetPositionAndRotation(_spawnPos, _spawnRot);
            _currentWaypointIndex = 0;
            _tadbanSlowTimer = 0f;
            _tadbanSlowMultiplier = 1f;
            _reactedToCurrentTadban = false;
            IsMoving = false;
            CurrentSpeed = 0f;
            SetHasCrate(true);
            if (chassisVisual != null) chassisVisual.localRotation = Quaternion.identity;
        }

        public void SetHasCrate(bool hasCrate)
        {
            HasCrate = hasCrate;
            if (stolenCrateVisual != null)
                stolenCrateVisual.SetActive(hasCrate);
        }

        public void ApplyTadbanSlow(float duration, float speedMultiplier)
        {
            // React once per Tadban activation
            if (_reactedToCurrentTadban && _tadbanSlowTimer > 0f) return;
            _reactedToCurrentTadban = true;
            _tadbanSlowTimer = duration;
            _tadbanSlowMultiplier = Mathf.Clamp(speedMultiplier, 0.25f, 0.9f);
        }

        private void Update()
        {
            if (_tadbanSlowTimer > 0f)
            {
                _tadbanSlowTimer -= Time.deltaTime;
                if (_tadbanSlowTimer <= 0f)
                {
                    _tadbanSlowMultiplier = 1f;
                    _reactedToCurrentTadban = false;
                }
            }

            if (monkeyDriverVisual != null)
            {
                float bounce = Mathf.Sin(Time.time * (IsMoving ? 10f : 4f)) * 0.05f;
                Vector3 lp = monkeyDriverVisual.localPosition;
                monkeyDriverVisual.localPosition = new Vector3(lp.x, 1.35f + bounce, lp.z);
            }

            if (!IsMoving || waypoints == null || waypoints.Count == 0)
            {
                CurrentSpeed = 0f;
                return;
            }

            Transform targetWp = waypoints[_currentWaypointIndex];
            if (targetWp == null) return;

            Vector3 toTarget = targetWp.position - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            float reachDist = missionConfig != null ? missionConfig.vanWaypointReachDistance : 3.2f;
            if (dist <= reachDist)
            {
                _currentWaypointIndex = (_currentWaypointIndex + 1) % waypoints.Count;
                targetWp = waypoints[_currentWaypointIndex];
                toTarget = targetWp.position - transform.position;
                toTarget.y = 0f;
            }

            if (toTarget.sqrMagnitude > 0.01f)
            {
                Vector3 desiredDir = toTarget.normalized;
                float angleToTurn = Vector3.Angle(transform.forward, desiredDir);
                float baseSpd = missionConfig != null ? missionConfig.vanBaseSpeed : 14.5f;
                float cornerSpd = missionConfig != null ? missionConfig.vanCornerSpeed : 9.5f;
                float cornerThreshold = missionConfig != null ? missionConfig.vanCornerAngleThreshold : 28f;
                float segMult = missionConfig != null ? missionConfig.GetSegmentMultiplier(_currentWaypointIndex) : 1f;

                float targetSpeed = angleToTurn > cornerThreshold ? cornerSpd : baseSpd * segMult;
                targetSpeed *= _tadbanSlowMultiplier;

                CurrentSpeed = Mathf.Lerp(CurrentSpeed, targetSpeed, 4.5f * Time.deltaTime);

                Quaternion targetRot = Quaternion.LookRotation(desiredDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 5.5f * Time.deltaTime);
                transform.position += transform.forward * (CurrentSpeed * Time.deltaTime);
            }

            if (chassisVisual != null)
            {
                if (_tadbanSlowTimer > 0f)
                {
                    _wobblePhase += Time.deltaTime * 16f;
                    chassisVisual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_wobblePhase) * 6.5f);
                }
                else
                {
                    chassisVisual.localRotation = Quaternion.Slerp(chassisVisual.localRotation, Quaternion.identity, 8f * Time.deltaTime);
                }
            }
        }
    }
}
