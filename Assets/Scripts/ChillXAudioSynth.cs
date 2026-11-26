using UnityEngine;

namespace BoomerangShop
{
    /// <summary>
    /// Procedural tactile audio synthesizer generating all UI, servo, AI scan, spring weigh,
    /// UPI chime, stepper-motor receipt, and UV audio clips in memory via AudioClip.Create.
    /// </summary>
    public class ChillXAudioSynth : MonoBehaviour
    {
        private const int SampleRate = 44100;

        public static ChillXAudioSynth Instance { get; private set; }

        [Header("Volumes")]
        [SerializeField, Range(0f, 1f)] private float uiVolume = 0.25f;
        [SerializeField, Range(0f, 1f)] private float hardwareVolume = 0.42f;

        private AudioSource _uiSource;
        private AudioSource _fxSource;
        private AudioSource _servoSource;

        private AudioClip _hoverClip;
        private AudioClip _clickClip;
        private AudioClip _servoOpenClip;
        private AudioClip _servoCloseClip;
        private AudioClip _scanClip;
        private AudioClip _thudClip;
        private AudioClip _upiChimeClip;
        private AudioClip _printerTicksClip;
        private AudioClip _printerSingleStepClip;
        private AudioClip _paperTearClip;
        private AudioClip _magneticSnapClip;

        private float _lastHoverTime = -1f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            InitializeAudioSourcesAndClips();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            DestroyClip(_hoverClip);
            DestroyClip(_clickClip);
            DestroyClip(_servoOpenClip);
            DestroyClip(_servoCloseClip);
            DestroyClip(_scanClip);
            DestroyClip(_thudClip);
            DestroyClip(_upiChimeClip);
            DestroyClip(_printerTicksClip);
            DestroyClip(_printerSingleStepClip);
            DestroyClip(_paperTearClip);
            DestroyClip(_magneticSnapClip);
        }

        public void PlayUIHover()
        {
            if (_uiSource == null || _hoverClip == null) return;
            if (Time.unscaledTime - _lastHoverTime < 0.045f) return;
            _lastHoverTime = Time.unscaledTime;
            _uiSource.pitch = Random.Range(0.97f, 1.04f);
            _uiSource.PlayOneShot(_hoverClip, uiVolume * 0.55f);
        }

        public void PlayUIClick()
        {
            if (_uiSource == null || _clickClip == null) return;
            _uiSource.pitch = Random.Range(0.98f, 1.02f);
            _uiSource.PlayOneShot(_clickClip, uiVolume * 0.85f);
        }

        public void PlayServoHum(bool expanding, float pitchMultiplier = 1f)
        {
            if (_servoSource == null) return;
            AudioClip clip = expanding ? _servoOpenClip : _servoCloseClip;
            if (clip == null) return;
            _servoSource.Stop();
            _servoSource.clip = clip;
            _servoSource.pitch = Mathf.Clamp(pitchMultiplier, 0.7f, 1.4f);
            _servoSource.volume = hardwareVolume * 0.52f;
            _servoSource.Play();
        }

        public void PlayMagneticLockSnap()
        {
            if (_fxSource == null || _magneticSnapClip == null) return;
            _fxSource.PlayOneShot(_magneticSnapClip, hardwareVolume * 0.85f);
        }

        public void PlayVisionScan()
        {
            if (_fxSource == null || _scanClip == null) return;
            _fxSource.PlayOneShot(_scanClip, hardwareVolume * 0.65f);
        }

        public void PlayPlatterThud()
        {
            if (_fxSource == null || _thudClip == null) return;
            _fxSource.PlayOneShot(_thudClip, hardwareVolume * 0.85f);
        }

        public void PlayUpiChime()
        {
            if (_fxSource == null || _upiChimeClip == null) return;
            _fxSource.PlayOneShot(_upiChimeClip, hardwareVolume * 0.80f);
        }

        public void PlayReceiptPrintSequence()
        {
            if (_fxSource == null) return;
            if (_printerTicksClip != null)
                _fxSource.PlayOneShot(_printerTicksClip, hardwareVolume * 0.72f);
            if (_paperTearClip != null)
                StartCoroutine(PlayTearDelayed(0.44f));
        }

        public void PlayPrinterStepTick(float pitch = 1f)
        {
            if (_fxSource == null || _printerSingleStepClip == null) return;
            _fxSource.pitch = Mathf.Clamp(pitch, 0.85f, 1.25f);
            _fxSource.PlayOneShot(_printerSingleStepClip, hardwareVolume * 0.65f);
        }

