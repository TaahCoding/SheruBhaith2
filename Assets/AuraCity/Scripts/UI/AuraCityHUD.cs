using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using AuraCity.Core;
using AuraCity.Data;
using AuraCity.Gameplay;
using AuraCity.Systems;

namespace AuraCity.UI
{
    /// <summary>
    /// Drives all UI screens: Garage (Start Chase, Cosmetic Shop with live preview, Aura Rank Track),
    /// Countdown, Chase HUD (timer, speed, Aura/Combo, Power bar, Tadban countdown, Reclaim progress,
    /// Van/Chai Stall distance & off-screen indicator, Stunt Banner, Chaiwala quote), Pause, and Results.
    /// </summary>
    public class AuraCityHUD : MonoBehaviour
    {
        [Header("System References")]
        public AuraCityGameManager gameManager;
        public AuraScoringSystem scoringSystem;
        public TadbanController tadbanController;
        public CosmeticApplier cosmeticApplier;
        public CosmeticCatalog cosmeticCatalog;
        public AuraRankTrack rankTrack;
        public ScootyController scooty;
        public RivalVanAI rivalVan;
        public ChaiStallZone chaiStall;
        public SheruCharacterController sheruOnFoot;

        [Header("Root Panels")]
        public GameObject garagePanel;
        public GameObject countdownPanel;
        public GameObject chaseHudPanel;
        public GameObject pausePanel;
        public GameObject resultsPanel;

        [Header("Garage UI")]
        public Text garageCashText;
        public Text garageAuraText;
        public Text garageRankTitleText;
        public Text garageRankPayoffText;
        public Image garageRankProgressFill;
        public Text garagePromptText;
        public Button startChaseButton;
        public Text suitItemNameText;
        public Text suitActionButtonText;
        public Button suitPrevButton;
        public Button suitNextButton;
        public Button suitActionButton;
        public Text scootyItemNameText;
        public Text scootyActionButtonText;
        public Button scootyPrevButton;
        public Button scootyNextButton;
        public Button scootyActionButton;

        [Header("Countdown UI")]
        public Text countdownText;

        [Header("Chase HUD UI")]
        public Text timerText;
        public Text speedText;
        public Text auraScoreText;
        public Text comboText;
        public Image powerFillImage;
        public Text powerLabelText;
        public GameObject tadbanActiveRoot;
        public Text tadbanCountdownText;
        public GameObject reclaimBarRoot;
        public Image reclaimFillImage;
        public Text reclaimLabelText;
        public Text objectiveTargetText;
        public RectTransform offscreenMarker;
        public Text offscreenMarkerText;
        public Text stuntBannerText;
        public GameObject chaiwalaBubbleRoot;
        public Text chaiwalaBubbleText;
        public Button pauseButton;
        public Image tadbanButtonImage;

        [Header("Pause UI")]
        public Button resumeButton;
        public Button pauseRetryButton;
        public Button pauseGarageButton;
        public Button shakeToggleButton;
        public Text shakeToggleText;

        [Header("Results UI")]
        public Text resultsTitleText;
        public Text resultsCashText;
        public Text resultsAuraText;
        public Text resultsComboText;
        public Text resultsTimeText;
        public Text resultsRankUpText;
        public Button resultsRetryButton;
        public Button resultsGarageButton;

        private List<CosmeticItem> _suitItems = new List<CosmeticItem>();
        private List<CosmeticItem> _scootyItems = new List<CosmeticItem>();
        private int _suitPreviewIndex;
        private int _scootyPreviewIndex;

        private float _bannerTimer;
        private float _chaiwalaTimer;

        private void OnEnable()
        {
            if (gameManager != null)
            {
                gameManager.OnStateChanged += HandleStateChanged;
                gameManager.OnMissionCompleted += HandleMissionCompleted;
                gameManager.OnBannerMessage += ShowBanner;
            }
            if (scoringSystem != null)
                scoringSystem.OnStuntBanner += ShowBanner;

            if (tadbanController != null)
            {
                tadbanController.OnTadbanBanner += ShowBanner;
                tadbanController.OnChaiwalaDialogue += ShowChaiwalaQuote;
            }
        }

