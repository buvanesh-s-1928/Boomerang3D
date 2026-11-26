using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace BoomerangShop
{
    [Serializable]
    public struct CinemaShotSpec
    {
        public string shotCode;
        public string title;
        public string specLine;
        public float duration;
        public Vector3 startWorldPos;
        public Vector3 endWorldPos;
        public Vector3 lookOffsetFromMachine;
        public float dofAperture;
    }

    /// <summary>
    /// Directs Stage 4 (ExplodedExplain) as a 6-shot movie-grade hardware showcase with studio
    /// 3-point lighting takeover, staggered 3-wave disassembly choreography, dynamic Bokeh DoF,
    /// and manual Free 360° Inspect breakout support.
    /// </summary>
    public class ChillXCinemaDirector : MonoBehaviour
    {
        private const int ActiveCinemaPriority = 25;
        private const int InactiveCinemaPriority = 0;

        [Header("Core References")]
        [SerializeField] private ChillXMachineController chillX;
        [SerializeField] private CinematicPostController cinematicPost;
        [SerializeField] private ExplodedOrbitController orbitController;
        [SerializeField] private CinemachineCamera freeOrbitCamera;

        [Header("Blending & Lighting")]
        [SerializeField] private float blendDuration = 1.35f;
        [SerializeField] private float lightTransitionSeconds = 0.80f;
        [SerializeField, Range(0.1f, 1f)] private float parlourDimFactor = 0.35f;

        [Header("Generated Scene Rig")]
        [SerializeField] private Transform studioRigRoot;
        [SerializeField] private Light studioKeyLight;
        [SerializeField] private Light studioRimLight;
        [SerializeField] private Light studioInternalLight;
        [SerializeField] private List<CinemachineCamera> shotCameras = new List<CinemachineCamera>();

        private readonly Dictionary<Light, float> _parlourLightBaseIntensities = new Dictionary<Light, float>();
        private float _baseAmbientIntensity = 1f;
        private float _baseReflectionIntensity = 1f;
        private bool _lightsCaptured;

        private bool _sequenceActive;
        private bool _freeInspectMode;
        private bool _isPaused;
        private float _lightingBlend01; // 0 = bright parlour, 1 = dark cinema studio
        private float _targetLightingBlend01;

        private int _currentShotIndex;
        private float _shotElapsed;
        private bool _shotWave2Fired;
        private bool _shotWave3Fired;
        private bool _shotActionFired;
        private bool _shotSnapSoundFired;
        private float _hoodFadeAmount;

        private CinemaShotSpec[] _shots;

        public int CurrentShotIndex => _currentShotIndex;
        public int ShotCount => _shots != null ? _shots.Length : 6;
        public bool IsPaused => _isPaused;
        public bool IsFreeInspect => _freeInspectMode;

        public event Action<int, CinemaShotSpec, float> ShotProgressUpdated;
        public event Action<int, CinemaShotSpec> ShotChanged;
        public event Action SequenceCompleted;

        private void Awake()
        {
            ResolveDependencies();
            BuildShotSpecs();
            CaptureParlourLights();
            EnsureStudioLightingAndCameras(saveMode: false);
            DisableAllShotCameras();
        }

        private void Update()
        {
            UpdateStudioLightingTransition(Time.deltaTime);

            if (!_sequenceActive || _freeInspectMode || _shots == null || _shots.Length == 0)
                return;

            if (!_isPaused)
                _shotElapsed += Time.deltaTime;

            CinemaShotSpec spec = _shots[_currentShotIndex];
            float t = Mathf.Clamp01(_shotElapsed / Mathf.Max(0.1f, spec.duration));

            UpdateActiveCameraDrift(_currentShotIndex, t);
            UpdateShotChoreographyBeats(_currentShotIndex, _shotElapsed, t);

            ShotProgressUpdated?.Invoke(_currentShotIndex, spec, t);

            if (!_isPaused && _shotElapsed >= spec.duration)
            {
                if (_currentShotIndex < _shots.Length - 1)
                {
                    JumpToShot(_currentShotIndex + 1);
                }
                else
                {
                    _isPaused = true;
                    SequenceCompleted?.Invoke();
                }
            }
        }

        /// <summary>
        /// Editor/Runtime setup helper creating the 3-point studio light rig and 6 CinemachineCamera shots.
        /// </summary>
        public void EnsureStudioLightingAndCameras(bool saveMode)
        {
            ResolveDependencies();
            BuildShotSpecs();

            if (Camera.main != null)
            {
                var brain = Camera.main.GetComponent<CinemachineBrain>();
                if (brain != null)
                {
                    brain.DefaultBlend.Style = CinemachineBlendDefinition.Styles.EaseInOut;
                    brain.DefaultBlend.Time = Mathf.Clamp(blendDuration, 1.2f, 1.6f);
                }
            }

            if (chillX != null && studioRigRoot == null)
            {
                Transform existingRig = chillX.transform.Find("ChillX_StudioLightRig");
                if (existingRig != null)
                {
                    studioRigRoot = existingRig;
                }
                else
                {
                    var rigGo = new GameObject("ChillX_StudioLightRig");
                    rigGo.transform.SetParent(chillX.transform, false);
                    studioRigRoot = rigGo.transform;
                }
            }

            if (studioRigRoot != null)
            {
                studioKeyLight = EnsureLight("Studio_KeyLight", studioRigRoot, LightType.Spot, new Color(1.0f, 0.94f, 0.85f, 1f), 4.5f, 44f, new Vector3(0.65f, 1.10f, 0.80f), new Vector3(0f, 0.16f, 0.02f), LightShadows.Soft);
                studioRimLight = EnsureLight("Studio_CyanRimLight", studioRigRoot, LightType.Spot, new Color(0.18f, 0.88f, 1.0f, 1f), 4.0f, 48f, new Vector3(-0.62f, 0.80f, -0.70f), new Vector3(0f, 0.18f, 0.02f), LightShadows.None);
                studioInternalLight = EnsureLight("Studio_InternalChassisLight", studioRigRoot, LightType.Point, new Color(0.50f, 0.92f, 1.0f, 1f), 0.55f, 0f, new Vector3(0f, 0.055f, -0.02f), Vector3.zero, LightShadows.None);
                studioInternalLight.intensity = 0f;
                studioKeyLight.intensity = 0f;
                studioRimLight.intensity = 0f;
                studioKeyLight.enabled = false;
                studioRimLight.enabled = false;
                studioInternalLight.enabled = false;
            }

            EnsureShotCamerasCreated();
        }

        public void BeginCinemaSequence()
        {
            ResolveDependencies();
            BuildShotSpecs();
            CaptureParlourLights();
            EnsureStudioLightingAndCameras(saveMode: false);

            _sequenceActive = true;
            _freeInspectMode = false;
            _isPaused = false;
            _targetLightingBlend01 = 1f;

            if (orbitController != null)
                orbitController.SetOrbitEnabled(false, resetAngle: false);
            SetCameraPriority(freeOrbitCamera, false);

            JumpToShot(0);
        }

        public void EndCinemaSequence()
        {
            _sequenceActive = false;
            _freeInspectMode = false;
            _isPaused = false;
            _targetLightingBlend01 = 0f;

            DisableAllShotCameras();
            SetCameraPriority(freeOrbitCamera, false);

            if (orbitController != null)
                orbitController.SetOrbitEnabled(false, resetAngle: false);

            if (chillX != null)
            {
                chillX.ResetCinemaEffects();
                chillX.SetScanBeamActive(false);
                chillX.SetXRayMode(false);
                chillX.SetExploded(false);
            }
        }

        public void TogglePlayPause()
        {
            _isPaused = !_isPaused;
        }

        public void StepShot(int delta)
        {
            if (_shots == null || _shots.Length == 0)
                return;
            int next = (_currentShotIndex + delta + _shots.Length) % _shots.Length;
            _isPaused = false;
            JumpToShot(next);
        }

        public void SetFreeInspectMode(bool enabled)
        {
            _freeInspectMode = enabled;
            if (enabled)
            {
                DisableAllShotCameras();
                SetCameraPriority(freeOrbitCamera, true);
                if (orbitController != null)
                    orbitController.SetOrbitEnabled(true, resetAngle: true);
                if (chillX != null)
                {
                    chillX.SetHoodXRayFade(0f);
                    chillX.SetHarnessPulseMode(HarnessPulseMode.None);
                    chillX.SetScanBeamActive(false);
                    chillX.SetExploded(true);
                }
                cinematicPost?.SetFocusTarget(chillX != null ? chillX.transform : null, 4.5f, new Vector3(0f, 0.19f, 0f));
            }
            else
            {
                SetCameraPriority(freeOrbitCamera, false);
                if (orbitController != null)
                    orbitController.SetOrbitEnabled(false, resetAngle: false);
                JumpToShot(_currentShotIndex);
            }
        }

        public void JumpToShot(int shotIndex)
        {
            if (_shots == null || _shots.Length == 0)
                return;

            _currentShotIndex = Mathf.Clamp(shotIndex, 0, _shots.Length - 1);
            _shotElapsed = 0f;
            _shotWave2Fired = false;
            _shotWave3Fired = false;
            _shotActionFired = false;
            _shotSnapSoundFired = false;

            for (int i = 0; i < shotCameras.Count; i++)
                SetCameraPriority(shotCameras[i], i == _currentShotIndex);

            ApplyInitialStateForShot(_currentShotIndex);
            UpdateActiveCameraDrift(_currentShotIndex, 0f);
            ShotChanged?.Invoke(_currentShotIndex, _shots[_currentShotIndex]);
        }

        private void ApplyInitialStateForShot(int idx)
        {
            if (chillX == null)
                return;

            CinemaShotSpec spec = _shots[idx];
            switch (idx)
            {
                case 0: // The Reveal: Wave 1 opens hood + frosted glass crossfade
                    _hoodFadeAmount = 0f;
                    chillX.ResetCinemaEffects();
                    chillX.SetScanBeamActive(false);
                    chillX.SetCinemaWaveTargets(1f, 0f, 0f);
                    chillX.SetStatusLED(ChillXMachineController.StatusCyan, false);
                    ChillXAudioSynth.Instance?.PlayServoHum(true, 0.86f);
                    cinematicPost?.SetFocusTarget(chillX.UpperEnclosureTransform != null ? chillX.UpperEnclosureTransform : chillX.transform, spec.dofAperture);
                    break;

                case 1: // AI Vision & Depth Array: Wave 1 open, macro canopy
                    chillX.SetCinemaWaveTargets(1f, 0f, 0f);
                    chillX.SetHoodXRayFade(0.84f);
                    chillX.SetFanSpinActive(false);
                    chillX.SetHarnessPulseMode(HarnessPulseMode.None);
                    chillX.SetScanBeamActive(true);
                    cinematicPost?.SetFocusTarget(chillX.CameraVisionTransform != null ? chillX.CameraVisionTransform : chillX.transform, spec.dofAperture);
                    break;

                case 2: // Precision Weighing Core: Wave 2 + Wave 3 + mini weigh + yellow pulse
                    chillX.SetScanBeamActive(false);
                    chillX.SetHoodXRayFade(0.84f);
                    chillX.SetFanSpinActive(false);
                    chillX.SetCinemaWaveTargets(1f, 1f, 0f);
                    ChillXAudioSynth.Instance?.PlayServoHum(true, 1.05f);
                    chillX.SetHarnessPulseMode(HarnessPulseMode.LoadCellYellow);
                    cinematicPost?.SetFocusTarget(chillX.Hx711BoardTransform != null ? chillX.Hx711BoardTransform : chillX.LoadCellTransform, spec.dofAperture);
                    break;

                case 3: // Edge AI Compute & Thermal Stack: All waves open + fan spin
                    chillX.SetScanBeamActive(false);
                    chillX.SetHoodXRayFade(0.84f);
                    chillX.SetCinemaWaveTargets(1f, 1f, 1f);
                    chillX.SetFanSpinActive(true);
                    chillX.SetHarnessPulseMode(HarnessPulseMode.LoadCellYellow);
                    cinematicPost?.SetFocusTarget(chillX.MainComputeBoardTransform != null ? chillX.MainComputeBoardTransform : chillX.AiFanTransform, spec.dofAperture);
                    break;

                case 4: // Sensing, Power & 58mm Printer: All harnesses pulsing
                    chillX.SetScanBeamActive(false);
                    chillX.SetHoodXRayFade(0.84f);
                    chillX.SetCinemaWaveTargets(1f, 1f, 1f);
                    chillX.SetFanSpinActive(true);
                    chillX.SetHarnessPulseMode(HarnessPulseMode.AllSubsystems);
                    cinematicPost?.SetFocusTarget(chillX.OpticalToFTransform != null ? chillX.OpticalToFTransform : chillX.ThermalPrinterTransform, spec.dofAperture);
                    break;

                case 5: // Magnetic Reassembly Snap: reverse close Wave 3 -> 2 -> 1
                    chillX.SetScanBeamActive(false);
                    chillX.SetFanSpinActive(false);
                    chillX.SetHarnessPulseMode(HarnessPulseMode.None);
                    chillX.SetCinemaWaveTargets(1f, 1f, 0f);
                    ChillXAudioSynth.Instance?.PlayServoHum(false, 1.15f);
                    cinematicPost?.SetFocusTarget(chillX.transform, spec.dofAperture, new Vector3(0f, 0.19f, 0f));
                    break;
            }
        }

        private void UpdateShotChoreographyBeats(int idx, float elapsed, float t)
        {
            if (chillX == null)
                return;

            switch (idx)
            {
                case 0:
                    _hoodFadeAmount = Mathf.SmoothStep(0f, 0.84f, Mathf.Clamp01(t * 1.15f));
                    chillX.SetHoodXRayFade(_hoodFadeAmount);
                    break;

                case 2:
                    if (!_shotWave3Fired && elapsed >= 0.75f)
                    {
                        _shotWave3Fired = true;
                        chillX.SetCinemaWaveTargets(1f, 1f, 1f);
                        ChillXAudioSynth.Instance?.PlayServoHum(true, 1.18f);
                    }
                    if (!_shotActionFired && elapsed >= 1.35f)
                    {
                        _shotActionFired = true;
                        chillX.TriggerPlatterWeigh(145f);
                    }
                    break;

                case 5:
                    float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.25f));
                    chillX.SetHoodXRayFade(0.84f * fadeOut);
                    if (!_shotWave2Fired && elapsed >= 0.55f)
                    {
                        _shotWave2Fired = true;
                        chillX.SetCinemaWaveTargets(1f, 0f, 0f);
                        ChillXAudioSynth.Instance?.PlayServoHum(false, 1.0f);
                    }
                    if (!_shotWave3Fired && elapsed >= 1.10f)
                    {
                        _shotWave3Fired = true;
                        chillX.SetCinemaWaveTargets(0f, 0f, 0f);
                        ChillXAudioSynth.Instance?.PlayServoHum(false, 0.85f);
                    }
                    if (!_shotSnapSoundFired && elapsed >= 1.90f)
                    {
                        _shotSnapSoundFired = true;
                        ChillXAudioSynth.Instance?.PlayMagneticLockSnap();
                        chillX.SetStatusLED(ChillXMachineController.StatusEmerald, true);
                    }
                    break;
            }
        }

        private void UpdateActiveCameraDrift(int idx, float t)
        {
            if (idx < 0 || idx >= shotCameras.Count || _shots == null || idx >= _shots.Length)
                return;

            CinemachineCamera cam = shotCameras[idx];
            if (cam == null)
                return;

            CinemaShotSpec spec = _shots[idx];
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            cam.transform.position = Vector3.Lerp(spec.startWorldPos, spec.endWorldPos, smoothT);
            Vector3 lookTarget = (chillX != null ? chillX.transform.position : new Vector3(1.15f, 0.904f, 1.04f)) + spec.lookOffsetFromMachine;
            cam.transform.rotation = Quaternion.LookRotation((lookTarget - cam.transform.position).normalized, Vector3.up);
        }

        private void UpdateStudioLightingTransition(float dt)
        {
            if (!_lightsCaptured && Mathf.Approximately(_lightingBlend01, _targetLightingBlend01))
                return;

            float step = dt / Mathf.Max(0.1f, lightTransitionSeconds);
            _lightingBlend01 = Mathf.MoveTowards(_lightingBlend01, _targetLightingBlend01, step);
            float s = Mathf.SmoothStep(0f, 1f, _lightingBlend01);

            foreach (var kv in _parlourLightBaseIntensities)
            {
                if (kv.Key != null)
                    kv.Key.intensity = Mathf.Lerp(kv.Value, kv.Value * parlourDimFactor, s);
            }

            RenderSettings.ambientIntensity = Mathf.Lerp(_baseAmbientIntensity, _baseAmbientIntensity * 0.42f, s);
            RenderSettings.reflectionIntensity = Mathf.Lerp(_baseReflectionIntensity, _baseReflectionIntensity * 0.65f, s);

            bool studioOn = s > 0.01f;
            if (studioKeyLight != null) { studioKeyLight.enabled = studioOn; studioKeyLight.intensity = 6.5f * s; }
            if (studioRimLight != null) { studioRimLight.enabled = studioOn; studioRimLight.intensity = 5.5f * s; }
            if (studioInternalLight != null) { studioInternalLight.enabled = studioOn; studioInternalLight.intensity = 1.6f * s; }
        }

        private void CaptureParlourLights()
        {
            if (_lightsCaptured)
                return;

            _parlourLightBaseIntensities.Clear();
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l == null) continue;
                if (studioRigRoot != null && l.transform.IsChildOf(studioRigRoot)) continue;
                if (chillX != null && l.transform.IsChildOf(chillX.transform)) continue;
                _parlourLightBaseIntensities[l] = l.intensity;
            }
            _baseAmbientIntensity = RenderSettings.ambientIntensity;
            _baseReflectionIntensity = RenderSettings.reflectionIntensity;
            _lightsCaptured = true;
        }

        private void EnsureShotCamerasCreated()
        {
            Transform camsRoot = GameObject.Find("--- CAMERAS ---")?.transform;
            Transform cinemaGroup = camsRoot != null ? camsRoot.Find("CinemaShots") : null;
            if (cinemaGroup == null)
            {
                var go = new GameObject("CinemaShots");
                if (camsRoot != null) go.transform.SetParent(camsRoot, false);
                cinemaGroup = go.transform;
            }

            if (shotCameras.Count == _shots.Length && shotCameras.TrueForAll(c => c != null))
                return;

            shotCameras.Clear();
            for (int i = 0; i < _shots.Length; i++)
            {
                string camName = $"VCam_CinemaShot_{i + 1}";
                Transform existing = cinemaGroup.Find(camName);
                GameObject camGo = existing != null ? existing.gameObject : new GameObject(camName);
                if (existing == null) camGo.transform.SetParent(cinemaGroup, false);

                var vcam = camGo.GetComponent<CinemachineCamera>();
                if (vcam == null)
                    vcam = camGo.AddComponent<CinemachineCamera>();
                vcam.Priority.Value = InactiveCinemaPriority;
                var lens = vcam.Lens;
                lens.FieldOfView = i == 0 || i == 5 ? 40f : 34f;
                lens.NearClipPlane = 0.04f;
                vcam.Lens = lens;

                camGo.transform.position = _shots[i].startWorldPos;
                shotCameras.Add(vcam);
            }
        }

        private void DisableAllShotCameras()
        {
            foreach (var c in shotCameras)
                SetCameraPriority(c, false);
        }

        private static void SetCameraPriority(CinemachineCamera cam, bool active)
        {
            if (cam != null)
                cam.Priority.Value = active ? ActiveCinemaPriority : InactiveCinemaPriority;
        }

        private static Light EnsureLight(string name, Transform parent, LightType type, Color color, float range, float spotAngle, Vector3 localPos, Vector3 lookTargetLocal, LightShadows shadows)
        {
            Transform t = parent.Find(name);
            GameObject go = t != null ? t.gameObject : new GameObject(name);
            if (t == null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            if (type == LightType.Spot)
                go.transform.localRotation = Quaternion.LookRotation((lookTargetLocal - localPos).normalized, Vector3.up);

            var l = go.GetComponent<Light>();
            if (l == null)
                l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.range = range;
            if (type == LightType.Spot) l.spotAngle = spotAngle;
            l.shadows = shadows;
            return l;
        }

        private void ResolveDependencies()
        {
            if (chillX == null)
                chillX = FindAnyObjectByType<ChillXMachineController>();
            if (cinematicPost == null)
                cinematicPost = FindAnyObjectByType<CinematicPostController>();
            if (orbitController == null)
                orbitController = FindAnyObjectByType<ExplodedOrbitController>();
            if (freeOrbitCamera == null)
                freeOrbitCamera = GameObject.Find("VCam_ExplodedInspection")?.GetComponent<CinemachineCamera>();
        }

        private void BuildShotSpecs()
        {
            Vector3 mPos = chillX != null ? chillX.transform.position : new Vector3(1.15f, 0.904f, 1.04f);

            _shots = new[]
            {
                new CinemaShotSpec
                {
                    shotCode = "01",
                    title = "THE REVEAL",
                    specLine = "CNC Porcelain Canopy Lift  •  Seamless Rim Lighting Contour",
                    duration = 3.5f,
                    startWorldPos = mPos + new Vector3(-0.42f, 0.14f, -0.48f),
                    endWorldPos = mPos + new Vector3(-0.14f, 0.25f, -0.60f),
                    lookOffsetFromMachine = new Vector3(0f, 0.24f, 0f),
                    dofAperture = 3.6f
                },
                new CinemaShotSpec
                {
                    shotCode = "02",
                    title = "AI VISION & DEPTH ARRAY",
                    specLine = "1080p Edge Camera  •  Cyan Scan Ring  •  UV-C Emitter Bar",
                    duration = 4.0f,
                    startWorldPos = mPos + new Vector3(-0.22f, 0.18f, -0.38f),
                    endWorldPos = mPos + new Vector3(-0.11f, 0.24f, -0.27f),
                    lookOffsetFromMachine = new Vector3(0f, 0.41f, -0.08f),
                    dofAperture = 2.8f
                },
                new CinemaShotSpec
                {
                    shotCode = "03",
                    title = "PRECISION WEIGHING CORE",
                    specLine = "Floating Stainless Platter  •  Shear-Beam Load Cell  •  24-Bit HX711 ADC",
                    duration = 4.5f,
                    startWorldPos = mPos + new Vector3(-0.39f, 0.22f, -0.30f),
                    endWorldPos = mPos + new Vector3(-0.29f, 0.14f, -0.10f),
                    lookOffsetFromMachine = new Vector3(-0.03f, 0.08f, -0.02f),
                    dofAperture = 3.0f
                },
                new CinemaShotSpec
                {
                    shotCode = "04",
                    title = "EDGE AI COMPUTE & THERMAL STACK",
                    specLine = "Neural Compute PCB  •  Finned Heatsink  •  Active Axial Blower",
                    duration = 4.0f,
                    startWorldPos = mPos + new Vector3(-0.33f, 0.34f, 0.46f),
                    endWorldPos = mPos + new Vector3(-0.11f, 0.25f, 0.40f),
                    lookOffsetFromMachine = new Vector3(0f, 0.08f, 0.15f),
                    dofAperture = 2.8f
                },
                new CinemaShotSpec
                {
                    shotCode = "05",
                    title = "SENSING, POWER & 58MM PRINTER",
                    specLine = "Optical Cup ToF  •  NFC Reader  •  Modular PSU  •  Color-Coded Harnesses",
                    duration = 4.5f,
                    startWorldPos = mPos + new Vector3(0.43f, 0.28f, -0.30f),
                    endWorldPos = mPos + new Vector3(0.31f, 0.17f, -0.14f),
                    lookOffsetFromMachine = new Vector3(0.01f, 0.07f, 0f),
                    dofAperture = 3.2f
                },
                new CinemaShotSpec
                {
                    shotCode = "06",
                    title = "MAGNETIC REASSEMBLY SNAP",
                    specLine = "Reverse Staggered Lock-In  •  Emerald Status Strip Confirmation",
                    duration = 3.0f,
                    startWorldPos = mPos + new Vector3(-0.43f, 0.36f, -0.62f),
                    endWorldPos = mPos + new Vector3(-0.52f, 0.38f, -0.74f),
                    lookOffsetFromMachine = new Vector3(0f, 0.19f, 0f),
                    dofAperture = 4.2f
                }
            };
        }
    }
}
