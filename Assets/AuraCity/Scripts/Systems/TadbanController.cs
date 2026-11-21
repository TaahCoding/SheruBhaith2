using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AuraCity.Core;
using AuraCity.Data;
using AuraCity.Gameplay;

namespace AuraCity.Systems
{
    /// <summary>
    /// Executes Tadban Mode: spends full Power meter, activates Sheru's gold chain magnet,
    /// arcs pooled steel tiffins onto the rival van to slow it down, and finishes with
    /// the tiny steel spoon bonking the bumper while the chaiwala yells for his spoon back.
    /// </summary>
    public class TadbanController : MonoBehaviour
    {
        [Header("References")]
        public PowerConfig powerConfig;
        public AuraScoringSystem scoringSystem;
        public ScootyController scooty;
        public RivalVanAI rivalVan;
        public ChaiStallZone chaiStall;
        public AuraFollowCamera followCamera;
        public GameObject magnetBurstVfx;
        public GameObject steelTiffinPrefab;
        public GameObject steelSpoonPrefab;

        public bool IsActive { get; private set; }
        public float TimeRemaining { get; private set; }

        public event Action<string> OnChaiwalaDialogue;
        public event Action<string, Color> OnTadbanBanner;

        private readonly List<GameObject> _tiffinPool = new List<GameObject>();
        private GameObject _spoonInstance;
        private Coroutine _activeRoutine;

        private void Awake()
        {
            BuildPools();
        }

        private void BuildPools()
        {
            int count = powerConfig != null ? Mathf.Max(5, powerConfig.tiffinCount) : 5;
            for (int i = _tiffinPool.Count; i < count; i++)
            {
                GameObject tiffin = steelTiffinPrefab != null
                    ? Instantiate(steelTiffinPrefab, transform)
                    : CreateFallbackSteelTiffin();
                tiffin.name = $"PooledTiffin_{i}";
                tiffin.SetActive(false);
                _tiffinPool.Add(tiffin);
            }

            if (_spoonInstance == null)
            {
                _spoonInstance = steelSpoonPrefab != null
                    ? Instantiate(steelSpoonPrefab, transform)
                    : CreateFallbackSteelSpoon();
                _spoonInstance.name = "PooledSteelSpoon";
                _spoonInstance.SetActive(false);
            }
        }

        public bool TryActivate()
        {
            if (IsActive || scoringSystem == null || rivalVan == null || scooty == null)
                return false;

            if (!scoringSystem.ConsumeFullPower())
                return false;

            BuildPools();
            _activeRoutine = StartCoroutine(RunTadbanSequence());
            return true;
        }

        public void CleanupAllEffects()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            StopAllCoroutines();

            IsActive = false;
            TimeRemaining = 0f;

            if (magnetBurstVfx != null) magnetBurstVfx.SetActive(false);

            for (int i = 0; i < _tiffinPool.Count; i++)
            {
                if (_tiffinPool[i] != null)
                {
                    _tiffinPool[i].transform.SetParent(transform, false);
                    _tiffinPool[i].SetActive(false);
                }
            }

            if (_spoonInstance != null)
            {
                _spoonInstance.transform.SetParent(transform, false);
                _spoonInstance.SetActive(false);
            }
        }

        private IEnumerator RunTadbanSequence()
        {
            IsActive = true;
            float duration = powerConfig != null ? powerConfig.tadbanDuration : 5.0f;
            float slowMult = powerConfig != null ? powerConfig.vanSlowMultiplier : 0.46f;
            int tiffinCount = powerConfig != null ? Mathf.Min(powerConfig.tiffinCount, _tiffinPool.Count) : _tiffinPool.Count;
            float stagger = powerConfig != null ? powerConfig.tiffinLaunchStagger : 0.14f;
            float tiffinTravel = powerConfig != null ? powerConfig.tiffinTravelDuration : 0.65f;
            float tiffinArc = powerConfig != null ? powerConfig.tiffinArcHeight : 4.2f;
            float spoonDelay = powerConfig != null ? powerConfig.spoonLaunchDelay : 1.05f;
            float spoonTravel = powerConfig != null ? powerConfig.spoonTravelDuration : 0.85f;
            float spoonArc = powerConfig != null ? powerConfig.spoonArcHeight : 3.2f;
            string banner = powerConfig != null ? powerConfig.activationBanner : "Bhai, gaadi hai ya magnet?";
            string quote = powerConfig != null ? powerConfig.chaiwalaQuote : "Bhai, chamach toh wapas kar!";

            TimeRemaining = duration;

            if (magnetBurstVfx != null) magnetBurstVfx.SetActive(true);
            if (AuraAudioManager.Instance != null) AuraAudioManager.Instance.PlayTadbanActivate();
            if (followCamera != null) followCamera.TriggerShake(0.18f, 0.28f);

            rivalVan.ApplyTadbanSlow(duration, slowMult);
            OnTadbanBanner?.Invoke(banner, new Color(1f, 0.55f, 0.12f, 1f));

            // Launch pooled steel tiffins arcing toward marked attachment points on the van
            for (int i = 0; i < tiffinCount; i++)
            {
                Transform attachTarget = (rivalVan.tiffinAttachPoints != null && rivalVan.tiffinAttachPoints.Count > 0)
                    ? rivalVan.tiffinAttachPoints[i % rivalVan.tiffinAttachPoints.Count]
                    : rivalVan.transform;

                Vector3 startOffset = scooty.transform.right * ((i % 2 == 0 ? 1f : -1f) * (2.5f + i * 0.4f)) + Vector3.up * 1.4f;
                Vector3 startPos = scooty.transform.position + startOffset;
                StartCoroutine(ArcTiffinToVan(_tiffinPool[i], startPos, attachTarget, tiffinTravel, tiffinArc, i * stagger));
            }

            // Launch the tiny steel spoon last for the comedy payoff
            StartCoroutine(ArcSpoonComedyGag(spoonDelay, spoonTravel, spoonArc, quote));

            while (TimeRemaining > 0f)
            {
                TimeRemaining -= Time.deltaTime;
                yield return null;
            }

            CleanupAllEffects();
        }

