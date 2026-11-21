using System;
using System.Collections.Generic;
using UnityEngine;

namespace AuraCity.Data
{
    [Serializable]
    public class AuraRankTier
    {
        public string rankTitle = "Gali Rookie";
        public int minAura = 0;
        public Color badgeColor = new Color(0.85f, 0.72f, 0.35f, 1f);
        public bool unlocksGoldenAuraRing = false;
        public string payoffNote = "Start building mohalla respect.";
    }

    [CreateAssetMenu(fileName = "AuraRankTrack", menuName = "Aura City/Aura Rank Track")]
    public class AuraRankTrack : ScriptableObject
    {
        public List<AuraRankTier> tiers = new List<AuraRankTier>
        {
            new AuraRankTier
            {
                rankTitle = "Gali Rookie",
                minAura = 0,
                badgeColor = new Color(0.75f, 0.75f, 0.82f, 1f),
                unlocksGoldenAuraRing = false,
                payoffNote = "Prove yourself on the pink scooty."
            },
            new AuraRankTier
            {
                rankTitle = "Chai Street Star",
                minAura = 200,
                badgeColor = new Color(1f, 0.78f, 0.22f, 1f),
                unlocksGoldenAuraRing = true,
                payoffNote = "Unlocked: Golden Aura Halo in Garage & Chase!"
            },
            new AuraRankTier
            {
                rankTitle = "Mohalla Boss",
                minAura = 550,
                badgeColor = new Color(1f, 0.45f, 0.15f, 1f),
                unlocksGoldenAuraRing = true,
                payoffNote = "Every chai stall salutes Sheru Bhai."
            },
            new AuraRankTier
            {
                rankTitle = "AURA MAHARAJA",
                minAura = 1100,
                badgeColor = new Color(0.88f, 0.24f, 0.96f, 1f),
                unlocksGoldenAuraRing = true,
                payoffNote = "Peak Indian Brainrot Legend."
            }
        };

        public int GetRankIndex(int totalAura)
        {
            int index = 0;
            for (int i = 0; i < tiers.Count; i++)
            {
                if (totalAura >= tiers[i].minAura)
                    index = i;
            }
            return index;
        }

        public AuraRankTier GetCurrentTier(int totalAura)
        {
            if (tiers == null || tiers.Count == 0)
                return new AuraRankTier();
            return tiers[GetRankIndex(totalAura)];
        }

        public AuraRankTier GetNextTier(int totalAura)
        {
            int idx = GetRankIndex(totalAura);
            if (tiers == null || idx + 1 >= tiers.Count) return null;
            return tiers[idx + 1];
        }

        public float GetProgressToNext(int totalAura)
        {
            if (tiers == null || tiers.Count == 0) return 1f;
            int idx = GetRankIndex(totalAura);
            if (idx + 1 >= tiers.Count) return 1f;
            int currMin = tiers[idx].minAura;
            int nextMin = tiers[idx + 1].minAura;
            if (nextMin <= currMin) return 1f;
            return Mathf.Clamp01((float)(totalAura - currMin) / (nextMin - currMin));
        }
    }
}