        private void OnDisable()
        {
            if (gameManager != null)
            {
                gameManager.OnStateChanged -= HandleStateChanged;
                gameManager.OnMissionCompleted -= HandleMissionCompleted;
                gameManager.OnBannerMessage -= ShowBanner;
            }
            if (scoringSystem != null)
                scoringSystem.OnStuntBanner -= ShowBanner;

            if (tadbanController != null)
            {
                tadbanController.OnTadbanBanner -= ShowBanner;
                tadbanController.OnChaiwalaDialogue -= ShowChaiwalaQuote;
            }
        }

        private void Start()
        {
            WireButtons();
            LoadCatalogIndices();
            RefreshGarageUI();
            RefreshShakeToggleUI();
            if (gameManager != null) HandleStateChanged(gameManager.CurrentState);
        }

        private void WireButtons()
        {
            if (startChaseButton != null)
                startChaseButton.onClick.AddListener(() => { if (gameManager != null) gameManager.StartChaseFromGarage(); });

            if (suitPrevButton != null) suitPrevButton.onClick.AddListener(() => CycleSuit(-1));
            if (suitNextButton != null) suitNextButton.onClick.AddListener(() => CycleSuit(1));
            if (suitActionButton != null) suitActionButton.onClick.AddListener(OnSuitBuyOrEquipClicked);

            if (scootyPrevButton != null) scootyPrevButton.onClick.AddListener(() => CycleScooty(-1));
            if (scootyNextButton != null) scootyNextButton.onClick.AddListener(() => CycleScooty(1));
            if (scootyActionButton != null) scootyActionButton.onClick.AddListener(OnScootyBuyOrEquipClicked);

            if (pauseButton != null)
                pauseButton.onClick.AddListener(() => { if (gameManager != null) gameManager.HandlePauseToggle(); });
            if (resumeButton != null)
                resumeButton.onClick.AddListener(() => { if (gameManager != null) gameManager.HandlePauseToggle(); });
            if (pauseRetryButton != null)
                pauseRetryButton.onClick.AddListener(() => { if (gameManager != null) gameManager.RetryMission(); });
            if (pauseGarageButton != null)
                pauseGarageButton.onClick.AddListener(() => { if (gameManager != null) gameManager.EnterGarage(); });
            if (shakeToggleButton != null)
                shakeToggleButton.onClick.AddListener(ToggleCameraShake);

            if (resultsRetryButton != null)
                resultsRetryButton.onClick.AddListener(() => { if (gameManager != null) gameManager.RetryMission(); });
            if (resultsGarageButton != null)
                resultsGarageButton.onClick.AddListener(() => { if (gameManager != null) gameManager.EnterGarage(); });
        }

        private void LoadCatalogIndices()
        {
            if (cosmeticCatalog == null) return;
            _suitItems = cosmeticCatalog.GetBySlot(CosmeticSlot.SuitColor);
            _scootyItems = cosmeticCatalog.GetBySlot(CosmeticSlot.ScootyPaint);

            _suitPreviewIndex = FindItemIndex(_suitItems, SaveManager.Data.equippedSuitId);
            _scootyPreviewIndex = FindItemIndex(_scootyItems, SaveManager.Data.equippedScootyId);
        }