        public void PlayPaperTear()
        {
            if (_fxSource == null || _paperTearClip == null) return;
            _fxSource.pitch = 1f;
            _fxSource.PlayOneShot(_paperTearClip, hardwareVolume * 0.75f);
        }

        private System.Collections.IEnumerator PlayTearDelayed(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (_fxSource != null && _paperTearClip != null)
                _fxSource.PlayOneShot(_paperTearClip, hardwareVolume * 0.60f);
        }

        private void InitializeAudioSourcesAndClips()
        {
            _uiSource = CreateSource("UI_AudioSource", 0f);
            _fxSource = CreateSource("FX_AudioSource", 0f);
            _servoSource = CreateSource("Servo_AudioSource", 0f);

            _hoverClip = BuildGlassHoverClip();
            _clickClip = BuildGlassClickClip();
            _servoOpenClip = BuildServoClip(82f, 134f, 0.55f);
            _servoCloseClip = BuildServoClip(134f, 76f, 0.50f);
            _scanClip = BuildVisionScanClip();
            _thudClip = BuildPlatterThudClip();
            _upiChimeClip = BuildUpiChimeClip();
            _printerTicksClip = BuildPrinterStepperClip();
            _printerSingleStepClip = BuildSinglePrinterStepClip();
            _paperTearClip = BuildPaperTearClip();
            _magneticSnapClip = BuildMagneticSnapClip();
        }

        private AudioSource CreateSource(string childName, float spatialBlend)
        {
            Transform t = transform.Find(childName);
            GameObject go = t != null ? t.gameObject : new GameObject(childName);
            if (t == null) go.transform.SetParent(transform, false);
            var src = go.GetComponent<AudioSource>();
            if (src == null)
                src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = spatialBlend;
            return src;
        }

