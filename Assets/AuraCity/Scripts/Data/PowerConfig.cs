using UnityEngine;

namespace AuraCity.Data
{
    [CreateAssetMenu(fileName = "PowerConfig", menuName = "Aura City/Power Config")]
    public class PowerConfig : ScriptableObject
    {
        [Header("Power Meter")]
        public float maxPower = 100f;
        public float driftExitPowerGain = 34f;
        public float nearMissPowerGain = 26f;
        public float rampLandingPowerGain = 38f;
        public float comboBonusPowerGain = 10f;

        [Header("Tadban Magnet Effect")]
        public float tadbanDuration = 5.0f;
        public float vanSlowMultiplier = 0.46f;
        public int tiffinCount = 5;
        public float tiffinLaunchStagger = 0.14f;
        public float tiffinTravelDuration = 0.65f;
        public float tiffinArcHeight = 4.2f;

        [Header("Spoon Comedy Payoff")]
        public float spoonLaunchDelay = 1.05f;
        public float spoonTravelDuration = 0.85f;
        public float spoonArcHeight = 3.2f;

        [Header("Hinglish Callouts")]
        public string activationBanner = "Bhai, gaadi hai ya magnet?";
        public string chaiwalaQuote = "Bhai, chamach toh wapas kar!";
    }
}
