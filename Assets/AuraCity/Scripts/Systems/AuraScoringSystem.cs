using System;
using System.Collections.Generic;
using UnityEngine;
using AuraCity.Core;
using AuraCity.Data;

namespace AuraCity.Systems
{
    public enum AuraEventType
    {
        DriftExit,
        NearMiss,
        RampLanding,
        CleanDelivery
    }

    /// <summary>
    /// Tracks run Aura, combo chaining across distinct skill events, temporary Tadban Power meter,
    /// anti-farming cooldowns, and Hinglish stunt callouts.
    /// </summary>
    public class AuraScoringSystem : MonoBehaviour
    {
        [Header("Config")]
        public PowerConfig powerConfig;

        [Header("Base Aura Awards")]
        public int driftExitAura = 45;
        public int nearMissAura = 35;
        public int rampLandingAura = 55;

        [Header("Combo & Anti-Farming")]
        public float comboWindowSeconds = 5.5f;
        public float driftAwardCooldown = 1.6f;
        public float nearMissAwardCooldown = 0.85f;
        public float rampAwardCooldown = 2.0f;

        public int RunAura { get; private set; }
        public int CurrentCombo { get; private set; }
        public int BestCombo { get; private set; }
        public float ComboMultiplier { get; private set; } = 1f;
        public float CurrentPower { get; private set; }
        public float MaxPower => powerConfig != null ? powerConfig.maxPower : 100f;
        public float NormalizedPower => Mathf.Clamp01(CurrentPower / Mathf.Max(1f, MaxPower));
        public bool IsPowerFull => CurrentPower >= MaxPower - 0.01f;
        public int HardCollisionsThisRun { get; private set; }

        public event Action<string, Color> OnStuntBanner;
        public event Action<int> OnCleanComboFinished;
        public event Action OnPowerBecameFull;

        private float _comboTimer;
        private readonly HashSet<AuraEventType> _distinctEventsInChain = new HashSet<AuraEventType>();
        private float _lastDriftAwardTime = -99f;
        private float _lastNearMissAwardTime = -99f;
        private float _lastRampAwardTime = -99f;
        private bool _powerFullAnnounced;

        public void ResetRun()
        {
            RunAura = 0;
            CurrentCombo = 0;
            BestCombo = 0;
            ComboMultiplier = 1f;
            CurrentPower = 0f;
            HardCollisionsThisRun = 0;
            _comboTimer = 0f;
            _distinctEventsInChain.Clear();
            _lastDriftAwardTime = -99f;
            _lastNearMissAwardTime = -99f;
            _lastRampAwardTime = -99f;
            _powerFullAnnounced = false;
        }

        private void Update()
        {
            if (CurrentCombo > 0 && _comboTimer > 0f)
            {
                _comboTimer -= Time.deltaTime;
                if (_comboTimer <= 0f)
                {
                    int completedCombo = CurrentCombo;
                    CurrentCombo = 0;
                    ComboMultiplier = 1f;
                    _distinctEventsInChain.Clear();

                    if (completedCombo >= 2)
                    {
                        OnCleanComboFinished?.Invoke(completedCombo);
                    }
                }
            }
        }

        public void AwardDriftExit(float driftDuration)
        {
            if (Time.time - _lastDriftAwardTime < driftAwardCooldown) return;
            _lastDriftAwardTime = Time.time;

            int bonus = driftDuration > 1.4f ? 15 : 0;
            float powerGain = powerConfig != null ? powerConfig.driftExitPowerGain : 34f;
            AwardSkillEvent(AuraEventType.DriftExit, driftExitAura + bonus, powerGain, "Full Swag Drift!");
        }

        public void AwardNearMiss()
        {
            if (Time.time - _lastNearMissAwardTime < nearMissAwardCooldown) return;
            _lastNearMissAwardTime = Time.time;

            float powerGain = powerConfig != null ? powerConfig.nearMissPowerGain : 26f;
            AwardSkillEvent(AuraEventType.NearMiss, nearMissAura, powerGain, "Bach Gaya Bhai!");
        }

        public void AwardRampLanding()
        {
            if (Time.time - _lastRampAwardTime < rampAwardCooldown) return;
            _lastRampAwardTime = Time.time;

            float powerGain = powerConfig != null ? powerConfig.rampLandingPowerGain : 38f;
            AwardSkillEvent(AuraEventType.RampLanding, rampLandingAura, powerGain, "Hawa Mein Swag!");
        }

        public void AwardBonusAura(int amount, string bannerText)
        {
            if (amount <= 0) return;
            RunAura += amount;
            if (!string.IsNullOrEmpty(bannerText))
                OnStuntBanner?.Invoke($"{bannerText}  Aura +{amount}", new Color(1f, 0.85f, 0.2f, 1f));
        }

        public void RegisterHardCollision()
        {
            HardCollisionsThisRun++;
            BreakCombo("Arey Bhai! Combo Tut Gaya!");
        }

        public void BreakCombo(string reasonBanner = null)
        {
            bool hadCombo = CurrentCombo > 0;
            CurrentCombo = 0;
            ComboMultiplier = 1f;
            _comboTimer = 0f;
            _distinctEventsInChain.Clear();

            if (hadCombo && !string.IsNullOrEmpty(reasonBanner))
            {
                OnStuntBanner?.Invoke(reasonBanner, new Color(1f, 0.35f, 0.25f, 1f));
            }
        }

        public bool ConsumeFullPower()
        {
            if (!IsPowerFull) return false;
            CurrentPower = 0f;
            _powerFullAnnounced = false;
            return true;
        }

        private void AwardSkillEvent(AuraEventType eventType, int baseAura, float basePower, string label)
        {
            CurrentCombo++;
            if (CurrentCombo > BestCombo) BestCombo = CurrentCombo;
            _comboTimer = comboWindowSeconds;

            bool isNewDistinct = _distinctEventsInChain.Add(eventType);
            ComboMultiplier = Mathf.Min(4.0f, 1.0f + (_distinctEventsInChain.Count - 1) * 0.5f + (CurrentCombo >= 4 ? 0.5f : 0f));

            int awardedAura = Mathf.RoundToInt(baseAura * ComboMultiplier);
            RunAura += awardedAura;

            float extraPower = isNewDistinct && CurrentCombo > 1 && powerConfig != null ? powerConfig.comboBonusPowerGain : 0f;
            CurrentPower = Mathf.Min(MaxPower, CurrentPower + basePower + extraPower);

            if (AuraAudioManager.Instance != null)
                AuraAudioManager.Instance.PlayAuraGain();

            string multSuffix = ComboMultiplier > 1.05f ? $" ({ComboMultiplier:0.0}x)" : "";
            OnStuntBanner?.Invoke($"{label}  Aura +{awardedAura}{multSuffix}", new Color(1f, 0.88f, 0.22f, 1f));

            if (IsPowerFull && !_powerFullAnnounced)
            {
                _powerFullAnnounced = true;
                OnPowerBecameFull?.Invoke();
                OnStuntBanner?.Invoke("TADBAN FULL! Press E / Tap TADBAN!", new Color(1f, 0.48f, 0.14f, 1f));
            }
        }
    }
}
