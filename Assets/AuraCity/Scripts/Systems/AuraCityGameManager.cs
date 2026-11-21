using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AuraCity.Core;
using AuraCity.Data;
using AuraCity.Gameplay;

namespace AuraCity.Systems
{
    public enum GameState
    {
        Garage,
        Countdown,
        Chase,
        ReturnToChaiStall,
        Results,
        Paused
    }

    public struct MissionResultData
    {
        public bool victory;
        public int cashEarned;
        public int auraEarned;
        public int bestCombo;
        public float missionTime;
        public bool rankedUp;
        public string newRankTitle;
    }

    /// <summary>
    /// Central offline state machine for Sheru Bhai: AURA CITY.
    /// Manages Garage -> Countdown -> Chase -> Reclaim -> Delivery -> Results -> Retry/Garage
    /// with strict single-resolution and single-payout guards.
    /// </summary>
    public class AuraCityGameManager : MonoBehaviour
    {
        public static AuraCityGameManager Instance { get; private set; }

        [Header("Configs")]
        public MissionConfig missionConfig;
        public AuraRankTrack rankTrack;

        [Header("Scene References")]
        public SheruCharacterController sheruOnFoot;
        public ScootyController scooty;
        public AuraFollowCamera followCamera;
        public RivalVanAI rivalVan;
        public ChaiStallZone chaiStall;
        public AuraScoringSystem scoringSystem;
        public TadbanController tadbanController;
        public CosmeticApplier cosmeticApplier;
        public CheckpointTracker checkpointTracker;

        [Header("Spawn Transforms")]
        public Transform sheruGarageSpawn;
        public Transform scootyGarageSpawn;
        public Transform scootyChaseStart;

        [Header("World Reactors")]
        public List<HazardObject> hazards = new List<HazardObject>();
        public List<NpcCrowdReactor> npcCrowd = new List<NpcCrowdReactor>();

        public GameState CurrentState { get; private set; } = GameState.Garage;
        public float TimeRemaining { get; private set; }
        public float CountdownRemaining { get; private set; }
        public float ReclaimProgress { get; private set; }
        public bool IsReclaiming { get; private set; }
        public MissionResultData LastResult { get; private set; }

        public event Action<GameState> OnStateChanged;
        public event Action<MissionResultData> OnMissionCompleted;
        public event Action<string, Color> OnBannerMessage;

        private GameState _stateBeforePause;
        private bool _missionResolved;
        private bool _payoutCommitted;
        private float _elapsedMissionTime;
        private Coroutine _startRoutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            SaveManager.Load();
        }

        private void OnEnable()
        {
            if (scooty != null)
            {
                scooty.OnCleanDriftExit += HandleDriftExit;
                scooty.OnNearMiss += HandleNearMiss;
                scooty.OnCleanRampLanding += HandleRampLanding;
                scooty.OnHardCollision += HandleHardCollision;
                scooty.OnRecoveredFromStuckOrFlip += HandleRecovery;
            }
            if (chaiStall != null)
                chaiStall.OnPlayerEnteredDeliveryZone += HandleDeliveryZoneEntered;

            if (scoringSystem != null)
                scoringSystem.OnCleanComboFinished += HandleCleanComboFinished;
        }

        private void OnDisable()
        {
            if (scooty != null)
            {
                scooty.OnCleanDriftExit -= HandleDriftExit;
                scooty.OnNearMiss -= HandleNearMiss;
                scooty.OnCleanRampLanding -= HandleRampLanding;
                scooty.OnHardCollision -= HandleHardCollision;
                scooty.OnRecoveredFromStuckOrFlip -= HandleRecovery;
            }
            if (chaiStall != null)
                chaiStall.OnPlayerEnteredDeliveryZone -= HandleDeliveryZoneEntered;

            if (scoringSystem != null)
                scoringSystem.OnCleanComboFinished -= HandleCleanComboFinished;

            if (AuraCityInputReader.Instance != null)
            {
                AuraCityInputReader.Instance.OnInteractOrTadbanPressed -= HandleInteractOrTadban;
                AuraCityInputReader.Instance.OnPausePressed -= HandlePauseToggle;
            }
        }

        private void Start()
        {
            if (AuraCityInputReader.Instance != null)
            {
                AuraCityInputReader.Instance.OnInteractOrTadbanPressed += HandleInteractOrTadban;
                AuraCityInputReader.Instance.OnPausePressed += HandlePauseToggle;
            }
            EnterGarage();
        }

