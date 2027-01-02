using System.Collections.Generic;
using UnityEngine;

namespace Deadpress.ArtAudio
{
    /// <summary>
    /// Procedural PCM synthesizer for DEADPRESS industrial print-bunker foley and ambience.
    /// Zero external audio files required; every clip uses at least a 5ms fade-in/fade-out envelope.
    /// </summary>
    public class ProceduralBunkerAudio : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const float EnvelopeSec = 0.005f;
        private const float PauseDuckMultiplier = 0.5f;
        private const float MaxAmplitude = 0.92f;
        private const int SfxPoolSize = 8;
        private const float TwoPi = Mathf.PI * 2f;

        [Range(0f, 1f)]
        [SerializeField] private float musicVolume = 0.55f;

        [Range(0f, 1f)]
        [SerializeField] private float sfxVolume = 0.85f;

        private bool _initialized;
        private bool _pausedDuck;
        private bool _ambientRequested;
        private int _nextPoolIndex;

        private AudioSource _ambientSource;
        private AudioSource[] _sfxPool;
        private readonly List<AudioClip> _ownedClips = new List<AudioClip>(16);
        private readonly List<string> _clipNames = new List<string>(16);

        private AudioClip _ambientLoop;
        private AudioClip _leverClunk;
        private AudioClip _reelTick;
        private AudioClip _reelStop;
        private AudioClip _nearMissSlowRoll;
        private AudioClip _patternChime;
        private AudioClip _redactedBlackout;
        private AudioClip _guillotineShingThunk;
        private AudioClip _clampEngaged;
        private AudioClip _clampReleased;
        private AudioClip _moltenHiss;
        private AudioClip _stampConfirm;
        private AudioClip _victoryChord;
        private AudioClip _gameOverDrone;

        public float MusicVolume
        {
            get { return musicVolume; }
            set
            {
                musicVolume = Mathf.Clamp01(value);
                ApplyVolumes();
            }
        }

        public float SfxVolume
        {
            get { return sfxVolume; }
            set
            {
                sfxVolume = Mathf.Clamp01(value);
                ApplyVolumes();
            }
        }