        private static AudioClip BuildGlassHoverClip()
        {
            int len = (int)(SampleRate * 0.028f);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, t / 0.003f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 140f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 1920f * t) * env * 0.35f;
            }
            return CreateClip("ChillX_UIHover", data);
        }

        private static AudioClip BuildGlassClickClip()
        {
            int len = (int)(SampleRate * 0.055f);
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, t / 0.002f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 78f);
                float freq = Mathf.Lerp(980f, 520f, Mathf.Clamp01(t / 0.03f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float tone = Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2.1f) * 0.15f;
                data[i] = tone * env * 0.45f;
            }
            return CreateClip("ChillX_UIClick", data);
        }

        private static AudioClip BuildServoClip(float startFreq, float endFreq, float dur)
        {
            int len = (int)(SampleRate * dur);
            var data = new float[len];
            float phase = 0f;
            float lpNoise = 0f;
            var rng = new System.Random(42);
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float t = (float)i / SampleRate;
                float fade = Mathf.Sin(Mathf.Min(1f, u / 0.15f) * Mathf.PI * 0.5f) * Mathf.Sin(Mathf.Min(1f, (1f - u) / 0.22f) * Mathf.PI * 0.5f);
                float freq = Mathf.Lerp(startFreq, endFreq, Mathf.SmoothStep(0f, 1f, u));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float rawNoise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpNoise = Mathf.Lerp(lpNoise, rawNoise, 0.04f);
                float motor = Mathf.Sin(phase) * 0.45f + Mathf.Sin(phase * 2f) * 0.22f + Mathf.Sin(phase * 3f) * 0.08f + lpNoise * 0.25f;
                data[i] = motor * fade * 0.40f;
            }
            return CreateClip("ChillX_Servo", data);
        }

        private static AudioClip BuildVisionScanClip()
        {
            int len = (int)(SampleRate * 0.68f);
            var data = new float[len];
            float phase1 = 0f;
            float phase2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float t = (float)i / SampleRate;
                float attack = Mathf.Clamp01(t / 0.03f);
                float decay = Mathf.Exp(-Mathf.Max(0f, t - 0.18f) * 4.8f);
                float freq = Mathf.Lerp(540f, 1280f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.25f)));
                phase1 += 2f * Mathf.PI * freq / SampleRate;
                phase2 += 2f * Mathf.PI * (freq * 1.5f) / SampleRate;
                data[i] = (Mathf.Sin(phase1) * 0.55f + Mathf.Sin(phase2) * 0.22f) * attack * decay * 0.42f;
            }
            return CreateClip("ChillX_VisionScan", data);
        }

        private static AudioClip BuildPlatterThudClip()
        {
            int len = (int)(SampleRate * 0.20f);
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float freq = Mathf.Lerp(125f, 52f, Mathf.Clamp01(t / 0.06f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float subEnv = Mathf.Exp(-t * 24f);
                float ringEnv = Mathf.Exp(-t * 48f);
                float sample = Mathf.Sin(phase) * subEnv * 0.72f + Mathf.Sin(2f * Mathf.PI * 365f * t) * ringEnv * 0.16f;
                data[i] = Mathf.Clamp(sample * 0.65f, -0.95f, 0.95f);
            }
            return CreateClip("ChillX_PlatterThud", data);
        }

        private static AudioClip BuildUpiChimeClip()
        {
            int len = (int)(SampleRate * 0.52f);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float n1 = t < 0.30f ? Mathf.Sin(Mathf.Min(1f, t / 0.008f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 10f) * Mathf.Sin(2f * Mathf.PI * 1046.5f * t) : 0f;
                float t2 = t - 0.12f;
                float n2 = t2 > 0f ? Mathf.Sin(Mathf.Min(1f, t2 / 0.008f) * Mathf.PI * 0.5f) * Mathf.Exp(-t2 * 7.5f) * (Mathf.Sin(2f * Mathf.PI * 1318.5f * t2) * 0.8f + Mathf.Sin(2f * Mathf.PI * 2637f * t2) * 0.18f) : 0f;
                data[i] = (n1 * 0.5f + n2 * 0.55f) * 0.65f;
            }
            return CreateClip("ChillX_UpiChime", data);
        }

        private static AudioClip BuildPrinterStepperClip()
        {
            int len = (int)(SampleRate * 0.44f);
            var data = new float[len];
            int stepCount = 8;
            float interval = 0.052f;
            var rng = new System.Random(17);
            for (int s = 0; s < stepCount; s++)
            {
                int startSample = (int)(s * interval * SampleRate);
                int pulseLen = (int)(0.022f * SampleRate);
                float pitch = 420f + (s % 2) * 55f;
                for (int j = 0; j < pulseLen && startSample + j < len; j++)
                {
                    float t = (float)j / SampleRate;
                    float env = Mathf.Sin(Mathf.Min(1f, t / 0.002f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 165f);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.25f;
                    data[startSample + j] += (Mathf.Sin(2f * Mathf.PI * pitch * t) * 0.6f + noise) * env * 0.42f;
                }
            }
            return CreateClip("ChillX_PrinterStepper", data);
        }

        private static AudioClip BuildSinglePrinterStepClip()
        {
            int len = (int)(SampleRate * 0.026f);
            var data = new float[len];
            var rng = new System.Random(23);
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, t / 0.002f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 165f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.22f;
                data[i] = (Mathf.Sin(2f * Mathf.PI * 445f * t) * 0.65f + noise) * env * 0.50f;
            }
            return CreateClip("ChillX_SinglePrinterStep", data);
        }

        private static AudioClip BuildPaperTearClip()
        {
            int len = (int)(SampleRate * 0.22f);
            var data = new float[len];
            float prev = 0f;
            var rng = new System.Random(99);
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float env = Mathf.Sin(Mathf.Min(1f, u / 0.12f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 6.5f);
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Simple high-pass character for crisp paper shear
                float hp = raw - prev * 0.82f;
                prev = raw;
                data[i] = Mathf.Clamp(hp * env * 0.48f, -0.9f, 0.9f);
            }
            return CreateClip("ChillX_PaperTear", data);
        }

        private static AudioClip BuildMagneticSnapClip()
        {
            int len = (int)(SampleRate * 0.16f);
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float click = Mathf.Sin(2f * Mathf.PI * 1450f * t) * Mathf.Exp(-t * 140f) * 0.45f;
                float freq = Mathf.Lerp(175f, 64f, Mathf.Clamp01(t / 0.05f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float latch = Mathf.Sin(phase) * Mathf.Exp(-t * 28f) * 0.65f;
                data[i] = Mathf.Clamp(click + latch, -0.95f, 0.95f);
            }
            return CreateClip("ChillX_MagneticSnap", data);
        }

        private static AudioClip CreateClip(string clipName, float[] samples)
        {
            var clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static void DestroyClip(AudioClip clip)
        {
            if (clip != null)
                Destroy(clip);
        }
    }
}
