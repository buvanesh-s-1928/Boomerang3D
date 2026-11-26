using System;
using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BoomerangShop
{
    /// <summary>
    /// Handles Stage 6 tactile 3D smartphone payments (UPI QR scan & NFC tap),
    /// thermal printer camera pan, rhythmic stepped paper extrusion,
    /// dynamic 1024x1600 thermal receipt generation, eye-level DoF inspection
    /// with mouse parallax, and clean reset.
    /// </summary>
    public class ChillXPaymentAndReceiptSequence : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ChillXMachineController chillX;
        [SerializeField] private CinematicPostController postController;
        [SerializeField] private CinemachineCamera printerInspectCam;

        public struct ReceiptData
        {
            public string OrderId;
            public string FlavorName;
            public string ScoopSize;
            public float GrossGrams;
            public float TareGrams;
            public float NetGrams;
            public float ConfidencePct;
            public int TotalInr;
            public string PaymentMethod;
            public string UpiRef;
        }

        public bool IsInspectingReceipt => _inspectingReceipt;
        public bool IsAnimating => _animating;

        private Transform _machineRoot;
        private Transform _propsRoot;

        // 3D Smartphone Prop
        private GameObject _phoneRoot;
        private Transform _phoneTransform;
        private Renderer _phoneScreenRenderer;
        private Material _phoneScreenMat;
        private Texture2D _phoneUpiTex;
        private GameObject _phoneScanLaser;
        private Transform _phoneScanLaserTf;
        private Material _phoneScanLaserMat;
        private GameObject _phonePaidOverlay;
        private Renderer _phonePaidOverlayRenderer;
        private Material _phonePaidOverlayMat;

        // NFC Concentric Ripple Rings on Top_Deck_Cover front-left zone
        private Transform _nfcZoneAnchor;
        private GameObject[] _nfcRings = Array.Empty<GameObject>();
        private Material[] _nfcRingMats = Array.Empty<Material>();

        // Hero Curved 3D Receipt Mesh for Eye-Level Inspection
        private GameObject _heroReceiptRoot;
        private Transform _heroReceiptTf;
        private Mesh _heroReceiptMesh;
        private Material _heroReceiptMat;
        private Texture2D _receiptTex;

        // Runtime / Parallax State
        private bool _initialized;
        private bool _animating;
        private bool _inspectingReceipt;
        private float _parallaxYaw;
        private float _parallaxPitch;
        private Vector3 _inspectBaseLocalScale = Vector3.one;
        private Coroutine _activeRoutine;

        // Key machine-local landmarks (measured in Boomerang3D scene)
        private static readonly Vector3 LocalPosFace = new Vector3(0.000f, 0.3331f, 0.1338f);
        private static readonly Vector3 LocalNfcZone = new Vector3(0.100f, 0.0935f, 0.115f);
        private static readonly Vector3 LocalPrinterSlot = new Vector3(-0.080f, 0.045f, 0.160f);

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (_phoneUpiTex != null) Destroy(_phoneUpiTex);
            if (_receiptTex != null) Destroy(_receiptTex);
            if (_heroReceiptMesh != null) Destroy(_heroReceiptMesh);
            if (_phoneScreenMat != null) Destroy(_phoneScreenMat);
            if (_phoneScanLaserMat != null) Destroy(_phoneScanLaserMat);
            if (_phonePaidOverlayMat != null) Destroy(_phonePaidOverlayMat);
            if (_heroReceiptMat != null) Destroy(_heroReceiptMat);
            for (int i = 0; i < _nfcRingMats.Length; i++)
            {
                if (_nfcRingMats[i] != null) Destroy(_nfcRingMats[i]);
            }
        }

        private void LateUpdate()
        {
            if (!_inspectingReceipt || _heroReceiptTf == null) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            // Keep anchored 0.45m in front of active camera with subtle mouse parallax (+-12 deg)
            Vector2 norm = Vector2.zero;
            if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 m = Mouse.current.position.ReadValue();
                norm.x = Mathf.Clamp((m.x / Screen.width) * 2f - 1f, -1f, 1f);
                norm.y = Mathf.Clamp((m.y / Screen.height) * 2f - 1f, -1f, 1f);
            }

            float targetYaw = norm.x * 12f;
            float targetPitch = -norm.y * 12f;
            float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
            _parallaxYaw = Mathf.Lerp(_parallaxYaw, targetYaw, k);
            _parallaxPitch = Mathf.Lerp(_parallaxPitch, targetPitch, k);

            Transform camTf = cam.transform;
            Vector3 anchorPos = camTf.position + camTf.forward * 0.45f + camTf.up * 0.022f;
            Quaternion faceCam = Quaternion.LookRotation(-camTf.forward, camTf.up);
            Quaternion tilt = Quaternion.Euler(_parallaxPitch, _parallaxYaw, 0f);

            _heroReceiptTf.position = anchorPos;
            _heroReceiptTf.rotation = faceCam * tilt;
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;

            if (chillX == null) chillX = GetComponent<ChillXMachineController>();
            if (chillX == null) chillX = FindAnyObjectByType<ChillXMachineController>();
            if (postController == null) postController = FindAnyObjectByType<CinematicPostController>();

            _machineRoot = chillX != null ? chillX.transform : transform;

            Transform existingProps = _machineRoot.Find("ChillX_PaymentProps");
            if (existingProps != null)
            {
                _propsRoot = existingProps;
                Destroy(existingProps.gameObject);
            }

            GameObject propsGo = new GameObject("ChillX_PaymentProps");
            propsGo.transform.SetParent(_machineRoot, false);
            _propsRoot = propsGo.transform;

            BuildSmartphoneProp();
            BuildNfcRippleRings();
            BuildHeroCurvedReceipt();
            EnsurePrinterCamera();

            _initialized = true;
            HideAllPropsImmediate();
        }

        public void HideAllPropsImmediate()
        {
            if (_phoneRoot != null) _phoneRoot.SetActive(false);
            if (_phoneScanLaser != null) _phoneScanLaser.SetActive(false);
            if (_phonePaidOverlay != null) _phonePaidOverlay.SetActive(false);
            for (int i = 0; i < _nfcRings.Length; i++)
            {
                if (_nfcRings[i] != null) _nfcRings[i].SetActive(false);
            }
            if (_heroReceiptRoot != null) _heroReceiptRoot.SetActive(false);
            if (printerInspectCam != null) printerInspectCam.Priority = 0;
            _inspectingReceipt = false;
            _animating = false;
        }

        public void ResetAll()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            EnsureInitialized();
            HideAllPropsImmediate();
            if (postController != null) postController.ClearDepthOfField();
            if (chillX != null)
            {
                chillX.ResetReceipt();
                chillX.SetPOSPaidState(false, 0);
            }
        }

        public Coroutine StartPaymentAndReceiptFlow(bool useNfcTap, ReceiptData data, Action onPaymentConfirmed, Action onReceiptReadyForAction)
        {
            EnsureInitialized();
            if (_activeRoutine != null) StopCoroutine(_activeRoutine);
            _activeRoutine = StartCoroutine(FullSequenceRoutine(useNfcTap, data, onPaymentConfirmed, onReceiptReadyForAction));
            return _activeRoutine;
        }

        public IEnumerator PlayTakeReceiptExitRoutine(Action onFinished)
        {
            EnsureInitialized();
            _inspectingReceipt = false;
            _animating = true;

            if (_heroReceiptRoot != null && _heroReceiptRoot.activeSelf)
            {
                Vector3 startPos = _heroReceiptTf.position;
                Vector3 endPos = startPos + Vector3.down * 0.34f + (Camera.main != null ? Camera.main.transform.right * 0.08f : Vector3.zero);
                Quaternion startRot = _heroReceiptTf.rotation;
                Quaternion endRot = startRot * Quaternion.Euler(22f, 0f, -8f);

                float dur = 0.38f;
                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / dur);
                    float ease = u * u * u;
                    _heroReceiptTf.position = Vector3.Lerp(startPos, endPos, ease);
                    _heroReceiptTf.rotation = Quaternion.Slerp(startRot, endRot, ease);
                    yield return null;
                }
                _heroReceiptRoot.SetActive(false);
            }

            if (postController != null) postController.ClearDepthOfField();
            if (printerInspectCam != null) printerInspectCam.Priority = 0;

            _animating = false;
            onFinished?.Invoke();
        }

        private IEnumerator FullSequenceRoutine(bool useNfcTap, ReceiptData data, Action onPaymentConfirmed, Action onReceiptReadyForAction)
        {
            _animating = true;
            _inspectingReceipt = false;

            // Pre-build 1024x1600 receipt texture so both the extruding printer strip and hero inspection paper carry live order data
            RebuildReceiptTexture(data);
            ApplyReceiptTextureToSlotAndHero();

            if (chillX != null)
            {
                chillX.ResetReceipt();
                chillX.SetPOSPaidState(false, data.TotalInr);
                chillX.SetReceiptExtrudeAmount(0f);
            }

            // 1. Smartphone Payment Animation (UPI QR Scan OR NFC Tap)
            if (useNfcTap)
            {
                yield return PlayNfcTapRoutine(data.TotalInr);
            }
            else
            {
                yield return PlayUpiQrScanRoutine(data.TotalInr);
            }

            onPaymentConfirmed?.Invoke();

            // Brief beat letting emerald bloom wave sweep across LED_Status_Strip before printer pan
            yield return new WaitForSeconds(0.28f);

            // 2. Camera Pan to Front-Right Thermal Printer Slot + Micro-Stepped Extrusion
            if (printerInspectCam != null)
            {
                printerInspectCam.Priority = 26;
            }
            yield return new WaitForSeconds(0.32f);

            yield return PlaySteppedReceiptExtrusionRoutine();

            // 3. Paper Tear + Curved 3D Receipt Float to Eye Level (0.45m) + Tight DoF Bokeh
            yield return PlayTearAndFloatToEyeLevelRoutine();

            _animating = false;
            _inspectingReceipt = true;
            _parallaxYaw = 0f;
            _parallaxPitch = 0f;

            if (postController != null && _heroReceiptTf != null)
            {
                postController.SetFocusTarget(_heroReceiptTf, 2.4f);
            }

            onReceiptReadyForAction?.Invoke();
            _activeRoutine = null;
        }

        private IEnumerator PlayUpiQrScanRoutine(int totalInr)
        {
            UpdatePhoneUpiScreenTexture(totalInr);

            _phoneRoot.SetActive(true);
            _phoneScanLaser.SetActive(false);
            _phonePaidOverlay.SetActive(false);

            Vector3 startPos = new Vector3(-0.07f, 0.08f, 0.44f);
            Vector3 scanPos = new Vector3(-0.085f, 0.275f, 0.305f);

            // Angled slightly toward POS_Screen_Glass while keeping glowing phone screen legible to customer camera
            Quaternion startRot = Quaternion.Euler(26f, 200f, 0f);
            Quaternion scanRot = Quaternion.Euler(14f, 168f, -4f);

            float riseDur = 0.38f;
            for (float t = 0f; t < riseDur; t += Time.deltaTime)
            {
                float u = EaseOutCubic(Mathf.Clamp01(t / riseDur));
                _phoneTransform.localPosition = Vector3.Lerp(startPos, scanPos, u);
                _phoneTransform.localRotation = Quaternion.Slerp(startRot, scanRot, u);
                yield return null;
            }
            _phoneTransform.localPosition = scanPos;
            _phoneTransform.localRotation = scanRot;

            // Sweep glowing cyan QR scan laser across screen for 0.90s
            _phoneScanLaser.SetActive(true);
            float scanDur = 0.90f;
            for (float t = 0f; t < scanDur; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / scanDur);
                float ping = Mathf.Sin(u * Mathf.PI * 2.5f);
                _phoneScanLaserTf.localPosition = new Vector3(0f, ping * 0.044f, 0.0052f);
                yield return null;
            }
            _phoneScanLaser.SetActive(false);

            // Confirm Payment -> Emerald state on Phone + POS_Screen_Glass + Audio + LED Strip Wave
            _phonePaidOverlay.SetActive(true);
            if (chillX != null)
            {
                chillX.SetPOSPaidState(true, totalInr);
                chillX.TriggerEmeraldBloomWave();
                chillX.SetStatusLED(new Color(0.16f, 0.95f, 0.56f), false);
            }
            ChillXAudioSynth.Instance?.PlayUpiChime();

            yield return new WaitForSeconds(0.48f);

            // Tuck phone smoothly down out of frame
            float exitDur = 0.30f;
            for (float t = 0f; t < exitDur; t += Time.deltaTime)
            {
                float u = EaseInCubic(Mathf.Clamp01(t / exitDur));
                _phoneTransform.localPosition = Vector3.Lerp(scanPos, startPos, u);
                _phoneTransform.localRotation = Quaternion.Slerp(scanRot, startRot, u);
                yield return null;
            }
            _phoneRoot.SetActive(false);
        }

        private IEnumerator PlayNfcTapRoutine(int totalInr)
        {
            UpdatePhoneUpiScreenTexture(totalInr);

            _phoneRoot.SetActive(true);
            _phoneScanLaser.SetActive(false);
            _phonePaidOverlay.SetActive(false);

            Vector3 startPos = LocalNfcZone + new Vector3(0.08f, 0.16f, 0.24f);
            // Hover 15mm above front-left NFC zone on Top_Deck_Cover
            Vector3 hoverPos = LocalNfcZone + new Vector3(0f, 0.015f + 0.006f, 0.015f);
            Quaternion startRot = Quaternion.Euler(34f, 188f, 6f);
            Quaternion tapRot = Quaternion.Euler(72f, 182f, 0f);

            float approachDur = 0.42f;
            for (float t = 0f; t < approachDur; t += Time.deltaTime)
            {
                float u = EaseOutCubic(Mathf.Clamp01(t / approachDur));
                _phoneTransform.localPosition = Vector3.Lerp(startPos, hoverPos, u);
                _phoneTransform.localRotation = Quaternion.Slerp(startRot, tapRot, u);
                yield return null;
            }
            _phoneTransform.localPosition = hoverPos;
            _phoneTransform.localRotation = tapRot;

            // Concentric cyan NFC ripple waves on Top_Deck_Cover
            float rippleDur = 0.78f;
            Color cyanColor = new Color(0.12f, 0.90f, 1.00f);
            for (float t = 0f; t < rippleDur; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / rippleDur);
                for (int r = 0; r < _nfcRings.Length; r++)
                {
                    float phase = (u + r * 0.28f) % 1f;
                    bool show = u < 0.96f;
                    _nfcRings[r].SetActive(show);
                    if (show)
                    {
                        float scale = Mathf.Lerp(0.016f, 0.090f, phase);
                        _nfcRings[r].transform.localScale = new Vector3(scale, 0.0012f, scale);
                        float fade = (1f - phase) * 0.92f;
                        ApplyRingMaterial(_nfcRingMats[r], cyanColor, fade);
                    }
                }
                yield return null;
            }

            // Snap NFC rings + Phone + POS screen to bright Emerald PAID!
            Color emeraldColor = new Color(0.16f, 0.95f, 0.56f);
            for (int r = 0; r < _nfcRings.Length; r++)
            {
                _nfcRings[r].SetActive(r == 0);
                if (r == 0)
                {
                    _nfcRings[0].transform.localScale = new Vector3(0.068f, 0.0016f, 0.068f);
                    ApplyRingMaterial(_nfcRingMats[0], emeraldColor, 0.95f);
                }
            }

            _phonePaidOverlay.SetActive(true);
            if (chillX != null)
            {
                chillX.SetPOSPaidState(true, totalInr);
                chillX.TriggerEmeraldBloomWave();
                chillX.SetStatusLED(emeraldColor, false);
            }
            ChillXAudioSynth.Instance?.PlayUpiChime();

            yield return new WaitForSeconds(0.45f);
            for (int r = 0; r < _nfcRings.Length; r++)
            {
                _nfcRings[r].SetActive(false);
            }

            // Lift and tuck out of frame
            float exitDur = 0.30f;
            for (float t = 0f; t < exitDur; t += Time.deltaTime)
            {
                float u = EaseInCubic(Mathf.Clamp01(t / exitDur));
                _phoneTransform.localPosition = Vector3.Lerp(hoverPos, startPos, u);
                _phoneTransform.localRotation = Quaternion.Slerp(tapRot, startRot, u);
                yield return null;
            }
            _phoneRoot.SetActive(false);
        }

        private IEnumerator PlaySteppedReceiptExtrusionRoutine()
        {
            // 14 micro-stepped motor bursts over ~1.40s synced to stepper ticks
            const int totalSteps = 14;
            for (int step = 1; step <= totalSteps; step++)
            {
                float prevFrac = (step - 1f) / totalSteps;
                float targetFrac = (float)step / totalSteps;

                ChillXAudioSynth.Instance?.PlayPrinterStepTick(0.94f + (step % 3) * 0.06f);

                float burstDur = 0.055f;
                for (float t = 0f; t < burstDur; t += Time.deltaTime)
                {
                    float u = Mathf.Clamp01(t / burstDur);
                    if (chillX != null)
                    {
                        chillX.SetReceiptExtrudeAmount(Mathf.Lerp(prevFrac, targetFrac, u));
                    }
                    yield return null;
                }
                if (chillX != null) chillX.SetReceiptExtrudeAmount(targetFrac);

                // Realistic micro-pause between thermal line feeds
                yield return new WaitForSeconds(step == 5 || step == 10 ? 0.075f : 0.040f);
            }

            yield return new WaitForSeconds(0.14f);
        }

        private IEnumerator PlayTearAndFloatToEyeLevelRoutine()
        {
            ChillXAudioSynth.Instance?.PlayPaperTear();

            // Compute exact slot world pose, hide extruded strip seamlessly as hero curved receipt lifts away
            Vector3 slotWorldPos = _machineRoot.TransformPoint(LocalPrinterSlot + new Vector3(0f, 0.02f, 0.07f));
            Quaternion slotWorldRot = _machineRoot.rotation * Quaternion.Euler(52f, 180f, 0f);

            if (chillX != null && chillX.ReceiptPaperTransform != null)
            {
                slotWorldPos = chillX.ReceiptPaperTransform.position;
                chillX.ResetReceipt();
            }

            Camera cam = Camera.main;
            float fov = cam != null ? cam.fieldOfView : 48f;
            float visibleHeightAt045 = 2f * 0.45f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float heroHeight = Mathf.Clamp(visibleHeightAt045 * 0.60f, 0.16f, 0.34f);
            float heroWidth = heroHeight * (1024f / 1600f);
            _inspectBaseLocalScale = new Vector3(heroWidth, heroHeight, 1f);

            _heroReceiptRoot.SetActive(true);
            _heroReceiptTf.localScale = _inspectBaseLocalScale * 0.38f;
            _heroReceiptTf.position = slotWorldPos;
            _heroReceiptTf.rotation = slotWorldRot;

            // Tear-off snap upward (0.20s)
            Vector3 tearPos = slotWorldPos + Vector3.up * 0.09f + _machineRoot.forward * 0.05f;
            Quaternion tearRot = slotWorldRot * Quaternion.Euler(-16f, 0f, 3f);
            for (float t = 0f; t < 0.20f; t += Time.deltaTime)
            {
                float u = EaseOutCubic(Mathf.Clamp01(t / 0.20f));
                _heroReceiptTf.position = Vector3.Lerp(slotWorldPos, tearPos, u);
                _heroReceiptTf.rotation = Quaternion.Slerp(slotWorldRot, tearRot, u);
                _heroReceiptTf.localScale = Vector3.Lerp(_inspectBaseLocalScale * 0.38f, _inspectBaseLocalScale * 0.56f, u);
                yield return null;
            }

            // Glide cleanly up to 0.45m eye level in front of Camera.main (0.58s)
            float glideDur = 0.58f;
            for (float t = 0f; t < glideDur; t += Time.deltaTime)
            {
                float u = EaseOutCubic(Mathf.Clamp01(t / glideDur));
                Transform camTf = cam != null ? cam.transform : _machineRoot;
                Vector3 targetPos = camTf.position + camTf.forward * 0.45f + camTf.up * 0.022f;
                Quaternion targetRot = Quaternion.LookRotation(-camTf.forward, camTf.up);

                _heroReceiptTf.position = Vector3.Lerp(tearPos, targetPos, u);
                _heroReceiptTf.rotation = Quaternion.Slerp(tearRot, targetRot, u);
                _heroReceiptTf.localScale = Vector3.Lerp(_inspectBaseLocalScale * 0.56f, _inspectBaseLocalScale, u);
                yield return null;
            }

            if (cam != null)
            {
                _heroReceiptTf.position = cam.transform.position + cam.transform.forward * 0.45f + cam.transform.up * 0.022f;
                _heroReceiptTf.rotation = Quaternion.LookRotation(-cam.transform.forward, cam.transform.up);
            }
            _heroReceiptTf.localScale = _inspectBaseLocalScale;
        }

        private void BuildSmartphoneProp()
        {
            _phoneRoot = new GameObject("Customer_Phone_Prop");
            _phoneRoot.transform.SetParent(_propsRoot, false);
            _phoneTransform = _phoneRoot.transform;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // Matte-black rounded body slab (main core + chamfer rails)
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Phone_Body";
            body.transform.SetParent(_phoneTransform, false);
            body.transform.localScale = new Vector3(0.070f, 0.146f, 0.008f);
            Destroy(body.GetComponent<Collider>());
            Material bodyMat = new Material(urpLit);
            bodyMat.color = new Color(0.06f, 0.065f, 0.075f);
            bodyMat.SetFloat("_Metallic", 0.72f);
            bodyMat.SetFloat("_Smoothness", 0.42f);
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // Subtle anodized camera bezel bump on back (-Z local)
            GameObject camBump = GameObject.CreatePrimitive(PrimitiveType.Cube);
            camBump.name = "Phone_CameraModule";
            camBump.transform.SetParent(_phoneTransform, false);
            camBump.transform.localPosition = new Vector3(0.017f, 0.050f, -0.0052f);
            camBump.transform.localScale = new Vector3(0.024f, 0.028f, 0.003f);
            Destroy(camBump.GetComponent<Collider>());
            Material camMat = new Material(urpLit);
            camMat.color = new Color(0.11f, 0.12f, 0.14f);
            camMat.SetFloat("_Metallic", 0.85f);
            camMat.SetFloat("_Smoothness", 0.65f);
            camBump.GetComponent<Renderer>().sharedMaterial = camMat;

            // Front OLED Screen (+Z local face)
            GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "Phone_Screen";
            screen.transform.SetParent(_phoneTransform, false);
            screen.transform.localPosition = new Vector3(0f, 0f, 0.0044f);
            screen.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Quad front faces -Z by default; flip to face +Z
            screen.transform.localScale = new Vector3(0.063f, 0.136f, 1f);
            Destroy(screen.GetComponent<Collider>());

            _phoneScreenRenderer = screen.GetComponent<Renderer>();
            _phoneScreenMat = new Material(urpLit);
            _phoneScreenMat.color = Color.white;
            _phoneScreenMat.SetFloat("_Metallic", 0f);
            _phoneScreenMat.SetFloat("_Smoothness", 0.88f);
            _phoneScreenMat.EnableKeyword("_EMISSION");
            _phoneScreenMat.SetColor("_EmissionColor", Color.white * 0.85f);
            _phoneScreenRenderer.sharedMaterial = _phoneScreenMat;

            // Cyan QR scan laser line hovering cleanly over phone OLED
            _phoneScanLaser = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _phoneScanLaser.name = "Phone_ScanLine";
            _phoneScanLaser.transform.SetParent(_phoneTransform, false);
            _phoneScanLaser.transform.localPosition = new Vector3(0f, 0f, 0.0052f);
            _phoneScanLaser.transform.localScale = new Vector3(0.056f, 0.0022f, 0.0012f);
            Destroy(_phoneScanLaser.GetComponent<Collider>());
            _phoneScanLaserTf = _phoneScanLaser.transform;

            _phoneScanLaserMat = new Material(urpLit);
            Color cyan = new Color(0.12f, 0.94f, 1.00f);
            _phoneScanLaserMat.color = cyan;
            _phoneScanLaserMat.EnableKeyword("_EMISSION");
            _phoneScanLaserMat.SetColor("_EmissionColor", cyan * 3.8f);
            _phoneScanLaser.GetComponent<Renderer>().sharedMaterial = _phoneScanLaserMat;

            // Emerald PAID checkmark overlay plane
            _phonePaidOverlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _phonePaidOverlay.name = "Phone_PaidOverlay";
            _phonePaidOverlay.transform.SetParent(_phoneTransform, false);
            _phonePaidOverlay.transform.localPosition = new Vector3(0f, 0f, 0.0050f);
            _phonePaidOverlay.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _phonePaidOverlay.transform.localScale = new Vector3(0.063f, 0.136f, 1f);
            Destroy(_phonePaidOverlay.GetComponent<Collider>());
            _phonePaidOverlayRenderer = _phonePaidOverlay.GetComponent<Renderer>();

            _phonePaidOverlayMat = new Material(urpLit);
            Texture2D paidTex = BuildPhonePaidTexture();
            _phonePaidOverlayMat.mainTexture = paidTex;
            if (_phonePaidOverlayMat.HasProperty("_BaseMap")) _phonePaidOverlayMat.SetTexture("_BaseMap", paidTex);
            _phonePaidOverlayMat.color = Color.white;
            _phonePaidOverlayMat.EnableKeyword("_EMISSION");
            _phonePaidOverlayMat.SetTexture("_EmissionMap", paidTex);
            _phonePaidOverlayMat.SetColor("_EmissionColor", new Color(0.85f, 1f, 0.90f) * 1.15f);
            _phonePaidOverlayRenderer.sharedMaterial = _phonePaidOverlayMat;
        }

        private void BuildNfcRippleRings()
        {
            GameObject anchor = new GameObject("NFC_RippleAnchor");
            anchor.transform.SetParent(_propsRoot, false);
            anchor.transform.localPosition = LocalNfcZone;
            _nfcZoneAnchor = anchor.transform;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            const int ringCount = 3;
            _nfcRings = new GameObject[ringCount];
            _nfcRingMats = new Material[ringCount];

            for (int i = 0; i < ringCount; i++)
            {
                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = $"NFC_Ripple_{i}";
                ring.transform.SetParent(_nfcZoneAnchor, false);
                ring.transform.localPosition = new Vector3(0f, 0.0012f * i, 0f);
                ring.transform.localScale = new Vector3(0.02f, 0.0012f, 0.02f);
                Destroy(ring.GetComponent<Collider>());

                Material mat = new Material(urpLit);
                // Transparent fade setup in URP Lit
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_EMISSION");
                mat.renderQueue = 3050;
                ApplyRingMaterial(mat, new Color(0.12f, 0.90f, 1.00f), 0.8f);

                ring.GetComponent<Renderer>().sharedMaterial = mat;
                ring.SetActive(false);
                _nfcRings[i] = ring;
                _nfcRingMats[i] = mat;
            }
        }

        private static void ApplyRingMaterial(Material mat, Color color, float alpha)
        {
            if (mat == null) return;
            Color c = new Color(color.r, color.g, color.b, alpha);
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            mat.SetColor("_EmissionColor", color * (2.6f * alpha));
        }

        private void BuildHeroCurvedReceipt()
        {
            _heroReceiptRoot = new GameObject("Hero_Receipt_Inspect");
            _heroReceiptRoot.transform.SetParent(_propsRoot, false);
            _heroReceiptTf = _heroReceiptRoot.transform;

            MeshFilter mf = _heroReceiptRoot.AddComponent<MeshFilter>();
            MeshRenderer mr = _heroReceiptRoot.AddComponent<MeshRenderer>();

            // Build subtle thermal-curl S-curve quad mesh (normalized width [-0.5..0.5], height [-0.5..0.5])
            _heroReceiptMesh = BuildCurvedPaperMesh(20, 28);
            mf.sharedMesh = _heroReceiptMesh;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _heroReceiptMat = new Material(urpLit);
            _heroReceiptMat.color = new Color(0.98f, 0.97f, 0.95f);
            _heroReceiptMat.SetFloat("_Metallic", 0f);
            _heroReceiptMat.SetFloat("_Smoothness", 0.14f);
            _heroReceiptMat.EnableKeyword("_EMISSION");
            _heroReceiptMat.SetColor("_EmissionColor", new Color(0.24f, 0.24f, 0.23f));
            mr.sharedMaterial = _heroReceiptMat;
        }

        private static Mesh BuildCurvedPaperMesh(int cols, int rows)
        {
            Mesh mesh = new Mesh { name = "HeroCurvedReceiptMesh" };
            int vCount = (cols + 1) * (rows + 1);
            Vector3[] verts = new Vector3[vCount];
            Vector2[] uvs = new Vector2[vCount];

            for (int r = 0; r <= rows; r++)
            {
                float v = (float)r / rows;
                float y = v - 0.5f;
                // Gentle natural thermal paper curve along vertical axis
                float curlZ = Mathf.Sin(v * Mathf.PI) * 0.018f - (1f - v) * 0.008f;

                for (int c = 0; c <= cols; c++)
                {
                    float u = (float)c / cols;
                    float x = u - 0.5f;
                    float edgeCup = (x * x) * 0.012f;
                    int idx = r * (cols + 1) + c;
                    verts[idx] = new Vector3(x, y, curlZ + edgeCup);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int[] tris = new int[cols * rows * 6];
            int ti = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int bl = r * (cols + 1) + c;
                    int br = bl + 1;
                    int tl = bl + (cols + 1);
                    int tr = tl + 1;

                    // Double-faced winding or front facing +Z
                    tris[ti++] = bl;
                    tris[ti++] = tl;
                    tris[ti++] = br;
                    tris[ti++] = br;
                    tris[ti++] = tl;
                    tris[ti++] = tr;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void EnsurePrinterCamera()
        {
            if (printerInspectCam != null) return;

            GameObject camRoot = GameObject.Find("--- CAMERAS ---");
            GameObject existing = GameObject.Find("VCam_PrinterInspect");
            if (existing != null)
            {
                printerInspectCam = existing.GetComponent<CinemachineCamera>();
            }
            if (printerInspectCam == null)
            {
                GameObject go = new GameObject("VCam_PrinterInspect");
                if (camRoot != null) go.transform.SetParent(camRoot.transform, false);
                printerInspectCam = go.AddComponent<CinemachineCamera>();
                CinemachineRotationComposer rot = go.AddComponent<CinemachineRotationComposer>();
                rot.Damping = new Vector2(0.18f, 0.18f);
            }

            // Macro angle facing front-right thermal printer slot on Base_Chassis
            Vector3 worldCamPos = _machineRoot.TransformPoint(new Vector3(-0.21f, 0.19f, 0.47f));
            Vector3 slotWorldPos = _machineRoot.TransformPoint(LocalPrinterSlot + new Vector3(0.01f, 0.01f, 0.04f));
            printerInspectCam.transform.position = worldCamPos;
            printerInspectCam.transform.LookAt(slotWorldPos, Vector3.up);

            GameObject targetGo = GameObject.Find("Printer_Slot_Target");
            if (targetGo == null)
            {
                targetGo = new GameObject("Printer_Slot_Target");
                targetGo.transform.SetParent(_propsRoot, false);
            }
            targetGo.transform.position = slotWorldPos;
            printerInspectCam.Target.TrackingTarget = targetGo.transform;
            printerInspectCam.Lens.FieldOfView = 42f;
            printerInspectCam.Priority = 0;
        }

        private void ApplyReceiptTextureToSlotAndHero()
        {
            if (_receiptTex == null) return;

            if (_heroReceiptMat != null)
            {
                _heroReceiptMat.mainTexture = _receiptTex;
                if (_heroReceiptMat.HasProperty("_BaseMap")) _heroReceiptMat.SetTexture("_BaseMap", _receiptTex);
                _heroReceiptMat.SetTexture("_EmissionMap", _receiptTex);
                _heroReceiptMat.SetColor("_EmissionColor", new Color(0.28f, 0.28f, 0.27f));
            }

            if (chillX != null && chillX.ReceiptPaperTransform != null)
            {
                Renderer r = chillX.ReceiptPaperTransform.GetComponentInChildren<Renderer>();
                if (r != null && r.sharedMaterial != null)
                {
                    r.material.mainTexture = _receiptTex;
                    if (r.material.HasProperty("_BaseMap")) r.material.SetTexture("_BaseMap", _receiptTex);
                }
            }
        }

        private void UpdatePhoneUpiScreenTexture(int totalInr)
        {
            if (_phoneUpiTex != null) Destroy(_phoneUpiTex);
            _phoneUpiTex = RenderUiToTexture(512, 1024, root =>
            {
                AddUiSolid(root, Vector2.zero, new Vector2(512, 1024), new Color(0.05f, 0.07f, 0.11f, 1f));
                AddUiSolid(root, new Vector2(0, 410), new Vector2(512, 110), new Color(0.07f, 0.11f, 0.18f, 1f));
                AddUiText(root, new Vector2(0, 412), new Vector2(460, 64), "UPI PAY", 36, FontStyles.Bold, new Color(0.22f, 0.88f, 0.98f), TextAlignmentOptions.Center);

                AddUiText(root, new Vector2(0, 290), new Vector2(460, 44), "PAYING MERCHANT", 18, FontStyles.Bold, new Color(0.58f, 0.68f, 0.78f), TextAlignmentOptions.Center);
                AddUiText(root, new Vector2(0, 236), new Vector2(460, 56), "Boomerang Ice Cream", 28, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                AddUiText(root, new Vector2(0, 140), new Vector2(460, 96), $"₹{totalInr}", 76, FontStyles.Bold, new Color(0.98f, 0.84f, 0.38f), TextAlignmentOptions.Center);

                // Viewfinder frame
                AddUiSolid(root, new Vector2(0, -70), new Vector2(310, 310), new Color(0.09f, 0.14f, 0.22f, 1f));
                AddUiSolid(root, new Vector2(0, -70), new Vector2(288, 288), new Color(0.04f, 0.06f, 0.09f, 1f));
                AddUiText(root, new Vector2(0, -70), new Vector2(260, 90), "ALIGN WITH\nCHILL X SCREEN", 21, FontStyles.Bold, new Color(0.45f, 0.88f, 0.98f), TextAlignmentOptions.Center);

                // Pay pill button at bottom
                AddUiSolid(root, new Vector2(0, -340), new Vector2(410, 86), new Color(0.11f, 0.65f, 0.82f, 1f));
                AddUiText(root, new Vector2(0, -340), new Vector2(390, 64), $"AUTHORIZE ₹{totalInr}", 26, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            });

            if (_phoneScreenMat != null && _phoneUpiTex != null)
            {
                _phoneScreenMat.mainTexture = _phoneUpiTex;
                if (_phoneScreenMat.HasProperty("_BaseMap")) _phoneScreenMat.SetTexture("_BaseMap", _phoneUpiTex);
                _phoneScreenMat.SetTexture("_EmissionMap", _phoneUpiTex);
            }
        }

        private Texture2D BuildPhonePaidTexture()
        {
            return RenderUiToTexture(512, 1024, root =>
            {
                AddUiSolid(root, Vector2.zero, new Vector2(512, 1024), new Color(0.04f, 0.22f, 0.14f, 1f));
                AddUiSolid(root, new Vector2(0, 85), new Vector2(184, 184), new Color(0.16f, 0.90f, 0.54f, 1f));
                // Crisp vector checkmark inside emerald badge (no glyph fallback dependency)
                Color checkCol = new Color(0.03f, 0.18f, 0.10f, 1f);
                GameObject legA = new GameObject("CheckA", typeof(RectTransform), typeof(Image));
                legA.layer = 5;
                legA.transform.SetParent(root, false);
                var rtA = legA.GetComponent<RectTransform>();
                rtA.anchoredPosition = new Vector2(-22f, 70f);
                rtA.sizeDelta = new Vector2(54f, 18f);
                rtA.localRotation = Quaternion.Euler(0f, 0f, -42f);
                legA.GetComponent<Image>().color = checkCol;

                GameObject legB = new GameObject("CheckB", typeof(RectTransform), typeof(Image));
                legB.layer = 5;
                legB.transform.SetParent(root, false);
                var rtB = legB.GetComponent<RectTransform>();
                rtB.anchoredPosition = new Vector2(18f, 88f);
                rtB.sizeDelta = new Vector2(96f, 18f);
                rtB.localRotation = Quaternion.Euler(0f, 0f, 46f);
                legB.GetComponent<Image>().color = checkCol;

                AddUiText(root, new Vector2(0, -80), new Vector2(460, 72), "PAYMENT VERIFIED", 34, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                AddUiText(root, new Vector2(0, -148), new Vector2(460, 48), "Boomerang • Chill X", 24, FontStyles.Normal, new Color(0.75f, 0.96f, 0.85f), TextAlignmentOptions.Center);
            });
        }

        private void RebuildReceiptTexture(ReceiptData data)
        {
            if (_receiptTex != null) Destroy(_receiptTex);

            int gst = Mathf.Max(1, Mathf.RoundToInt(data.TotalInr - (data.TotalInr / 1.05f)));
            int subtotal = Mathf.Max(1, data.TotalInr - gst);
            string timestamp = DateTime.Now.ToString("dd MMM yyyy  •  hh:mm tt");

            Texture2D barcodeTex = BuildProceduralBarcodeTexture(760, 108);

            _receiptTex = RenderUiToTexture(1024, 1600, root =>
            {
                Color inkDark = new Color(0.07f, 0.08f, 0.10f, 1f);
                Color inkMuted = new Color(0.30f, 0.33f, 0.38f, 1f);
                Color paperWhite = new Color(0.985f, 0.975f, 0.955f, 1f);
                Color dividerCol = new Color(0.18f, 0.20f, 0.24f, 0.65f);

                AddUiSolid(root, Vector2.zero, new Vector2(1024, 1600), paperWhite);

                // Top perforated accent header strip
                AddUiSolid(root, new Vector2(0, 756), new Vector2(920, 6), inkDark);

                AddUiText(root, new Vector2(0, 676), new Vector2(900, 72), "BOOMERANG ICE CREAM", 52, FontStyles.Bold, inkDark, TextAlignmentOptions.Center);
                AddUiText(root, new Vector2(0, 614), new Vector2(900, 44), "Coimbatore  •  Chill X Auto-POS", 28, FontStyles.Bold, inkMuted, TextAlignmentOptions.Center);

                AddUiText(root, new Vector2(0, 558), new Vector2(900, 34), "........................................................", 28, FontStyles.Normal, dividerCol, TextAlignmentOptions.Center);

                // Timestamp & Order ID row
                AddUiText(root, new Vector2(-200, 502), new Vector2(480, 40), timestamp, 24, FontStyles.Normal, inkMuted, TextAlignmentOptions.Left);
                AddUiText(root, new Vector2(220, 502), new Vector2(440, 40), $"Order {data.OrderId}", 26, FontStyles.Bold, inkDark, TextAlignmentOptions.Right);

                // Chosen Flavor & Scoop Size
                AddUiSolid(root, new Vector2(0, 412), new Vector2(900, 96), new Color(0.93f, 0.92f, 0.90f, 1f));
                AddUiText(root, new Vector2(-140, 424), new Vector2(580, 48), data.FlavorName.ToUpperInvariant(), 32, FontStyles.Bold, inkDark, TextAlignmentOptions.Left);
                AddUiText(root, new Vector2(-140, 386), new Vector2(580, 36), $"{data.ScoopSize} Scoop  •  Auto-Weighed", 24, FontStyles.Normal, inkMuted, TextAlignmentOptions.Left);
                AddUiText(root, new Vector2(270, 406), new Vector2(320, 56), $"₹{data.TotalInr}.00", 36, FontStyles.Bold, inkDark, TextAlignmentOptions.Right);

                AddUiText(root, new Vector2(0, 336), new Vector2(900, 34), "........................................................", 28, FontStyles.Normal, dividerCol, TextAlignmentOptions.Center);

                // Weight & AI Vision Audit rows
                AddReceiptRow(root, 276, "Gross Weight", $"{data.GrossGrams:F1} g", inkMuted, inkDark, 28, false);
                AddReceiptRow(root, 222, "Auto Cup Tare", $"-{data.TareGrams:F1} g", inkMuted, inkDark, 28, false);
                AddReceiptRow(root, 166, "Net Ice Cream", $"{data.NetGrams:F1} g", inkDark, inkDark, 30, true);
                AddReceiptRow(root, 110, "AI Vision Match", $"{data.ConfidencePct:F1}%  (Verified)", inkMuted, new Color(0.05f, 0.45f, 0.24f), 27, true);

                AddUiText(root, new Vector2(0, 48), new Vector2(900, 34), "........................................................", 28, FontStyles.Normal, dividerCol, TextAlignmentOptions.Center);

                // INR Subtotal + GST + TOTAL PAID
                AddReceiptRow(root, -14, "Subtotal", $"₹{subtotal}.00", inkMuted, inkDark, 28, false);
                AddReceiptRow(root, -68, "GST (5% Incl.)", $"₹{gst}.00", inkMuted, inkDark, 28, false);

                AddUiSolid(root, new Vector2(0, -142), new Vector2(900, 86), inkDark);
                AddUiText(root, new Vector2(-190, -142), new Vector2(480, 62), "TOTAL PAID", 38, FontStyles.Bold, paperWhite, TextAlignmentOptions.Left);
                AddUiText(root, new Vector2(190, -142), new Vector2(480, 68), $"₹{data.TotalInr}.00", 48, FontStyles.Bold, new Color(0.45f, 0.96f, 0.66f), TextAlignmentOptions.Right);

                AddUiText(root, new Vector2(0, -214), new Vector2(900, 34), "........................................................", 28, FontStyles.Normal, dividerCol, TextAlignmentOptions.Center);

                // Payment Verification Reference
                AddUiText(root, new Vector2(0, -270), new Vector2(900, 44), $"{data.PaymentMethod}  •  VERIFIED", 27, FontStyles.Bold, new Color(0.06f, 0.46f, 0.26f), TextAlignmentOptions.Center);
                AddUiText(root, new Vector2(0, -314), new Vector2(900, 38), $"UPI Ref: {data.UpiRef}", 24, FontStyles.Normal, inkMuted, TextAlignmentOptions.Center);

                // Procedural crisp B&W Barcode
                GameObject barGo = new GameObject("Barcode", typeof(RectTransform), typeof(RawImage));
                barGo.transform.SetParent(root, false);
                RectTransform barRt = barGo.GetComponent<RectTransform>();
                barRt.anchoredPosition = new Vector2(0, -455);
                barRt.sizeDelta = new Vector2(760, 112);
                RawImage barRaw = barGo.GetComponent<RawImage>();
                barRaw.texture = barcodeTex;

                AddUiText(root, new Vector2(0, -536), new Vector2(880, 36), "CHX-4082-CBE-2026-8819", 22, FontStyles.Normal, inkMuted, TextAlignmentOptions.Center);
                AddUiText(root, new Vector2(0, -636), new Vector2(900, 56), "Thank you! Scoop. Weigh. Go.", 34, FontStyles.Bold, inkDark, TextAlignmentOptions.Center);

                AddUiSolid(root, new Vector2(0, -736), new Vector2(920, 6), inkDark);
            });

            Destroy(barcodeTex);
        }

        private static void AddReceiptRow(Transform root, float y, string label, string value, Color labelCol, Color valueCol, int fontSize, bool bold)
        {
            FontStyles style = bold ? FontStyles.Bold : FontStyles.Normal;
            AddUiText(root, new Vector2(-180, y), new Vector2(520, 46), label, fontSize, style, labelCol, TextAlignmentOptions.Left);
            AddUiText(root, new Vector2(200, y), new Vector2(480, 46), value, fontSize, bold ? FontStyles.Bold : FontStyles.Normal, valueCol, TextAlignmentOptions.Right);
        }

        private static Texture2D BuildProceduralBarcodeTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;

            Color[] pixels = new Color[width * height];
            Color white = new Color(0.985f, 0.975f, 0.955f, 1f);
            Color black = new Color(0.06f, 0.07f, 0.08f, 1f);

            bool[] cols = new bool[width];
            int x = 10;
            uint seed = 0x4082BEEF;
            while (x < width - 16)
            {
                seed = seed * 1664525u + 1013904223u;
                int barW = ((int)((seed >> 16) % 4) + 1) * 4;
                seed = seed * 1664525u + 1013904223u;
                int gapW = ((int)((seed >> 16) % 3) + 1) * 4;

                for (int b = 0; b < barW && x + b < width - 10; b++)
                    cols[x + b] = true;

                x += barW + gapW;
            }

            // Classic taller guard bars at ends & center
            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int cx = 0; cx < width; cx++)
                {
                    pixels[rowOffset + cx] = cols[cx] ? black : white;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D RenderUiToTexture(int width, int height, Action<RectTransform> buildUi)
        {
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 16, RenderTextureFormat.ARGB32);
            rt.Create();

            GameObject camGo = new GameObject("TempOffscreenUICam");
            camGo.transform.position = new Vector3(0f, 0f, -5000f);
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.orthographic = true;
            cam.orthographicSize = height * 0.5f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            cam.cullingMask = 1 << 5; // UI Layer
            cam.targetTexture = rt;
            cam.enabled = false;

            GameObject canvasGo = new GameObject("TempOffscreenCanvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.layer = 5;
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;

            RectTransform rootRt = canvasGo.GetComponent<RectTransform>();
            rootRt.sizeDelta = new Vector2(width, height);

            buildUi?.Invoke(rootRt);

            Canvas.ForceUpdateCanvases();
            cam.Render();

            RenderTexture prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply(true);
            tex.anisoLevel = 8;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            RenderTexture.active = prevActive;
            cam.targetTexture = null;
            DestroyImmediate(canvasGo);
            DestroyImmediate(camGo);
            RenderTexture.ReleaseTemporary(rt);

            return tex;
        }

        private static void AddUiSolid(Transform parent, Vector2 anchoredPos, Vector2 size, Color color)
        {
            GameObject go = new GameObject("Solid", typeof(RectTransform), typeof(Image));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = color;
        }

        private static void AddUiText(Transform parent, Vector2 anchoredPos, Vector2 size, string text, int fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
        }

        private static float EaseOutCubic(float u)
        {
            float inv = 1f - u;
            return 1f - inv * inv * inv;
        }

        private static float EaseInCubic(float u)
        {
            return u * u * u;
        }
    }
}
