using System;
using System.Collections.Generic;
using UnityEngine;
using AuraCity.Core;

namespace AuraCity.Gameplay
{
    /// <summary>
    /// The neighborhood Chai Stall: handles samosa crate delivery, wobbling chai cups
    /// when Sheru drifts past, and the Chaiwala NPC who reacts to the Tadban spoon gag.
    /// </summary>
    public class ChaiStallZone : MonoBehaviour
    {
        [Header("Delivery & Props")]
        public Transform deliveryMarker;
        public Transform chaiwalaNpc;
        public List<Transform> chaiCups = new List<Transform>();
        public float driftWobbleRadius = 11f;

        public event Action OnPlayerEnteredDeliveryZone;

        private float _wobbleTimer;
        private float _chaiwalaBounceTimer;
        private Vector3 _chaiwalaBaseLocalPos;

        private void Start()
        {
            if (chaiwalaNpc != null)
                _chaiwalaBaseLocalPos = chaiwalaNpc.localPosition;
        }

        public void TriggerCupWobble()
        {
            _wobbleTimer = 1.6f;
            if (AuraAudioManager.Instance != null)
                AuraAudioManager.Instance.PlayCupWobble();
        }

        public void TriggerChaiwalaReaction()
        {
            _chaiwalaBounceTimer = 2.2f;
        }

        public void CheckDriftPass(Vector3 scootyPos, bool isDrifting)
        {
            if (!isDrifting || _wobbleTimer > 0.35f) return;
            if (Vector3.Distance(transform.position, scootyPos) <= driftWobbleRadius)
            {
                TriggerCupWobble();
            }
        }

        private void Update()
        {
            if (_wobbleTimer > 0f)
            {
                _wobbleTimer -= Time.deltaTime;
                float angle = Mathf.Sin(Time.time * 26f) * 16f * Mathf.Clamp01(_wobbleTimer);
                for (int i = 0; i < chaiCups.Count; i++)
                {
                    if (chaiCups[i] != null)
                        chaiCups[i].localRotation = Quaternion.Euler(angle, 0f, -angle * 0.7f);
                }
            }

            if (_chaiwalaBounceTimer > 0f && chaiwalaNpc != null)
            {
                _chaiwalaBounceTimer -= Time.deltaTime;
                float jump = Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.28f;
                chaiwalaNpc.localPosition = _chaiwalaBaseLocalPos + Vector3.up * jump;
            }
            else if (chaiwalaNpc != null)
            {
                chaiwalaNpc.localPosition = Vector3.Lerp(chaiwalaNpc.localPosition, _chaiwalaBaseLocalPos, 8f * Time.deltaTime);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<ScootyController>() != null)
            {
                OnPlayerEnteredDeliveryZone?.Invoke();
            }
        }
    }
}
