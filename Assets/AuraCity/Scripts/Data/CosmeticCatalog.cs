using System;
using System.Collections.Generic;
using UnityEngine;

namespace AuraCity.Data
{
    public enum CosmeticSlot
    {
        SuitColor = 0,
        ScootyPaint = 1
    }

    [Serializable]
    public class CosmeticItem
    {
        public string id = "suit_royal_purple";
        public string displayName = "Royal Purple Suit";
        public CosmeticSlot slot = CosmeticSlot.SuitColor;
        public int paisaCost = 0;
        public bool unlockedByDefault = false;
        public Color primaryColor = new Color(0.45f, 0.14f, 0.66f, 1f);
        public Color accentColor = new Color(1.0f, 0.82f, 0.18f, 1f);
        [Range(0f, 1f)] public float metallic = 0.1f;
        [Range(0f, 1f)] public float smoothness = 0.55f;

        [Header("Future Direct-Purchase Pack Extensibility (Unused in Offline Prototype)")]
        public string packId = "";
        public string flavorText = "Full mohalla boss energy.";
    }

    [CreateAssetMenu(fileName = "CosmeticCatalog", menuName = "Aura City/Cosmetic Catalog")]
    public class CosmeticCatalog : ScriptableObject
    {
        public List<CosmeticItem> items = new List<CosmeticItem>();

        public CosmeticItem GetById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].id == id) return items[i];
            }
            return null;
        }

        public List<CosmeticItem> GetBySlot(CosmeticSlot slot)
        {
            var result = new List<CosmeticItem>();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].slot == slot) result.Add(items[i]);
            }
            return result;
        }

        public CosmeticItem GetDefaultForSlot(CosmeticSlot slot)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].slot == slot && items[i].unlockedByDefault)
                    return items[i];
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].slot == slot)
                    return items[i];
            }
            return null;
        }
    }
}
