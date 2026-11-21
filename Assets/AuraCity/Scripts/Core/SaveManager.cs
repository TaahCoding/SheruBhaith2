using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AuraCity.Core
{
    [Serializable]
    public class SaveDataV1
    {
        public int saveVersion = 1;
        public int cash = 0;
        public int totalAura = 0;
        public int bestScore = 0;
        public float bestCompletionTime = -1f;
        public List<string> ownedCosmetics = new List<string>();
        public string equippedSuitId = "suit_royal_purple";
        public string equippedScootyId = "scooty_bubblegum_pink";
        public bool cameraShakeEnabled = true;
        public int highestRankIndex = 0;
    }

    public static class SaveManager
    {
        private const int CurrentVersion = 1;
        private const string FileName = "auracity_save.json";
        private static SaveDataV1 _data;

        public static SaveDataV1 Data
        {
            get
            {
                if (_data == null) Load();
                return _data;
            }
        }

        public static string SaveFilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static void Load()
        {
            try
            {
                if (File.Exists(SaveFilePath))
                {
                    string json = File.ReadAllText(SaveFilePath);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var loaded = JsonUtility.FromJson<SaveDataV1>(json);
                        if (loaded != null && loaded.saveVersion >= 1)
                        {
                            _data = Sanitize(loaded);
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AuraCity] Save file unreadable, falling back to defaults: {ex.Message}");
            }

            _data = CreateDefault();
            Save();
        }

        public static void Save()
        {
            if (_data == null) _data = CreateDefault();
            _data.saveVersion = CurrentVersion;
            try
            {
                string dir = Path.GetDirectoryName(SaveFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string json = JsonUtility.ToJson(_data, true);
                File.WriteAllText(SaveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AuraCity] Failed to persist save data: {ex.Message}");
            }
        }

        public static bool IsOwned(string cosmeticId)
        {
            if (string.IsNullOrEmpty(cosmeticId)) return false;
            return Data.ownedCosmetics != null && Data.ownedCosmetics.Contains(cosmeticId);
        }

        public static bool TryPurchaseCosmetic(string cosmeticId, int cost)
        {
            if (string.IsNullOrEmpty(cosmeticId)) return false;
            if (IsOwned(cosmeticId)) return true;
            if (Data.cash < cost) return false;

            Data.cash -= cost;
            Data.ownedCosmetics.Add(cosmeticId);
            Save();
            return true;
        }

        public static void EquipSuit(string cosmeticId)
        {
            if (!IsOwned(cosmeticId)) return;
            Data.equippedSuitId = cosmeticId;
            Save();
        }

        public static void EquipScooty(string cosmeticId)
        {
            if (!IsOwned(cosmeticId)) return;
            Data.equippedScootyId = cosmeticId;
            Save();
        }

        public static void SetCameraShake(bool enabled)
        {
            Data.cameraShakeEnabled = enabled;
            Save();
        }

        private static SaveDataV1 CreateDefault()
        {
            return new SaveDataV1
            {
                saveVersion = CurrentVersion,
                cash = 0,
                totalAura = 0,
                bestScore = 0,
                bestCompletionTime = -1f,
                ownedCosmetics = new List<string>
                {
                    "suit_royal_purple",
                    "scooty_bubblegum_pink"
                },
                equippedSuitId = "suit_royal_purple",
                equippedScootyId = "scooty_bubblegum_pink",
                cameraShakeEnabled = true,
                highestRankIndex = 0
            };
        }

        private static SaveDataV1 Sanitize(SaveDataV1 d)
        {
            if (d.ownedCosmetics == null) d.ownedCosmetics = new List<string>();
            if (!d.ownedCosmetics.Contains("suit_royal_purple"))
                d.ownedCosmetics.Add("suit_royal_purple");
            if (!d.ownedCosmetics.Contains("scooty_bubblegum_pink"))
                d.ownedCosmetics.Add("scooty_bubblegum_pink");
            if (string.IsNullOrEmpty(d.equippedSuitId) || !d.ownedCosmetics.Contains(d.equippedSuitId))
                d.equippedSuitId = "suit_royal_purple";
            if (string.IsNullOrEmpty(d.equippedScootyId) || !d.ownedCosmetics.Contains(d.equippedScootyId))
                d.equippedScootyId = "scooty_bubblegum_pink";
            d.cash = Mathf.Max(0, d.cash);
            d.totalAura = Mathf.Max(0, d.totalAura);
            d.bestScore = Mathf.Max(0, d.bestScore);
            d.highestRankIndex = Mathf.Max(0, d.highestRankIndex);
            return d;
        }
    }
}
