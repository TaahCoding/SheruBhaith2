using System.Collections.Generic;
using UnityEngine;
using AuraCity.Core;
using AuraCity.Data;

namespace AuraCity.Systems
{
    /// <summary>
    /// Applies equipped or previewed Suit Color and Scooty Paint cosmetics to Sheru and his scooty,
    /// and toggles the Golden Aura Ring payoff unlocked on the first Aura rank-up.
    /// </summary>
    public class CosmeticApplier : MonoBehaviour
    {
        public CosmeticCatalog catalog;
        public AuraRankTrack rankTrack;

        [Header("Renderers")]
        public List<Renderer> suitRenderers = new List<Renderer>();
        public List<Renderer> scootyRenderers = new List<Renderer>();

        [Header("Aura Rank-Up Payoff Visuals")]
        public List<GameObject> goldenAuraRings = new List<GameObject>();

        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
        }

        private void Start()
        {
            ApplyEquippedFromSave();
        }

        public void ApplyEquippedFromSave()
        {
            if (catalog == null) return;
            var suit = catalog.GetById(SaveManager.Data.equippedSuitId) ?? catalog.GetDefaultForSlot(CosmeticSlot.SuitColor);
            var scooty = catalog.GetById(SaveManager.Data.equippedScootyId) ?? catalog.GetDefaultForSlot(CosmeticSlot.ScootyPaint);

            if (suit != null) ApplyCosmeticPreview(suit);
            if (scooty != null) ApplyCosmeticPreview(scooty);
            RefreshAuraRankPayoff();
        }

        public void ApplyCosmeticPreview(CosmeticItem item)
        {
            if (item == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            List<Renderer> targets = item.slot == CosmeticSlot.SuitColor ? suitRenderers : scootyRenderers;
            for (int i = 0; i < targets.Count; i++)
            {
                Renderer r = targets[i];
                if (r == null) continue;

                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", item.primaryColor);
                _mpb.SetColor("_Color", item.primaryColor);
                _mpb.SetFloat("_Metallic", item.metallic);
                _mpb.SetFloat("_Smoothness", item.smoothness);
                r.SetPropertyBlock(_mpb);
            }
        }

        public void RefreshAuraRankPayoff()
        {
            bool unlocked = false;
            if (rankTrack != null)
            {
                var tier = rankTrack.GetCurrentTier(SaveManager.Data.totalAura);
                unlocked = tier != null && tier.unlocksGoldenAuraRing;
            }

            for (int i = 0; i < goldenAuraRings.Count; i++)
            {
                if (goldenAuraRings[i] != null)
                    goldenAuraRings[i].SetActive(unlocked);
            }
        }
    }
}