        private IEnumerator ArcTiffinToVan(GameObject tiffin, Vector3 startPos, Transform targetPoint, float travelDur, float arcHeight, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (!IsActive || tiffin == null || targetPoint == null) yield break;

            tiffin.transform.SetParent(null);
            tiffin.transform.position = startPos;
            tiffin.SetActive(true);

            float elapsed = 0f;
            while (elapsed < travelDur && IsActive)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, travelDur));
                Vector3 endPos = targetPoint.position;
                Vector3 pos = Vector3.Lerp(startPos, endPos, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
                tiffin.transform.position = pos;
                tiffin.transform.Rotate(360f * Time.deltaTime, 480f * Time.deltaTime, 220f * Time.deltaTime);
                yield return null;
            }

            if (!IsActive || targetPoint == null) yield break;
            tiffin.transform.SetParent(targetPoint, false);
            tiffin.transform.localPosition = Vector3.zero;
            tiffin.transform.localRotation = Quaternion.identity;

            if (AuraAudioManager.Instance != null) AuraAudioManager.Instance.PlayTiffinClang();
        }

        private IEnumerator ArcSpoonComedyGag(float delay, float travelDur, float arcHeight, string chaiwalaQuote)
        {
            yield return new WaitForSeconds(delay);
            if (!IsActive || _spoonInstance == null || rivalVan == null) yield break;

            Transform bumper = rivalVan.spoonBumperPoint != null ? rivalVan.spoonBumperPoint : rivalVan.transform;
            Vector3 startPos = (chaiStall != null && Vector3.Distance(chaiStall.transform.position, rivalVan.transform.position) < 40f)
                ? chaiStall.transform.position + Vector3.up * 2.0f
                : scooty.transform.position + scooty.transform.right * 3.5f + Vector3.up * 2.2f;

            _spoonInstance.transform.SetParent(null);
            _spoonInstance.transform.position = startPos;
            _spoonInstance.SetActive(true);

            float elapsed = 0f;
            while (elapsed < travelDur && IsActive)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, travelDur));
                Vector3 endPos = bumper.position;
                Vector3 pos = Vector3.Lerp(startPos, endPos, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
                _spoonInstance.transform.position = pos;
                _spoonInstance.transform.Rotate(720f * Time.deltaTime, 300f * Time.deltaTime, 540f * Time.deltaTime);
                yield return null;
            }

            if (!IsActive) yield break;

            // Harmless bonk on the van bumper!
            if (AuraAudioManager.Instance != null) AuraAudioManager.Instance.PlaySpoonBonk();
            if (chaiStall != null) chaiStall.TriggerChaiwalaReaction();
            OnChaiwalaDialogue?.Invoke(chaiwalaQuote);

            // Little bounce away after the bonk
            Vector3 bonkStart = _spoonInstance.transform.position;
            Vector3 bounceVel = (-rivalVan.transform.forward * 3.5f + Vector3.up * 3.2f + rivalVan.transform.right * 1.4f);
            float bounceTime = 0f;
            while (bounceTime < 0.75f && IsActive)
            {
                bounceTime += Time.deltaTime;
                _spoonInstance.transform.position = bonkStart + bounceVel * bounceTime + Vector3.down * (4.9f * bounceTime * bounceTime);
                _spoonInstance.transform.Rotate(540f * Time.deltaTime, 420f * Time.deltaTime, 0f);
                yield return null;
            }
            if (_spoonInstance != null) _spoonInstance.SetActive(false);
        }

        private GameObject CreateFallbackSteelTiffin()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.transform.localScale = new Vector3(0.38f, 0.28f, 0.38f);
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        private GameObject CreateFallbackSteelSpoon()
        {
            var root = new GameObject("SteelSpoon");
            var handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.transform.SetParent(root.transform, false);
            handle.transform.localScale = new Vector3(0.05f, 0.02f, 0.34f);
            Destroy(handle.GetComponent<Collider>());

            var bowl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bowl.transform.SetParent(root.transform, false);
            bowl.transform.localPosition = new Vector3(0f, 0f, 0.2f);
            bowl.transform.localScale = new Vector3(0.11f, 0.04f, 0.14f);
            Destroy(bowl.GetComponent<Collider>());
            return root;
        }
    }
}
