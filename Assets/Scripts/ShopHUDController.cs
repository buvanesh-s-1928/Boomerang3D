using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BoomerangShop
{
    [Serializable]
    public struct MenuItemOption
    {
        public string name;
        public int singlePriceInr;
        public float singleNetGrams;
        public Color scoopColor;
        public Color drizzleColor;
    }

    /// <summary>
    /// Modern frosted-obsidian glass HUD controller using UIThemeBuilder 9-slice rounded panels,
    /// top-center 7-dot chapter pill, toggleable hotkey corner hint, horizontal flavor carousel,
    /// and unscaled smooth alpha + slide reveals across all 7 stages.
    /// </summary>
    public class ShopHUDController : MonoBehaviour
    {
        private bool _built;
        private bool _hintsVisible = true;

        // Minimal top-center pill + corner hint
        private GameObject _topChapterPill;
        private TMP_Text _chapterLabelText;
        private readonly List<Image> _progressDots = new List<Image>();
        private GameObject _cornerHintPill;

        // Stage panels
        private GameObject _cutsceneOverlay;
        private TMP_Text _cutsceneEyebrowText;
        private TMP_Text _cutsceneTitleText;
        private GameObject _enterBanner;
        private TMP_Text _enterBannerText;
        private GameObject _placeOrderPanel;
        private GameObject _meetMachinePanel;
        private GameObject _explodedPanel;
        private GameObject _liveBillingPanel;
        private GameObject _checkoutPanel;
        private GameObject _completePanel;
        private GameObject _cornerXRayContainer;

        // PlaceOrder horizontal carousel controls
        private Button _singleScoopBtn;
        private Button _doubleScoopBtn;
        private Button _orderPrimaryBtn;
        private readonly List<Button> _flavorButtons = new List<Button>();
        private readonly List<GlassInteractiveMotion> _flavorMotions = new List<GlassInteractiveMotion>();
        private readonly List<TMP_Text> _flavorPriceTexts = new List<TMP_Text>();
        private TMP_Text _orderSummaryText;

        // Exploded / Cinema controls
        private RectTransform _letterboxTopBar;
        private RectTransform _letterboxBottomBar;
        private float _letterboxTarget;
        private float _letterboxProgress;
        private GameObject _lowerThirdCard;
        private TMP_Text _lowerThirdTitleText;
        private TMP_Text _lowerThirdSpecText;
        private Image _lowerThirdProgressFill;
        private Button _cinemaPlayPauseBtn;
        private TMP_Text _cinemaPlayPauseText;
        private Toggle _freeInspectToggle;
        private GameObject _freeInspectControlsCard;
        private Slider _explodeSlider;
        private TMP_Text _explodePctText;
        private Toggle _explodedXRayToggle;

        // LiveBilling controls
        private Toggle _cornerXRayToggle;
        private TMP_Text _liveBillingStatusText;
        private Button _liveProceedBtn;
        private TMP_Text _liveProceedBtnText;

        // Checkout & Receipt Inspection controls
        private GameObject _checkoutCard;
        private Button _scanQrBtn;
        private TMP_Text _scanQrBtnText;
        private Button _tapNfcBtn;
        private TMP_Text _tapNfcBtnText;
        private TMP_Text _checkoutStatusText;
        private Toggle _analyticsToggle;
        private GameObject _receiptInspectBar;
        private Toggle _inspectAnalyticsToggle;
        private Button _takeReceiptBtn;
        private GameObject _analyticsSideCard;
        private TMP_Text _analyticsSideText;

        // Callbacks
        public event Action<int> FlavorSelected;
        public event Action<bool> ScoopSizeChanged;
        public event Action ConfirmOrderClicked;
        public event Action AskHowItWorksClicked;
        public event Action ProceedStraightBillingClicked;
        public event Action<float> ExplodeSliderChanged;
        public event Action<bool> XRayToggled;
        public event Action CinemaPlayPauseClicked;
        public event Action PrevShotClicked;
        public event Action NextShotClicked;
        public event Action<bool> FreeInspectToggled;
        public event Action ProceedToCheckoutClicked;
        public event Action ScanQrClicked;
        public event Action TapNfcClicked;
        public event Action TakeReceiptClicked;
        public event Action SimulateHandOnScaleClicked;
        public event Action SimulateWrongItemClicked;
        public event Action ClearFaultClicked;
        public event Action<bool> AnalyticsViewToggled;
        public event Action SkipCutsceneClicked;
        public event Action ReplayCutsceneClicked;
        public event Action FreeRoamClicked;
        public event Action ReplayDemoClicked;

        private void Update()
        {
            // Animate 16:9 cinema letterbox bars smoothly in/out (7% top and bottom)
            if (_letterboxTopBar != null && _letterboxBottomBar != null)
            {
                if (!Mathf.Approximately(_letterboxProgress, _letterboxTarget))
                {
                    _letterboxProgress = Mathf.MoveTowards(_letterboxProgress, _letterboxTarget, Time.unscaledDeltaTime * 2.4f);
                    float s = Mathf.SmoothStep(0f, 1f, _letterboxProgress);
                    _letterboxTopBar.anchorMin = new Vector2(0f, Mathf.Lerp(1f, 0.93f, s));
                    _letterboxTopBar.anchorMax = new Vector2(1f, 1f);
                    _letterboxBottomBar.anchorMin = new Vector2(0f, 0f);
                    _letterboxBottomBar.anchorMax = new Vector2(1f, Mathf.Lerp(0f, 0.07f, s));

                    bool visible = s > 0.005f;
                    _letterboxTopBar.gameObject.SetActive(visible);
                    _letterboxBottomBar.gameObject.SetActive(visible);
                }
            }

            // Subtle breathing scale accent on PlaceOrder primary CTA when visible
            if (_orderPrimaryBtn != null && _placeOrderPanel != null && _placeOrderPanel.activeInHierarchy)
            {
                float pulse = 1f + 0.014f * Mathf.Sin(Time.unscaledTime * 3.2f);
                var border = _orderPrimaryBtn.transform.Find("ButtonBorder")?.GetComponent<Image>();
                if (border != null)
                    border.color = Color.Lerp(UIThemeBuilder.HairlineBorder, UIThemeBuilder.WarmGold, 0.45f + 0.35f * Mathf.Sin(Time.unscaledTime * 3.2f));
                if (_orderPrimaryBtn.transform.localScale.x <= 1.02f)
                    _orderPrimaryBtn.transform.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        public void EnsureBuilt(TMP_Text legacyStateHudText, MenuItemOption[] menuOptions)
        {
            if (_built)
                return;

            // Hide legacy prototype top-left debug banner cleanly
            var oldPanel = transform.Find("StateHudPanel");
            if (oldPanel != null)
                oldPanel.gameObject.SetActive(false);

            BuildTopChapterPill();
            BuildCornerJumpHint();
            BuildCutsceneOverlay();
            BuildEnterShopBanner();
            BuildPlaceOrderCarousel(menuOptions);
            BuildMeetMachinePanel();
            BuildExplodedPanel();
            BuildCornerXRayToggle();
            BuildLiveBillingPanel();
            BuildCheckoutPanel();
            BuildCompletePanel();

            HideAllStagePanels();
            _built = true;
        }

        public void UpdateChapterPill(ExperienceState state, bool freeRoamCompleted = false)
        {
            int activeIdx = (int)state;
            for (int i = 0; i < _progressDots.Count; i++)
            {
                Image dot = _progressDots[i];
                if (dot == null) continue;
                bool isActive = i == activeIdx;
                bool isPast = i < activeIdx;
                dot.color = isActive
                    ? UIThemeBuilder.IonCyan
                    : (isPast ? new Color(0.96f, 0.95f, 0.92f, 0.62f) : new Color(1f, 1f, 1f, 0.20f));
                dot.rectTransform.localScale = isActive ? Vector3.one * 1.38f : Vector3.one;
            }

            if (_chapterLabelText == null)
                return;

            string chapterName = state switch
            {
                ExperienceState.EnterShop => "01  ENTERING BOOMERANG",
                ExperienceState.PlaceOrder => "02  SELECT YOUR SCOOP",
                ExperienceState.MeetTheMachine => "03  MEET CHILL X",
                ExperienceState.ExplodedExplain => "04  INSIDE THE HARDWARE",
                ExperienceState.LiveBilling => "05  AI VISION & WEIGHING",
                ExperienceState.CheckoutAndMore => "06  UPI & ANALYTICS",
                ExperienceState.Complete => freeRoamCompleted ? "07  FREE-ROAM PARLOUR" : "07  UV-C COMPLETE",
                _ => "BOOMERANG"
            };
            _chapterLabelText.text = chapterName;
        }

        public void ToggleJumpHint()
        {
            _hintsVisible = !_hintsVisible;
            if (_cornerHintPill != null)
                _cornerHintPill.SetActive(_hintsVisible && _letterboxTarget < 0.5f);
        }

        public void SetCutsceneOverlay(bool active, string eyebrow = null, string title = null)
        {
            if (active)
            {
                HideAllStagePanels();
                _letterboxTarget = 1f;
                if (_topChapterPill != null) _topChapterPill.SetActive(false);
                if (_cornerHintPill != null) _cornerHintPill.SetActive(false);
                if (_cutsceneOverlay != null) _cutsceneOverlay.SetActive(true);
                if (_cutsceneEyebrowText != null && !string.IsNullOrEmpty(eyebrow))
                    _cutsceneEyebrowText.text = eyebrow;
                if (_cutsceneTitleText != null && !string.IsNullOrEmpty(title))
                    _cutsceneTitleText.text = title;
            }
            else
            {
                if (_cutsceneOverlay != null) _cutsceneOverlay.SetActive(false);
            }
        }

        public void ShowStage(ExperienceState state, bool freeRoamCompleted = false)
        {
            HideAllStagePanels();
            if (_cutsceneOverlay != null) _cutsceneOverlay.SetActive(false);
            UpdateChapterPill(state, freeRoamCompleted);

            bool inCinema = !freeRoamCompleted && state == ExperienceState.ExplodedExplain;
            _letterboxTarget = inCinema ? 1f : 0f;
            if (_topChapterPill != null)
                _topChapterPill.SetActive(!inCinema);
            if (_cornerHintPill != null)
                _cornerHintPill.SetActive(_hintsVisible && !inCinema);

            if (freeRoamCompleted)
                return;

            switch (state)
            {
                case ExperienceState.EnterShop:
                    _enterBanner?.SetActive(true);
                    break;
                case ExperienceState.PlaceOrder:
                    _placeOrderPanel?.SetActive(true);
                    break;
                case ExperienceState.MeetTheMachine:
                    _meetMachinePanel?.SetActive(true);
                    break;
                case ExperienceState.ExplodedExplain:
                    _explodedPanel?.SetActive(true);
                    SetCinemaFreeInspectUI(false);
                    SetCinemaPaused(false);
                    break;
                case ExperienceState.LiveBilling:
                    _liveBillingPanel?.SetActive(true);
                    _cornerXRayContainer?.SetActive(true);
                    break;
                case ExperienceState.CheckoutAndMore:
                    _checkoutPanel?.SetActive(true);
                    break;
                case ExperienceState.Complete:
                    _completePanel?.SetActive(true);
                    break;
            }
        }

        public void UpdateEnterPrompt(bool nearCounter)
        {
            if (_enterBannerText == null)
                return;
            _enterBannerText.text = nearCounter
                ? "Counter Reached  •  Press <color=#F5C757><b>[E]</b></color> to Open Order Menu"
                : "Walk to counter  •  <color=#8BE0FF>WASD Move  •  Click/Drag Look  •  [C] City Flyover</color>";
        }

        public void UpdateOrderSelection(MenuItemOption[] items, int selectedIdx, bool isDouble)
        {
            SetGlassButtonFill(_singleScoopBtn, !isDouble ? new Color(0.10f, 0.42f, 0.56f, 0.92f) : UIThemeBuilder.GlassButtonBg);
            SetGlassButtonFill(_doubleScoopBtn, isDouble ? new Color(0.10f, 0.42f, 0.56f, 0.92f) : UIThemeBuilder.GlassButtonBg);

            int mult = isDouble ? 2 : 1;
            for (int i = 0; i < _flavorButtons.Count && i < items.Length; i++)
            {
                bool active = i == selectedIdx;
                SetGlassButtonFill(_flavorButtons[i], active ? new Color(0.12f, 0.24f, 0.35f, 0.94f) : UIThemeBuilder.GlassButtonBg);
                if (i < _flavorMotions.Count && _flavorMotions[i] != null)
                    _flavorMotions[i].SetSelectedVisual(active, UIThemeBuilder.WarmGold);
                if (i < _flavorPriceTexts.Count)
                    _flavorPriceTexts[i].text = $"₹{items[i].singlePriceInr * mult}";
            }

            if (_orderSummaryText != null && selectedIdx >= 0 && selectedIdx < items.Length)
            {
                var item = items[selectedIdx];
                string sizeLabel = isDouble ? "Double" : "Single";
                _orderSummaryText.text = $"<b>{item.name}</b>  •  {sizeLabel} ({item.singleNetGrams * mult:F0}g)  •  <color=#F5C757><b>₹{item.singlePriceInr * mult}</b></color>";
            }
        }

        public void SyncExplodeSlider(float t)
        {
            if (_explodeSlider != null)
                _explodeSlider.SetValueWithoutNotify(Mathf.Clamp01(t));
            if (_explodePctText != null)
                _explodePctText.text = $"{Mathf.RoundToInt(Mathf.Clamp01(t) * 100f)}%";
        }

        public void SyncXRayToggles(bool enabled)
        {
            if (_explodedXRayToggle != null) _explodedXRayToggle.SetIsOnWithoutNotify(enabled);
            if (_cornerXRayToggle != null) _cornerXRayToggle.SetIsOnWithoutNotify(enabled);
        }

        public void UpdateCinemaLowerThird(CinemaShotSpec spec, float progress01)
        {
            if (_lowerThirdTitleText != null)
                _lowerThirdTitleText.text = $"<color=#28DDFB>{spec.shotCode}</color>  //  {spec.title}";
            if (_lowerThirdSpecText != null)
                _lowerThirdSpecText.text = spec.specLine;
            if (_lowerThirdProgressFill != null)
            {
                var rt = _lowerThirdProgressFill.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(Mathf.Clamp01(progress01), 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }

        public void SetCinemaPaused(bool paused)
        {
            if (_cinemaPlayPauseText != null)
                _cinemaPlayPauseText.text = paused ? "▶ Play" : "❚❚ Pause";
        }

        public void SetCinemaFreeInspectUI(bool freeInspect)
        {
            if (_freeInspectToggle != null)
                _freeInspectToggle.SetIsOnWithoutNotify(freeInspect);
            if (_lowerThirdCard != null)
                _lowerThirdCard.SetActive(!freeInspect);
            if (_freeInspectControlsCard != null)
                _freeInspectControlsCard.SetActive(freeInspect);
            if (_topChapterPill != null && _explodedPanel != null && _explodedPanel.activeSelf)
                _topChapterPill.SetActive(freeInspect);
        }

        public void UpdateLiveBillingCard(string statusRichText, bool weightLocked, float autoAdvanceSecondsRemaining)
        {
            if (_liveBillingStatusText != null)
                _liveBillingStatusText.text = statusRichText;
            if (_liveProceedBtn != null)
                _liveProceedBtn.interactable = weightLocked;
            if (_liveProceedBtnText != null)
            {
                _liveProceedBtnText.text = !weightLocked
                    ? "Scanning & Weighing..."
                    : (autoAdvanceSecondsRemaining > 0.05f
                        ? $"Proceed to Checkout  ({autoAdvanceSecondsRemaining:F1}s)"
                        : "Proceed to Checkout  →");
            }
        }

        public void UpdateCheckoutState(bool paid, bool animatingPayment, bool inspectingReceipt, bool analyticsOpen, string faultSummary, string flavorName, float netGrams, int totalInr)
        {
            if (_analyticsToggle != null)
                _analyticsToggle.SetIsOnWithoutNotify(analyticsOpen);
            if (_inspectAnalyticsToggle != null)
                _inspectAnalyticsToggle.SetIsOnWithoutNotify(analyticsOpen);

            if (_analyticsSideText != null)
            {
                _analyticsSideText.text =
                    $"<color=#F5C757><b>OWNER ANALYTICS VIEW</b></color>\n\n" +
                    $"• Tub Deduction:    <color=#28DDFB><b>-{netGrams:F0}g</b></color> ({flavorName})\n" +
                    $"• Checkout Speed:  <color=#4EF2A6><b>3.2s Auto vs 22s Manual</b></color>\n" +
                    $"• Accuracy:             <b>0 Manual Billing Errors</b>\n" +
                    $"• Hygiene:               UV-C Platter Sweep Between Orders";
            }

            if (inspectingReceipt)
            {
                if (_checkoutCard != null) _checkoutCard.SetActive(false);
                if (_receiptInspectBar != null) _receiptInspectBar.SetActive(true);
                if (_analyticsSideCard != null) _analyticsSideCard.SetActive(analyticsOpen);
                if (_takeReceiptBtn != null) _takeReceiptBtn.interactable = true;
                return;
            }

            if (animatingPayment)
            {
                if (_checkoutCard != null) _checkoutCard.SetActive(false);
                if (_receiptInspectBar != null) _receiptInspectBar.SetActive(false);
                if (_analyticsSideCard != null) _analyticsSideCard.SetActive(false);
                return;
            }

            if (_checkoutCard != null) _checkoutCard.SetActive(true);
            if (_receiptInspectBar != null) _receiptInspectBar.SetActive(false);
            if (_analyticsSideCard != null) _analyticsSideCard.SetActive(analyticsOpen);

            if (_scanQrBtn != null)
                _scanQrBtn.interactable = !paid;
            if (_scanQrBtnText != null)
                _scanQrBtnText.text = paid ? "PAID" : $"Scan UPI QR  •  ₹{totalInr}";

            if (_tapNfcBtn != null)
                _tapNfcBtn.interactable = !paid;
            if (_tapNfcBtnText != null)
                _tapNfcBtnText.text = "Tap Phone (NFC)";

            if (_checkoutStatusText != null)
            {
                if (!string.IsNullOrEmpty(faultSummary))
                    _checkoutStatusText.text = $"<color=#FFAE52>{faultSummary}</color>";
                else
                    _checkoutStatusText.text = $"Ready to pay <color=#F5C757><b>₹{totalInr}</b></color>. Scan QR on screen or tap phone on NFC pad.";
            }
        }

        private void HideAllStagePanels()
        {
            _enterBanner?.SetActive(false);
            _placeOrderPanel?.SetActive(false);
            _meetMachinePanel?.SetActive(false);
            _explodedPanel?.SetActive(false);
            _liveBillingPanel?.SetActive(false);
            _checkoutPanel?.SetActive(false);
            _completePanel?.SetActive(false);
            _cornerXRayContainer?.SetActive(false);
            _analyticsSideCard?.SetActive(false);
        }

        private void BuildTopChapterPill()
        {
            _topChapterPill = UIThemeBuilder.CreateGlassPanel(
                "TopChapterPill", transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -20f), new Vector2(460f, 44f), pill: true, animateReveal: false);

            _progressDots.Clear();
            float startX = 24f;
            float spacing = 18f;
            for (int i = 0; i < 7; i++)
            {
                var dotGo = new GameObject($"Dot_{i}");
                dotGo.transform.SetParent(_topChapterPill.transform, false);
                var dotImg = dotGo.AddComponent<Image>();
                dotImg.sprite = UIThemeBuilder.GetCircleSprite();
                dotImg.color = new Color(1f, 1f, 1f, 0.25f);
                dotImg.raycastTarget = false;
                var rt = dotImg.rectTransform;
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(startX + i * spacing, 0f);
                rt.sizeDelta = new Vector2(8f, 8f);
                _progressDots.Add(dotImg);
            }

            _chapterLabelText = UIThemeBuilder.CreateTMPText("ChapterText", _topChapterPill.transform, 14f, FontStyles.Bold, UIThemeBuilder.PorcelainWhite, TextAlignmentOptions.MidlineRight);
            SetRectMargins(_chapterLabelText.rectTransform, 152f, 0f, 22f, 0f);
        }

        private void BuildCornerJumpHint()
        {
            _cornerHintPill = UIThemeBuilder.CreateGlassPanel(
                "CornerHintPill", transform, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-20f, 18f), new Vector2(214f, 30f), pill: true, animateReveal: false);
            var bg = _cornerHintPill.GetComponent<Image>();
            if (bg != null) bg.color = new Color(0.059f, 0.078f, 0.118f, 0.62f);

            var txt = UIThemeBuilder.CreateTMPText("HintText", _cornerHintPill.transform, 11.5f, FontStyles.Normal, UIThemeBuilder.MutedPorcelain, TextAlignmentOptions.Center);
            txt.text = "Press 1-7 to jump  •  [H] Hide";
            txt.raycastTarget = false;
            Stretch(txt.rectTransform, 10f, 2f);
        }

        private void BuildCutsceneOverlay()
        {
            _cutsceneOverlay = new GameObject("CityCutsceneOverlay");
            _cutsceneOverlay.transform.SetParent(transform, false);
            Stretch(_cutsceneOverlay.AddComponent<RectTransform>(), 0f, 0f);

            var captionCard = UIThemeBuilder.CreateGlassPanel(
                "CutsceneCaptionCard", _cutsceneOverlay.transform,
                new Vector2(0f, 0.07f), new Vector2(0f, 0.07f),
                new Vector2(36f, 22f), new Vector2(560f, 82f), animateReveal: true);

            _cutsceneEyebrowText = UIThemeBuilder.CreateTMPText("CutsceneEyebrow", captionCard.transform, 12.5f, FontStyles.Bold, UIThemeBuilder.IonCyan, TextAlignmentOptions.MidlineLeft);
            SetAnchoredRect(_cutsceneEyebrowText.rectTransform, 22f, 44f, 516f, 22f);

            _cutsceneTitleText = UIThemeBuilder.CreateTMPText("CutsceneTitle", captionCard.transform, 17f, FontStyles.Bold, UIThemeBuilder.PorcelainWhite, TextAlignmentOptions.MidlineLeft);
            SetAnchoredRect(_cutsceneTitleText.rectTransform, 22f, 14f, 516f, 28f);

            var skipBtn = UIThemeBuilder.CreateGlassButton(
                "SkipCutsceneBtn", _cutsceneOverlay.transform,
                "Skip Intro  [Space]  →", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.WarmGold, 13.5f,
                () => SkipCutsceneClicked?.Invoke(), pill: true);
            var skipRt = skipBtn.GetComponent<RectTransform>();
            skipRt.anchorMin = new Vector2(1f, 0.035f);
            skipRt.anchorMax = new Vector2(1f, 0.035f);
            skipRt.pivot = new Vector2(1f, 0.5f);
            skipRt.anchoredPosition = new Vector2(-28f, 0f);
            skipRt.sizeDelta = new Vector2(214f, 36f);

            _cutsceneOverlay.SetActive(false);
        }

        private void BuildEnterShopBanner()
        {
            _enterBanner = UIThemeBuilder.CreateGlassPanel(
                "EnterShopBanner", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 30f), new Vector2(740f, 50f), pill: true);
            _enterBannerText = UIThemeBuilder.CreateTMPText("BannerText", _enterBanner.transform, 16f, FontStyles.Bold, UIThemeBuilder.PorcelainWhite, TextAlignmentOptions.Center);
            Stretch(_enterBannerText.rectTransform, 18f, 6f);
            UpdateEnterPrompt(false);
        }

        private void BuildPlaceOrderCarousel(MenuItemOption[] items)
        {
            _placeOrderPanel = UIThemeBuilder.CreateGlassPanel(
                "PlaceOrderPanel", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(1020f, 256f), pill: false);

            var title = UIThemeBuilder.CreateTMPText("MenuTitle", _placeOrderPanel.transform, 18f, FontStyles.Bold, UIThemeBuilder.WarmGold, TextAlignmentOptions.MidlineLeft);
            title.text = "BOOMERANG FLAVOR GALLERY";
            SetAnchoredRect(title.rectTransform, 24f, 208f, 320f, 32f);

            _orderSummaryText = UIThemeBuilder.CreateTMPText("OrderSummary", _placeOrderPanel.transform, 14f, FontStyles.Normal, UIThemeBuilder.PorcelainWhite, TextAlignmentOptions.MidlineLeft);
            SetAnchoredRect(_orderSummaryText.rectTransform, 24f, 182f, 460f, 24f);

            // Top-right Scoop Pills + Primary CTA
            _singleScoopBtn = UIThemeBuilder.CreateGlassButton("SingleBtn", _placeOrderPanel.transform, "Single Scoop", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.IonCyan, 13.5f, () => ScoopSizeChanged?.Invoke(false), pill: true);
            SetAnchoredRect(_singleScoopBtn.GetComponent<RectTransform>(), 500f, 190f, 134f, 42f);

            _doubleScoopBtn = UIThemeBuilder.CreateGlassButton("DoubleBtn", _placeOrderPanel.transform, "Double Scoop", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.IonCyan, 13.5f, () => ScoopSizeChanged?.Invoke(true), pill: true);
            SetAnchoredRect(_doubleScoopBtn.GetComponent<RectTransform>(), 644f, 190f, 134f, 42f);

            _orderPrimaryBtn = UIThemeBuilder.CreateGlassButton("ConfirmOrderBtn", _placeOrderPanel.transform, "Order & Weigh  →", UIThemeBuilder.EmeraldAccent, UIThemeBuilder.WarmGold, 15.5f, () => ConfirmOrderClicked?.Invoke(), pill: true);
            SetAnchoredRect(_orderPrimaryBtn.GetComponent<RectTransform>(), 792f, 188f, 204f, 46f);

            // Horizontal 5-card carousel row
            _flavorButtons.Clear();
            _flavorMotions.Clear();
            _flavorPriceTexts.Clear();

            float cardW = 182f;
            float gap = 14f;
            float startX = 24f;
            for (int i = 0; i < items.Length; i++)
            {
                int idx = i;
                float x = startX + i * (cardW + gap);
                var btn = UIThemeBuilder.CreateGlassButton($"FlavorCard_{i}", _placeOrderPanel.transform, "", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.WarmGold, 14f, () => FlavorSelected?.Invoke(idx), pill: false);
                SetAnchoredRect(btn.GetComponent<RectTransform>(), x, 20f, cardW, 150f);

                var defaultLbl = btn.transform.Find("Label")?.GetComponent<TMP_Text>();
                if (defaultLbl != null)
                {
                    defaultLbl.text = items[i].name;
                    defaultLbl.fontSize = 14.5f;
                    defaultLbl.alignment = TextAlignmentOptions.Center;
                    SetAnchoredRect(defaultLbl.rectTransform, 10f, 40f, cardW - 20f, 40f);
                }

                // Swatch ring + flavor dot
                var ringGo = new GameObject("SwatchRing");
                ringGo.transform.SetParent(btn.transform, false);
                var ringImg = ringGo.AddComponent<Image>();
                ringImg.sprite = UIThemeBuilder.GetCircleSprite();
                ringImg.color = new Color(1f, 1f, 1f, 0.22f);
                ringImg.raycastTarget = false;
                SetAnchoredRect(ringImg.rectTransform, cardW * 0.5f - 23f, 88f, 46f, 46f);

                var swGo = new GameObject("Swatch");
                swGo.transform.SetParent(ringGo.transform, false);
                var swImg = swGo.AddComponent<Image>();
                swImg.sprite = UIThemeBuilder.GetCircleSprite();
                swImg.color = items[i].scoopColor;
                swImg.raycastTarget = false;
                Stretch(swImg.rectTransform, 4f, 4f);

                var priceTxt = UIThemeBuilder.CreateTMPText("Price", btn.transform, 17f, FontStyles.Bold, UIThemeBuilder.WarmGold, TextAlignmentOptions.Center);
                priceTxt.text = $"₹{items[i].singlePriceInr}";
                priceTxt.raycastTarget = false;
                SetAnchoredRect(priceTxt.rectTransform, 10f, 12f, cardW - 20f, 26f);

                _flavorButtons.Add(btn);
                _flavorMotions.Add(btn.GetComponent<GlassInteractiveMotion>());
                _flavorPriceTexts.Add(priceTxt);
            }
        }

        private void BuildMeetMachinePanel()
        {
            _meetMachinePanel = UIThemeBuilder.CreateGlassPanel(
                "MeetMachinePanel", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 30f), new Vector2(640f, 148f));

            var title = UIThemeBuilder.CreateTMPText("MeetTitle", _meetMachinePanel.transform, 20f, FontStyles.Bold, UIThemeBuilder.PorcelainWhite, TextAlignmentOptions.Center);
            title.text = "Meet Chill X — Automatic AI Weighing & Billing";
            SetAnchoredRect(title.rectTransform, 20f, 96f, 600f, 34f);

            var sub = UIThemeBuilder.CreateTMPText("MeetSub", _meetMachinePanel.transform, 13.5f, FontStyles.Normal, UIThemeBuilder.MutedPorcelain, TextAlignmentOptions.Center);
            sub.text = "Inspect the 6 modular hardware subsystems or run live scoop billing.";
            SetAnchoredRect(sub.rectTransform, 20f, 70f, 600f, 24f);

            var howBtn = UIThemeBuilder.CreateGlassButton("AskHowItWorksBtn", _meetMachinePanel.transform, "Ask How It Works (Exploded 3D)", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.IonCyan, 14.5f, () => AskHowItWorksClicked?.Invoke(), pill: true);
            SetAnchoredRect(howBtn.GetComponent<RectTransform>(), 24f, 16f, 286f, 44f);

            var straightBtn = UIThemeBuilder.CreateGlassButton("ProceedStraightBtn", _meetMachinePanel.transform, "Proceed Straight to Billing  →", UIThemeBuilder.EmeraldAccent, UIThemeBuilder.WarmGold, 14.5f, () => ProceedStraightBillingClicked?.Invoke(), pill: true);
            SetAnchoredRect(straightBtn.GetComponent<RectTransform>(), 330f, 16f, 286f, 44f);
        }

        private void BuildExplodedPanel()
        {
            Color cinemaBlack = new Color(0.015f, 0.02f, 0.03f, 0.98f);

            // Top 7% black letterbox bar
            var topGo = new GameObject("CinemaLetterboxTop");
            topGo.transform.SetParent(transform, false);
            var topImg = topGo.AddComponent<Image>();
            topImg.color = cinemaBlack;
            topImg.raycastTarget = false;
            _letterboxTopBar = topImg.rectTransform;
            _letterboxTopBar.anchorMin = new Vector2(0f, 1f);
            _letterboxTopBar.anchorMax = new Vector2(1f, 1f);
            _letterboxTopBar.offsetMin = Vector2.zero;
            _letterboxTopBar.offsetMax = Vector2.zero;
            topGo.SetActive(false);

            // Bottom 7% black letterbox bar (contains minimal unobtrusive cinema controls)
            var botGo = new GameObject("CinemaLetterboxBottom");
            botGo.transform.SetParent(transform, false);
            var botImg = botGo.AddComponent<Image>();
            botImg.color = cinemaBlack;
            _letterboxBottomBar = botImg.rectTransform;
            _letterboxBottomBar.anchorMin = new Vector2(0f, 0f);
            _letterboxBottomBar.anchorMax = new Vector2(1f, 0f);
            _letterboxBottomBar.offsetMin = Vector2.zero;
            _letterboxBottomBar.offsetMax = Vector2.zero;
            botGo.SetActive(false);

            _explodedPanel = new GameObject("ExplodedHUDRoot");
            _explodedPanel.transform.SetParent(transform, false);
            Stretch(_explodedPanel.AddComponent<RectTransform>(), 0f, 0f);

            // Clean Lower-Third Hardware-Keynote Card (just above 7% bottom letterbox bar)
            _lowerThirdCard = UIThemeBuilder.CreateGlassPanel("CinemaLowerThird", _explodedPanel.transform, new Vector2(0f, 0.07f), new Vector2(0f, 0.07f), new Vector2(36f, 22f), new Vector2(620f, 90f));
            var ltBg = _lowerThirdCard.GetComponent<Image>();
            if (ltBg != null) ltBg.color = new Color(0.045f, 0.062f, 0.095f, 0.78f);

            _lowerThirdTitleText = UIThemeBuilder.CreateTMPText("LowerThirdTitle", _lowerThirdCard.transform, 19f, FontStyles.Bold, UIThemeBuilder.PorcelainWhite, TextAlignmentOptions.MidlineLeft);
            SetAnchoredRect(_lowerThirdTitleText.rectTransform, 22f, 46f, 576f, 30f);

            _lowerThirdSpecText = UIThemeBuilder.CreateTMPText("LowerThirdSpec", _lowerThirdCard.transform, 13.5f, FontStyles.Normal, UIThemeBuilder.MutedPorcelain, TextAlignmentOptions.MidlineLeft);
            SetAnchoredRect(_lowerThirdSpecText.rectTransform, 22f, 20f, 576f, 24f);

            // Thin animated progress bar at bottom edge of lower-third card
            var progTrack = new GameObject("ProgressTrack");
            progTrack.transform.SetParent(_lowerThirdCard.transform, false);
            var ptImg = progTrack.AddComponent<Image>();
            ptImg.color = new Color(1f, 1f, 1f, 0.14f);
            ptImg.raycastTarget = false;
            SetAnchoredRect(ptImg.rectTransform, 22f, 10f, 576f, 3f);

            var progFill = new GameObject("ProgressFill");
            progFill.transform.SetParent(progTrack.transform, false);
            _lowerThirdProgressFill = progFill.AddComponent<Image>();
            _lowerThirdProgressFill.color = UIThemeBuilder.IonCyan;
            _lowerThirdProgressFill.raycastTarget = false;
            Stretch(_lowerThirdProgressFill.rectTransform, 0f, 0f);

            // Subtle controls inside the 7% bottom letterbox bar (docked cleanly at bottom-center)
            var barControls = new GameObject("CinemaBottomControls");
            barControls.transform.SetParent(_explodedPanel.transform, false);
            var barRt = barControls.AddComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 0.035f);
            barRt.anchorMax = new Vector2(0.5f, 0.035f);
            barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.anchoredPosition = Vector2.zero;
            barRt.sizeDelta = new Vector2(880f, 40f);

            _cinemaPlayPauseBtn = UIThemeBuilder.CreateGlassButton("PlayPauseBtn", barControls.transform, "❚❚ Pause", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.IonCyan, 13f, () => CinemaPlayPauseClicked?.Invoke(), pill: true);
            _cinemaPlayPauseText = _cinemaPlayPauseBtn.GetComponentInChildren<TMP_Text>();
            SetAnchoredRect(_cinemaPlayPauseBtn.GetComponent<RectTransform>(), 0f, 2f, 118f, 36f);

            var prevBtn = UIThemeBuilder.CreateGlassButton("PrevShotBtn", barControls.transform, "◀ Prev Shot", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.IonCyan, 13f, () => PrevShotClicked?.Invoke(), pill: true);
            SetAnchoredRect(prevBtn.GetComponent<RectTransform>(), 128f, 2f, 124f, 36f);

            var nextBtn = UIThemeBuilder.CreateGlassButton("NextShotBtn", barControls.transform, "Next Shot ▶", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.IonCyan, 13f, () => NextShotClicked?.Invoke(), pill: true);
            SetAnchoredRect(nextBtn.GetComponent<RectTransform>(), 262f, 2f, 124f, 36f);

            _freeInspectToggle = UIThemeBuilder.CreateGlassToggle("Free360Toggle", barControls.transform, "Free 360° Inspect", val => FreeInspectToggled?.Invoke(val));
            SetAnchoredRect(_freeInspectToggle.GetComponent<RectTransform>(), 402f, 2f, 206f, 36f);

            var billingBtn = UIThemeBuilder.CreateGlassButton("CinemaToBillingBtn", barControls.transform, "Proceed to Live Billing  →", UIThemeBuilder.EmeraldAccent, UIThemeBuilder.WarmGold, 13.5f, () => ProceedStraightBillingClicked?.Invoke(), pill: true);
            SetAnchoredRect(billingBtn.GetComponent<RectTransform>(), 624f, 1f, 256f, 38f);

            // Optional Free 360° Inspect floating mini-toolbar (only shown when Free 360° toggle is active)
            _freeInspectControlsCard = UIThemeBuilder.CreateGlassPanel("FreeInspectControls", _explodedPanel.transform, new Vector2(0f, 0.07f), new Vector2(0f, 0.07f), new Vector2(28f, 22f), new Vector2(460f, 84f), pill: true);

            var sliderLabel = UIThemeBuilder.CreateTMPText("ExplodeLbl", _freeInspectControlsCard.transform, 12f, FontStyles.Bold, UIThemeBuilder.MutedPorcelain, TextAlignmentOptions.MidlineLeft);
            sliderLabel.text = "EXPLODE";
            SetAnchoredRect(sliderLabel.rectTransform, 26f, 46f, 80f, 22f);

            _explodePctText = UIThemeBuilder.CreateTMPText("ExplodePct", _freeInspectControlsCard.transform, 13f, FontStyles.Bold, UIThemeBuilder.WarmGold, TextAlignmentOptions.MidlineRight);
            _explodePctText.text = "100%";
            SetAnchoredRect(_explodePctText.rectTransform, 200f, 46f, 52f, 22f);

            _explodeSlider = UIThemeBuilder.CreateGlassSlider("ExplodeSlider", _freeInspectControlsCard.transform, val => ExplodeSliderChanged?.Invoke(val));
            SetAnchoredRect(_explodeSlider.GetComponent<RectTransform>(), 26f, 14f, 226f, 28f);

            _explodedXRayToggle = UIThemeBuilder.CreateGlassToggle("XRayToggle", _freeInspectControlsCard.transform, "X-Ray Shell", val => XRayToggled?.Invoke(val));
            SetAnchoredRect(_explodedXRayToggle.GetComponent<RectTransform>(), 272f, 21f, 164f, 42f);

            _freeInspectControlsCard.SetActive(false);
        }

        private void BuildCornerXRayToggle()
        {
            _cornerXRayContainer = UIThemeBuilder.CreateGlassPanel("CornerXRayCard", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(190f, 48f), pill: true);
            _cornerXRayToggle = UIThemeBuilder.CreateGlassToggle("CornerXRayToggle", _cornerXRayContainer.transform, "X-Ray Shell", val => XRayToggled?.Invoke(val));
            Stretch(_cornerXRayToggle.GetComponent<RectTransform>(), 4f, 4f);
        }

        private void BuildLiveBillingPanel()
        {
            _liveBillingPanel = UIThemeBuilder.CreateGlassPanel("LiveBillingPanel", transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(468f, 178f));

            var hdr = UIThemeBuilder.CreateTMPText("LiveHdr", _liveBillingPanel.transform, 15f, FontStyles.Bold, UIThemeBuilder.IonCyan, TextAlignmentOptions.MidlineLeft);
            hdr.text = "CHILLX LIVE AI WEIGHING & TARE";
            SetAnchoredRect(hdr.rectTransform, 20f, 134f, 428f, 26f);

            _liveBillingStatusText = UIThemeBuilder.CreateTMPText("LiveStatusTxt", _liveBillingPanel.transform, 14f, FontStyles.Normal, UIThemeBuilder.PorcelainWhite, TextAlignmentOptions.TopLeft);
            SetAnchoredRect(_liveBillingStatusText.rectTransform, 20f, 70f, 428f, 60f);

            _liveProceedBtn = UIThemeBuilder.CreateGlassButton("LiveProceedBtn", _liveBillingPanel.transform, "Scanning & Weighing...", UIThemeBuilder.EmeraldAccent, UIThemeBuilder.WarmGold, 15f, () => ProceedToCheckoutClicked?.Invoke(), pill: true);
            _liveProceedBtnText = _liveProceedBtn.GetComponentInChildren<TMP_Text>();
            SetAnchoredRect(_liveProceedBtn.GetComponent<RectTransform>(), 20f, 16f, 428f, 44f);
        }

        private void BuildCheckoutPanel()
        {
            _checkoutPanel = new GameObject("CheckoutHUDRoot");
            _checkoutPanel.transform.SetParent(transform, false);
            Stretch(_checkoutPanel.AddComponent<RectTransform>(), 0f, 0f);

            _checkoutCard = UIThemeBuilder.CreateGlassPanel("CheckoutPanel", _checkoutPanel.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(464f, 304f));

            var title = UIThemeBuilder.CreateTMPText("CheckoutTitle", _checkoutCard.transform, 15.5f, FontStyles.Bold, UIThemeBuilder.WarmGold, TextAlignmentOptions.MidlineLeft);
            title.text = "CONTACTLESS CHECKOUT";
            SetAnchoredRect(title.rectTransform, 20f, 258f, 424f, 28f);

            _checkoutStatusText = UIThemeBuilder.CreateTMPText("CheckoutStatus", _checkoutCard.transform, 13.5f, FontStyles.Normal, UIThemeBuilder.PorcelainWhite, TextAlignmentOptions.TopLeft);
            SetAnchoredRect(_checkoutStatusText.rectTransform, 20f, 212f, 424f, 42f);

            // Primary Dual Contactless Payment Buttons: Scan UPI QR & Tap Phone (NFC)
            _scanQrBtn = UIThemeBuilder.CreateGlassButton("ScanQrBtn", _checkoutCard.transform, "Scan UPI QR", UIThemeBuilder.EmeraldAccent, UIThemeBuilder.WarmGold, 14.5f, () => ScanQrClicked?.Invoke(), pill: true);
            _scanQrBtnText = _scanQrBtn.GetComponentInChildren<TMP_Text>();
            SetAnchoredRect(_scanQrBtn.GetComponent<RectTransform>(), 20f, 156f, 208f, 46f);

            _tapNfcBtn = UIThemeBuilder.CreateGlassButton("TapNfcBtn", _checkoutCard.transform, "Tap Phone (NFC)", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.IonCyan, 14.5f, () => TapNfcClicked?.Invoke(), pill: true);
            _tapNfcBtnText = _tapNfcBtn.GetComponentInChildren<TMP_Text>();
            SetAnchoredRect(_tapNfcBtn.GetComponent<RectTransform>(), 236f, 156f, 208f, 46f);

            // Compact Secondary Controls: Edge-Case Fault Simulation & Owner Analytics
            var simLabel = UIThemeBuilder.CreateTMPText("SimLabel", _checkoutCard.transform, 11f, FontStyles.Bold, UIThemeBuilder.MutedPorcelain, TextAlignmentOptions.MidlineLeft);
            simLabel.text = "SIMULATE FAULT  &  ANALYTICS";
            SetAnchoredRect(simLabel.rectTransform, 20f, 122f, 424f, 22f);

            var handBtn = UIThemeBuilder.CreateGlassButton("HandScaleBtn", _checkoutCard.transform, "Hand on Scale", UIThemeBuilder.AmberAccent, UIThemeBuilder.WarmGold, 12.5f, () => SimulateHandOnScaleClicked?.Invoke(), pill: true);
            SetAnchoredRect(handBtn.GetComponent<RectTransform>(), 20f, 76f, 142f, 38f);

            var mismatchBtn = UIThemeBuilder.CreateGlassButton("MismatchBtn", _checkoutCard.transform, "Wrong Item", UIThemeBuilder.CrimsonAccent, UIThemeBuilder.WarmGold, 12.5f, () => SimulateWrongItemClicked?.Invoke(), pill: true);
            SetAnchoredRect(mismatchBtn.GetComponent<RectTransform>(), 170f, 76f, 134f, 38f);

            var clearBtn = UIThemeBuilder.CreateGlassButton("ClearFaultBtn", _checkoutCard.transform, "Clear", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.IonCyan, 12.5f, () => ClearFaultClicked?.Invoke(), pill: true);
            SetAnchoredRect(clearBtn.GetComponent<RectTransform>(), 312f, 76f, 132f, 38f);

            _analyticsToggle = UIThemeBuilder.CreateGlassToggle("OwnerAnalyticsToggle", _checkoutCard.transform, "Owner Analytics", val => AnalyticsViewToggled?.Invoke(val));
            SetAnchoredRect(_analyticsToggle.GetComponent<RectTransform>(), 20f, 18f, 424f, 42f);

            // Bottom-center clean floating glass bar for Eye-Level 3D Receipt Inspection
            _receiptInspectBar = UIThemeBuilder.CreateGlassPanel("ReceiptInspectBar", _checkoutPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(610f, 62f), pill: true);

            _inspectAnalyticsToggle = UIThemeBuilder.CreateGlassToggle("InspectAnalyticsToggle", _receiptInspectBar.transform, "Owner Analytics", val => AnalyticsViewToggled?.Invoke(val));
            SetAnchoredRect(_inspectAnalyticsToggle.GetComponent<RectTransform>(), 12f, 10f, 210f, 42f);

            _takeReceiptBtn = UIThemeBuilder.CreateGlassButton("TakeReceiptBtn", _receiptInspectBar.transform, "Take Receipt & Grab Ice Cream  →", UIThemeBuilder.EmeraldAccent, UIThemeBuilder.WarmGold, 15f, () => TakeReceiptClicked?.Invoke(), pill: true);
            SetAnchoredRect(_takeReceiptBtn.GetComponent<RectTransform>(), 234f, 9f, 364f, 44f);
            _receiptInspectBar.SetActive(false);

            // Slide-out Owner Analytics card docked cleanly beside the hero receipt
            _analyticsSideCard = UIThemeBuilder.CreateGlassPanel("OwnerAnalyticsSideCard", _checkoutPanel.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 12f), new Vector2(376f, 224f));
            _analyticsSideText = UIThemeBuilder.CreateTMPText("AnalyticsSideTxt", _analyticsSideCard.transform, 14f, FontStyles.Normal, UIThemeBuilder.PorcelainWhite, TextAlignmentOptions.TopLeft);
            Stretch(_analyticsSideText.rectTransform, 20f, 18f);
            _analyticsSideCard.SetActive(false);
        }

        private void BuildCompletePanel()
        {
            _completePanel = UIThemeBuilder.CreateGlassPanel("CompletePanel", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(710f, 152f));

            var title = UIThemeBuilder.CreateTMPText("CompleteTitle", _completePanel.transform, 19f, FontStyles.Bold, new Color(0.45f, 0.96f, 0.72f, 1f), TextAlignmentOptions.Center);
            title.text = "Order Complete  •  UV-C Sanitize Running (0.0g Ready)";
            SetAnchoredRect(title.rectTransform, 20f, 96f, 670f, 36f);

            var sub = UIThemeBuilder.CreateTMPText("CompleteSub", _completePanel.transform, 13.5f, FontStyles.Normal, UIThemeBuilder.MutedPorcelain, TextAlignmentOptions.Center);
            sub.text = "Stroll freely through Boomerang Parlour & the expanded sunlit avenue, or replay.";
            SetAnchoredRect(sub.rectTransform, 20f, 68f, 670f, 24f);

            var roamBtn = UIThemeBuilder.CreateGlassButton("FreeRoamBtn", _completePanel.transform, "Free-Roam City & Shop", UIThemeBuilder.EmeraldAccent, UIThemeBuilder.WarmGold, 14.5f, () => FreeRoamClicked?.Invoke(), pill: true);
            SetAnchoredRect(roamBtn.GetComponent<RectTransform>(), 24f, 16f, 242f, 44f);

            var flyBtn = UIThemeBuilder.CreateGlassButton("CityFlyoverBtn", _completePanel.transform, "City Flyover  [C]", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.IonCyan, 14.5f, () => ReplayCutsceneClicked?.Invoke(), pill: true);
            SetAnchoredRect(flyBtn.GetComponent<RectTransform>(), 278f, 16f, 202f, 44f);

            var replayBtn = UIThemeBuilder.CreateGlassButton("ReplayDemoBtn", _completePanel.transform, "Replay Demo", UIThemeBuilder.GlassButtonBg, UIThemeBuilder.IonCyan, 14.5f, () => ReplayDemoClicked?.Invoke(), pill: true);
            SetAnchoredRect(replayBtn.GetComponent<RectTransform>(), 492f, 16f, 194f, 44f);
        }

        private static void SetGlassButtonFill(Button btn, Color fill)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = fill;
        }

        private static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static void SetAnchoredRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetRectMargins(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }
    }
}
