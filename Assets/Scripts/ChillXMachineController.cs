using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BoomerangShop
{
    public enum POSScreenMode
    {
        WelcomeReady = 0,
        LiveWeighing = 1,
        UpiQrPayment = 2,
        FaultAlert = 3,
        OwnerAnalytics = 4
    }

    public enum HarnessPulseMode
    {
        None = 0,
        LoadCellYellow = 1,
        AllSubsystems = 2
    }

    [Serializable]
    public class ComponentTourStop
    {
        public int stopNumber;
        public string id;
        public string title;
        public string summary;
        public Transform focusTransform;
        public Vector3 localOffset;
    }

    /// <summary>
    /// Controls ChillX hardware visualization, local-space exploded assembly, X-Ray shell
    /// swapping, platter weighing spring physics, volumetric AI scan cone + AR reticle,
    /// status/UV LEDs, receipt paper slide, and the 22-degree World-Space POS UI.
    /// </summary>
    [DisallowMultipleComponent]
    public class ChillXMachineController : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public static readonly Color StatusSoftWhite = new Color(1.0f, 0.96f, 0.88f, 1f);
        public static readonly Color StatusCyan = new Color(0.0f, 0.90f, 1.0f, 1f);
        public static readonly Color StatusEmerald = new Color(0.10f, 0.92f, 0.42f, 1f);
        public static readonly Color StatusFault = new Color(1.0f, 0.28f, 0.08f, 1f);

        [Header("Materials")]
        [SerializeField] private Material xRayShellMaterial;

        [Header("Weighing & Pricing")]
        [SerializeField] private float cupTareGrams = 18f;
        [SerializeField] private float pricePerGramInr = 0.95f;
        [SerializeField] private float platterDepressMeters = 0.003f;
        [SerializeField] private float weighSpringStiffness = 180f;
        [SerializeField] private float weighSpringDamping = 14f;

        [Header("Exploded View")]
        [SerializeField] private float explodeLerpSpeed = 6f;
        [SerializeField, Range(0f, 1f)] private float currentExplodeAmount;

        [Header("Receipt & UV Sanitize")]
        [SerializeField] private float receiptSlideMeters = 0.055f;
        [SerializeField] private float receiptSlideSpeed = 3.5f;
        [SerializeField] private float uvSweepDuration = 1.5f;

        [Header("Auto-Bound Hardware Parts")]
        [SerializeField] private Transform baseChassis;
        [SerializeField] private Transform baseRubberFeet;
        [SerializeField] private Transform topDeckCover;
        [SerializeField] private Transform upperEnclosureShell;
        [SerializeField] private Transform posDisplayBezel;
        [SerializeField] private Transform posScreenGlass;
        [SerializeField] private Transform visorTrimBezel;
        [SerializeField] private Transform cArmOverhang;
        [SerializeField] private Transform cameraVisionModule;
        [SerializeField] private Transform scanLedRing;
        [SerializeField] private Transform uvSanitizeLedBar;
        [SerializeField] private Transform opticalCupTofSensor;
        [SerializeField] private Transform weighingPlatter;
        [SerializeField] private Transform loadCellAssembly;
        [SerializeField] private Transform hx711AdcBoard;
        [SerializeField] private Transform mainComputeBoard;
        [SerializeField] private Transform aiHeatsinkFan;
        [SerializeField] private Transform thermalPrinterModule;
        [SerializeField] private Transform receiptPaper;
        [SerializeField] private Transform powerSupplyModule;
        [SerializeField] private Transform rearIoPanel;
        [SerializeField] private Transform nfcPaymentReader;
        [SerializeField] private Transform ledStatusStrip;
        [SerializeField] private Transform harnessLoadCell;
        [SerializeField] private Transform harnessPower;
        [SerializeField] private Transform harnessSensors;
        [SerializeField] private Transform harnessPrinterLed;

        [Header("6-Stop Component Tour")]
        [SerializeField] private List<ComponentTourStop> tourStops = new List<ComponentTourStop>();

        // Local-space animation state
        private readonly Dictionary<Transform, Vector3> _baseLocalPositions = new Dictionary<Transform, Vector3>();
        private readonly Dictionary<Transform, Quaternion> _baseLocalRotations = new Dictionary<Transform, Quaternion>();
        private readonly Dictionary<Transform, Vector3> _explodeMachineOffsets = new Dictionary<Transform, Vector3>();
        private readonly Dictionary<Transform, int> _partWaveIndex = new Dictionary<Transform, int>();
        private readonly Dictionary<Renderer, Material[]> _originalShellMaterials = new Dictionary<Renderer, Material[]>();

        private static readonly AnimationCurve WeightedOvershootCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0.4f),
            new Keyframe(0.74f, 1.035f, 0.35f, 0.1f),
            new Keyframe(1f, 1f, -0.15f, 0f));

        private bool _initialized;
        private float _targetExplodeAmount;
        private bool _isXRayMode;
        private bool _cinemaWaveDriven;
        private float _wave1Progress;
        private float _wave2Progress;
        private float _wave3Progress;
        private float _wave1Target;
        private float _wave2Target;
        private float _wave3Target;
        private float _hoodXRayFade;
        private Material _hoodFadeRuntimeMat;
        private bool _fanSpinActive;
        private Transform _fanImpellerTransform;
        private GameObject _computeBoardLedDot;
        private Material _computeBoardLedMat;
        private HarnessPulseMode _harnessPulseMode;
        private readonly List<(Transform orb, Vector3[] path, float speed, float phase)> _harnessPulseOrbs = new List<(Transform, Vector3[], float, float)>();
        private readonly List<Material> _harnessPulseMats = new List<Material>();

        // Platter spring state (local downward offset in meters)
        private float _platterWeighOffsetY;
        private float _platterWeighVelocity;
        private float _platterTargetRestDipY;
        private float _weighDipTimer;

        // Receipt slide state
        private float _receiptAmount;
        private float _receiptTargetAmount;

        // LED & UV state
        private Material _statusLedRuntimeMat;
        private Material _uvLedRuntimeMat;
        private Color _statusBaseColor = StatusCyan;
        private float _statusBaseIntensity = 2.4f;
        private bool _statusPulse;
        private float _uvSweepTimer;

        // Runtime VFX + AR Reticle
        private GameObject _scanBeamRoot;
        private Material _scanBeamMat;
        private GameObject _arReticleRoot;
        private TMP_Text _arReticleFlavorText;
        private TMP_Text _arReticleWeightText;
        private Light _uvPointLight;
        private Transform _uvSweepRibbon;
        private Material _uvSweepRibbonMat;
        private Texture2D _qrTexture;
        private bool _scanBeamActive;
        private GameObject _tourHighlightHalo;
        private readonly Dictionary<Renderer, Material[]> _highlightedStopOrigMats = new Dictionary<Renderer, Material[]>();
        private Material _tourHighlightMat;
        private TMP_Text _receiptPaperText;
        private string _deductedFlavor = "Boomerang Swirl";
        private float _deductedGrams = 180f;
        private bool _showTareInReadout = true;
        private bool _showPriceInReadout = true;
        private float _displayTareGrams = 18f;

        // World-Space POS UI
        private Canvas _posCanvas;
        private readonly Dictionary<POSScreenMode, GameObject> _posPanels = new Dictionary<POSScreenMode, GameObject>();
        private TMP_Text _posWeighDetailText;
        private TMP_Text _posWeighTotalText;
        private TMP_Text _posUpiAmountText;
        private TMP_Text _posFaultDetailText;
        private TMP_Text _posAnalyticsDetailText;
        private TMP_Text _posWeighFlavorBadgeText;
        private Texture2D _weighCurveTex;
        private RawImage _weighCurveImage;
        private GameObject _posUpiPaidBadge;
        private TMP_Text _posUpiPaidText;
        private GameObject _statusBloomOrb;
        private Material _statusBloomOrbMat;
        private float _statusBloomSweepTimer = -1f;

        // Live telemetry data
        private string _activeFlavor = "Boomerang Swirl";
        private float _activeConfidencePct = 98.6f;
        private float _lastGrossGrams = 198f;
        private float _lastNetGrams = 180f;
        private int _lastTotalInr = 171;
        private string _faultCode = "ERR-TOF-04";
        private string _faultMessage = "Optical Cup Sensor Obstructed\nClear Platter Zone";
        private int _ordersServedToday = 142;
        private int _revenueTodayInr = 26480;
        private int _uvCyclesToday = 142;

        public IReadOnlyList<ComponentTourStop> TourStops => tourStops;
        public float ExplodeAmount => currentExplodeAmount;
        public bool IsXRayMode => _isXRayMode;
        public POSScreenMode CurrentPOSScreen { get; private set; } = POSScreenMode.WelcomeReady;
        public Transform WeighingPlatterTransform => weighingPlatter;
        public Transform PosScreenTransform => posScreenGlass;
        public Transform ReceiptPaperTransform => receiptPaper;
        public Transform UpperEnclosureTransform => upperEnclosureShell;
        public Transform CameraVisionTransform => cameraVisionModule != null ? cameraVisionModule : scanLedRing;
        public Transform LoadCellTransform => loadCellAssembly;
        public Transform Hx711BoardTransform => hx711AdcBoard;
        public Transform MainComputeBoardTransform => mainComputeBoard;
        public Transform AiFanTransform => aiHeatsinkFan;
        public Transform OpticalToFTransform => opticalCupTofSensor;
        public Transform NfcReaderTransform => nfcPaymentReader;
        public Transform ThermalPrinterTransform => thermalPrinterModule;
        public Transform PowerSupplyTransform => powerSupplyModule;
        public Transform BaseChassisTransform => baseChassis;

        public Vector3 PlatterSurfaceWorldPos
        {
            get
            {
                if (weighingPlatter != null)
                {
                    var r = weighingPlatter.GetComponentInChildren<Renderer>(true);
                    if (r != null)
                        return new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z);
                }
                return transform.TransformPoint(new Vector3(0f, 0.097f, 0.060f));
            }
        }

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void Update()
        {
            if (!_initialized)
                InitializeIfNeeded();

            UpdateExplodedView(Time.deltaTime);
            UpdateWeighSpring(Time.deltaTime);
            UpdateReceiptSlide(Time.deltaTime);
            UpdateStatusLedPulse(Time.time);
            UpdateScanBeamAnimation(Time.time);
            UpdateUVSweep(Time.deltaTime);
            UpdateStatusBloomWave(Time.deltaTime);
            UpdateFanAndComputeLed(Time.deltaTime, Time.time);
            UpdateHarnessPulseOrbs(Time.time);
            ApplyAnimatedPartTransforms();
        }

        private void OnDestroy()
        {
            if (_statusLedRuntimeMat != null) DestroyRuntimeObject(_statusLedRuntimeMat);
            if (_uvLedRuntimeMat != null) DestroyRuntimeObject(_uvLedRuntimeMat);
            if (_scanBeamMat != null) DestroyRuntimeObject(_scanBeamMat);
            if (_uvSweepRibbonMat != null) DestroyRuntimeObject(_uvSweepRibbonMat);
            if (_qrTexture != null) DestroyRuntimeObject(_qrTexture);
            if (_weighCurveTex != null) DestroyRuntimeObject(_weighCurveTex);
            if (_statusBloomOrbMat != null) DestroyRuntimeObject(_statusBloomOrbMat);
            if (_tourHighlightMat != null) DestroyRuntimeObject(_tourHighlightMat);
            if (_hoodFadeRuntimeMat != null) DestroyRuntimeObject(_hoodFadeRuntimeMat);
            if (_computeBoardLedMat != null) DestroyRuntimeObject(_computeBoardLedMat);
            foreach (var pm in _harnessPulseMats)
                if (pm != null) DestroyRuntimeObject(pm);
        }

        /// <summary>
        /// Editor-safe setup helper: binds all Fusion parts, builds the 6-stop tour metadata,
        /// and mounts the 22-degree World-Space POS UI Canvas onto POS_Screen_Glass.
        /// </summary>
        public void BindPartsAndMountPOSUI()
        {
            BindParts();
            BuildTourMetadata();
            EnsureWorldSpacePOSCanvas();
            CurrentPOSScreen = POSScreenMode.WelcomeReady;
            foreach (var kv in _posPanels)
            {
                if (kv.Value != null)
                    kv.Value.SetActive(kv.Key == POSScreenMode.WelcomeReady);
            }
            RefreshTelemetryTexts();
        }

        /// <summary>
        /// Auto-binds all Fusion 360 sub-components by exact name, snapshots rest poses,
        /// creates runtime LED instances, and ensures the World-Space POS UI is mounted.
        /// </summary>
        public void InitializeIfNeeded()
        {
            if (_initialized)
                return;

            _initialized = true;
            BindParts();
            CacheBasePosesAndExplodeOffsets();
            CacheShellOriginalMaterials();
            BuildTourMetadata();
            PrepareRuntimeLedMaterials();
            EnsureScanBeamAndReticle();
            EnsureUVSweepVisuals();
            EnsureWorldSpacePOSCanvas();

            SetScanBeamActive(false);
            SetPOSScreen(POSScreenMode.WelcomeReady);
        }

        /// <summary>
        ///Smoothly animates the exploded CAD assembly open (true) or closed (false).
        /// </summary>
        public void SetExploded(bool exploded)
        {
            InitializeIfNeeded();
            _cinemaWaveDriven = false;
            float nextTarget = exploded ? 1f : 0f;
            if (Application.isPlaying && !Mathf.Approximately(nextTarget, _targetExplodeAmount))
                ChillXAudioSynth.Instance?.PlayServoHum(exploded);
            _targetExplodeAmount = nextTarget;
        }

        /// <summary>
        /// Sets the normalized explode amount immediately (0 = assembled, 1 = fully exploded).
        /// </summary>
        public void SetExplodeAmount(float t)
        {
            InitializeIfNeeded();
            _cinemaWaveDriven = false;
            float clamped = Mathf.Clamp01(t);
            currentExplodeAmount = clamped;
            _targetExplodeAmount = clamped;
            _wave1Progress = EvaluateWaveFromMaster(clamped, 0.00f, 0.44f);
            _wave2Progress = EvaluateWaveFromMaster(clamped, 0.24f, 0.72f);
            _wave3Progress = EvaluateWaveFromMaster(clamped, 0.46f, 1.00f);
            _wave1Target = _wave1Progress;
            _wave2Target = _wave2Progress;
            _wave3Target = _wave3Progress;
            ApplyAnimatedPartTransforms();
        }

        /// <summary>
        /// Directly drives the 3 staggered physical assembly waves during the Cinema Showcase.
        /// </summary>
        public void SetCinemaWaveTargets(float wave1Target, float wave2Target, float wave3Target, bool immediate = false)
        {
            InitializeIfNeeded();
            _cinemaWaveDriven = true;
            _wave1Target = Mathf.Clamp01(wave1Target);
            _wave2Target = Mathf.Clamp01(wave2Target);
            _wave3Target = Mathf.Clamp01(wave3Target);
            if (immediate)
            {
                _wave1Progress = _wave1Target;
                _wave2Progress = _wave2Target;
                _wave3Progress = _wave3Target;
                currentExplodeAmount = (_wave1Progress + _wave2Progress + _wave3Progress) / 3f;
                ApplyAnimatedPartTransforms();
            }
        }

        /// <summary>
        /// Crossfades Upper_Enclosure_Shell smoothly between solid satin cream and translucent frosted X-Ray glass.
        /// </summary>
        public void SetHoodXRayFade(float fade01)
        {
            InitializeIfNeeded();
            _hoodXRayFade = Mathf.Clamp01(fade01);
            if (upperEnclosureShell == null || _isXRayMode)
                return;

            if (_hoodXRayFade <= 0.01f)
            {
                foreach (var r in upperEnclosureShell.GetComponentsInChildren<Renderer>(true))
                    if (_originalShellMaterials.TryGetValue(r, out var orig)) r.sharedMaterials = orig;
                return;
            }

            if (_hoodFadeRuntimeMat == null)
            {
                _hoodFadeRuntimeMat = CreateTransparentLitMat(new Color(0.85f, 0.91f, 0.94f, 0.92f), new Color(0.08f, 0.36f, 0.56f, 1f));
                _hoodFadeRuntimeMat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
                _hoodFadeRuntimeMat.SetFloat("_Smoothness", 0.85f);
            }

            float alpha = Mathf.Lerp(0.95f, 0.24f, _hoodXRayFade);
            Color baseC = Color.Lerp(new Color(0.96f, 0.93f, 0.87f, alpha), new Color(0.45f, 0.85f, 1.0f, alpha), _hoodXRayFade);
            _hoodFadeRuntimeMat.SetColor(BaseColorId, baseC);
            _hoodFadeRuntimeMat.SetColor(EmissionColorId, new Color(0.10f, 0.42f, 0.68f, 1f) * (_hoodXRayFade * 0.9f));

            foreach (var r in upperEnclosureShell.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = _hoodFadeRuntimeMat;
                r.sharedMaterials = arr;
            }
        }

        /// <summary>
        /// Spins AI_Heatsink_Fan impeller around its hub and pulses a diagnostic LED on Main_Compute_Board.
        /// </summary>
        public void SetFanSpinActive(bool active)
        {
            InitializeIfNeeded();
            _fanSpinActive = active;
            if (_computeBoardLedDot != null)
                _computeBoardLedDot.SetActive(active);
        }

        /// <summary>
        /// Toggles glowing color-coded energy/data pulse orbs streaming along internal cable harnesses.
        /// </summary>
        public void SetHarnessPulseMode(HarnessPulseMode mode)
        {
            InitializeIfNeeded();
            _harnessPulseMode = mode;
            EnsureHarnessPulseOrbs();
            foreach (var p in _harnessPulseOrbs)
            {
                if (p.orb == null) continue;
                bool show = mode == HarnessPulseMode.AllSubsystems
                    || (mode == HarnessPulseMode.LoadCellYellow && p.orb.name.Contains("LoadCell"));
                p.orb.gameObject.SetActive(show);
            }
        }

        /// <summary>
        /// Clears all cinema-specific FX (hood X-Ray fade, fan spin, harness data orbs, wave override).
        /// </summary>
        public void ResetCinemaEffects()
        {
            _cinemaWaveDriven = false;
            SetHoodXRayFade(0f);
            SetFanSpinActive(false);
            SetHarnessPulseMode(HarnessPulseMode.None);
        }

        /// <summary>
        /// Toggles X-Ray mode by swapping Base_Chassis, Top_Deck_Cover, and Upper_Enclosure_Shell
        /// between their solid satin porcelain cream material and MAT_ChillX_XRayShell.
        /// </summary>
        public void SetXRayMode(bool enabled)
        {
            InitializeIfNeeded();
            _isXRayMode = enabled;

            if (enabled && xRayShellMaterial == null)
                xRayShellMaterial = LoadXRayFallbackMaterial();

            foreach (var kv in _originalShellMaterials)
            {
                Renderer r = kv.Key;
                if (r == null)
                    continue;

                if (enabled && xRayShellMaterial != null)
                {
                    var swapped = new Material[kv.Value.Length];
                    for (int i = 0; i < swapped.Length; i++)
                        swapped[i] = xRayShellMaterial;
                    r.sharedMaterials = swapped;
                }
                else
                {
                    r.sharedMaterials = kv.Value;
                }
            }
        }

        /// <summary>
        /// Depresses Weighing_Platter downward by 3 mm with a damped spring settle and updates
        /// live Gross / Tare / Net weight and INR billing telemetry.
        /// </summary>
        public void TriggerPlatterWeigh(float grossGrams)
        {
            InitializeIfNeeded();
            _lastGrossGrams = Mathf.Max(0f, grossGrams);
            _lastNetGrams = Mathf.Max(0f, _lastGrossGrams - cupTareGrams);
            _lastTotalInr = Mathf.RoundToInt(_lastNetGrams * pricePerGramInr);

            _platterTargetRestDipY = -platterDepressMeters;
            _platterWeighVelocity = -0.055f;
            _weighDipTimer = 0.25f;

            if (Application.isPlaying)
                ChillXAudioSynth.Instance?.PlayPlatterThud();

            RefreshTelemetryTexts();
        }

        /// <summary>
        /// Sets the active AI vision flavor & confidence shown in the AR reticle and POS display.
        /// </summary>
        public void SetVisionClassification(string flavorName, float confidencePct)
        {
            _activeFlavor = string.IsNullOrWhiteSpace(flavorName) ? "Boomerang Swirl" : flavorName;
            _activeConfidencePct = Mathf.Clamp(confidencePct, 0f, 100f);
            RefreshTelemetryTexts();
        }

        /// <summary>
        /// Toggles the translucent cyan volumetric scan cone below Scan_LED_Ring and floating AR reticle.
        /// </summary>
        public void SetScanBeamActive(bool active)
        {
            InitializeIfNeeded();
            bool wasActive = _scanBeamActive;
            _scanBeamActive = active;
            if (Application.isPlaying && active && !wasActive)
                ChillXAudioSynth.Instance?.PlayVisionScan();
            if (_scanBeamRoot != null)
                _scanBeamRoot.SetActive(active);
            if (_arReticleRoot != null)
                _arReticleRoot.SetActive(active);
            RefreshTelemetryTexts();
        }

        /// <summary>
        /// Updates LED_Status_Strip emission color and optional breathing pulse.
        /// </summary>
        public void SetStatusLED(Color color, bool pulse)
        {
            InitializeIfNeeded();
            _statusBaseColor = color;
            _statusPulse = pulse;

            if (_statusLedRuntimeMat != null)
            {
                _statusLedRuntimeMat.EnableKeyword("_EMISSION");
                _statusLedRuntimeMat.SetColor(BaseColorId, color);
                _statusLedRuntimeMat.SetColor(ColorId, color);
                _statusLedRuntimeMat.SetColor(EmissionColorId, color * _statusBaseIntensity);
            }
        }

        /// <summary>
        /// Smoothly slides Receipt_Paper outward 55 mm from the front printer slot.
        /// </summary>
        public void TriggerReceiptPrint()
        {
            InitializeIfNeeded();
            if (Application.isPlaying && _receiptTargetAmount < 0.5f)
                ChillXAudioSynth.Instance?.PlayReceiptPrintSequence();
            _receiptTargetAmount = 1f;
        }

        /// <summary>
        /// Smoothly retracts Receipt_Paper back into its stowed slot position.
        /// </summary>
        public void ResetReceipt()
        {
            InitializeIfNeeded();
            _receiptTargetAmount = 0f;
            _receiptAmount = 0f;
            ApplyAnimatedPartTransforms();
        }

        /// <summary>
        /// Directly drives Receipt_Paper extrusion fraction (0..1 = 0..55mm) for micro-stepped burst animation.
        /// </summary>
        public void SetReceiptExtrudeAmount(float fraction01)
        {
            InitializeIfNeeded();
            float clamped = Mathf.Clamp01(fraction01);
            _receiptTargetAmount = clamped;
            _receiptAmount = clamped;
            ApplyAnimatedPartTransforms();
        }

        /// <summary>
        /// Updates the live stabilization curve on POS_Screen_Glass from jittery cyan to locked flat emerald.
        /// </summary>
        public void SetWeightStabilization(float stability01, bool locked)
        {
            if (_weighCurveTex == null)
                return;

            int w = _weighCurveTex.width;
            int h = _weighCurveTex.height;
            Color bg = new Color(0.04f, 0.06f, 0.11f, 1f);
            Color grid = new Color(1f, 1f, 1f, 0.07f);
            Color line = locked ? new Color(0.12f, 0.94f, 0.48f, 1f) : new Color(0.12f, 0.88f, 1.0f, 1f);
            Color glow = new Color(line.r, line.g, line.b, 0.22f);

            var pixels = new Color[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;

            for (int x = 0; x < w; x += 32)
                for (int y = 0; y < h; y++) pixels[y * w + x] = grid;
            for (int x = 0; x < w; x++) pixels[(h / 2) * w + x] = grid;

            float amp = locked ? 0f : Mathf.Lerp(0.38f, 0.02f, Mathf.Clamp01(stability01));
            float tNow = Application.isPlaying ? Time.time : 0f;
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                float envelope = Mathf.Lerp(0.45f, 1.0f, u);
                float wave = Mathf.Sin(u * 26f - tNow * 14f) * Mathf.Cos(u * 11f + tNow * 6f);
                int yMid = Mathf.Clamp(Mathf.RoundToInt(h * (0.5f + wave * amp * envelope)), 2, h - 3);
                for (int dy = -2; dy <= 2; dy++)
                {
                    int yy = Mathf.Clamp(yMid + dy, 0, h - 1);
                    pixels[yy * w + x] = Mathf.Abs(dy) <= 1 ? line : glow;
                }
            }

            _weighCurveTex.SetPixels(pixels);
            _weighCurveTex.Apply();
        }

        /// <summary>
        /// Shows or clears the bright green PAID checkmark badge on POS_Screen_Glass.
        /// </summary>
        public void SetPOSPaidState(bool paid, int amountInr)
        {
            InitializeIfNeeded();
            if (_posUpiPaidBadge != null)
                _posUpiPaidBadge.SetActive(paid);
            if (_posUpiPaidText != null && paid)
                _posUpiPaidText.text = $"PAID  •  VERIFIED\n₹{amountInr}";
        }

        /// <summary>
        /// Fires a sweeping HDR emerald bloom wave across LED_Status_Strip.
        /// </summary>
        public void TriggerEmeraldBloomWave()
        {
            InitializeIfNeeded();
            SetStatusLED(StatusEmerald * 1.4f, false);
            if (_statusLedRuntimeMat != null)
                _statusLedRuntimeMat.SetColor(EmissionColorId, StatusEmerald * 3.8f);

            if (_statusBloomOrb == null)
            {
                _statusBloomOrb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _statusBloomOrb.name = "ChillX_StatusBloomOrb";
                DestroyImmediateColliderIfAny(_statusBloomOrb.GetComponent<Collider>());
                _statusBloomOrb.transform.SetParent(transform, false);
                _statusBloomOrb.transform.localScale = new Vector3(0.022f, 0.011f, 0.011f);
                _statusBloomOrbMat = CreateTransparentLitMat(StatusEmerald, StatusEmerald * 5.0f);
                var mr = _statusBloomOrb.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _statusBloomOrbMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _statusBloomOrb.SetActive(true);
            _statusBloomSweepTimer = 0.65f;
        }

        private void UpdateStatusBloomWave(float dt)
        {
            if (_statusBloomSweepTimer < 0f)
                return;

            _statusBloomSweepTimer -= dt;
            float u = 1f - Mathf.Clamp01(_statusBloomSweepTimer / 0.65f);
            if (_statusBloomOrb != null)
            {
                float x = Mathf.Lerp(0.11f, -0.11f, Mathf.SmoothStep(0f, 1f, u));
                _statusBloomOrb.transform.localPosition = new Vector3(x, 0.077f, 0.160f);
                if (_statusBloomSweepTimer <= 0f)
                    _statusBloomOrb.SetActive(false);
            }
            if (_statusBloomSweepTimer <= 0f)
            {
                _statusBloomSweepTimer = -1f;
                SetStatusLED(StatusEmerald, false);
            }
        }

        /// <summary>
        /// Pulses UV_Sanitize_LED_Bar and sweeps violet UV-C illumination over Weighing_Platter for 1.5s.
        /// </summary>
        public void TriggerUVSanitizeSweep()
        {
            InitializeIfNeeded();
            _uvSweepTimer = uvSweepDuration;
            _uvCyclesToday++;
            RefreshTelemetryTexts();

            if (_uvLedRuntimeMat != null)
                _uvLedRuntimeMat.EnableKeyword("_EMISSION");
            if (_uvPointLight != null)
                _uvPointLight.enabled = true;
            if (_uvSweepRibbon != null)
                _uvSweepRibbon.gameObject.SetActive(true);
        }

        /// <summary>
        /// Switches the active panel on the World-Space POS display mounted on POS_Screen_Glass.
        /// </summary>
        public void SetPOSScreen(POSScreenMode mode)
        {
            InitializeIfNeeded();
            CurrentPOSScreen = mode;
            foreach (var kv in _posPanels)
            {
                if (kv.Value != null)
                    kv.Value.SetActive(kv.Key == mode);
            }
            RefreshTelemetryTexts();
        }

        /// <summary>
        /// Updates the diagnostic code and banner shown in FaultAlert screen mode.
        /// </summary>
        public void SetFaultMessage(string code, string message)
        {
            _faultCode = string.IsNullOrWhiteSpace(code) ? "ERR-SYS-01" : code;
            _faultMessage = string.IsNullOrWhiteSpace(message) ? "Check ChillX Sensor Bay" : message;
            RefreshTelemetryTexts();
        }

        public ComponentTourStop GetTourStop(int index)
        {
            if (tourStops == null || tourStops.Count == 0)
                return null;
            int clamped = Mathf.Clamp(index, 0, tourStops.Count - 1);
            return tourStops[clamped];
        }

        /// <summary>
        /// Highlights the active guided-tour subsystem in ExplodedExplain mode without altering saved material assets.
        /// </summary>
        public void HighlightTourStop(int index)
        {
            InitializeIfNeeded();
            ClearTourStopHighlight();

            ComponentTourStop stop = GetTourStop(index);
            if (stop == null || stop.focusTransform == null)
                return;

            if (_tourHighlightMat == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit");
                _tourHighlightMat = new Material(s) { name = "ChillX_TourHighlight_Runtime" };
                _tourHighlightMat.SetColor(BaseColorId, new Color(0.18f, 0.92f, 1.0f, 1f));
                _tourHighlightMat.SetFloat("_Metallic", 0.35f);
                _tourHighlightMat.SetFloat("_Smoothness", 0.75f);
                _tourHighlightMat.EnableKeyword("_EMISSION");
                _tourHighlightMat.SetColor(EmissionColorId, new Color(0.15f, 1.6f, 2.2f, 1f));
            }

            Bounds targetBounds = new Bounds(stop.focusTransform.position, Vector3.one * 0.05f);
            bool init = false;
            foreach (var r in stop.focusTransform.GetComponentsInChildren<Renderer>(true))
            {
                if (!init) { targetBounds = r.bounds; init = true; }
                else targetBounds.Encapsulate(r.bounds);

                if (!_highlightedStopOrigMats.ContainsKey(r))
                    _highlightedStopOrigMats[r] = r.sharedMaterials;

                var swapped = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < swapped.Length; i++)
                    swapped[i] = _tourHighlightMat;
                r.sharedMaterials = swapped;
            }

            if (_tourHighlightHalo == null)
            {
                _tourHighlightHalo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _tourHighlightHalo.name = "ChillX_TourHalo";
                DestroyImmediateColliderIfAny(_tourHighlightHalo.GetComponent<Collider>());
                var mr = _tourHighlightHalo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = CreateTransparentLitMat(new Color(0.10f, 0.90f, 1.0f, 0.16f), new Color(0f, 0.7f, 1.0f, 1f));
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            _tourHighlightHalo.transform.SetParent(stop.focusTransform, true);
            _tourHighlightHalo.transform.position = targetBounds.center;
            float diam = Mathf.Clamp(targetBounds.size.magnitude * 0.9f, 0.055f, 0.14f);
            _tourHighlightHalo.transform.localScale = Vector3.one * diam;
            _tourHighlightHalo.SetActive(true);
        }

        /// <summary>
        /// Restores original subsystem materials and hides the tour halo indicator.
        /// </summary>
        public void ClearTourStopHighlight()
        {
            foreach (var kv in _highlightedStopOrigMats)
            {
                if (kv.Key != null)
                    kv.Key.sharedMaterials = kv.Value;
            }
            _highlightedStopOrigMats.Clear();

            if (_tourHighlightHalo != null)
                _tourHighlightHalo.SetActive(false);
        }

        /// <summary>
        /// Updates live Gross / Tare / Net and INR billing display values during LiveBilling step animations.
        /// </summary>
        public void SetTelemetryDisplay(float grossGrams, float tareGrams, float netGrams, int totalInr, bool showTare = true, bool showPrice = true)
        {
            _lastGrossGrams = Mathf.Max(0f, grossGrams);
            _displayTareGrams = Mathf.Max(0f, tareGrams);
            _lastNetGrams = Mathf.Max(0f, netGrams);
            _lastTotalInr = Mathf.Max(0, totalInr);
            _showTareInReadout = showTare;
            _showPriceInReadout = showPrice;
            RefreshTelemetryTexts();
        }

        /// <summary>
        /// Updates the Owner Analytics readout with exact tub weight deduction and checkout telemetry.
        /// </summary>
        public void UpdateOwnerAnalytics(string flavorName, float gramsDeducted, int ordersDelta = 0, int revenueDeltaInr = 0)
        {
            _deductedFlavor = string.IsNullOrWhiteSpace(flavorName) ? _activeFlavor : flavorName;
            _deductedGrams = Mathf.Max(0f, gramsDeducted);
            _ordersServedToday += ordersDelta;
            _revenueTodayInr += revenueDeltaInr;
            RefreshTelemetryTexts();
        }

        /// <summary>
        /// Prints itemized Boomerang billing text directly onto the sliding Receipt_Paper strip.
        /// </summary>
        public void UpdateReceiptBill(string itemName, float netGrams, int totalInr)
        {
            InitializeIfNeeded();
            if (receiptPaper == null)
                return;

            if (_receiptPaperText == null)
            {
                var existing = FindDeepChild(receiptPaper, "ChillX_ReceiptPrintText");
                if (existing != null)
                {
                    _receiptPaperText = existing.GetComponent<TMP_Text>();
                }
                else
                {
                    var go = new GameObject("ChillX_ReceiptPrintText");
                    go.transform.SetParent(receiptPaper, false);
                    go.transform.localPosition = new Vector3(-0.080f, 0.0462f, 0.128f);
                    go.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);
                    var canvas = go.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.WorldSpace;
                    var rt = go.GetComponent<RectTransform>();
                    rt.sizeDelta = new Vector2(240f, 300f);
                    rt.localScale = Vector3.one * 0.00020f;

                    _receiptPaperText = CreateTMPText("ReceiptText", go.transform, 24f, FontStyles.Bold, new Color(0.08f, 0.10f, 0.16f, 1f), TextAlignmentOptions.Center);
                    StretchFull(_receiptPaperText.rectTransform);
                }
            }

            if (_receiptPaperText != null)
            {
                _receiptPaperText.text =
                    $"BOOMERANG\nCHILLX RECEIPT\n----------\n{itemName}\nNet: {netGrams:F0}g\nPAID: ₹{totalInr}\nTHANK YOU!";
            }
        }

        private void BindParts()
        {
            baseChassis = FindPartTransform("Base_Chassis");
            baseRubberFeet = FindPartTransform("Base_Rubber_Feet");
            topDeckCover = FindPartTransform("Top_Deck_Cover");
            upperEnclosureShell = FindPartTransform("Upper_Enclosure_Shell");
            posDisplayBezel = FindPartTransform("POS_Display_Bezel");
            posScreenGlass = FindPartTransform("POS_Screen_Glass");
            visorTrimBezel = FindPartTransform("Visor_Trim_Bezel");
            cArmOverhang = FindPartTransform("C_Arm_Overhang");
            cameraVisionModule = FindPartTransform("Camera_Vision_Module");
            scanLedRing = FindPartTransform("Scan_LED_Ring");
            uvSanitizeLedBar = FindPartTransform("UV_Sanitize_LED_Bar");
            opticalCupTofSensor = FindPartTransform("Optical_Cup_ToF_Sensor");
            weighingPlatter = FindPartTransform("Weighing_Platter");
            loadCellAssembly = FindPartTransform("Load_Cell_Assembly");
            hx711AdcBoard = FindPartTransform("HX711_ADC_Board");
            mainComputeBoard = FindPartTransform("Main_Compute_Board");
            aiHeatsinkFan = FindPartTransform("AI_Heatsink_Fan");
            thermalPrinterModule = FindPartTransform("Thermal_Printer_Module");
            receiptPaper = FindPartTransform("Receipt_Paper");
            powerSupplyModule = FindPartTransform("Power_Supply_Module");
            rearIoPanel = FindPartTransform("Rear_IO_Panel");
            nfcPaymentReader = FindPartTransform("NFC_Payment_Reader");
            ledStatusStrip = FindPartTransform("LED_Status_Strip");
            harnessLoadCell = FindPartTransform("Harness_LoadCell");
            harnessPower = FindPartTransform("Harness_Power");
            harnessSensors = FindPartTransform("Harness_Sensors");
            harnessPrinterLed = FindPartTransform("Harness_Printer_LED");
            _fanImpellerTransform = FindPartTransform("Fan_Impeller");
        }

        private Transform FindPartTransform(string exactName)
        {
            Transform fallbackContainer = null;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t == transform)
                    continue;
                if (t.name == exactName)
                    return t;
                if (fallbackContainer == null && t.name.StartsWith(exactName + ":", StringComparison.Ordinal))
                    fallbackContainer = t;
            }
            return fallbackContainer;
        }

        private void CacheBasePosesAndExplodeOffsets()
        {
            _baseLocalPositions.Clear();
            _baseLocalRotations.Clear();
            _explodeMachineOffsets.Clear();
            _partWaveIndex.Clear();

            // Wave 1: Upper hood & vision canopy assembly (+Y, slightly back -Z, rigid tilt-back)
            RegisterPart(upperEnclosureShell, new Vector3(0f, 0.25f, -0.045f), 1);
            RegisterPart(posDisplayBezel, new Vector3(0f, 0.25f, -0.045f), 1);
            RegisterPart(posScreenGlass, new Vector3(0f, 0.25f, -0.045f), 1);
            RegisterPart(visorTrimBezel, new Vector3(0f, 0.25f, -0.045f), 1);
            RegisterPart(cArmOverhang, new Vector3(0f, 0.12f, -0.045f), 1);
            RegisterPart(cameraVisionModule, new Vector3(0f, 0.16f, 0.025f), 1);
            RegisterPart(scanLedRing, new Vector3(0f, 0.135f, 0.025f), 1);
            RegisterPart(uvSanitizeLedBar, new Vector3(0f, 0.175f, -0.015f), 1);

            // Wave 2: Floating weighing deck, platter & cup sensor (levitating with +/-2mm drift)
            RegisterPart(weighingPlatter, new Vector3(0f, 0.165f, 0.015f), 2);
            RegisterPart(topDeckCover, new Vector3(0f, 0.095f, 0f), 2);
            RegisterPart(opticalCupTofSensor, new Vector3(0f, 0.105f, -0.01f), 2);

            // Wave 3: Radial electronics & 4 color-coded harness looms
            RegisterPart(loadCellAssembly, new Vector3(-0.045f, 0.045f, 0.03f), 3);
            RegisterPart(hx711AdcBoard, new Vector3(0.085f, 0.038f, 0.04f), 3);
            RegisterPart(nfcPaymentReader, new Vector3(0.105f, 0.058f, 0.068f), 3);
            RegisterPart(mainComputeBoard, new Vector3(0f, 0.046f, -0.075f), 3);
            RegisterPart(aiHeatsinkFan, new Vector3(0f, 0.080f, -0.085f), 3);
            RegisterPart(powerSupplyModule, new Vector3(-0.095f, 0.040f, -0.055f), 3);
            RegisterPart(thermalPrinterModule, new Vector3(-0.088f, 0.036f, 0.065f), 3);
            RegisterPart(receiptPaper, new Vector3(-0.088f, 0.036f, 0.065f), 3);
            RegisterPart(rearIoPanel, new Vector3(0f, 0.020f, -0.105f), 3);
            RegisterPart(ledStatusStrip, new Vector3(0f, 0.015f, 0.065f), 3);

            RegisterPart(harnessLoadCell, new Vector3(0.055f, 0.026f, 0f), 3);
            RegisterPart(harnessPower, new Vector3(-0.055f, 0.028f, -0.035f), 3);
            RegisterPart(harnessSensors, new Vector3(0.065f, 0.034f, 0.025f), 3);
            RegisterPart(harnessPrinterLed, new Vector3(-0.045f, 0.034f, 0.040f), 3);
        }

        private void RegisterPart(Transform part, Vector3 machineLocalExplodeOffset, int waveIndex)
        {
            if (part == null)
                return;

            if (!_baseLocalPositions.ContainsKey(part))
                _baseLocalPositions[part] = part.localPosition;
            if (!_baseLocalRotations.ContainsKey(part))
                _baseLocalRotations[part] = part.localRotation;
            _explodeMachineOffsets[part] = machineLocalExplodeOffset;
            _partWaveIndex[part] = waveIndex;
        }

        private static float EvaluateWaveFromMaster(float master, float start, float end)
        {
            return Mathf.Clamp01(Mathf.InverseLerp(start, end, master));
        }

        private void CacheShellOriginalMaterials()
        {
            _originalShellMaterials.Clear();
            CacheShellRenderers(baseChassis);
            CacheShellRenderers(topDeckCover);
            CacheShellRenderers(upperEnclosureShell);
        }

        private void CacheShellRenderers(Transform shellRoot)
        {
            if (shellRoot == null)
                return;

            foreach (var r in shellRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (!_originalShellMaterials.ContainsKey(r))
                    _originalShellMaterials[r] = r.sharedMaterials;
            }
        }

        private void BuildTourMetadata()
        {
            if (tourStops != null && tourStops.Count == 6)
            {
                // Re-sync Transform refs if needed
                tourStops[0].focusTransform = scanLedRing != null ? scanLedRing : cameraVisionModule;
                tourStops[1].focusTransform = loadCellAssembly != null ? loadCellAssembly : hx711AdcBoard;
                tourStops[2].focusTransform = mainComputeBoard != null ? mainComputeBoard : aiHeatsinkFan;
                tourStops[3].focusTransform = nfcPaymentReader != null ? nfcPaymentReader : opticalCupTofSensor;
                tourStops[4].focusTransform = thermalPrinterModule != null ? thermalPrinterModule : receiptPaper;
                tourStops[5].focusTransform = powerSupplyModule != null ? powerSupplyModule : harnessSensors;
                return;
            }

            tourStops = new List<ComponentTourStop>
            {
                new ComponentTourStop
                {
                    stopNumber = 1,
                    id = "vision_scan_ring",
                    title = "AI Vision & Scan Ring",
                    summary = "Downward 1080p edge-vision dome paired with a programmable cyan LED illumination ring for instant flavor & topping recognition.",
                    focusTransform = scanLedRing != null ? scanLedRing : cameraVisionModule,
                    localOffset = new Vector3(0f, 0.305f, 0.06f)
                },
                new ComponentTourStop
                {
                    stopNumber = 2,
                    id = "load_cell_hx711",
                    title = "Shear-Beam Load Cell & HX711",
                    summary = "Precision CNC aluminum shear-beam load cell sampled by a 24-bit HX711 ADC board for sub-gram cup tare & net scoop billing.",
                    focusTransform = loadCellAssembly != null ? loadCellAssembly : hx711AdcBoard,
                    localOffset = new Vector3(0.02f, 0.055f, 0.06f)
                },
                new ComponentTourStop
                {
                    stopNumber = 3,
                    id = "edge_compute_fan",
                    title = "Edge AI Compute & Cooling Fan",
                    summary = "Embedded neural compute PCB with finned aluminum heatsink and axial blower for zero-latency on-device inference.",
                    focusTransform = mainComputeBoard != null ? mainComputeBoard : aiHeatsinkFan,
                    localOffset = new Vector3(0f, 0.025f, -0.10f)
                },
                new ComponentTourStop
                {
                    stopNumber = 4,
                    id = "tof_nfc_reader",
                    title = "Cup ToF & NFC Payment Reader",
                    summary = "Optical Time-of-Flight cup presence sensor triggers automatic weigh capture, paired with front deck tap-to-pay NFC coil.",
                    focusTransform = nfcPaymentReader != null ? nfcPaymentReader : opticalCupTofSensor,
                    localOffset = new Vector3(0.08f, 0.09f, 0.09f)
                },
                new ComponentTourStop
                {
                    stopNumber = 5,
                    id = "thermal_printer",
                    title = "58mm Thermal Printer",
                    summary = "Compact front-eject 58mm receipt mechanism prints itemized flavor breakdown, net grams, and INR tax invoice.",
                    focusTransform = thermalPrinterModule != null ? thermalPrinterModule : receiptPaper,
                    localOffset = new Vector3(-0.08f, 0.035f, 0.09f)
                },
                new ComponentTourStop
                {
                    stopNumber = 6,
                    id = "power_harnesses",
                    title = "Power & Color-Coded Sensor Harnesses",
                    summary = "Serviceable modular PSU brick with color-coded load-cell (yellow), DC power (red/black), sensor (cyan), and printer/LED (orange) looms.",
                    focusTransform = powerSupplyModule != null ? powerSupplyModule : harnessSensors,
                    localOffset = new Vector3(0f, 0.03f, -0.02f)
                }
            };
        }

        private void PrepareRuntimeLedMaterials()
        {
            if (!Application.isPlaying)
                return;

            if (ledStatusStrip != null)
            {
                var r = ledStatusStrip.GetComponentInChildren<Renderer>(true);
                if (r != null && r.sharedMaterial != null)
                {
                    _statusLedRuntimeMat = new Material(r.sharedMaterial) { name = "ChillX_StatusLED_Runtime" };
                    r.sharedMaterial = _statusLedRuntimeMat;
                    _statusBaseColor = StatusCyan;
                    _statusLedRuntimeMat.EnableKeyword("_EMISSION");
                    _statusLedRuntimeMat.SetColor(EmissionColorId, _statusBaseColor * _statusBaseIntensity);
                }
            }

            if (uvSanitizeLedBar != null)
            {
                var r = uvSanitizeLedBar.GetComponentInChildren<Renderer>(true);
                if (r != null && r.sharedMaterial != null)
                {
                    _uvLedRuntimeMat = new Material(r.sharedMaterial) { name = "ChillX_UVBar_Runtime" };
                    _uvLedRuntimeMat.DisableKeyword("_EMISSION");
                    _uvLedRuntimeMat.SetColor(EmissionColorId, new Color(1.54f, 0.56f, 2.80f, 1f));
                    r.sharedMaterial = _uvLedRuntimeMat;
                }
            }
        }

        private void UpdateExplodedView(float dt)
        {
            if (_cinemaWaveDriven)
            {
                float wSpeed = 2.35f;
                _wave1Progress = Mathf.MoveTowards(_wave1Progress, _wave1Target, wSpeed * dt);
                _wave2Progress = Mathf.MoveTowards(_wave2Progress, _wave2Target, wSpeed * dt);
                _wave3Progress = Mathf.MoveTowards(_wave3Progress, _wave3Target, wSpeed * dt);
                currentExplodeAmount = (_wave1Progress + _wave2Progress + _wave3Progress) / 3f;
                return;
            }

            if (Mathf.Approximately(currentExplodeAmount, _targetExplodeAmount))
                return;

            currentExplodeAmount = Mathf.MoveTowards(currentExplodeAmount, _targetExplodeAmount, explodeLerpSpeed * 0.45f * dt);
            _wave1Progress = EvaluateWaveFromMaster(currentExplodeAmount, 0.00f, 0.44f);
            _wave2Progress = EvaluateWaveFromMaster(currentExplodeAmount, 0.24f, 0.72f);
            _wave3Progress = EvaluateWaveFromMaster(currentExplodeAmount, 0.46f, 1.00f);
        }

        private void UpdateWeighSpring(float dt)
        {
            if (_weighDipTimer > 0f)
            {
                _weighDipTimer -= dt;
                if (_weighDipTimer <= 0f)
                    _platterTargetRestDipY = -platterDepressMeters * 0.45f;
            }

            float displacement = _platterTargetRestDipY - _platterWeighOffsetY;
            float accel = displacement * weighSpringStiffness - _platterWeighVelocity * weighSpringDamping;
            _platterWeighVelocity += accel * dt;
            _platterWeighOffsetY += _platterWeighVelocity * dt;
        }

        private void UpdateReceiptSlide(float dt)
        {
            if (Mathf.Approximately(_receiptAmount, _receiptTargetAmount))
                return;
            _receiptAmount = Mathf.MoveTowards(_receiptAmount, _receiptTargetAmount, receiptSlideSpeed * dt);
        }

        private void UpdateStatusLedPulse(float time)
        {
            if (_statusLedRuntimeMat == null)
                return;

            float mult = _statusPulse ? 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(time * 5.2f)) : 1f;
            _statusLedRuntimeMat.SetColor(EmissionColorId, _statusBaseColor * (_statusBaseIntensity * mult));
        }

        private void UpdateScanBeamAnimation(float time)
        {
            if (!_scanBeamActive || _scanBeamMat == null)
                return;

            float alpha = 0.22f + 0.10f * Mathf.Sin(time * 6.5f);
            _scanBeamMat.SetColor(BaseColorId, new Color(0.05f, 0.88f, 1.0f, alpha));
            _scanBeamMat.SetColor(EmissionColorId, new Color(0.0f, 0.65f, 0.90f, 1f) * (0.75f + 0.35f * Mathf.Sin(time * 6.5f)));

            if (_scanBeamRoot != null)
                _scanBeamRoot.transform.localRotation = Quaternion.Euler(0f, time * 45f, 0f);
        }

        private void UpdateUVSweep(float dt)
        {
            if (_uvSweepTimer <= 0f)
                return;

            _uvSweepTimer = Mathf.Max(0f, _uvSweepTimer - dt);
            float progress = 1f - (_uvSweepTimer / Mathf.Max(0.01f, uvSweepDuration));
            float envelope = Mathf.Sin(progress * Mathf.PI);

            if (_uvLedRuntimeMat != null)
            {
                if (_uvSweepTimer > 0f)
                    _uvLedRuntimeMat.SetColor(EmissionColorId, new Color(1.54f, 0.56f, 2.80f, 1f) * (0.6f + 0.8f * envelope));
                else
                    _uvLedRuntimeMat.DisableKeyword("_EMISSION");
            }

            if (_uvPointLight != null)
            {
                _uvPointLight.intensity = 1.6f * envelope;
                float sweepZ = Mathf.Lerp(0.00f, 0.12f, progress);
                _uvPointLight.transform.localPosition = new Vector3(0f, 0.26f, sweepZ);
                if (_uvSweepTimer <= 0f)
                    _uvPointLight.enabled = false;
            }

            if (_uvSweepRibbon != null)
            {
                float sweepZ = Mathf.Lerp(-0.005f, 0.125f, progress);
                _uvSweepRibbon.localPosition = new Vector3(0f, 0.205f, sweepZ);
                if (_uvSweepRibbonMat != null)
                {
                    _uvSweepRibbonMat.SetColor(BaseColorId, new Color(0.55f, 0.20f, 1.0f, 0.26f * envelope));
                    _uvSweepRibbonMat.SetColor(EmissionColorId, new Color(0.65f, 0.22f, 1.25f, 1f) * envelope);
                }
                if (_uvSweepTimer <= 0f)
                    _uvSweepRibbon.gameObject.SetActive(false);
            }
        }

        private void UpdateFanAndComputeLed(float dt, float time)
        {
            if (!_fanSpinActive)
                return;

            if (_fanImpellerTransform != null)
            {
                var r = _fanImpellerTransform.GetComponentInChildren<Renderer>(true);
                Vector3 hubWorld = r != null ? r.bounds.center : _fanImpellerTransform.position;
                _fanImpellerTransform.RotateAround(hubWorld, transform.up, 720f * dt);
            }

            if (_computeBoardLedDot == null && mainComputeBoard != null)
            {
                _computeBoardLedDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _computeBoardLedDot.name = "ChillX_ComputeBoardLED";
                DestroyImmediateColliderIfAny(_computeBoardLedDot.GetComponent<Collider>());
                _computeBoardLedDot.transform.SetParent(mainComputeBoard, false);
                _computeBoardLedDot.transform.localPosition = new Vector3(0.032f, 0.017f, -0.080f);
                _computeBoardLedDot.transform.localScale = Vector3.one * 0.0055f;
                _computeBoardLedMat = CreateTransparentLitMat(new Color(0.15f, 1f, 0.65f, 1f), new Color(0.15f, 2.8f, 1.4f, 1f));
                _computeBoardLedDot.GetComponent<MeshRenderer>().sharedMaterial = _computeBoardLedMat;
            }

            if (_computeBoardLedMat != null)
            {
                float pulse = 0.65f + 0.55f * Mathf.Sin(time * 7f);
                _computeBoardLedMat.SetColor(EmissionColorId, new Color(0.12f, 2.8f, 1.4f, 1f) * pulse);
            }
        }

        private void EnsureHarnessPulseOrbs()
        {
            if (_harnessPulseOrbs.Count > 0)
                return;

            AddPulseOrb("ChillX_Pulse_LoadCell", new Color(1.0f, 0.86f, 0.12f, 1f), new[]
            {
                new Vector3(-0.079f, 0.015f, 0.025f),
                new Vector3(0.080f, 0.018f, 0.060f),
                new Vector3(0.050f, 0.018f, -0.020f),
                new Vector3(0.000f, 0.018f, -0.095f)
            }, 0.85f, 0.0f);

            AddPulseOrb("ChillX_Pulse_Sensors", new Color(0.10f, 0.92f, 1.0f, 1f), new[]
            {
                new Vector3(0.100f, 0.084f, 0.115f),
                new Vector3(0.072f, 0.048f, 0.025f),
                new Vector3(0.015f, 0.045f, -0.046f),
                new Vector3(0.000f, 0.018f, -0.095f)
            }, 0.95f, 0.25f);

            AddPulseOrb("ChillX_Pulse_Power", new Color(1.0f, 0.22f, 0.18f, 1f), new[]
            {
                new Vector3(0.000f, 0.036f, -0.155f),
                new Vector3(-0.095f, 0.024f, -0.100f),
                new Vector3(-0.053f, 0.020f, -0.100f),
                new Vector3(0.000f, 0.018f, -0.100f)
            }, 1.05f, 0.50f);

            AddPulseOrb("ChillX_Pulse_PrinterLED", new Color(1.0f, 0.48f, 0.08f, 1f), new[]
            {
                new Vector3(0.000f, 0.018f, -0.095f),
                new Vector3(-0.055f, 0.022f, -0.015f),
                new Vector3(-0.080f, 0.030f, 0.066f),
                new Vector3(0.000f, 0.075f, 0.152f)
            }, 0.80f, 0.75f);
        }

        private void AddPulseOrb(string orbName, Color color, Vector3[] machineLocalPath, float speed, float phase)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = orbName;
            DestroyImmediateColliderIfAny(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * 0.0095f;
            var mat = CreateTransparentLitMat(color, color * 3.2f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);

            _harnessPulseMats.Add(mat);
            _harnessPulseOrbs.Add((go.transform, machineLocalPath, speed, phase));
        }

        private void UpdateHarnessPulseOrbs(float time)
        {
            if (_harnessPulseMode == HarnessPulseMode.None || _harnessPulseOrbs.Count == 0)
                return;

            float wave3Eased = WeightedOvershootCurve.Evaluate(_wave3Progress);
            Vector3 radialLift = new Vector3(0f, 0.030f * wave3Eased, 0f);

            foreach (var p in _harnessPulseOrbs)
            {
                if (p.orb == null || !p.orb.gameObject.activeSelf || p.path.Length < 2)
                    continue;

                float u = Mathf.Repeat(time * p.speed + p.phase, 1f);
                float scaled = u * (p.path.Length - 1);
                int idx = Mathf.Min(p.path.Length - 2, Mathf.FloorToInt(scaled));
                float segT = scaled - idx;
                Vector3 localPt = Vector3.Lerp(p.path[idx], p.path[idx + 1], segT) + radialLift;
                p.orb.localPosition = localPt;
            }
        }

        private void ApplyAnimatedPartTransforms()
        {
            float w1 = WeightedOvershootCurve.Evaluate(_wave1Progress);
            float w2 = WeightedOvershootCurve.Evaluate(_wave2Progress);
            float w3 = WeightedOvershootCurve.Evaluate(_wave3Progress);

            Quaternion hoodTilt = Quaternion.AngleAxis(-6.5f * w1, Vector3.right);
            Vector3 hoodPivot = new Vector3(0f, 0.25f, -0.04f);

            foreach (var kv in _baseLocalPositions)
            {
                Transform part = kv.Key;
                if (part == null || part.parent == null)
                    continue;

                int waveIdx = _partWaveIndex.TryGetValue(part, out int wi) ? wi : 3;
                float weight = waveIdx == 1 ? w1 : (waveIdx == 2 ? w2 : w3);

                Vector3 machineOffset = Vector3.zero;
                if (_explodeMachineOffsets.TryGetValue(part, out Vector3 exp))
                    machineOffset += exp * weight;

                // Subtle +/-2mm continuous micro-levitation drift for Wave 2 suspended platter & deck
                if (waveIdx == 2 && _wave2Progress > 0.25f)
                {
                    float phase = part == weighingPlatter ? 1.3f : 0f;
                    machineOffset.y += 0.002f * Mathf.Sin(Time.time * 2.1f + phase) * Mathf.Clamp01((_wave2Progress - 0.25f) * 2f);
                }

                if (part == weighingPlatter)
                    machineOffset.y += _platterWeighOffsetY;

                if (part == receiptPaper)
                    machineOffset.z += receiptSlideMeters * _receiptAmount;

                // Apply unified rear-hinge tilt-back for the upper hood assembly during Wave 1
                bool isHoodTiltPart = part == upperEnclosureShell || part == visorTrimBezel || part == posDisplayBezel || part == posScreenGlass;
                if (isHoodTiltPart && _wave1Progress > 0.001f)
                {
                    Vector3 baseMachinePos = transform.InverseTransformPoint(part.parent.TransformPoint(kv.Value));
                    Vector3 rotatedOffset = (hoodTilt * (baseMachinePos - hoodPivot)) - (baseMachinePos - hoodPivot);
                    machineOffset += rotatedOffset;

                    if (_baseLocalRotations.TryGetValue(part, out Quaternion baseRot))
                    {
                        Quaternion targetWorldRot = transform.rotation * hoodTilt * Quaternion.Inverse(transform.rotation) * part.parent.rotation * baseRot;
                        part.localRotation = Quaternion.Inverse(part.parent.rotation) * targetWorldRot;
                    }
                }
                else if (_baseLocalRotations.TryGetValue(part, out Quaternion baseRot))
                {
                    part.localRotation = baseRot;
                }

                Vector3 worldDelta = transform.TransformDirection(machineOffset);
                Vector3 parentLocalDelta = part.parent.InverseTransformDirection(worldDelta);
                part.localPosition = kv.Value + parentLocalDelta;
            }

            if (_scanBeamRoot != null)
                _scanBeamRoot.transform.localPosition = new Vector3(0f, 0.201f + 0.135f * w1, 0.060f + 0.025f * w1);
        }

        private void EnsureScanBeamAndReticle()
        {
            if (_scanBeamRoot == null)
            {
                Transform existing = transform.Find("ChillX_ScanBeam");
                if (existing != null)
                {
                    _scanBeamRoot = existing.gameObject;
                    var existingMr = _scanBeamRoot.GetComponent<MeshRenderer>();
                    if (existingMr != null)
                    {
                        _scanBeamMat = CreateTransparentLitMat(new Color(0.05f, 0.88f, 1.0f, 0.24f), new Color(0f, 0.65f, 0.90f, 1f));
                        existingMr.sharedMaterial = _scanBeamMat;
                    }
                }
                else
                {
                    _scanBeamRoot = new GameObject("ChillX_ScanBeam");
                    _scanBeamRoot.transform.SetParent(transform, false);
                    _scanBeamRoot.transform.localPosition = new Vector3(0f, 0.201f, 0.060f);

                    var mf = _scanBeamRoot.AddComponent<MeshFilter>();
                    mf.sharedMesh = BuildTruncatedConeMesh(0.024f, 0.068f, 0.206f, 28);
                    var mr = _scanBeamRoot.AddComponent<MeshRenderer>();
                    _scanBeamMat = CreateTransparentLitMat(new Color(0.05f, 0.88f, 1.0f, 0.24f), new Color(0f, 0.65f, 0.90f, 1f));
                    mr.sharedMaterial = _scanBeamMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            if (_arReticleRoot == null)
            {
                Transform existingRet = transform.Find("ChillX_ARReticle");
                if (existingRet != null)
                {
                    _arReticleRoot = existingRet.gameObject;
                    _arReticleFlavorText = FindDeepChild(existingRet, "AR_Flavor")?.GetComponent<TMP_Text>();
                    _arReticleWeightText = FindDeepChild(existingRet, "AR_Weights")?.GetComponent<TMP_Text>();
                }
                else
                {
                    _arReticleRoot = new GameObject("ChillX_ARReticle");
                    _arReticleRoot.transform.SetParent(transform, false);
                    _arReticleRoot.transform.localPosition = new Vector3(-0.085f, 0.195f, 0.065f);
                    // Face +Z machine local (toward customer standing in front)
                    _arReticleRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                    var canvas = _arReticleRoot.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.WorldSpace;
                    var rt = _arReticleRoot.GetComponent<RectTransform>();
                    rt.sizeDelta = new Vector2(460f, 240f);
                    rt.localScale = Vector3.one * 0.00028f;

                    var bg = CreatePanelImage("AR_Card", _arReticleRoot.transform, new Color(0.03f, 0.10f, 0.16f, 0.84f));
                    StretchFull(bg.rectTransform);
                    var outline = bg.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(0.10f, 0.90f, 1.0f, 0.9f);
                    outline.effectDistance = new Vector2(3f, -3f);

                    _arReticleFlavorText = CreateTMPText("AR_Flavor", bg.transform, 34f, FontStyles.Bold, new Color(0.35f, 0.96f, 1f, 1f), TextAlignmentOptions.TopLeft);
                    SetRect(_arReticleFlavorText.rectTransform, new Vector2(0.06f, 0.50f), new Vector2(0.94f, 0.92f));

                    _arReticleWeightText = CreateTMPText("AR_Weights", bg.transform, 26f, FontStyles.Normal, Color.white, TextAlignmentOptions.BottomLeft);
                    SetRect(_arReticleWeightText.rectTransform, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.50f));
                }
            }
        }

        private void EnsureUVSweepVisuals()
        {
            if (_uvPointLight == null)
            {
                Transform existingLight = transform.Find("ChillX_UVSweepLight");
                if (existingLight != null)
                {
                    _uvPointLight = existingLight.GetComponent<Light>();
                }
                else
                {
                    var go = new GameObject("ChillX_UVSweepLight");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(0f, 0.26f, 0.04f);
                    _uvPointLight = go.AddComponent<Light>();
                    _uvPointLight.type = LightType.Point;
                    _uvPointLight.color = new Color(0.55f, 0.22f, 1.0f, 1f);
                    _uvPointLight.range = 0.45f;
                    _uvPointLight.intensity = 0f;
                    _uvPointLight.shadows = LightShadows.None;
                    _uvPointLight.enabled = false;
                }
            }

            if (_uvSweepRibbon == null)
            {
                Transform existingRibbon = transform.Find("ChillX_UVSweepRibbon");
                if (existingRibbon != null)
                {
                    _uvSweepRibbon = existingRibbon;
                }
                else
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = "ChillX_UVSweepRibbon";
                    DestroyImmediateColliderIfAny(go.GetComponent<Collider>());
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(0f, 0.205f, 0.05f);
                    go.transform.localScale = new Vector3(0.14f, 0.20f, 0.014f);
                    _uvSweepRibbonMat = CreateTransparentLitMat(new Color(0.55f, 0.20f, 1.0f, 0.25f), new Color(0.65f, 0.22f, 1.25f, 1f));
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = _uvSweepRibbonMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    go.SetActive(false);
                    _uvSweepRibbon = go.transform;
                }
            }
        }

        /// <summary>
        /// Parents the World-Space POS UI Canvas directly to POS_Screen_Glass, aligned to its exact
        /// 22-degree front face normal and offset 1.5 mm in front of the glass to prevent Z-fighting.
        /// </summary>
        public void EnsureWorldSpacePOSCanvas()
        {
            if (posScreenGlass == null)
                BindParts();
            if (posScreenGlass == null)
                return;

            Transform existing = posScreenGlass.Find("ChillX_POS_Canvas");
            if (existing != null && _posCanvas != null && _posPanels.Count == 5)
                return;

            if (existing != null)
            {
                _posCanvas = existing.GetComponent<Canvas>();
                if (_posCanvas != null && _posPanels.Count == 0 && RebuildPanelRefsFromExisting(existing))
                {
                    RefreshTelemetryTexts();
                    return;
                }
                DestroyRuntimeObject(existing.gameObject);
            }

            // Compute front face center and 22-degree outward normal directly in POS_Screen_Glass local space
            Vector3 machineFaceCenter = new Vector3(0f, 0.3331f, 0.1338f);
            Vector3 machineFrontNormal = new Vector3(0f, 0.3746f, 0.9272f).normalized; // 22 deg upward/forward
            Vector3 machineSlopeUp = new Vector3(0f, 0.9272f, -0.3746f).normalized;

            Vector3 worldFaceCenter = transform.TransformPoint(machineFaceCenter + machineFrontNormal * 0.0020f);
            Vector3 worldFrontNormal = transform.TransformDirection(machineFrontNormal).normalized;
            Vector3 worldUp = transform.TransformDirection(machineSlopeUp).normalized;

            var canvasGo = new GameObject("ChillX_POS_Canvas");
            canvasGo.transform.SetParent(posScreenGlass, false);
            canvasGo.transform.position = worldFaceCenter;
            // UI Canvas reads from -forward, so point forward into the screen (-worldFrontNormal)
            canvasGo.transform.rotation = Quaternion.LookRotation(-worldFrontNormal, worldUp);

            _posCanvas = canvasGo.AddComponent<Canvas>();
            _posCanvas.renderMode = RenderMode.WorldSpace;
            _posCanvas.sortingOrder = 5;
            canvasGo.AddComponent<CanvasScaler>();

            var rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1380f, 820f);
            rt.localScale = Vector3.one * 0.000090f; // 1380 * 0.000090 = 0.124m x 0.074m inset cleanly inside rounded glass corners

            var backdrop = CreatePanelImage("POS_Backdrop", canvasGo.transform, new Color(0.055f, 0.086f, 0.145f, 1f));
            StretchFull(backdrop.rectTransform);

            // Top persistent header bar
            var header = CreatePanelImage("POS_Header", backdrop.transform, new Color(0.09f, 0.14f, 0.24f, 1f));
            SetRect(header.rectTransform, new Vector2(0f, 0.84f), new Vector2(1f, 1f));
            var brand = CreateTMPText("Brand", header.transform, 42f, FontStyles.Bold, new Color(0.98f, 0.82f, 0.34f, 1f), TextAlignmentOptions.MidlineLeft);
            brand.text = "BOOMERANG CHILLX  •  AI KIOSK";
            SetRect(brand.rectTransform, new Vector2(0.04f, 0f), new Vector2(0.74f, 1f));
            var ver = CreateTMPText("UnitTag", header.transform, 30f, FontStyles.Bold, new Color(0.35f, 0.92f, 1f, 1f), TextAlignmentOptions.MidlineRight);
            ver.text = "INR ₹  |  0.1g SCALE";
            SetRect(ver.rectTransform, new Vector2(0.72f, 0f), new Vector2(0.96f, 1f));

            _posPanels.Clear();
            BuildWelcomePanel(backdrop.transform);
            BuildLiveWeighingPanel(backdrop.transform);
            BuildUpiQrPanel(backdrop.transform);
            BuildFaultPanel(backdrop.transform);
            BuildAnalyticsPanel(backdrop.transform);

            RefreshTelemetryTexts();
        }

        private bool RebuildPanelRefsFromExisting(Transform canvasTf)
        {
            _posPanels.Clear();
            foreach (POSScreenMode mode in Enum.GetValues(typeof(POSScreenMode)))
            {
                var p = FindDeepChild(canvasTf, $"Panel_{mode}");
                if (p == null) return false;
                _posPanels[mode] = p.gameObject;
            }
            _posWeighDetailText = FindDeepChild(canvasTf, "WeighDetails")?.GetComponent<TMP_Text>();
            _posWeighTotalText = FindDeepChild(canvasTf, "WeighTotal")?.GetComponent<TMP_Text>();
            _posWeighFlavorBadgeText = FindDeepChild(canvasTf, "FlavorBadgeTxt")?.GetComponent<TMP_Text>();
            _weighCurveImage = FindDeepChild(canvasTf, "WeighCurveGraph")?.GetComponent<RawImage>();
            _posUpiAmountText = FindDeepChild(canvasTf, "UpiAmount")?.GetComponent<TMP_Text>();
            _posUpiPaidBadge = FindDeepChild(canvasTf, "UpiPaidBadge")?.gameObject;
            _posUpiPaidText = FindDeepChild(canvasTf, "UpiPaidTxt")?.GetComponent<TMP_Text>();
            _posFaultDetailText = FindDeepChild(canvasTf, "FaultDetails")?.GetComponent<TMP_Text>();
            _posAnalyticsDetailText = FindDeepChild(canvasTf, "AnalyticsDetails")?.GetComponent<TMP_Text>();
            if (_weighCurveImage != null && _weighCurveImage.texture is Texture2D curTex)
                _weighCurveTex = curTex;
            return true;
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform c in parent.GetComponentsInChildren<Transform>(true))
                if (c.name == name) return c;
            return null;
        }

        private void BuildWelcomePanel(Transform parent)
        {
            var panel = CreateContentPanel($"Panel_{POSScreenMode.WelcomeReady}", parent, new Color(0.07f, 0.11f, 0.18f, 1f));
            var title = CreateTMPText("WelcomeTitle", panel.transform, 70f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            title.text = "SCOOP. WEIGH. GO.";
            SetRect(title.rectTransform, new Vector2(0.06f, 0.52f), new Vector2(0.94f, 0.86f));

            var sub = CreateTMPText("WelcomeSub", panel.transform, 42f, FontStyles.Normal, new Color(0.75f, 0.92f, 0.98f, 1f), TextAlignmentOptions.Center);
            sub.text = "Place your cup on the stainless steel platter\nfor instant AI flavor scan & ₹ billing";
            SetRect(sub.rectTransform, new Vector2(0.08f, 0.24f), new Vector2(0.92f, 0.54f));

            var pill = CreatePanelImage("ReadyPill", panel.transform, new Color(0.08f, 0.65f, 0.45f, 1f));
            SetRect(pill.rectTransform, new Vector2(0.28f, 0.06f), new Vector2(0.72f, 0.20f));
            var pillTxt = CreateTMPText("ReadyPillTxt", pill.transform, 34f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            pillTxt.text = "SYSTEM READY  •  TARE: -18g";
            StretchFull(pillTxt.rectTransform);

            _posPanels[POSScreenMode.WelcomeReady] = panel;
        }

        private void BuildLiveWeighingPanel(Transform parent)
        {
            var panel = CreateContentPanel($"Panel_{POSScreenMode.LiveWeighing}", parent, new Color(0.035f, 0.052f, 0.088f, 1f));

            // Flavor badge pill
            var badge = CreatePanelImage("FlavorBadge", panel.transform, new Color(0.08f, 0.14f, 0.24f, 1f));
            SetRect(badge.rectTransform, new Vector2(0.04f, 0.78f), new Vector2(0.96f, 0.95f));
            _posWeighFlavorBadgeText = CreateTMPText("FlavorBadgeTxt", badge.transform, 34f, FontStyles.Bold, new Color(0.24f, 0.92f, 1f, 1f), TextAlignmentOptions.Center);
            StretchFull(_posWeighFlavorBadgeText.rectTransform);

            // Real-time stabilization curve graph
            var graphGo = new GameObject("WeighCurveGraph");
            graphGo.transform.SetParent(panel.transform, false);
            _weighCurveImage = graphGo.AddComponent<RawImage>();
            _weighCurveTex = new Texture2D(320, 84, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _weighCurveImage.texture = _weighCurveTex;
            SetRect(_weighCurveImage.rectTransform, new Vector2(0.04f, 0.48f), new Vector2(0.96f, 0.74f));
            SetWeightStabilization(1f, true);

            // Clean 3-line/column weight audit readout
            _posWeighDetailText = CreateTMPText("WeighDetails", panel.transform, 31f, FontStyles.Bold, new Color(0.90f, 0.95f, 1f, 1f), TextAlignmentOptions.Center);
            SetRect(_posWeighDetailText.rectTransform, new Vector2(0.04f, 0.28f), new Vector2(0.96f, 0.46f));

            // Bold INR total bar
            var totalBox = CreatePanelImage("TotalBar", panel.transform, new Color(0.08f, 0.56f, 0.36f, 1f));
            SetRect(totalBox.rectTransform, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.25f));
            _posWeighTotalText = CreateTMPText("WeighTotal", totalBox.transform, 58f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(_posWeighTotalText.rectTransform);

            _posPanels[POSScreenMode.LiveWeighing] = panel;
        }

        private void BuildUpiQrPanel(Transform parent)
        {
            var panel = CreateContentPanel($"Panel_{POSScreenMode.UpiQrPayment}", parent, new Color(0.035f, 0.052f, 0.088f, 1f));
            var qrCard = CreatePanelImage("QrCard", panel.transform, Color.white);
            SetRect(qrCard.rectTransform, new Vector2(0.05f, 0.09f), new Vector2(0.47f, 0.91f));

            var qrGo = new GameObject("QR_Graphic");
            qrGo.transform.SetParent(qrCard.transform, false);
            var raw = qrGo.AddComponent<RawImage>();
            _qrTexture = BuildProceduralQrTexture(29);
            raw.texture = _qrTexture;
            raw.texture.filterMode = FilterMode.Point;
            SetRect(raw.rectTransform, new Vector2(0.07f, 0.07f), new Vector2(0.93f, 0.93f));

            _posUpiAmountText = CreateTMPText("UpiAmount", panel.transform, 48f, FontStyles.Bold, new Color(0.98f, 0.86f, 0.38f, 1f), TextAlignmentOptions.MidlineLeft);
            SetRect(_posUpiAmountText.rectTransform, new Vector2(0.51f, 0.14f), new Vector2(0.96f, 0.88f));

            // Paid Checkmark Overlay
            var paidBg = CreatePanelImage("UpiPaidBadge", panel.transform, new Color(0.06f, 0.68f, 0.38f, 0.96f));
            SetRect(paidBg.rectTransform, new Vector2(0.05f, 0.09f), new Vector2(0.95f, 0.91f));
            _posUpiPaidText = CreateTMPText("UpiPaidTxt", paidBg.transform, 78f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            _posUpiPaidText.text = "PAID  •  VERIFIED\n₹54";
            StretchFull(_posUpiPaidText.rectTransform);
            paidBg.gameObject.SetActive(false);
            _posUpiPaidBadge = paidBg.gameObject;

            _posPanels[POSScreenMode.UpiQrPayment] = panel;
        }

        private void BuildFaultPanel(Transform parent)
        {
            var panel = CreateContentPanel($"Panel_{POSScreenMode.FaultAlert}", parent, new Color(0.24f, 0.05f, 0.05f, 1f));
            var banner = CreatePanelImage("FaultHeader", panel.transform, new Color(0.90f, 0.22f, 0.08f, 1f));
            SetRect(banner.rectTransform, new Vector2(0.05f, 0.72f), new Vector2(0.95f, 0.92f));
            var bText = CreateTMPText("FaultHeaderTxt", banner.transform, 46f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            bText.text = "HARDWARE FAULT ALERT";
            StretchFull(bText.rectTransform);

            _posFaultDetailText = CreateTMPText("FaultDetails", panel.transform, 44f, FontStyles.Bold, new Color(1f, 0.88f, 0.72f, 1f), TextAlignmentOptions.Center);
            SetRect(_posFaultDetailText.rectTransform, new Vector2(0.08f, 0.12f), new Vector2(0.92f, 0.68f));

            _posPanels[POSScreenMode.FaultAlert] = panel;
        }

        private void BuildAnalyticsPanel(Transform parent)
        {
            var panel = CreateContentPanel($"Panel_{POSScreenMode.OwnerAnalytics}", parent, new Color(0.06f, 0.10f, 0.16f, 1f));
            var title = CreateTMPText("AnalyticsHeader", panel.transform, 44f, FontStyles.Bold, new Color(0.38f, 0.92f, 1f, 1f), TextAlignmentOptions.MidlineLeft);
            title.text = "STORE OWNER TELEMETRY  •  TODAY";
            SetRect(title.rectTransform, new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.95f));

            _posAnalyticsDetailText = CreateTMPText("AnalyticsDetails", panel.transform, 40f, FontStyles.Normal, Color.white, TextAlignmentOptions.TopLeft);
            SetRect(_posAnalyticsDetailText.rectTransform, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.76f));

            _posPanels[POSScreenMode.OwnerAnalytics] = panel;
        }

        private void RefreshTelemetryTexts()
        {
            if (_arReticleFlavorText != null)
                _arReticleFlavorText.text = $"{_activeFlavor.ToUpperInvariant()}\n{_activeConfidencePct:F1}% AI CONFIDENCE";

            if (_arReticleWeightText != null)
            {
                string tarePart = _showTareInReadout ? $" | Tare: -{_displayTareGrams:F0}g" : " | Tare: ...";
                string pricePart = _showPriceInReadout ? $"  •  ₹{_lastTotalInr}" : "";
                _arReticleWeightText.text = $"Gross: {_lastGrossGrams:F1}g{tarePart}\nNet: {_lastNetGrams:F1}g{pricePart}";
            }

            if (_posWeighFlavorBadgeText != null)
                _posWeighFlavorBadgeText.text = $"{_activeFlavor.ToUpperInvariant()}   •   AI MATCH {_activeConfidencePct:F1}%";

            if (_posWeighDetailText != null)
            {
                string tareTxt = _showTareInReadout ? $"-{_displayTareGrams:F0}g" : "...";
                string netTxt = _showTareInReadout ? $"{_lastNetGrams:F0}g" : "...";
                _posWeighDetailText.text =
                    $"GROSS: <color=#8BE0FF>{_lastGrossGrams:F0}g</color>   |   CUP TARE: <color=#F5C757>{tareTxt}</color>   |   NET: <color=#4EF2A6><b>{netTxt}</b></color>";
            }

            if (_posWeighTotalText != null)
                _posWeighTotalText.text = _showPriceInReadout ? $"TOTAL DUE:  ₹{_lastTotalInr}" : "CALCULATING ₹...";

            if (_posUpiAmountText != null)
            {
                _posUpiAmountText.text =
                    $"SCAN & PAY UPI\n\n" +
                    $"<color=#60F0FF>₹{_lastTotalInr}</color>\n\n" +
                    $"<size=32>UPI ID: boomerang@upi\nTap NFC or Scan QR</size>";
            }

            if (_posFaultDetailText != null)
                _posFaultDetailText.text = $"[{_faultCode}]\n\n{_faultMessage}";

            if (_posAnalyticsDetailText != null)
            {
                _posAnalyticsDetailText.text =
                    $"Tub Deducted:   <b>-{_deductedGrams:F0}g ({_deductedFlavor})</b>\n" +
                    $"Speed Gain:       <b>3.2s Auto vs 22s Manual</b>\n" +
                    $"Billing Errors:    <b>0 Manual Errors</b>\n" +
                    $"Today:  <b>{_ordersServedToday} orders  •  ₹{_revenueTodayInr:N0}</b>";
            }
        }

        private static GameObject CreateContentPanel(string name, Transform parent, Color color)
        {
            var img = CreatePanelImage(name, parent, color);
            SetRect(img.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.84f));
            return img.gameObject;
        }

        private static Image CreatePanelImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private static TMP_Text CreateTMPText(string name, Transform parent, float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<TextMeshProUGUI>();
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.textWrappingMode = TextWrappingModes.Normal;
            return txt;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Mesh BuildTruncatedConeMesh(float topRadius, float bottomRadius, float height, int segments)
        {
            var mesh = new Mesh { name = "ChillX_ScanConeMesh" };
            int vertCount = (segments + 1) * 2;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segments * 6];
            float halfH = height * 0.5f;

            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float angle = u * Mathf.PI * 2f;
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);
                verts[i * 2] = new Vector3(c * topRadius, halfH, s * topRadius);
                verts[i * 2 + 1] = new Vector3(c * bottomRadius, -halfH, s * bottomRadius);
                uvs[i * 2] = new Vector2(u, 1f);
                uvs[i * 2 + 1] = new Vector2(u, 0f);
            }

            for (int i = 0; i < segments; i++)
            {
                int k = i * 2;
                int t = i * 6;
                tris[t] = k;
                tris[t + 1] = k + 2;
                tris[t + 2] = k + 1;
                tris[t + 3] = k + 1;
                tris[t + 4] = k + 2;
                tris[t + 5] = k + 3;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Texture2D BuildProceduralQrTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool tl = x < 7 && y >= size - 7;
                    bool tr = x >= size - 7 && y >= size - 7;
                    bool bl = x < 7 && y < 7;
                    bool align = x >= size - 9 && x <= size - 5 && y >= 4 && y <= 8;
                    bool quiet = (x == 7 && (y < 8 || y >= size - 8)) || (y == 7 && x < 8) || (y == size - 8 && (x < 8 || x >= size - 8)) || (x == size - 8 && y >= size - 8);
                    bool dark;
                    if (tl || tr || bl)
                    {
                        int lx = x < 7 ? x : x - (size - 7);
                        int ly = y < 7 ? y : y - (size - 7);
                        dark = lx == 0 || lx == 6 || ly == 0 || ly == 6 || (lx >= 2 && lx <= 4 && ly >= 2 && ly <= 4);
                    }
                    else if (align)
                    {
                        int ax = x - (size - 9);
                        int ay = y - 4;
                        dark = ax == 0 || ax == 4 || ay == 0 || ay == 4 || (ax == 2 && ay == 2);
                    }
                    else if (quiet)
                    {
                        dark = false;
                    }
                    else
                    {
                        int hash = (x * 73 + y * 139 + x * y * 17) ^ (x * 19 + y * 31);
                        dark = (Mathf.Abs(hash) % 11) < 5;
                    }
                    tex.SetPixel(x, y, dark ? new Color(0.04f, 0.06f, 0.10f, 1f) : Color.white);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Material CreateTransparentLitMat(Color baseColor, Color emissionColor)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(s);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor(BaseColorId, baseColor);
            m.EnableKeyword("_EMISSION");
            m.SetColor(EmissionColorId, emissionColor);
            return m;
        }

        private static Material LoadXRayFallbackMaterial()
        {
            var mat = CreateTransparentLitMat(new Color(0.45f, 0.85f, 1.0f, 0.25f), new Color(0.12f, 0.48f, 0.75f, 1f));
            mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            mat.SetFloat("_Smoothness", 0.90f);
            return mat;
        }

        private static void DestroyRuntimeObject(UnityEngine.Object obj)
        {
            if (obj == null)
                return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        private static void DestroyImmediateColliderIfAny(Collider col)
        {
            if (col != null)
                DestroyImmediate(col);
        }
    }
}
