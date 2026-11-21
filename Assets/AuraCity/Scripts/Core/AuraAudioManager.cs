using UnityEngine;

namespace AuraCity.Core
{
    /// <summary>
    /// 100% offline procedural audio synthesizer so the prototype ships with
    /// original sound cues without external audio files or internet access.
    /// </summary>
    public class AuraAudioManager : MonoBehaviour
    {
        public static AuraAudioManager Instance { get; private set; }

        private AudioSource _sfxSource;
        private AudioSource _engineSource;
        private AudioSource _driftSource;

        private AudioClip _engineClip;
        private AudioClip _driftClip;
        private AudioClip _countdownBeep;
        private AudioClip _goHorn;
        private AudioClip _auraChime;
        private AudioClip _tadbanMagnet;
        private AudioClip _tiffinClang;
        private AudioClip _spoonBonk;
        private AudioClip _crowdCheer;
        private AudioClip _crashThud;
        private AudioClip _victoryFanfare;
        private AudioClip _timeoutFail;
        private AudioClip _cashClink;
        private AudioClip _cupWobble;

        private const int SampleRate = 22050;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _engineSource = gameObject.AddComponent<AudioSource>();
            _engineSource.playOnAwake = false;
            _engineSource.loop = true;
            _engineSource.volume = 0f;

            _driftSource = gameObject.AddComponent<AudioSource>();
            _driftSource.playOnAwake = false;
            _driftSource.loop = true;
            _driftSource.volume = 0f;

            GenerateClips();

            _engineSource.clip = _engineClip;
            _driftSource.clip = _driftClip;
        }

        private void GenerateClips()
        {
            _engineClip = CreateEngineLoop(0.8f, 92f);
            _driftClip = CreateNoiseLoop(0.5f, 0.25f);
            _countdownBeep = CreateTone(0.16f, 520f, 520f, 0.35f, false);
            _goHorn = CreateDualTone(0.42f, 440f, 554f, 0.45f);
            _auraChime = CreateArpeggio(new float[] { 587f, 740f, 880f, 1175f }, 0.065f, 0.35f);
            _tadbanMagnet = CreateSweep(0.75f, 180f, 920f, 0.42f);
            _tiffinClang = CreateMetallicPing(0.28f, 1380f, 0.42f);
            _spoonBonk = CreateMetallicPing(0.22f, 2450f, 0.48f);
            _crowdCheer = CreateCheerBurst(0.65f, 0.32f);
            _crashThud = CreateThud(0.28f, 135f, 0.55f);
            _victoryFanfare = CreateArpeggio(new float[] { 523f, 659f, 784f, 1046f, 1318f }, 0.09f, 0.4f);
            _timeoutFail = CreateArpeggio(new float[] { 392f, 349f, 311f, 261f }, 0.14f, 0.38f);
            _cashClink = CreateArpeggio(new float[] { 1046f, 1568f }, 0.07f, 0.36f);
            _cupWobble = CreateMetallicPing(0.18f, 1820f, 0.28f);
        }

        public void SetEngineState(bool active, float normalizedSpeed, bool drifting)
        {
            if (_engineSource == null) return;
            if (active)
            {
                if (!_engineSource.isPlaying) _engineSource.Play();
                _engineSource.pitch = Mathf.Lerp(0.85f, 2.05f, Mathf.Clamp01(normalizedSpeed));
                _engineSource.volume = Mathf.Lerp(0.08f, 0.22f, Mathf.Clamp01(normalizedSpeed));
            }
            else
            {
                if (_engineSource.isPlaying) _engineSource.Stop();
            }

            if (_driftSource != null)
            {
                if (active && drifting)
                {
                    if (!_driftSource.isPlaying) _driftSource.Play();
                    _driftSource.volume = 0.22f;
                    _driftSource.pitch = 1.15f;
                }
                else if (_driftSource.isPlaying)
                {
                    _driftSource.Stop();
                }
            }
        }

