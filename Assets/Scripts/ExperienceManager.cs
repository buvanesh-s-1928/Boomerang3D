using System;
using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BoomerangShop
{
    public enum ExperienceState
    {
        EnterShop = 0,
        PlaceOrder = 1,
        MeetTheMachine = 2,
        ExplodedExplain = 3,
        LiveBilling = 4,
        CheckoutAndMore = 5,
        Complete = 6
    }

    /// <summary>
    /// Coordinates the 7-stage Boomerang Ice Cream Shop experience, Cinemachine 3 camera
    /// transitions, ChillX hardware choreography, cursor-lock rules, and debug hotkeys (1-7).
    /// </summary>
    public class ExperienceManager : MonoBehaviour
    {
        private const int ActiveCameraPriority = 20;
        private const int InactiveCameraPriority = 0;
        private const float CupTareGrams = 18f;

        private static readonly MenuItemOption[] MenuItems =
        {
            new MenuItemOption { name = "Vanilla Classic", singlePriceInr = 54, singleNetGrams = 60f, scoopColor = new Color(0.98f, 0.94f, 0.80f, 1f), drizzleColor = new Color(0.92f, 0.78f, 0.45f, 1f) },
            new MenuItemOption { name = "Caramel Sundae", singlePriceInr = 102, singleNetGrams = 110f, scoopColor = new Color(0.92f, 0.72f, 0.42f, 1f), drizzleColor = new Color(0.70f, 0.36f, 0.10f, 1f) },
            new MenuItemOption { name = "Nutty Crunch", singlePriceInr = 126, singleNetGrams = 135f, scoopColor = new Color(0.76f, 0.56f, 0.36f, 1f), drizzleColor = new Color(0.45f, 0.25f, 0.12f, 1f) },
            new MenuItemOption { name = "Jelly Jellos", singlePriceInr = 144, singleNetGrams = 155f, scoopColor = new Color(0.95f, 0.40f, 0.56f, 1f), drizzleColor = new Color(0.75f, 0.12f, 0.28f, 1f) },
            new MenuItemOption { name = "Hot Fudge Nut Sundae", singlePriceInr = 192, singleNetGrams = 205f, scoopColor = new Color(0.44f, 0.24f, 0.15f, 1f), drizzleColor = new Color(0.18f, 0.08f, 0.05f, 1f) }
        };

        [Header("State")]
        [SerializeField] private ExperienceState initialState = ExperienceState.EnterShop;
        [SerializeField] private bool playOpeningCutsceneOnStart = true;
        [SerializeField] private bool logStateTransitions = true;

        [Header("Core References")]
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private ExplodedOrbitController explodedOrbitController;
        [SerializeField] private ChillXMachineController chillX;
        [SerializeField] private ShopHUDController hudController;
        [SerializeField] private CinematicPostController cinematicPost;
        [SerializeField] private ChillXAudioSynth audioSynth;
        [SerializeField] private ChillXCinemaDirector cinemaDirector;
        [SerializeField] private ChillXPaymentAndReceiptSequence paymentReceiptSequence;
        [SerializeField] private CityCutsceneDirector cityCutsceneDirector;

        [Header("Counter Zone")]
        [SerializeField] private Vector3 counterZoneCenter = new Vector3(0.25f, 1.0f, 0.10f);
        [SerializeField] private Vector3 counterZoneExtents = new Vector3(2.05f, 1.4f, 0.90f);
        [SerializeField] private Vector3 counterCupSpot = new Vector3(1.42f, 0.900f, 0.98f);
        [SerializeField] private Vector3 shopSpawnPos = new Vector3(-2.30f, 0.0f, -5.20f);
        [SerializeField] private float shopSpawnYaw = 18f;

        [Header("Cinemachine 3 Cameras")]
        [SerializeField] private CinemachineCamera playerFirstPersonCamera;
        [SerializeField] private CinemachineCamera counterOrderingCamera;
        [SerializeField] private CinemachineCamera machineHeroCamera;
        [SerializeField] private CinemachineCamera explodedInspectionCamera;
        [SerializeField] private CinemachineCamera posBillingCamera;

        [Header("Optional HUD")]
        [SerializeField] private TMP_Text stateHudText;

        private GameObject _activeCup;
        private int _selectedMenuIndex;
        private bool _doubleScoop;
        private bool _wasInCounterZone;
        private bool _liveBillingLocked;
        private bool _autoAdvancePaused;
        private float _autoAdvanceTimer;
        private bool _upiPaid;
        private bool _paymentAnimating;
        private bool _receiptInspectActive;
        private bool _ownerAnalyticsOpen;
        private bool _freeRoamUnlockedAfterComplete;
        private bool _inCityCutscene;
        private string _activeFaultText;
        private int _orderCounter = 4082;
        private Coroutine _stageRoutine;

        public ExperienceState CurrentState { get; private set; }
        public event Action<ExperienceState, ExperienceState> StateChanged;

        private void Awake()
        {
            ResolveSceneReferences();
            if (hudController != null)
            {
                hudController.EnsureBuilt(stateHudText, MenuItems);
                BindHudEvents();
            }
        }

        private void Start()
        {
            SetState(initialState, forceNotify: true);
            if (playOpeningCutsceneOnStart && initialState == ExperienceState.EnterShop && cityCutsceneDirector != null)
            {
                BeginOpeningCityCutscene();
            }
        }

        private void Update()
        {
            HandleDebugHotkeys();
            UpdateStateSpecificLogic();
        }

        /// <summary>
        /// Transitions cleanly to the target experience state, orchestrating cameras,
        /// cursor-lock rules, ChillX animations, and HUD state.
        /// </summary>
        public void SetState(ExperienceState newState, bool forceNotify = false)
        {
            if (!forceNotify && newState == CurrentState)
                return;

            StopActiveStageRoutine();

            ExperienceState previous = CurrentState;
            CurrentState = newState;
            _freeRoamUnlockedAfterComplete = false;

            if (chillX != null && newState != ExperienceState.ExplodedExplain)
                chillX.ClearTourStopHighlight();

            if (_inCityCutscene)
            {
                _inCityCutscene = false;
                cityCutsceneDirector?.StopAllCutscenes();
            }
            if (previous == ExperienceState.Complete && newState != ExperienceState.Complete)
                cityCutsceneDirector?.StopAllCutscenes();

            if (previous == ExperienceState.ExplodedExplain && newState != ExperienceState.ExplodedExplain && cinemaDirector != null)
                cinemaDirector.EndCinemaSequence();

            if (previous == ExperienceState.CheckoutAndMore && newState != ExperienceState.CheckoutAndMore)
            {
                paymentReceiptSequence?.ResetAll();
                _paymentAnimating = false;
                _receiptInspectActive = false;
            }

            ApplyCameraForState(newState);
            ApplyControlsForState(newState);
            EnterStateBehavior(newState);
            UpdateHud(newState);

            if (logStateTransitions)
                Debug.Log($"[ExperienceManager] State: {previous} -> {newState}");

            StateChanged?.Invoke(previous, newState);
        }

        private void ResolveSceneReferences()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<FirstPersonController>();
            if (explodedOrbitController == null)
                explodedOrbitController = FindAnyObjectByType<ExplodedOrbitController>();
            if (chillX == null)
                chillX = FindAnyObjectByType<ChillXMachineController>();
            if (cinematicPost == null)
            {
                cinematicPost = FindAnyObjectByType<CinematicPostController>();
                if (cinematicPost == null)
                    cinematicPost = gameObject.AddComponent<CinematicPostController>();
            }
            if (audioSynth == null)
            {
                audioSynth = FindAnyObjectByType<ChillXAudioSynth>();
                if (audioSynth == null)
                    audioSynth = gameObject.AddComponent<ChillXAudioSynth>();
            }
            if (cinemaDirector == null)
            {
                cinemaDirector = FindAnyObjectByType<ChillXCinemaDirector>();
                if (cinemaDirector == null)
                    cinemaDirector = gameObject.AddComponent<ChillXCinemaDirector>();
            }
            if (paymentReceiptSequence == null)
            {
                paymentReceiptSequence = FindAnyObjectByType<ChillXPaymentAndReceiptSequence>();
                if (paymentReceiptSequence == null && chillX != null)
                    paymentReceiptSequence = chillX.gameObject.AddComponent<ChillXPaymentAndReceiptSequence>();
            }
            if (cityCutsceneDirector == null)
            {
                cityCutsceneDirector = FindAnyObjectByType<CityCutsceneDirector>();
                if (cityCutsceneDirector == null)
                    cityCutsceneDirector = gameObject.AddComponent<CityCutsceneDirector>();
            }
            if (hudController == null)
            {
                var canvasGo = GameObject.Find("Shop_HUD_Canvas");
                if (canvasGo != null)
                {
                    hudController = canvasGo.GetComponent<ShopHUDController>();
                    if (hudController == null)
                        hudController = canvasGo.AddComponent<ShopHUDController>();
                }
            }
        }

        private void BindHudEvents()
        {
            hudController.FlavorSelected += idx =>
            {
                _selectedMenuIndex = Mathf.Clamp(idx, 0, MenuItems.Length - 1);
                hudController.UpdateOrderSelection(MenuItems, _selectedMenuIndex, _doubleScoop);
            };
            hudController.ScoopSizeChanged += isDouble =>
            {
                _doubleScoop = isDouble;
                hudController.UpdateOrderSelection(MenuItems, _selectedMenuIndex, _doubleScoop);
            };
            hudController.ConfirmOrderClicked += () =>
            {
                SpawnOrReplaceOrderCup();
                SetState(ExperienceState.MeetTheMachine);
                StartCoroutine(AnimateCupServeDropRoutine());
            };
            hudController.AskHowItWorksClicked += () => SetState(ExperienceState.ExplodedExplain);
            hudController.ProceedStraightBillingClicked += () => SetState(ExperienceState.LiveBilling);

            hudController.ExplodeSliderChanged += val =>
            {
                if (chillX != null) chillX.SetExplodeAmount(val);
                hudController.SyncExplodeSlider(val);
            };
            hudController.XRayToggled += enabled =>
            {
                if (chillX != null) chillX.SetXRayMode(enabled);
                hudController.SyncXRayToggles(enabled);
                if (CurrentState == ExperienceState.LiveBilling && _liveBillingLocked)
                    _autoAdvancePaused = true;
            };
            hudController.CinemaPlayPauseClicked += () =>
            {
                if (cinemaDirector != null)
                {
                    cinemaDirector.TogglePlayPause();
                    hudController.SetCinemaPaused(cinemaDirector.IsPaused);
                }
            };
            hudController.PrevShotClicked += () =>
            {
                cinemaDirector?.StepShot(-1);
                hudController.SetCinemaPaused(false);
            };
            hudController.NextShotClicked += () =>
            {
                cinemaDirector?.StepShot(+1);
                hudController.SetCinemaPaused(false);
            };
            hudController.FreeInspectToggled += enabled =>
            {
                cinemaDirector?.SetFreeInspectMode(enabled);
                hudController.SetCinemaFreeInspectUI(enabled);
                if (chillX != null) hudController.SyncXRayToggles(chillX.IsXRayMode);
            };

            if (cinemaDirector != null)
            {
                cinemaDirector.ShotProgressUpdated += (idx, spec, t) =>
                {
                    if (CurrentState == ExperienceState.ExplodedExplain && !cinemaDirector.IsFreeInspect)
                        hudController.UpdateCinemaLowerThird(spec, t);
                };
                cinemaDirector.ShotChanged += (idx, spec) =>
                {
                    if (CurrentState == ExperienceState.ExplodedExplain)
                        hudController.UpdateCinemaLowerThird(spec, 0f);
                };
                cinemaDirector.SequenceCompleted += () =>
                {
                    if (CurrentState == ExperienceState.ExplodedExplain)
                        hudController.SetCinemaPaused(true);
                };
            }
            hudController.ProceedToCheckoutClicked += () => SetState(ExperienceState.CheckoutAndMore);

            hudController.ScanQrClicked += () => HandleStartPayment(useNfcTap: false);
            hudController.TapNfcClicked += () => HandleStartPayment(useNfcTap: true);
            hudController.TakeReceiptClicked += HandleTakeReceiptAndComplete;
            hudController.SimulateHandOnScaleClicked += HandleSimulateHandOnScale;
            hudController.SimulateWrongItemClicked += HandleSimulateWrongItem;
            hudController.ClearFaultClicked += HandleClearFault;
            hudController.AnalyticsViewToggled += HandleAnalyticsToggled;
            hudController.SkipCutsceneClicked += () => cityCutsceneDirector?.SkipArrivalCutscene();
            hudController.ReplayCutsceneClicked += BeginOpeningCityCutscene;
            hudController.FreeRoamClicked += HandleFreeRoamAfterComplete;
            hudController.ReplayDemoClicked += HandleReplayDemo;

            if (cityCutsceneDirector != null)
            {
                cityCutsceneDirector.SubtitleUpdated += (eyebrow, title) =>
                {
                    if (_inCityCutscene)
                        hudController?.SetCutsceneOverlay(true, eyebrow, title);
                };
                cityCutsceneDirector.ArrivalCompleted += FinishOpeningCityCutscene;
            }
        }

        private void BeginOpeningCityCutscene()
        {
            if (cityCutsceneDirector == null)
                return;

            StopActiveStageRoutine();
            cityCutsceneDirector.StopAllCutscenes();

            if (CurrentState != ExperienceState.EnterShop)
                SetState(ExperienceState.EnterShop, forceNotify: false);

            _inCityCutscene = true;
            if (playerController != null)
            {
                playerController.ResetPose(shopSpawnPos, shopSpawnYaw, 0f);
                playerController.SetWalkthroughEnabled(false);
            }
            cityCutsceneDirector.BeginArrivalCutscene();
        }

        private void FinishOpeningCityCutscene()
        {
            _inCityCutscene = false;
            hudController?.SetCutsceneOverlay(false);
            ApplyControlsForState(CurrentState);
            UpdateHud(CurrentState);
        }

        private void HandleDebugHotkeys()
        {
            var kb = Keyboard.current;
            if (kb == null)
                return;

            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)
                SetState(ExperienceState.EnterShop);
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)
                SetState(ExperienceState.PlaceOrder);
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame)
                SetState(ExperienceState.MeetTheMachine);
            else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame)
                SetState(ExperienceState.ExplodedExplain);
            else if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame)
                SetState(ExperienceState.LiveBilling);
            else if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame)
                SetState(ExperienceState.CheckoutAndMore);
            else if (kb.digit7Key.wasPressedThisFrame || kb.numpad7Key.wasPressedThisFrame)
                SetState(ExperienceState.Complete);
            else if (kb.spaceKey.wasPressedThisFrame && _inCityCutscene)
                cityCutsceneDirector?.SkipArrivalCutscene();
            else if (kb.cKey.wasPressedThisFrame && (CurrentState == ExperienceState.EnterShop || CurrentState == ExperienceState.Complete))
                BeginOpeningCityCutscene();
            else if (kb.hKey.wasPressedThisFrame)
                hudController?.ToggleJumpHint();
        }

        private void UpdateStateSpecificLogic()
        {
            if (CurrentState == ExperienceState.EnterShop && playerController != null)
            {
                Vector3 p = playerController.transform.position;
                Vector3 d = p - counterZoneCenter;
                bool inZone = Mathf.Abs(d.x) <= counterZoneExtents.x
                           && Mathf.Abs(d.y) <= counterZoneExtents.y
                           && Mathf.Abs(d.z) <= counterZoneExtents.z;

                bool nearForKey = inZone || Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(counterZoneCenter.x, 0f, counterZoneCenter.z)) <= 3.0f;
                hudController?.UpdateEnterPrompt(nearForKey);

                if (!_wasInCounterZone && inZone)
                {
                    _wasInCounterZone = true;
                    SetState(ExperienceState.PlaceOrder);
                    return;
                }
                _wasInCounterZone = inZone;

                var kb = Keyboard.current;
                if (nearForKey && kb != null && kb.eKey.wasPressedThisFrame)
                    SetState(ExperienceState.PlaceOrder);
            }
            else if (CurrentState == ExperienceState.ExplodedExplain && chillX != null && hudController != null)
            {
                hudController.SyncExplodeSlider(chillX.ExplodeAmount);
            }
            else if (CurrentState == ExperienceState.LiveBilling && _liveBillingLocked && !_autoAdvancePaused)
            {
                _autoAdvanceTimer -= Time.deltaTime;
                var item = GetSelectedMenuItem();
                float netG = GetOrderedNetGrams();
                int price = GetOrderedPriceInr();
                hudController?.UpdateLiveBillingCard(
                    $"<b>{item.name}</b> locked ({netG:F0}g net  •  <b>₹{price}</b>)\nStatus LED: <color=#70FFB8>Emerald Green</color>",
                    true, Mathf.Max(0f, _autoAdvanceTimer));

                if (_autoAdvanceTimer <= 0f)
                    SetState(ExperienceState.CheckoutAndMore);
            }
        }

        private void ApplyCameraForState(ExperienceState state)
        {
            CinemachineCamera targetCamera = state switch
            {
                ExperienceState.EnterShop => playerFirstPersonCamera,
                ExperienceState.PlaceOrder => counterOrderingCamera,
                ExperienceState.MeetTheMachine => machineHeroCamera,
                ExperienceState.ExplodedExplain => explodedInspectionCamera,
                ExperienceState.LiveBilling => machineHeroCamera,
                ExperienceState.CheckoutAndMore => posBillingCamera,
                ExperienceState.Complete => machineHeroCamera,
                _ => playerFirstPersonCamera
            };

            SetPriority(playerFirstPersonCamera, targetCamera == playerFirstPersonCamera);
            SetPriority(counterOrderingCamera, targetCamera == counterOrderingCamera);
            SetPriority(machineHeroCamera, targetCamera == machineHeroCamera);
            SetPriority(explodedInspectionCamera, targetCamera == explodedInspectionCamera);
            SetPriority(posBillingCamera, targetCamera == posBillingCamera);
        }

        private static void SetPriority(CinemachineCamera cam, bool active)
        {
            if (cam == null)
                return;
            cam.Priority.Value = active ? ActiveCameraPriority : InactiveCameraPriority;
        }

        private void ApplyControlsForState(ExperienceState state)
        {
            // Lock cursor strictly during First-Person walking; unlocked for all UI/orbit stages
            bool walkthroughActive = state == ExperienceState.EnterShop;
            if (playerController != null)
                playerController.SetWalkthroughEnabled(walkthroughActive);

            // Orbit controller stays off during scripted cinema shots until Free 360 Inspect is toggled on
            if (explodedOrbitController != null && state != ExperienceState.ExplodedExplain)
                explodedOrbitController.SetOrbitEnabled(false, resetAngle: false);
        }

        private void EnterStateBehavior(ExperienceState state)
        {
            switch (state)
            {
                case ExperienceState.EnterShop:
                    cinematicPost?.ClearDepthOfField();
                    if (playerController != null)
                    {
                        Vector3 p = playerController.transform.position;
                        Vector3 d = p - counterZoneCenter;
                        _wasInCounterZone = Mathf.Abs(d.x) <= counterZoneExtents.x && Mathf.Abs(d.z) <= counterZoneExtents.z;
                    }
                    if (chillX != null)
                    {
                        chillX.SetScanBeamActive(false);
                        chillX.SetExploded(false);
                        chillX.SetStatusLED(ChillXMachineController.StatusCyan, false);
                        chillX.SetPOSScreen(POSScreenMode.WelcomeReady);
                    }
                    break;

                case ExperienceState.PlaceOrder:
                    cinematicPost?.ClearDepthOfField();
                    if (chillX != null)
                    {
                        chillX.SetScanBeamActive(false);
                        chillX.SetExploded(false);
                    }
                    hudController?.UpdateOrderSelection(MenuItems, _selectedMenuIndex, _doubleScoop);
                    break;

                case ExperienceState.MeetTheMachine:
                    EnsureCupSpawnedBesideMachine();
                    if (chillX != null)
                    {
                        cinematicPost?.SetFocusTarget(chillX.transform, 4.0f, new Vector3(0f, 0.19f, 0f));
                        chillX.SetExploded(false);
                        chillX.SetScanBeamActive(false);
                        chillX.SetStatusLED(ChillXMachineController.StatusSoftWhite, false);
                        chillX.SetPOSScreen(POSScreenMode.WelcomeReady);
                    }
                    break;

                case ExperienceState.ExplodedExplain:
                    if (cinemaDirector != null)
                        cinemaDirector.BeginCinemaSequence();
                    hudController?.SyncXRayToggles(chillX != null && chillX.IsXRayMode);
                    break;

                case ExperienceState.LiveBilling:
                    EnsureCupSpawnedBesideMachine();
                    if (chillX != null)
                        cinematicPost?.SetFocusTarget(chillX.WeighingPlatterTransform != null ? chillX.WeighingPlatterTransform : chillX.transform, 3.8f);
                    _stageRoutine = StartCoroutine(RunLiveBillingSequence());
                    break;

                case ExperienceState.CheckoutAndMore:
                    EnsureCupSeatedOnPlatterInstant();
                    _upiPaid = false;
                    _paymentAnimating = false;
                    _receiptInspectActive = false;
                    _ownerAnalyticsOpen = false;
                    _activeFaultText = null;
                    paymentReceiptSequence?.ResetAll();
                    if (chillX != null)
                    {
                        cinematicPost?.SetFocusTarget(chillX.PosScreenTransform != null ? chillX.PosScreenTransform : chillX.transform, 5.4f, new Vector3(0f, -0.06f, 0f));
                        chillX.SetExploded(false);
                        chillX.ResetReceipt();
                        chillX.SetScanBeamActive(false);
                        float netG = GetOrderedNetGrams();
                        int price = GetOrderedPriceInr();
                        var item = GetSelectedMenuItem();
                        chillX.SetVisionClassification(item.name, 98.6f);
                        chillX.SetTelemetryDisplay(netG + CupTareGrams, CupTareGrams, netG, price, true, true);
                        chillX.SetWeightStabilization(1f, true);
                        chillX.SetPOSPaidState(false, price);
                        chillX.SetStatusLED(ChillXMachineController.StatusEmerald, false);
                        chillX.SetPOSScreen(POSScreenMode.UpiQrPayment);
                        chillX.UpdateOwnerAnalytics(item.name, netG);
                        hudController?.UpdateCheckoutState(false, false, false, false, null, item.name, netG, price);
                    }
                    break;

                case ExperienceState.Complete:
                    if (chillX != null)
                        cinematicPost?.SetFocusTarget(chillX.WeighingPlatterTransform != null ? chillX.WeighingPlatterTransform : chillX.transform, 4.2f);
                    _stageRoutine = StartCoroutine(RunCompleteSequence());
                    break;
            }
        }

        private IEnumerator RunLiveBillingSequence()
        {
            _liveBillingLocked = false;
            _autoAdvancePaused = false;
            _autoAdvanceTimer = 2.0f;

            var item = GetSelectedMenuItem();
            float netGrams = GetOrderedNetGrams();
            float grossGrams = netGrams + CupTareGrams;
            int totalInr = GetOrderedPriceInr();

            hudController?.SyncXRayToggles(chillX != null && chillX.IsXRayMode);
            hudController?.UpdateLiveBillingCard($"Moving <b>{item.name}</b> cup onto ChillX platter...", false, 0f);

            if (chillX != null)
            {
                chillX.SetExploded(false);
                chillX.SetStatusLED(ChillXMachineController.StatusSoftWhite, false);
                chillX.SetPOSScreen(POSScreenMode.LiveWeighing);
                chillX.SetVisionClassification(item.name, 98.6f);
                chillX.SetWeightStabilization(0f, false);
                chillX.SetTelemetryDisplay(0f, CupTareGrams, 0f, 0, false, false);
            }

            // Wait briefly if machine was heavily exploded
            yield return new WaitForSeconds(0.25f);

            // Smoothly arc cup from counter onto Weighing_Platter
            if (_activeCup != null && chillX != null)
            {
                _activeCup.transform.SetParent(null, true);
                Vector3 startPos = _activeCup.transform.position;
                Vector3 endPos = chillX.PlatterSurfaceWorldPos;
                float moveDur = 0.65f;
                float elapsed = 0f;
                while (elapsed < moveDur)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / moveDur));
                    Vector3 pos = Vector3.Lerp(startPos, endPos, u);
                    pos.y += Mathf.Sin(u * Mathf.PI) * 0.11f;
                    _activeCup.transform.position = pos;
                    yield return null;
                }
                _activeCup.transform.position = endPos;
                if (chillX.WeighingPlatterTransform != null)
                    _activeCup.transform.SetParent(chillX.WeighingPlatterTransform, true);
            }

            // Platter depress + Cyan scan beam + animated live weight stabilization curve
            if (chillX != null)
            {
                chillX.TriggerPlatterWeigh(grossGrams);
                chillX.SetStatusLED(ChillXMachineController.StatusCyan, true);
                chillX.SetScanBeamActive(true);
                chillX.SetTelemetryDisplay(grossGrams, 0f, 0f, 0, false, false);
            }

            hudController?.UpdateLiveBillingCard(
                $"AI Vision: <b>{item.name}</b> (98.6%)  •  Gross: <b>{grossGrams:F1}g</b>\nApplying Cup Tare (-18g)...",
                false, 0f);

            float settleDur = 0.70f;
            float settleElapsed = 0f;
            while (settleElapsed < settleDur)
            {
                settleElapsed += Time.deltaTime;
                float u = Mathf.Clamp01(settleElapsed / settleDur);
                chillX?.SetWeightStabilization(u * 0.80f, false);
                yield return null;
            }

            // Step 2: Cup Tare -18g -> Net g + Ticking INR price + Emerald lock curve
            float tickDur = 0.85f;
            float t = 0f;
            while (t < tickDur)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / tickDur));
                int tickedInr = Mathf.RoundToInt(Mathf.Lerp(0f, totalInr, u));
                float tickedNet = Mathf.Lerp(0f, netGrams, u);
                chillX?.SetWeightStabilization(Mathf.Lerp(0.80f, 1f, u), false);
                chillX?.SetTelemetryDisplay(grossGrams, CupTareGrams, tickedNet, tickedInr, true, true);
                hudController?.UpdateLiveBillingCard(
                    $"Gross {grossGrams:F0}g  −  Cup Tare {CupTareGrams:F0}g  =  Net <b>{tickedNet:F0}g</b>  •  <b>₹{tickedInr}</b>",
                    false, 0f);
                yield return null;
            }

            chillX?.SetWeightStabilization(1f, true);
            chillX?.SetTelemetryDisplay(grossGrams, CupTareGrams, netGrams, totalInr, true, true);
            chillX?.SetStatusLED(ChillXMachineController.StatusEmerald, false);

            _liveBillingLocked = true;
            hudController?.UpdateLiveBillingCard(
                $"<b>{item.name}</b> locked ({netGrams:F0}g net  •  <b>₹{totalInr}</b>)\nStatus LED: <color=#70FFB8>Emerald Green</color>",
                true, _autoAdvanceTimer);
        }

        private IEnumerator RunCompleteSequence()
        {
            if (chillX != null)
                chillX.SetScanBeamActive(false);

            // Lift cup smoothly off Weighing_Platter back onto takeaway spot
            if (_activeCup != null)
            {
                _activeCup.transform.SetParent(null, true);
                Vector3 startPos = _activeCup.transform.position;
                Vector3 endPos = counterCupSpot;
                float dur = 0.55f;
                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                    Vector3 pos = Vector3.Lerp(startPos, endPos, u);
                    pos.y += Mathf.Sin(u * Mathf.PI) * 0.12f;
                    _activeCup.transform.position = pos;
                    yield return null;
                }
                _activeCup.transform.position = endPos;
            }

            if (chillX != null)
            {
                chillX.TriggerUVSanitizeSweep();
                chillX.SetTelemetryDisplay(0f, CupTareGrams, 0f, 0, true, false);
                chillX.SetPOSScreen(POSScreenMode.WelcomeReady);
                chillX.SetStatusLED(ChillXMachineController.StatusSoftWhite, false);
            }

            yield return new WaitForSeconds(0.95f);
            if (CurrentState == ExperienceState.Complete && !_freeRoamUnlockedAfterComplete)
                cityCutsceneDirector?.BeginFinaleCutscene();
        }

        private IEnumerator AnimateCupServeDropRoutine()
        {
            if (_activeCup == null) yield break;
            Vector3 endPos = counterCupSpot;
            Vector3 startPos = endPos + new Vector3(0.28f, 0.22f, 0.22f);
            _activeCup.transform.position = startPos;
            _activeCup.transform.localScale = Vector3.one * 0.72f;
            float dur = 0.65f;
            float t = 0f;
            while (t < dur && _activeCup != null)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                Vector3 pos = Vector3.Lerp(startPos, endPos, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * 0.08f;
                _activeCup.transform.position = pos;
                _activeCup.transform.localScale = Vector3.Lerp(Vector3.one * 0.72f, Vector3.one, u);
                yield return null;
            }
            if (_activeCup != null)
            {
                _activeCup.transform.position = endPos;
                _activeCup.transform.localScale = Vector3.one;
            }
        }

        private void HandleStartPayment(bool useNfcTap)
        {
            if (_upiPaid || _paymentAnimating)
                return;

            _upiPaid = true;
            _paymentAnimating = true;
            _receiptInspectActive = false;
            _ownerAnalyticsOpen = false;
            _activeFaultText = null;

            var item = GetSelectedMenuItem();
            float netG = GetOrderedNetGrams();
            int price = GetOrderedPriceInr();
            string orderId = $"#CHX-{_orderCounter}";
            _orderCounter++;

            if (chillX != null)
            {
                chillX.SetStatusLED(ChillXMachineController.StatusCyan, false);
                chillX.SetVisionClassification(item.name, 98.6f);
                chillX.SetPOSScreen(POSScreenMode.UpiQrPayment);
                chillX.UpdateReceiptBill(item.name + (_doubleScoop ? " x2" : ""), netG, price);
                chillX.UpdateOwnerAnalytics(item.name, netG, ordersDelta: 1, revenueDeltaInr: price);
            }

            hudController?.UpdateCheckoutState(_upiPaid, _paymentAnimating, _receiptInspectActive, _ownerAnalyticsOpen, null, item.name, netG, price);

            var data = new ChillXPaymentAndReceiptSequence.ReceiptData
            {
                OrderId = orderId,
                FlavorName = item.name,
                ScoopSize = _doubleScoop ? "Double" : "Single",
                GrossGrams = netG + CupTareGrams,
                TareGrams = CupTareGrams,
                NetGrams = netG,
                ConfidencePct = 98.6f,
                TotalInr = price,
                PaymentMethod = useNfcTap ? "NFC Tap (UPI)" : "UPI QR Scan",
                UpiRef = "632819402811"
            };

            if (paymentReceiptSequence != null)
            {
                paymentReceiptSequence.StartPaymentAndReceiptFlow(
                    useNfcTap,
                    data,
                    onPaymentConfirmed: null,
                    onReceiptReadyForAction: () =>
                    {
                        _paymentAnimating = false;
                        _receiptInspectActive = true;
                        hudController?.UpdateCheckoutState(_upiPaid, _paymentAnimating, _receiptInspectActive, _ownerAnalyticsOpen, null, item.name, netG, price);
                    });
            }
            else
            {
                _paymentAnimating = false;
                _receiptInspectActive = true;
                hudController?.UpdateCheckoutState(_upiPaid, _paymentAnimating, _receiptInspectActive, _ownerAnalyticsOpen, null, item.name, netG, price);
            }
        }

        private void HandleTakeReceiptAndComplete()
        {
            if (_paymentAnimating)
                return;

            _receiptInspectActive = false;
            _ownerAnalyticsOpen = false;
            var item = GetSelectedMenuItem();
            float netG = GetOrderedNetGrams();
            int price = GetOrderedPriceInr();
            hudController?.UpdateCheckoutState(_upiPaid, true, false, false, null, item.name, netG, price);

            if (paymentReceiptSequence != null)
            {
                StartCoroutine(paymentReceiptSequence.PlayTakeReceiptExitRoutine(() =>
                {
                    SetState(ExperienceState.Complete);
                }));
            }
            else
            {
                SetState(ExperienceState.Complete);
            }
        }

        private void HandleSimulateHandOnScale()
        {
            if (_paymentAnimating || _receiptInspectActive)
                return;

            var item = GetSelectedMenuItem();
            float netG = GetOrderedNetGrams();
            int price = GetOrderedPriceInr();
            _activeFaultText = "HAND ON SCALE: Unstable weight spike detected (Amber LED)";

            if (chillX != null)
            {
                chillX.SetStatusLED(new Color(1.0f, 0.62f, 0.06f, 1f), true);
                chillX.SetFaultMessage("WARN-LOAD-02", "Unstable Weight / Hand on Scale\nRemove Hand to Resume");
                chillX.SetPOSScreen(POSScreenMode.FaultAlert);
            }
            hudController?.UpdateCheckoutState(_upiPaid, _paymentAnimating, _receiptInspectActive, false, _activeFaultText, item.name, netG, price);
        }

        private void HandleSimulateWrongItem()
        {
            if (_paymentAnimating || _receiptInspectActive)
                return;

            var item = GetSelectedMenuItem();
            float netG = GetOrderedNetGrams();
            int price = GetOrderedPriceInr();
            _activeFaultText = "MISMATCH ALERT: Low AI confidence (41.2%) — Staff Override";

            if (chillX != null)
            {
                chillX.SetStatusLED(ChillXMachineController.StatusFault, true);
                chillX.SetVisionClassification("Unknown Item?", 41.2f);
                chillX.SetFaultMessage("ERR-VIS-09", "Wrong Item / Low Confidence (41%)\nStaff Override Required");
                chillX.SetPOSScreen(POSScreenMode.FaultAlert);
            }
            hudController?.UpdateCheckoutState(_upiPaid, _paymentAnimating, _receiptInspectActive, false, _activeFaultText, item.name, netG, price);
        }

        private void HandleClearFault()
        {
            if (_paymentAnimating || _receiptInspectActive)
                return;

            var item = GetSelectedMenuItem();
            float netG = GetOrderedNetGrams();
            int price = GetOrderedPriceInr();
            _activeFaultText = null;

            if (chillX != null)
            {
                chillX.SetStatusLED(ChillXMachineController.StatusEmerald, false);
                chillX.SetVisionClassification(item.name, 98.6f);
                chillX.SetPOSScreen(_ownerAnalyticsOpen ? POSScreenMode.OwnerAnalytics : POSScreenMode.UpiQrPayment);
            }
            hudController?.UpdateCheckoutState(_upiPaid, _paymentAnimating, _receiptInspectActive, _ownerAnalyticsOpen, null, item.name, netG, price);
        }

        private void HandleAnalyticsToggled(bool enabled)
        {
            _ownerAnalyticsOpen = enabled;
            var item = GetSelectedMenuItem();
            float netG = GetOrderedNetGrams();
            int price = GetOrderedPriceInr();

            if (chillX != null && !_receiptInspectActive)
            {
                chillX.UpdateOwnerAnalytics(item.name, netG);
                chillX.SetPOSScreen(enabled ? POSScreenMode.OwnerAnalytics : POSScreenMode.UpiQrPayment);
            }
            else if (chillX != null)
            {
                chillX.UpdateOwnerAnalytics(item.name, netG);
            }
            hudController?.UpdateCheckoutState(_upiPaid, _paymentAnimating, _receiptInspectActive, _ownerAnalyticsOpen, _activeFaultText, item.name, netG, price);
        }

        private void HandleFreeRoamAfterComplete()
        {
            _freeRoamUnlockedAfterComplete = true;
            cityCutsceneDirector?.StopAllCutscenes();
            cinematicPost?.ClearDepthOfField();
            SetPriority(playerFirstPersonCamera, true);
            SetPriority(machineHeroCamera, false);
            if (playerController != null)
                playerController.SetWalkthroughEnabled(true);
            hudController?.ShowStage(ExperienceState.Complete, freeRoamCompleted: true);
            UpdateHud(ExperienceState.Complete);
        }

        private void HandleReplayDemo()
        {
            _inCityCutscene = false;
            cityCutsceneDirector?.StopAllCutscenes();
            _paymentAnimating = false;
            _receiptInspectActive = false;
            _upiPaid = false;
            _ownerAnalyticsOpen = false;
            paymentReceiptSequence?.ResetAll();
            cinematicPost?.ClearDepthOfField();
            if (_activeCup != null)
            {
                Destroy(_activeCup);
                _activeCup = null;
            }
            if (chillX != null)
            {
                chillX.ResetReceipt();
                chillX.SetPOSPaidState(false, 0);
                chillX.SetScanBeamActive(false);
                chillX.SetXRayMode(false);
                chillX.SetExploded(false);
            }
            if (playerController != null)
                playerController.ResetPose(shopSpawnPos, shopSpawnYaw, 0f);

            _wasInCounterZone = false;
            SetState(ExperienceState.EnterShop, forceNotify: true);
        }

        private void EnsureCupSpawnedBesideMachine()
        {
            if (_activeCup == null)
                SpawnOrReplaceOrderCup();
            else if (_activeCup.transform.parent != null)
            {
                _activeCup.transform.SetParent(null, true);
                _activeCup.transform.position = counterCupSpot;
            }
        }

        private void EnsureCupSeatedOnPlatterInstant()
        {
            EnsureCupSpawnedBesideMachine();
            if (_activeCup != null && chillX != null)
            {
                _activeCup.transform.SetParent(null, true);
                _activeCup.transform.position = chillX.PlatterSurfaceWorldPos;
                if (chillX.WeighingPlatterTransform != null)
                    _activeCup.transform.SetParent(chillX.WeighingPlatterTransform, true);
            }
        }

        private void SpawnOrReplaceOrderCup()
        {
            if (_activeCup != null)
                Destroy(_activeCup);

            var item = GetSelectedMenuItem();
            var cup = new GameObject("Boomerang_OrderCup");
            cup.transform.position = counterCupSpot;

            // Paper cup body (base rests at y=0)
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Cup_Body";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(cup.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.028f, 0f);
            body.transform.localScale = new Vector3(0.068f, 0.028f, 0.068f);
            ApplyUnlitOrLitColor(body.GetComponent<MeshRenderer>(), new Color(0.96f, 0.94f, 0.90f, 1f), 0.35f);

            // Boomerang navy accent sleeve
            var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.name = "Cup_BoomerangBand";
            Destroy(band.GetComponent<Collider>());
            band.transform.SetParent(cup.transform, false);
            band.transform.localPosition = new Vector3(0f, 0.030f, 0f);
            band.transform.localScale = new Vector3(0.070f, 0.011f, 0.070f);
            ApplyUnlitOrLitColor(band.GetComponent<MeshRenderer>(), new Color(0.08f, 0.14f, 0.28f, 1f), 0.4f);

            // Scoop 1
            var scoop1 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            scoop1.name = "Scoop_Primary";
            Destroy(scoop1.GetComponent<Collider>());
            scoop1.transform.SetParent(cup.transform, false);
            scoop1.transform.localPosition = new Vector3(0f, 0.064f, 0f);
            scoop1.transform.localScale = Vector3.one * 0.062f;
            ApplyUnlitOrLitColor(scoop1.GetComponent<MeshRenderer>(), item.scoopColor, 0.55f);

            float topY = 0.095f;
            if (_doubleScoop)
            {
                var scoop2 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                scoop2.name = "Scoop_Double";
                Destroy(scoop2.GetComponent<Collider>());
                scoop2.transform.SetParent(cup.transform, false);
                scoop2.transform.localPosition = new Vector3(0.004f, 0.102f, -0.003f);
                scoop2.transform.localScale = Vector3.one * 0.052f;
                ApplyUnlitOrLitColor(scoop2.GetComponent<MeshRenderer>(), item.scoopColor, 0.55f);
                topY = 0.128f;
            }

            // Topping drizzle / garnish cap
            var garnish = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            garnish.name = "Scoop_Garnish";
            Destroy(garnish.GetComponent<Collider>());
            garnish.transform.SetParent(cup.transform, false);
            garnish.transform.localPosition = new Vector3(0f, topY, 0f);
            garnish.transform.localScale = new Vector3(0.034f, 0.014f, 0.034f);
            ApplyUnlitOrLitColor(garnish.GetComponent<MeshRenderer>(), item.drizzleColor, 0.72f);

            _activeCup = cup;
        }

        private static void ApplyUnlitOrLitColor(MeshRenderer mr, Color c, float smoothness)
        {
            if (mr == null) return;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Smoothness", smoothness);
            mr.sharedMaterial = mat;
        }

        private MenuItemOption GetSelectedMenuItem() => MenuItems[Mathf.Clamp(_selectedMenuIndex, 0, MenuItems.Length - 1)];
        private float GetOrderedNetGrams() => GetSelectedMenuItem().singleNetGrams * (_doubleScoop ? 2f : 1f);
        private int GetOrderedPriceInr() => GetSelectedMenuItem().singlePriceInr * (_doubleScoop ? 2 : 1);

        private void StopActiveStageRoutine()
        {
            if (_stageRoutine != null)
            {
                StopCoroutine(_stageRoutine);
                _stageRoutine = null;
            }
        }

        private void UpdateHud(ExperienceState state)
        {
            hudController?.ShowStage(state, _freeRoamUnlockedAfterComplete);
        }
    }
}