        private int FindItemIndex(List<CosmeticItem> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].id == id) return i;
            return 0;
        }

        private void HandleStateChanged(GameState state)
        {
            if (garagePanel != null) garagePanel.SetActive(state == GameState.Garage);
            if (countdownPanel != null) countdownPanel.SetActive(state == GameState.Countdown);
            if (chaseHudPanel != null) chaseHudPanel.SetActive(state == GameState.Chase || state == GameState.ReturnToChaiStall);
            if (pausePanel != null) pausePanel.SetActive(state == GameState.Paused);
            if (resultsPanel != null) resultsPanel.SetActive(state == GameState.Results);

            if (state == GameState.Garage)
            {
                LoadCatalogIndices();
                RefreshGarageUI();
            }
            if (state == GameState.Countdown || state == GameState.Garage)
            {
                _bannerTimer = 0f;
                _chaiwalaTimer = 0f;
                if (stuntBannerText != null) stuntBannerText.gameObject.SetActive(false);
                if (chaiwalaBubbleRoot != null) chaiwalaBubbleRoot.SetActive(false);
            }
        }

        private void HandleMissionCompleted(MissionResultData result)
        {
            if (resultsTitleText != null)
                resultsTitleText.text = result.victory ? "SAMOSA DELIVERED! FULL AURA!" : "TIME UP! BANDAR BHAAG GAYA!";
            if (resultsCashText != null)
                resultsCashText.text = $"Paisa Earned: +{result.cashEarned} Rs  (Total: {SaveManager.Data.cash} Rs)";
            if (resultsAuraText != null)
                resultsAuraText.text = $"Aura Earned: +{result.auraEarned}  (Total: {SaveManager.Data.totalAura})";
            if (resultsComboText != null)
                resultsComboText.text = $"Best Combo: {result.bestCombo}x";
            if (resultsTimeText != null)
                resultsTimeText.text = $"Mission Time: {result.missionTime:0.0}s";
            if (resultsRankUpText != null)
            {
                resultsRankUpText.gameObject.SetActive(result.rankedUp);
                if (result.rankedUp)
                    resultsRankUpText.text = $"RANK UP! {result.newRankTitle} — Golden Aura Halo Unlocked!";
            }
        }

        private void Update()
        {
            if (gameManager == null) return;

            if (gameManager.CurrentState == GameState.Garage)
            {
                if (garagePromptText != null && sheruOnFoot != null)
                {
                    garagePromptText.text = sheruOnFoot.IsNearScooty
                        ? "Near Pink Scooty — Press [E] or Tap START CHASE!"
                        : "Walk with WASD / Stick to Scooty, or Tap START CHASE";
                }
            }
            else if (gameManager.CurrentState == GameState.Countdown)
            {
                if (countdownText != null)
                {
                    int sec = Mathf.CeilToInt(gameManager.CountdownRemaining);
                    countdownText.text = sec > 0 ? sec.ToString() : "CHALO!";
                }
            }
            else if (gameManager.CurrentState == GameState.Chase || gameManager.CurrentState == GameState.ReturnToChaiStall)
            {
                UpdateChaseHud();
            }
        }

        private void UpdateChaseHud()
        {
            if (timerText != null)
            {
                timerText.text = $"{gameManager.TimeRemaining:0.0}s";
                timerText.color = gameManager.TimeRemaining <= 10f ? new Color(1f, 0.3f, 0.25f, 1f) : Color.white;
            }

            if (speedText != null && scooty != null)
                speedText.text = $"{Mathf.RoundToInt(scooty.CurrentSpeed * 3.6f)} km/h";

            if (scoringSystem != null)
            {
                if (auraScoreText != null) auraScoreText.text = $"AURA: {scoringSystem.RunAura}";
                if (comboText != null)
                {
                    comboText.gameObject.SetActive(scoringSystem.CurrentCombo > 0);
                    comboText.text = $"COMBO {scoringSystem.CurrentCombo}x ({scoringSystem.ComboMultiplier:0.0}x)";
                }
                if (powerFillImage != null) powerFillImage.fillAmount = scoringSystem.NormalizedPower;
                if (powerLabelText != null)
                    powerLabelText.text = scoringSystem.IsPowerFull ? "TADBAN READY! [E]" : $"POWER {Mathf.RoundToInt(scoringSystem.NormalizedPower * 100f)}%";
                if (tadbanButtonImage != null)
                {
                    float pulse = scoringSystem.IsPowerFull ? (0.75f + Mathf.PingPong(Time.time * 2.5f, 0.25f)) : 0.45f;
                    tadbanButtonImage.color = scoringSystem.IsPowerFull
                        ? new Color(1f, 0.62f, 0.1f, pulse)
                        : new Color(0.35f, 0.35f, 0.4f, 0.65f);
                }
            }

            if (tadbanController != null && tadbanActiveRoot != null)
            {
                tadbanActiveRoot.SetActive(tadbanController.IsActive);
                if (tadbanController.IsActive && tadbanCountdownText != null)
                    tadbanCountdownText.text = $"TADBAN MAGNET: {tadbanController.TimeRemaining:0.0}s";
            }

            if (reclaimBarRoot != null)
            {
                bool showReclaim = gameManager.CurrentState == GameState.Chase && gameManager.ReclaimProgress > 0.01f;
                reclaimBarRoot.SetActive(showReclaim);
                if (showReclaim)
                {
                    if (reclaimFillImage != null) reclaimFillImage.fillAmount = gameManager.ReclaimProgress;
                    if (reclaimLabelText != null) reclaimLabelText.text = "RECLAIMING SAMOSA CRATE...";
                }
            }

            UpdateTargetIndicator();

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.deltaTime;
                if (_bannerTimer <= 0f && stuntBannerText != null)
                    stuntBannerText.gameObject.SetActive(false);
            }

            if (_chaiwalaTimer > 0f)
            {
                _chaiwalaTimer -= Time.deltaTime;
                if (_chaiwalaTimer <= 0f && chaiwalaBubbleRoot != null)
                    chaiwalaBubbleRoot.SetActive(false);
            }
        }

        private void UpdateTargetIndicator()
        {
            Transform target = gameManager.CurrentState == GameState.Chase
                ? (rivalVan != null ? rivalVan.transform : null)
                : (chaiStall != null ? chaiStall.transform : null);

            if (target == null || scooty == null) return;

            float dist = Vector3.Distance(scooty.transform.position, target.position);
            string label = gameManager.CurrentState == GameState.Chase ? "MONKEY VAN" : "CHAI STALL";

            if (objectiveTargetText != null)
                objectiveTargetText.text = $"{label}: {Mathf.RoundToInt(dist)}m";

            if (offscreenMarker != null && Camera.main != null)
            {
                Vector3 vp = Camera.main.WorldToViewportPoint(target.position + Vector3.up * 2.2f);
                bool behind = vp.z < 0f;
                bool offscreen = behind || vp.x < 0.06f || vp.x > 0.94f || vp.y < 0.08f || vp.y > 0.92f;
                offscreenMarker.gameObject.SetActive(offscreen);

                if (offscreen)
                {
                    if (behind)
                    {
                        vp.x = 1f - vp.x;
                        vp.y = 0.12f;
                    }
                    float clampedX = Mathf.Clamp(vp.x, 0.08f, 0.92f);
                    float clampedY = Mathf.Clamp(vp.y, 0.16f, 0.86f);
                    offscreenMarker.anchorMin = new Vector2(clampedX, clampedY);
                    offscreenMarker.anchorMax = new Vector2(clampedX, clampedY);
                    offscreenMarker.anchoredPosition = Vector2.zero;

                    if (offscreenMarkerText != null)
                    {
                        string arrow = clampedX < 0.25f ? "◀ " : (clampedX > 0.75f ? " ▶" : " ▲ ");
                        offscreenMarkerText.text = $"{arrow}{label} {Mathf.RoundToInt(dist)}m";
                    }
                }
            }
        }

        private void ShowBanner(string message, Color color)
        {
            if (stuntBannerText == null) return;
            stuntBannerText.text = message;
            stuntBannerText.color = color;
            stuntBannerText.gameObject.SetActive(true);
            _bannerTimer = 2.4f;
        }

        private void ShowChaiwalaQuote(string quote)
        {
            if (chaiwalaBubbleRoot == null || chaiwalaBubbleText == null) return;
            chaiwalaBubbleText.text = $"Chaiwala: \"{quote}\"";
            chaiwalaBubbleRoot.SetActive(true);
            _chaiwalaTimer = 3.2f;
        }

        private void CycleSuit(int delta)
        {
            if (_suitItems.Count == 0) return;
            _suitPreviewIndex = (_suitPreviewIndex + delta + _suitItems.Count) % _suitItems.Count;
            if (cosmeticApplier != null) cosmeticApplier.ApplyCosmeticPreview(_suitItems[_suitPreviewIndex]);
            RefreshGarageUI();
        }

        private void CycleScooty(int delta)
        {
            if (_scootyItems.Count == 0) return;
            _scootyPreviewIndex = (_scootyPreviewIndex + delta + _scootyItems.Count) % _scootyItems.Count;
            if (cosmeticApplier != null) cosmeticApplier.ApplyCosmeticPreview(_scootyItems[_scootyPreviewIndex]);
            RefreshGarageUI();
        }

        private void OnSuitBuyOrEquipClicked()
        {
            if (_suitItems.Count == 0) return;
            CosmeticItem item = _suitItems[_suitPreviewIndex];
            if (!SaveManager.IsOwned(item.id))
            {
                if (SaveManager.TryPurchaseCosmetic(item.id, item.paisaCost))
                {
                    SaveManager.EquipSuit(item.id);
                    if (AuraAudioManager.Instance != null) AuraAudioManager.Instance.PlayCash();
                }
            }
            else
            {
                SaveManager.EquipSuit(item.id);
            }
            if (cosmeticApplier != null) cosmeticApplier.ApplyEquippedFromSave();
            RefreshGarageUI();
        }

        private void OnScootyBuyOrEquipClicked()
        {
            if (_scootyItems.Count == 0) return;
            CosmeticItem item = _scootyItems[_scootyPreviewIndex];
            if (!SaveManager.IsOwned(item.id))
            {
                if (SaveManager.TryPurchaseCosmetic(item.id, item.paisaCost))
                {
                    SaveManager.EquipScooty(item.id);
                    if (AuraAudioManager.Instance != null) AuraAudioManager.Instance.PlayCash();
                }
            }
            else
            {
                SaveManager.EquipScooty(item.id);
            }
            if (cosmeticApplier != null) cosmeticApplier.ApplyEquippedFromSave();
            RefreshGarageUI();
        }

        private void RefreshGarageUI()
        {
            if (garageCashText != null) garageCashText.text = $"PAISA: {SaveManager.Data.cash} Rs";
            if (garageAuraText != null) garageAuraText.text = $"TOTAL AURA: {SaveManager.Data.totalAura}";

            if (rankTrack != null)
            {
                var curr = rankTrack.GetCurrentTier(SaveManager.Data.totalAura);
                var next = rankTrack.GetNextTier(SaveManager.Data.totalAura);
                if (garageRankTitleText != null)
                    garageRankTitleText.text = next != null
                        ? $"RANK: {curr.rankTitle}  →  Next: {next.rankTitle} ({next.minAura} Aura)"
                        : $"RANK: {curr.rankTitle} (MAX)";
                if (garageRankPayoffText != null) garageRankPayoffText.text = curr.payoffNote;
                if (garageRankProgressFill != null) garageRankProgressFill.fillAmount = rankTrack.GetProgressToNext(SaveManager.Data.totalAura);
            }

            if (_suitItems.Count > 0)
            {
                var item = _suitItems[_suitPreviewIndex];
                bool owned = SaveManager.IsOwned(item.id);
                bool equipped = SaveManager.Data.equippedSuitId == item.id;
                if (suitItemNameText != null) suitItemNameText.text = $"Suit: {item.displayName}";
                if (suitActionButtonText != null)
                    suitActionButtonText.text = equipped ? "EQUIPPED" : (owned ? "EQUIP" : $"BUY ({item.paisaCost} Rs)");
                if (suitActionButton != null)
                    suitActionButton.interactable = !equipped && (owned || SaveManager.Data.cash >= item.paisaCost);
            }

            if (_scootyItems.Count > 0)
            {
                var item = _scootyItems[_scootyPreviewIndex];
                bool owned = SaveManager.IsOwned(item.id);
                bool equipped = SaveManager.Data.equippedScootyId == item.id;
                if (scootyItemNameText != null) scootyItemNameText.text = $"Scooty: {item.displayName}";
                if (scootyActionButtonText != null)
                    scootyActionButtonText.text = equipped ? "EQUIPPED" : (owned ? "EQUIP" : $"BUY ({item.paisaCost} Rs)");
                if (scootyActionButton != null)
                    scootyActionButton.interactable = !equipped && (owned || SaveManager.Data.cash >= item.paisaCost);
            }
        }

        private void ToggleCameraShake()
        {
            SaveManager.SetCameraShake(!SaveManager.Data.cameraShakeEnabled);
            RefreshShakeToggleUI();
        }

        private void RefreshShakeToggleUI()
        {
            if (shakeToggleText != null)
                shakeToggleText.text = SaveManager.Data.cameraShakeEnabled ? "Camera Shake: ON" : "Camera Shake: OFF";
        }
    }
}