        public void EnterGarage()
        {
            Time.timeScale = 1f;
            if (_startRoutine != null) { StopCoroutine(_startRoutine); _startRoutine = null; }
            if (tadbanController != null) tadbanController.CleanupAllEffects();
            if (scoringSystem != null) scoringSystem.ResetRun();
            if (AuraCityInputReader.Instance != null) AuraCityInputReader.Instance.ClearTouchState();

            ResetWorldObjects();

            if (scooty != null && scootyGarageSpawn != null)
            {
                scooty.DrivingEnabled = false;
                scooty.AutoAccelerateActive = false;
                scooty.ResetScooty(scootyGarageSpawn.position, scootyGarageSpawn.rotation, false);
            }

            if (sheruOnFoot != null && sheruGarageSpawn != null)
            {
                sheruOnFoot.ResetToSpawn(sheruGarageSpawn.position, sheruGarageSpawn.rotation);
                sheruOnFoot.ControlEnabled = true;
            }

            if (followCamera != null) followCamera.SetChaseMode(false);
            if (cosmeticApplier != null) cosmeticApplier.ApplyEquippedFromSave();

            ReclaimProgress = 0f;
            IsReclaiming = false;
            _missionResolved = false;
            _payoutCommitted = false;

            SetState(GameState.Garage);
        }

        public void StartChaseFromGarage()
        {
            if (CurrentState != GameState.Garage) return;
            if (_startRoutine != null) StopCoroutine(_startRoutine);
            _startRoutine = StartCoroutine(MountAndStartCountdown(true));
        }

        public void RetryMission()
        {
            Time.timeScale = 1f;
            if (_startRoutine != null) StopCoroutine(_startRoutine);
            _startRoutine = StartCoroutine(MountAndStartCountdown(false));
        }

        private IEnumerator MountAndStartCountdown(bool playMountPose)
        {
            Time.timeScale = 1f;
            if (tadbanController != null) tadbanController.CleanupAllEffects();
            if (scoringSystem != null) scoringSystem.ResetRun();
            if (AuraCityInputReader.Instance != null) AuraCityInputReader.Instance.ClearTouchState();

            _missionResolved = false;
            _payoutCommitted = false;
            ReclaimProgress = 0f;
            IsReclaiming = false;
            _elapsedMissionTime = 0f;
            TimeRemaining = missionConfig != null ? missionConfig.timeLimitSeconds : 60f;

            ResetWorldObjects();

            if (playMountPose && sheruOnFoot != null)
            {
                sheruOnFoot.ControlEnabled = false;
                sheruOnFoot.PlayMountPose(0.55f);
                yield return new WaitForSeconds(0.55f);
            }

            if (sheruOnFoot != null) sheruOnFoot.gameObject.SetActive(false);

            Transform startTf = scootyChaseStart != null ? scootyChaseStart : scootyGarageSpawn;
            if (scooty != null && startTf != null)
            {
                scooty.DrivingEnabled = false;
                scooty.AutoAccelerateActive = false;
                scooty.ResetScooty(startTf.position, startTf.rotation, true);
            }

            if (checkpointTracker != null) checkpointTracker.ResetTracker();
            if (followCamera != null) followCamera.SetChaseMode(true);
            if (cosmeticApplier != null) cosmeticApplier.ApplyEquippedFromSave();

            SetState(GameState.Countdown);

            float cd = missionConfig != null ? missionConfig.countdownSeconds : 3f;
            CountdownRemaining = cd;
            int lastWhole = Mathf.CeilToInt(cd) + 1;

            while (CountdownRemaining > 0f)
            {
                int whole = Mathf.CeilToInt(CountdownRemaining);
                if (whole < lastWhole && whole > 0)
                {
                    lastWhole = whole;
                    if (AuraAudioManager.Instance != null) AuraAudioManager.Instance.PlayCountdownBeep(false);
                }
                CountdownRemaining -= Time.deltaTime;
                yield return null;
            }

            CountdownRemaining = 0f;
            if (AuraAudioManager.Instance != null) AuraAudioManager.Instance.PlayCountdownBeep(true);

            // Monkey van takes off with the samosa crate!
            if (rivalVan != null) rivalVan.IsMoving = true;
            if (scooty != null)
            {
                scooty.DrivingEnabled = true;
                scooty.AutoAccelerateActive = AuraCityInputReader.Instance != null && AuraCityInputReader.Instance.IsMobileOrTouchActive;
            }

            SetState(GameState.Chase);
            OnBannerMessage?.Invoke("Bandar Samosa Le Gaya! Pakad Usse!", new Color(1f, 0.85f, 0.22f, 1f));
        }