        public bool IsPausedDucked { get { return _pausedDuck; } }
        public int ClipCount { get { return _ownedClips.Count; } }
        public IReadOnlyList<string> ClipNames { get { return _clipNames; } }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedClips.Count; i++)
            {
                AudioClip clip = _ownedClips[i];
                if (clip == null) continue;
                if (Application.isPlaying) Destroy(clip);
                else DestroyImmediate(clip);
            }
            _ownedClips.Clear();
            _clipNames.Clear();
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _ambientSource = CreateSource("AmbientBunkerSource", true);
            _sfxPool = new AudioSource[SfxPoolSize];
            for (int i = 0; i < SfxPoolSize; i++)
            {
                _sfxPool[i] = CreateSource("SfxPool_" + i, false);
            }

            _ambientLoop = RegisterClip("AmbientBunkerLoop", BuildAmbientBunkerLoop());
            _leverClunk = RegisterClip("LeverClunk", BuildLeverClunk());
            _reelTick = RegisterClip("ReelTick", BuildReelTick());
            _reelStop = RegisterClip("ReelStop", BuildReelStop());
            _nearMissSlowRoll = RegisterClip("NearMissSlowRoll", BuildNearMissSlowRoll());
            _patternChime = RegisterClip("PatternChime", BuildPatternChime());
            _redactedBlackout = RegisterClip("RedactedBlackout", BuildRedactedBlackout());
            _guillotineShingThunk = RegisterClip("GuillotineShingThunk", BuildGuillotineShingThunk());
            _clampEngaged = RegisterClip("ClampEngaged", BuildClampClick(true));
            _clampReleased = RegisterClip("ClampReleased", BuildClampClick(false));
            _moltenHiss = RegisterClip("MoltenHiss", BuildMoltenHiss());
            _stampConfirm = RegisterClip("StampConfirm", BuildStampConfirm());
            _victoryChord = RegisterClip("VictoryChord", BuildVictoryChord());
            _gameOverDrone = RegisterClip("GameOverDrone", BuildGameOverDrone());

            if (_ambientSource != null)
            {
                _ambientSource.clip = _ambientLoop;
            }
            ApplyVolumes();

            if (_ambientRequested)
            {
                SetAmbientPlaying(true);
            }
        }

        public void SetAmbientPlaying(bool playing)
        {
            _ambientRequested = playing;
            EnsureInitialized();
            if (_ambientSource == null || _ambientLoop == null) return;

            ApplyVolumes();
            if (playing)
            {
                if (!_ambientSource.isPlaying && isActiveAndEnabled)
                {
                    _ambientSource.Play();
                }
            }
            else
            {
                if (_ambientSource.isPlaying)
                {
                    _ambientSource.Stop();
                }
            }
        }

        public void SetPausedDuck(bool paused)
        {
            _pausedDuck = paused;
            EnsureInitialized();
            ApplyVolumes();
        }

        public void PlayLeverClunk()
        {
            PlayClip(_leverClunk, 1.0f, 1.0f);
        }

        public void PlayReelTick(int colIndex)
        {
            int c = Mathf.Clamp(colIndex, 0, 4);
            float pitch = 0.88f + c * 0.085f;
            PlayClip(_reelTick, 0.72f, pitch);
        }

        public void PlayReelStop(int colIndex)
        {
            int c = Mathf.Clamp(colIndex, 0, 4);
            float pitch = 0.86f + c * 0.07f;
            PlayClip(_reelStop, 0.90f, pitch);
        }

        public void PlayNearMissSlowRoll()
        {
            PlayClip(_nearMissSlowRoll, 0.82f, 1.0f);
        }

        public void PlayPatternChime(int comboIndex)
        {
            int clamped = Mathf.Clamp(comboIndex, 0, 14);
            float pitch = Mathf.Pow(1.08f, clamped);
            PlayClip(_patternChime, 0.85f, pitch);
        }

        public void PlayRedactedBlackout()
        {
            PlayClip(_redactedBlackout, 0.98f, 1.0f);
        }

        public void PlayGuillotineShingThunk()
        {
            PlayClip(_guillotineShingThunk, 1.0f, 1.0f);
        }

        public void PlayClampClick(bool engaged)
        {
            PlayClip(engaged ? _clampEngaged : _clampReleased, 0.78f, 1.0f);
        }

        public void PlayMoltenHiss()
        {
            PlayClip(_moltenHiss, 0.68f, 1.0f);
        }

        public void PlayStampConfirm()
        {
            PlayClip(_stampConfirm, 0.88f, 1.0f);
        }

        public void PlayVictoryChord()
        {
            PlayClip(_victoryChord, 0.92f, 1.0f);
        }

        public void PlayGameOverDrone()
        {
            PlayClip(_gameOverDrone, 0.94f, 1.0f);
        }

        private AudioSource CreateSource(string childName, bool loop)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            AudioSource src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            return src;
        }

        private AudioClip RegisterClip(string clipName, float[] samples)
        {
            ApplyEnvelope(samples, EnvelopeSec, EnvelopeSec);
            ClampAmplitude(samples, MaxAmplitude);
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            _ownedClips.Add(clip);
            _clipNames.Add(clipName);
            return clip;
        }

        private void ApplyVolumes()
        {
            float duck = _pausedDuck ? PauseDuckMultiplier : 1f;
            if (_ambientSource != null)
            {
                _ambientSource.volume = musicVolume * duck;
            }
            if (_sfxPool != null)
            {
                float sfx = sfxVolume * duck;
                for (int i = 0; i < _sfxPool.Length; i++)
                {
                    if (_sfxPool[i] != null) _sfxPool[i].volume = sfx;
                }
            }
        }

        private void PlayClip(AudioClip clip, float gainScale, float pitch)
        {
            EnsureInitialized();
            if (clip == null || _sfxPool == null || _sfxPool.Length == 0 || !isActiveAndEnabled) return;

            AudioSource src = _sfxPool[_nextPoolIndex];
            _nextPoolIndex = (_nextPoolIndex + 1) % _sfxPool.Length;
            if (src == null) return;

            float duck = _pausedDuck ? PauseDuckMultiplier : 1f;
            src.pitch = Mathf.Clamp(pitch, 0.35f, 3.0f);
            src.volume = sfxVolume * duck;
            src.PlayOneShot(clip, Mathf.Clamp01(gainScale));
        }

        private static float[] BuildAmbientBunkerLoop()
        {
            // 4.0s exact integer-cycle frequencies (22/44/66/88 Hz) for click-free looping.
            int len = SampleRate * 4;
            float[] buf = new float[len];
            uint rng = 0x1924A001u;
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float subHum = Mathf.Sin(TwoPi * 44f * t) * 0.22f
                             + Mathf.Sin(TwoPi * 66f * t) * 0.08f
                             + Mathf.Sin(TwoPi * 22f * t) * 0.14f;
                float slowPulse = 0.72f + 0.28f * Mathf.Sin(TwoPi * 0.5f * t);

                // Low-pass filtered steam vent air bed.
                float noise = NextSigned(ref rng);
                lp += (noise - lp) * 0.045f;
                float steam = lp * 0.20f;

                // Distant subterranean boiler thump every 2.0s (at 0.35s and 2.35s).
                float boiler = 0f;
                float cycleT = t % 2.0f;
                if (cycleT >= 0.35f && cycleT < 0.85f)
                {
                    float bt = cycleT - 0.35f;
                    float env = Mathf.Exp(-bt * 9.5f) * Mathf.Min(1f, bt / 0.012f);
                    float freq = Mathf.Lerp(74f, 31f, Mathf.Clamp01(bt / 0.25f));
                    boiler = Mathf.Sin(TwoPi * freq * bt) * env * 0.36f;
                }

                buf[i] = subHum * slowPulse + steam + boiler;
            }
            return buf;
        }

        private static float[] BuildLeverClunk()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.28f);
            float[] buf = new float[len];
            uint rng = 0x1924B002u;
            float bp = 0f;
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float thudEnv = Mathf.Exp(-t * 22f);
                float thud = Mathf.Sin(TwoPi * Mathf.Lerp(135f, 38f, Mathf.Clamp01(t / 0.11f)) * t) * thudEnv * 0.78f;

                // Heavy cast-iron latch snap + secondary rebound tick at 0.095s.
                float n = NextSigned(ref rng);
                bp += (n - bp) * 0.28f;
                lp += (bp - lp) * 0.10f;
                float clack = (bp - lp) * Mathf.Exp(-t * 48f) * 0.90f;

                float spring = 0f;
                if (t > 0.085f)
                {
                    float st = t - 0.085f;
                    spring = (Mathf.Sin(TwoPi * 410f * st) * 0.22f + Mathf.Sin(TwoPi * 635f * st) * 0.12f)
                           * Mathf.Exp(-st * 26f);
                }

                buf[i] = thud + clack + spring;
            }
            return buf;
        }

        private static float[] BuildReelTick()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.065f);
            float[] buf = new float[len];
            uint rng = 0x1924C003u;
            float prev = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 95f);
                float n = NextSigned(ref rng);
                float hp = n - prev * 0.75f;
                prev = n;

                float brass = Mathf.Sin(TwoPi * 1120f * t) * 0.34f + Mathf.Sin(TwoPi * 2380f * t) * 0.18f;
                buf[i] = (hp * 0.55f + brass) * env;
            }
            return buf;
        }

        private static float[] BuildReelStop()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.16f);
            float[] buf = new float[len];
            uint rng = 0x1924D004u;
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float body = Mathf.Sin(TwoPi * Mathf.Lerp(165f, 48f, Mathf.Clamp01(t / 0.09f)) * t) * Mathf.Exp(-t * 28f) * 0.80f;
                float detent = (Mathf.Sin(TwoPi * 520f * t) * 0.22f + Mathf.Sin(TwoPi * 940f * t) * 0.12f) * Mathf.Exp(-t * 52f);
                float n = NextSigned(ref rng);
                lp += (n - lp) * 0.22f;
                float grit = lp * Mathf.Exp(-t * 42f) * 0.55f;
                buf[i] = body + detent + grit;
            }
            return buf;
        }

        private static float[] BuildNearMissSlowRoll()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.85f);
            float[] buf = new float[len];
            uint rng = 0x1924E005u;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float p = t / 0.85f;
                float swell = Mathf.Sin(Mathf.PI * p);

                // Low rising suspense spring tension.
                float droneFreq = Mathf.Lerp(62f, 118f, p * p);
                float whirr = (Mathf.Sin(TwoPi * droneFreq * t) * 0.32f + Mathf.Sin(TwoPi * droneFreq * 1.505f * t) * 0.14f) * swell;

                // Decelerating clockwork pawl clicks.
                float phase = t * Mathf.Lerp(19f, 5.5f, p);
                float frac = phase - Mathf.Floor(phase);
                float tick = frac < 0.09f ? (1f - frac / 0.09f) * (NextSigned(ref rng) * 0.35f + Mathf.Sin(TwoPi * 980f * t) * 0.28f) : 0f;

                buf[i] = whirr + tick * 0.55f;
            }
            return buf;
        }

        private static float[] BuildPatternChime()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.42f);
            float[] buf = new float[len];

            // Tarnished brass bell: 3 inharmonic partials (1.0, 2.02, 3.17).
            float baseHz = 440f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float p1 = Mathf.Sin(TwoPi * baseHz * t) * 0.58f * Mathf.Exp(-t * 6.5f);
                float p2 = Mathf.Sin(TwoPi * (baseHz * 2.02f) * t) * 0.26f * Mathf.Exp(-t * 10.5f);
                float p3 = Mathf.Sin(TwoPi * (baseHz * 3.17f) * t) * 0.14f * Mathf.Exp(-t * 16.0f);
                buf[i] = p1 + p2 + p3;
            }
            return buf;
        }

        private static float[] BuildRedactedBlackout()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.68f);
            float[] buf = new float[len];
            uint rng = 0x1924F006u;
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float subFreq = Mathf.Lerp(98f, 26f, Mathf.Clamp01(t / 0.32f));
                float slam = Mathf.Sin(TwoPi * subFreq * t) * Mathf.Exp(-t * 4.8f) * 0.85f;
                float n = NextSigned(ref rng);
                lp += (n - lp) * Mathf.Lerp(0.32f, 0.04f, Mathf.Clamp01(t / 0.5f));
                float burst = lp * Mathf.Exp(-t * 6.5f) * 0.72f;
                float clang = Mathf.Sin(TwoPi * 182f * t) * Mathf.Sin(TwoPi * 57f * t) * Mathf.Exp(-t * 8.5f) * 0.25f;
                buf[i] = slam + burst + clang;
            }
            return buf;
        }

        private static float[] BuildGuillotineShingThunk()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.78f);
            float[] buf = new float[len];
            uint rng = 0x19250007u;
            float lp = 0f;
            float prev = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextSigned(ref rng);
                float sample = 0f;

                // Phase 1 (0.00 - 0.34s): metallic blade slide "shing".
                if (t < 0.38f)
                {
                    float st = t / 0.38f;
                    float hp = n - prev * 0.86f;
                    prev = n;
                    float shimmer = Mathf.Sin(TwoPi * Mathf.Lerp(1450f, 3400f, st) * t) * 0.20f
                                  + Mathf.Sin(TwoPi * Mathf.Lerp(2180f, 4420f, st) * t) * 0.12f;
                    float env = Mathf.Sin(Mathf.PI * st);
                    sample += (hp * 0.36f + shimmer) * env;
                }

                // Phase 2 (0.40s onward): heavy wet-iron chop + anvil ring.
                if (t >= 0.40f)
                {
                    float ct = t - 0.40f;
                    float chop = Mathf.Sin(TwoPi * Mathf.Lerp(148f, 29f, Mathf.Clamp01(ct / 0.14f)) * ct)
                               * Mathf.Exp(-ct * 11f) * 0.92f;
                    lp += (n - lp) * 0.20f;
                    float wetNoise = lp * Mathf.Exp(-ct * 18f) * 0.68f;
                    float anvil = (Mathf.Sin(TwoPi * 780f * ct) * 0.16f + Mathf.Sin(TwoPi * 1615f * ct) * 0.08f)
                                * Mathf.Exp(-ct * 12f);
                    sample += chop + wetNoise + anvil;
                }

                buf[i] = sample;
            }
            return buf;
        }

        private static float[] BuildClampClick(bool engaged)
        {
            int len = Mathf.RoundToInt(SampleRate * 0.09f);
            float[] buf = new float[len];
            uint rng = engaged ? 0x19251008u : 0x19251009u;
            float prev = 0f;
            float f1 = engaged ? 940f : 690f;
            float f2 = engaged ? 1780f : 1210f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float n = NextSigned(ref rng);
                float hp = n - prev * 0.72f;
                prev = n;
                float snap = (Mathf.Sin(TwoPi * f1 * t) * 0.38f + Mathf.Sin(TwoPi * f2 * t) * 0.24f)
                           * Mathf.Exp(-t * 68f);
                buf[i] = snap + hp * Mathf.Exp(-t * 110f) * 0.45f;
            }
            return buf;
        }

        private static float[] BuildMoltenHiss()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.52f);
            float[] buf = new float[len];
            uint rng = 0x1925200Au;
            float lp = 0f;
            float prev = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float p = t / 0.52f;
                float n = NextSigned(ref rng);
                float hp = n - prev * 0.65f;
                prev = n;
                lp += (hp - lp) * 0.42f;
                float env = Mathf.Sin(Mathf.PI * p) * 0.58f;

                // Subtle bubbling pitch pops inside the lead crucible.
                float pop = 0f;
                float cycle = (t * 9f) % 1f;
                if (cycle < 0.18f)
                {
                    float pt = cycle / 0.18f;
                    pop = Mathf.Sin(TwoPi * Mathf.Lerp(180f, 520f, pt) * t) * (1f - pt) * 0.18f;
                }
                buf[i] = lp * env + pop;
            }
            return buf;
        }

        private static float[] BuildStampConfirm()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.14f);
            float[] buf = new float[len];
            uint rng = 0x1925300Bu;
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float thump = Mathf.Sin(TwoPi * Mathf.Lerp(190f, 64f, Mathf.Clamp01(t / 0.06f)) * t)
                            * Mathf.Exp(-t * 36f) * 0.78f;
                float n = NextSigned(ref rng);
                lp += (n - lp) * 0.30f;
                float paper = lp * Mathf.Exp(-t * 58f) * 0.52f;
                buf[i] = thump + paper;
            }
            return buf;
        }

        private static float[] BuildVictoryChord()
        {
            int len = Mathf.RoundToInt(SampleRate * 1.65f);
            float[] buf = new float[len];
            float[] freqs = { 146.83f, 220.00f, 369.99f }; // D3, A3, F#4 warm brass chord.

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float swell = Mathf.Min(1f, t / 0.045f) * Mathf.Exp(-t * 1.65f);
                float sum = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float f = freqs[k];
                    sum += Mathf.Sin(TwoPi * f * t) * 0.30f
                         + Mathf.Sin(TwoPi * f * 2.01f * t) * 0.10f * Mathf.Exp(-t * 2.4f);
                }
                buf[i] = sum * swell;
            }
            return buf;
        }

        private static float[] BuildGameOverDrone()
        {
            int len = Mathf.RoundToInt(SampleRate * 2.10f);
            float[] buf = new float[len];
            uint rng = 0x1925400Cu;
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float p = t / 2.10f;
                float f = Mathf.Lerp(73.42f, 41.20f, Ease.OutQuad(p));
                float drone = (Mathf.Sin(TwoPi * f * t) * 0.52f
                             + Mathf.Sin(TwoPi * f * 1.498f * t) * 0.24f
                             + Mathf.Sin(TwoPi * f * 2.005f * t) * 0.12f)
                            * (1f - p * 0.65f);
                float n = NextSigned(ref rng);
                lp += (n - lp) * 0.06f;
                buf[i] = drone + lp * (1f - p) * 0.16f;
            }
            return buf;
        }

        private static float NextSigned(ref uint state)
        {
            unchecked
            {
                state = state * 1664525u + 1013904223u;
                return (state / 2147483648f) - 1f;
            }
        }

        private static void ApplyEnvelope(float[] samples, float fadeInSec, float fadeOutSec)
        {
            int len = samples.Length;
            int inSamples = Mathf.Min(len / 2, Mathf.Max(1, Mathf.RoundToInt(SampleRate * fadeInSec)));
            int outSamples = Mathf.Min(len / 2, Mathf.Max(1, Mathf.RoundToInt(SampleRate * fadeOutSec)));

            for (int i = 0; i < inSamples; i++)
            {
                samples[i] *= i / (float)inSamples;
            }
            for (int i = 0; i < outSamples; i++)
            {
                samples[len - 1 - i] *= i / (float)outSamples;
            }
        }

        private static void ClampAmplitude(float[] samples, float ceiling)
        {
            float peak = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float a = Mathf.Abs(samples[i]);
                if (a > peak) peak = a;
            }
            if (peak > ceiling && peak > 0.0001f)
            {
                float scale = ceiling / peak;
                for (int i = 0; i < samples.Length; i++)
                {
                    samples[i] *= scale;
                }
            }
        }
    }
}