        public void PlayCountdownBeep(bool isGo) => PlayOneShot(isGo ? _goHorn : _countdownBeep, 0.85f);
        public void PlayAuraGain() => PlayOneShot(_auraChime, 0.75f);
        public void PlayTadbanActivate() => PlayOneShot(_tadbanMagnet, 0.9f);
        public void PlayTiffinClang() => PlayOneShot(_tiffinClang, 0.85f);
        public void PlaySpoonBonk() => PlayOneShot(_spoonBonk, 0.95f);
        public void PlayCrowdCheer() => PlayOneShot(_crowdCheer, 0.75f);
        public void PlayCrash() => PlayOneShot(_crashThud, 0.9f);
        public void PlayVictory() => PlayOneShot(_victoryFanfare, 0.9f);
        public void PlayTimeout() => PlayOneShot(_timeoutFail, 0.85f);
        public void PlayCash() => PlayOneShot(_cashClink, 0.85f);
        public void PlayCupWobble() => PlayOneShot(_cupWobble, 0.65f);

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (_sfxSource != null && clip != null)
                _sfxSource.PlayOneShot(clip, volume);
        }

        private static AudioClip CreateEngineLoop(float duration, float baseFreq)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float v = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.5f
                        + Mathf.Sin(2f * Mathf.PI * baseFreq * 2f * t) * 0.3f
                        + Mathf.Sin(2f * Mathf.PI * baseFreq * 3f * t) * 0.15f;
                data[i] = v * 0.4f;
            }
            var clip = AudioClip.Create("EngineLoop", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseLoop(float duration, float amp)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float raw = Random.Range(-1f, 1f);
                prev = prev * 0.65f + raw * 0.35f;
                data[i] = prev * amp;
            }
            var clip = AudioClip.Create("DriftLoop", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTone(float duration, float startFreq, float endFreq, float amp, bool square)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float p = (float)i / samples;
                float freq = Mathf.Lerp(startFreq, endFreq, p);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float wave = square ? Mathf.Sign(Mathf.Sin(phase)) : Mathf.Sin(phase);
                float env = 1f - p;
                data[i] = wave * env * amp;
            }
            var clip = AudioClip.Create("Tone", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDualTone(float duration, float f1, float f2, float amp)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Clamp01(1f - (float)i / samples);
                float v = (Mathf.Sin(2f * Mathf.PI * f1 * t) + Mathf.Sin(2f * Mathf.PI * f2 * t)) * 0.5f;
                data[i] = v * env * amp;
            }
            var clip = AudioClip.Create("DualTone", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSweep(float duration, float fStart, float fEnd, float amp)
        {
            return CreateTone(duration, fStart, fEnd, amp, false);
        }

        private static AudioClip CreateArpeggio(float[] notes, float noteDur, float amp)
        {
            int noteSamples = Mathf.Max(1, Mathf.RoundToInt(noteDur * SampleRate));
            int total = noteSamples * notes.Length;
            float[] data = new float[total];
            for (int n = 0; n < notes.Length; n++)
            {
                float freq = notes[n];
                for (int i = 0; i < noteSamples; i++)
                {
                    float t = (float)i / SampleRate;
                    float env = 1f - ((float)i / noteSamples) * 0.65f;
                    data[n * noteSamples + i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * amp;
                }
            }
            var clip = AudioClip.Create("Arpeggio", total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateMetallicPing(float duration, float baseFreq, float amp)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-10f * t);
                float v = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.6f
                        + Mathf.Sin(2f * Mathf.PI * baseFreq * 1.47f * t) * 0.4f;
                data[i] = v * env * amp;
            }
            var clip = AudioClip.Create("MetallicPing", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateThud(float duration, float startFreq, float amp)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float p = (float)i / samples;
                float freq = Mathf.Lerp(startFreq, 38f, p);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Exp(-7f * p);
                data[i] = (Mathf.Sin(phase) * 0.7f + Random.Range(-0.3f, 0.3f)) * env * amp;
            }
            var clip = AudioClip.Create("Thud", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateCheerBurst(float duration, float amp)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float p = (float)i / samples;
                float t = (float)i / SampleRate;
                float env = Mathf.Sin(Mathf.PI * p);
                float crowd = Random.Range(-0.5f, 0.5f) * 0.6f
                            + Mathf.Sin(2f * Mathf.PI * (420f + 160f * p) * t) * 0.25f
                            + Mathf.Sin(2f * Mathf.PI * (640f + 110f * p) * t) * 0.15f;
                data[i] = crowd * env * amp;
            }
            var clip = AudioClip.Create("Cheer", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