        private void Update()
        {
            if (CurrentState != GameState.Chase && CurrentState != GameState.ReturnToChaiStall)
                return;

            // Keep mobile auto-accelerate synced if touch starts mid-chase
            if (scooty != null && AuraCityInputReader.Instance != null)
                scooty.AutoAccelerateActive = AuraCityInputReader.Instance.IsMobileOrTouchActive;

            // Chai cups wobble when Sheru drifts past the stall!
            if (chaiStall != null && scooty != null)
                chaiStall.CheckDriftPass(scooty.transform.position, scooty.IsDrifting);

            _elapsedMissionTime += Time.deltaTime;
            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining <= 0f)
            {
                TimeRemaining = 0f;
                ResolveMission(false);
                return;
            }

            if (CurrentState == GameState.Chase)
            {
                UpdateCrateReclaim();
            }
        }

        private void UpdateCrateReclaim()
        {
            if (scooty == null || rivalVan == null || !rivalVan.HasCrate) return;

            float reclaimDist = missionConfig != null ? missionConfig.reclaimDistance : 8.0f;
            float maxSpeedDiff = missionConfig != null ? missionConfig.reclaimMaxSpeedDiff : 9.0f;
            float reclaimDur = missionConfig != null ? missionConfig.reclaimDuration : 1.5f;
            float decayRate = missionConfig != null ? missionConfig.reclaimDecayRate : 0.65f;

            float dist = Vector3.Distance(scooty.transform.position, rivalVan.transform.position);
            float speedDiff = Mathf.Abs(scooty.CurrentSpeed - rivalVan.CurrentSpeed);

            if (dist <= reclaimDist && speedDiff <= maxSpeedDiff)
            {
                IsReclaiming = true;
                ReclaimProgress = Mathf.Clamp01(ReclaimProgress + Time.deltaTime / Mathf.Max(0.2f, reclaimDur));
                if (ReclaimProgress >= 1f)
                {
                    CompleteCrateReclaim();
                }
            }
            else
            {
                IsReclaiming = false;
                ReclaimProgress = Mathf.Clamp01(ReclaimProgress - decayRate * Time.deltaTime);
            }
        }

        private void CompleteCrateReclaim()
        {
            IsReclaiming = false;
            ReclaimProgress = 1f;
            if (rivalVan != null) rivalVan.SetHasCrate(false);
            if (scooty != null) scooty.SetMountedVisuals(true, true);
            if (scoringSystem != null) scoringSystem.AwardBonusAura(50, "Samosa secured!");
            if (followCamera != null) followCamera.TriggerShake(0.14f, 0.2f);
            TriggerCrowdCheer();

            SetState(GameState.ReturnToChaiStall);
            OnBannerMessage?.Invoke("Samosa secured! Deliver to Chai Stall!", new Color(0.32f, 1f, 0.45f, 1f));
        }

        private void HandleDeliveryZoneEntered()
        {
            if (CurrentState != GameState.ReturnToChaiStall) return;
            ResolveMission(true);
        }

        private void ResolveMission(bool victory)
        {
            // Strict single-resolution guard
            if (_missionResolved) return;
            _missionResolved = true;

            if (scooty != null) scooty.DrivingEnabled = false;
            if (rivalVan != null) rivalVan.IsMoving = false;
            if (tadbanController != null) tadbanController.CleanupAllEffects();

            int cashEarned = 0;
            int auraEarned = scoringSystem != null ? scoringSystem.RunAura : 0;
            int bestCombo = scoringSystem != null ? scoringSystem.BestCombo : 0;
            bool rankedUp = false;
            string newRankTitle = "";

            if (victory)
            {
                int completionAura = missionConfig != null ? missionConfig.completionAuraBonus : 120;
                int cleanAura = (scoringSystem != null && scoringSystem.HardCollisionsThisRun == 0 && missionConfig != null)
                    ? missionConfig.cleanDeliveryAuraBonus
                    : 0;
                auraEarned += completionAura + cleanAura;

                int baseCash = missionConfig != null ? missionConfig.basePaisaReward : 200;
                int maxStyle = missionConfig != null ? missionConfig.maxStylePaisaBonus : 150;
                float ratio = missionConfig != null ? missionConfig.auraToStylePaisaRatio : 0.4f;
                int styleCash = Mathf.Min(maxStyle, Mathf.RoundToInt(auraEarned * ratio));
                cashEarned = baseCash + styleCash;

                if (AuraAudioManager.Instance != null)
                {
                    AuraAudioManager.Instance.PlayVictory();
                    AuraAudioManager.Instance.PlayCash();
                }
                TriggerCrowdCheer();
            }
            else
            {
                if (AuraAudioManager.Instance != null) AuraAudioManager.Instance.PlayTimeout();
            }

            // Strict single-commit payout guard
            if (!_payoutCommitted)
            {
                _payoutCommitted = true;
                int prevRank = rankTrack != null ? rankTrack.GetRankIndex(SaveManager.Data.totalAura) : 0;

                SaveManager.Data.cash += cashEarned;
                SaveManager.Data.totalAura += auraEarned;
                if (auraEarned > SaveManager.Data.bestScore)
                    SaveManager.Data.bestScore = auraEarned;

                if (victory && (SaveManager.Data.bestCompletionTime < 0f || _elapsedMissionTime < SaveManager.Data.bestCompletionTime))
                    SaveManager.Data.bestCompletionTime = _elapsedMissionTime;

                if (rankTrack != null)
                {
                    int newRank = rankTrack.GetRankIndex(SaveManager.Data.totalAura);
                    if (newRank > prevRank)
                    {
                        rankedUp = true;
                        newRankTitle = rankTrack.GetCurrentTier(SaveManager.Data.totalAura).rankTitle;
                        SaveManager.Data.highestRankIndex = Mathf.Max(SaveManager.Data.highestRankIndex, newRank);
                    }
                }

                SaveManager.Save();
                if (cosmeticApplier != null) cosmeticApplier.RefreshAuraRankPayoff();
            }

            LastResult = new MissionResultData
            {
                victory = victory,
                cashEarned = cashEarned,
                auraEarned = auraEarned,
                bestCombo = bestCombo,
                missionTime = _elapsedMissionTime,
                rankedUp = rankedUp,
                newRankTitle = newRankTitle
            };

            SetState(GameState.Results);
            OnMissionCompleted?.Invoke(LastResult);
        }

        private void HandleInteractOrTadban()
        {
            if (CurrentState == GameState.Garage)
            {
                if (sheruOnFoot == null || sheruOnFoot.IsNearScooty)
                    StartChaseFromGarage();
            }
            else if (CurrentState == GameState.Chase || CurrentState == GameState.ReturnToChaiStall)
            {
                if (tadbanController != null)
                    tadbanController.TryActivate();
            }
        }

        public void HandlePauseToggle()
        {
            if (CurrentState == GameState.Paused)
            {
                Time.timeScale = 1f;
                SetState(_stateBeforePause);
            }
            else if (CurrentState == GameState.Chase || CurrentState == GameState.ReturnToChaiStall || CurrentState == GameState.Countdown)
            {
                _stateBeforePause = CurrentState;
                Time.timeScale = 0f;
                SetState(GameState.Paused);
            }
        }

        private void HandleDriftExit(float duration)
        {
            if (scoringSystem != null) scoringSystem.AwardDriftExit(duration);
        }

        private void HandleNearMiss(HazardObject hazard)
        {
            if (scoringSystem != null) scoringSystem.AwardNearMiss();
        }

        private void HandleRampLanding()
        {
            if (scoringSystem != null) scoringSystem.AwardRampLanding();
            if (followCamera != null) followCamera.TriggerShake(0.1f, 0.14f);
        }

        private void HandleHardCollision(HazardObject hazard)
        {
            if (scoringSystem != null) scoringSystem.RegisterHardCollision();
            if (followCamera != null) followCamera.TriggerShake(0.2f, 0.22f);
        }

        private void HandleRecovery()
        {
            float penalty = missionConfig != null ? missionConfig.recoveryPenaltySeconds : 2f;
            TimeRemaining = Mathf.Max(1f, TimeRemaining - penalty);
            if (scoringSystem != null) scoringSystem.BreakCombo();
            OnBannerMessage?.Invoke($"Scooty Recovered! -{penalty:0}s Penalty", new Color(1f, 0.42f, 0.25f, 1f));
        }

        private void HandleCleanComboFinished(int comboCount)
        {
            TriggerCrowdCheer();
            OnBannerMessage?.Invoke($"Mohalla Cheers! {comboCount}x Clean Combo!", new Color(0.45f, 1f, 0.72f, 1f));
        }

        private void TriggerCrowdCheer()
        {
            if (AuraAudioManager.Instance != null) AuraAudioManager.Instance.PlayCrowdCheer();
            for (int i = 0; i < npcCrowd.Count; i++)
            {
                if (npcCrowd[i] != null) npcCrowd[i].TriggerCheer();
            }
        }

        private void ResetWorldObjects()
        {
            if (rivalVan != null) rivalVan.ResetVan();
            for (int i = 0; i < hazards.Count; i++)
            {
                if (hazards[i] != null) hazards[i].ResetHazard();
            }
        }

        private void SetState(GameState next)
        {
            CurrentState = next;
            OnStateChanged?.Invoke(next);
        }
    }
}
