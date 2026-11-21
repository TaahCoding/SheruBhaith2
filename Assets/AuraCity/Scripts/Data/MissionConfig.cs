using System;
using UnityEngine;

namespace AuraCity.Data
{
    [CreateAssetMenu(fileName = "MissionConfig", menuName = "Aura City/Mission Config")]
    public class MissionConfig : ScriptableObject
    {
        [Header("Identity")]
        public string missionId = "mohalla_samosa_chase";
        public string displayName = "Mohalla Samosa Chase";
        [TextArea] public string subtitle = "Chori hua samosa crate wapas lao, chai stall tak pahunchao!";

        [Header("Timing")]
        public float countdownSeconds = 3f;
        public float timeLimitSeconds = 60f;
        public float recoveryPenaltySeconds = 2f;

        [Header("Van AI Tuning")]
        public float vanBaseSpeed = 14.5f;
        public float vanCornerSpeed = 9.5f;
        public float vanCornerAngleThreshold = 28f;
        public float vanWaypointReachDistance = 3.2f;
        public float[] segmentSpeedMultipliers = new float[]
        {
            1.0f, 1.08f, 0.92f, 0.85f, 1.05f, 0.90f, 1.0f, 0.95f
        };

        [Header("Catch & Reclaim Tuning")]
        public float reclaimDistance = 8.0f;
        public float reclaimDuration = 1.5f;
        public float reclaimMaxSpeedDiff = 9.0f;
        public float reclaimDecayRate = 0.65f;

        [Header("Payouts & Aura")]
        public int basePaisaReward = 200;
        public int maxStylePaisaBonus = 150;
        public float auraToStylePaisaRatio = 0.4f;
        public int completionAuraBonus = 120;
        public int cleanDeliveryAuraBonus = 60;

        public float GetSegmentMultiplier(int index)
        {
            if (segmentSpeedMultipliers == null || segmentSpeedMultipliers.Length == 0)
                return 1f;
            int safeIndex = ((index % segmentSpeedMultipliers.Length) + segmentSpeedMultipliers.Length) % segmentSpeedMultipliers.Length;
            return Mathf.Clamp(segmentSpeedMultipliers[safeIndex], 0.5f, 1.6f);
        }
    }
}
