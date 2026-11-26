using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BoomerangShop
{
    /// <summary>
    /// Smoothly reveals a UI panel with CanvasGroup alpha fade and a gentle 12px slide-up
    /// using an unscaled cubic ease-out curve.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class SmoothPanelReveal : MonoBehaviour
    {
        [SerializeField] private float duration = 0.28f;
        [SerializeField] private float slidePixels = 12f;

        private CanvasGroup _group;
        private RectTransform _rt;
        private Vector2 _targetPos;
        private bool _hasTargetPos;
        private float _elapsed;
        private bool _animating;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _rt = GetComponent<RectTransform>();
            if (!_hasTargetPos && _rt != null)
            {
                _targetPos = _rt.anchoredPosition;
                _hasTargetPos = true;
            }
        }

        private void OnEnable()
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (_rt == null) _rt = GetComponent<RectTransform>();
            if (!_hasTargetPos && _rt != null)
            {
                _targetPos = _rt.anchoredPosition;
                _hasTargetPos = true;
            }

            _elapsed = 0f;
            _animating = true;
            if (_group != null) _group.alpha = 0f;
            if (_rt != null) _rt.anchoredPosition = _targetPos - new Vector2(0f, slidePixels);
        }

        private void Update()
        {
            if (!_animating)
                return;

            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.05f, duration));
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            if (_group != null)
                _group.alpha = eased;
            if (_rt != null)
                _rt.anchoredPosition = Vector2.Lerp(_targetPos - new Vector2(0f, slidePixels), _targetPos, eased);

            if (t >= 1f)
                _animating = false;
        }
    }

    /// <summary>
    /// Adds subtle 1.03x hover scaling, border accent highlighting, and soft tactile glass audio
    /// to modern glass buttons and interactive cards.
    /// </summary>
    public class GlassInteractiveMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private Image borderImage;
        [SerializeField] private Image fillImage;
        [SerializeField] private Color baseBorderColor = UIThemeBuilder.HairlineBorder;
        [SerializeField] private Color hoverBorderColor = UIThemeBuilder.IonCyan;
        [SerializeField] private float hoverScale = 1.03f;
        [SerializeField] private bool playClickSound = true;

        private bool _hovered;
        private bool _pressed;
        private bool _selected;
        private Selectable _selectable;

        public void Configure(Image border, Image fill, Color normalBorder, Color accentBorder, float scaleOnHover = 1.03f, bool clickAudio = true)
        {
            borderImage = border;
            fillImage = fill;
            baseBorderColor = normalBorder;
            hoverBorderColor = accentBorder;
            hoverScale = scaleOnHover;
            playClickSound = clickAudio;
        }

        public void SetSelectedVisual(bool selected, Color selectedBorder)
        {
            _selected = selected;
            if (borderImage != null)
                borderImage.color = selected ? selectedBorder : (_hovered ? hoverBorderColor : baseBorderColor);
        }

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
        }

        private void OnDisable()
        {
            _hovered = false;
            _pressed = false;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            bool interactable = _selectable == null || _selectable.interactable;
            float targetScale = 1f;
            if (interactable)
            {
                if (_pressed) targetScale = 0.985f;
                else if (_hovered) targetScale = hoverScale;
            }

            float cur = transform.localScale.x;
            if (!Mathf.Approximately(cur, targetScale))
            {
                float next = Mathf.Lerp(cur, targetScale, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                transform.localScale = new Vector3(next, next, 1f);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_selectable != null && !_selectable.interactable)
                return;
            _hovered = true;
            if (borderImage != null && !_selected)
                borderImage.color = hoverBorderColor;
            ChillXAudioSynth.Instance?.PlayUIHover();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            _pressed = false;
            if (borderImage != null && !_selected)
                borderImage.color = baseBorderColor;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable != null && !_selectable.interactable)
                return;
            _pressed = true;
            if (playClickSound)
                ChillXAudioSynth.Instance?.PlayUIClick();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pressed = false;
        }
    }

    /// <summary>
    /// Generates anti-aliased procedural 9-slice rounded-rectangle sprites at runtime and
    /// provides factory helpers for luxury obsidian frosted-glass panels, pills, and buttons.
    /// </summary>
    public static class UIThemeBuilder
    {
        public static readonly Color GlassObsidian = new Color(0.059f, 0.078f, 0.118f, 0.85f);   // #0F141ED9
        public static readonly Color GlassObsidianCard = new Color(0.059f, 0.078f, 0.118f, 0.80f); // #0F141ECC
        public static readonly Color GlassButtonBg = new Color(0.11f, 0.145f, 0.21f, 0.88f);
        public static readonly Color HairlineBorder = new Color(1f, 1f, 1f, 0.133f);             // #FFFFFF22
        public static readonly Color SubtleInnerHighlight = new Color(1f, 1f, 1f, 0.22f);
        public static readonly Color PorcelainWhite = new Color(0.965f, 0.957f, 0.937f, 1f);
        public static readonly Color MutedPorcelain = new Color(0.74f, 0.80f, 0.88f, 0.82f);
        public static readonly Color WarmGold = new Color(0.96f, 0.78f, 0.34f, 1f);
        public static readonly Color IonCyan = new Color(0.16f, 0.86f, 0.98f, 1f);
        public static readonly Color EmeraldAccent = new Color(0.10f, 0.72f, 0.45f, 1f);
        public static readonly Color AmberAccent = new Color(0.92f, 0.58f, 0.12f, 1f);
        public static readonly Color CrimsonAccent = new Color(0.86f, 0.22f, 0.20f, 1f);

        private static Sprite _roundedPanelFillSprite;
        private static Sprite _roundedPanelBorderSprite;
        private static Sprite _roundedPillFillSprite;
        private static Sprite _roundedPillBorderSprite;
        private static Sprite _circleSprite;

        public static Sprite GetRoundedPanelFillSprite()
        {
            if (_roundedPanelFillSprite == null)
                _roundedPanelFillSprite = CreateRoundedRectSprite(128, 24f, 0f, fillWithEdgeHighlight: true, name: "UI_GlassFill_24");
            return _roundedPanelFillSprite;
        }

        public static Sprite GetRoundedPanelBorderSprite()
        {
            if (_roundedPanelBorderSprite == null)
                _roundedPanelBorderSprite = CreateRoundedRectSprite(128, 24f, 1.75f, fillWithEdgeHighlight: false, name: "UI_GlassBorder_24");
            return _roundedPanelBorderSprite;
        }

        public static Sprite GetPillFillSprite()
        {
            if (_roundedPillFillSprite == null)
                _roundedPillFillSprite = CreateRoundedRectSprite(96, 46f, 0f, fillWithEdgeHighlight: true, name: "UI_PillFill");
            return _roundedPillFillSprite;
        }

        public static Sprite GetPillBorderSprite()
        {
            if (_roundedPillBorderSprite == null)
                _roundedPillBorderSprite = CreateRoundedRectSprite(96, 46f, 1.5f, fillWithEdgeHighlight: false, name: "UI_PillBorder");
            return _roundedPillBorderSprite;
        }

        public static Sprite GetCircleSprite()
        {
            if (_circleSprite == null)
                _circleSprite = CreateCircleSprite(64, "UI_Circle");
            return _circleSprite;
        }

        public static GameObject CreateGlassPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, bool pill = false, bool animateReveal = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(
                Mathf.Approximately(anchorMin.x, 1f) ? 1f : (Mathf.Approximately(anchorMin.x, 0f) ? 0f : 0.5f),
                Mathf.Approximately(anchorMin.y, 1f) ? 1f : (Mathf.Approximately(anchorMin.y, 0f) ? 0f : 0.5f));
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var bg = go.AddComponent<Image>();
            bg.sprite = pill ? GetPillFillSprite() : GetRoundedPanelFillSprite();
            bg.type = Image.Type.Sliced;
            bg.color = GlassObsidian;

            var borderGo = new GameObject("HairlineBorder");
            borderGo.transform.SetParent(go.transform, false);
            var borderImg = borderGo.AddComponent<Image>();
            borderImg.sprite = pill ? GetPillBorderSprite() : GetRoundedPanelBorderSprite();
            borderImg.type = Image.Type.Sliced;
            borderImg.color = HairlineBorder;
            borderImg.raycastTarget = false;
            StretchFull(borderImg.rectTransform);

            if (animateReveal)
            {
                go.AddComponent<CanvasGroup>();
                go.AddComponent<SmoothPanelReveal>();
            }
            return go;
        }

        public static Button CreateGlassButton(
            string name, Transform parent, string label, Color fillColor, Color accentBorder,
            float fontSize, Action onClick, bool pill = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();

            var img = go.AddComponent<Image>();
            img.sprite = pill ? GetPillFillSprite() : GetRoundedPanelFillSprite();
            img.type = Image.Type.Sliced;
            img.color = fillColor;

            var borderGo = new GameObject("ButtonBorder");
            borderGo.transform.SetParent(go.transform, false);
            var borderImg = borderGo.AddComponent<Image>();
            borderImg.sprite = pill ? GetPillBorderSprite() : GetRoundedPanelBorderSprite();
            borderImg.type = Image.Type.Sliced;
            borderImg.color = HairlineBorder;
            borderImg.raycastTarget = false;
            StretchFull(borderImg.rectTransform);

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.disabledColor = new Color(0.45f, 0.48f, 0.55f, 0.55f);
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var motion = go.AddComponent<GlassInteractiveMotion>();
            motion.Configure(borderImg, img, HairlineBorder, accentBorder, 1.03f, true);

            var txt = CreateTMPText("Label", go.transform, fontSize, FontStyles.Bold, PorcelainWhite, TextAlignmentOptions.Center);
            txt.text = label;
            StretchFull(txt.rectTransform, 10f, 4f);
            return btn;
        }

        public static Toggle CreateGlassToggle(string name, Transform parent, string label, Action<bool> onChanged)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();

            var bg = go.AddComponent<Image>();
            bg.sprite = GetRoundedPanelFillSprite();
            bg.type = Image.Type.Sliced;
            bg.color = GlassButtonBg;

            var borderGo = new GameObject("ToggleBorder");
            borderGo.transform.SetParent(go.transform, false);
            var borderImg = borderGo.AddComponent<Image>();
            borderImg.sprite = GetRoundedPanelBorderSprite();
            borderImg.type = Image.Type.Sliced;
            borderImg.color = HairlineBorder;
            borderImg.raycastTarget = false;
            StretchFull(borderImg.rectTransform);

            var trackGo = new GameObject("SwitchTrack");
            trackGo.transform.SetParent(go.transform, false);
            var trackImg = trackGo.AddComponent<Image>();
            trackImg.sprite = GetPillFillSprite();
            trackImg.type = Image.Type.Sliced;
            trackImg.color = new Color(0.20f, 0.26f, 0.36f, 1f);
            var trackRt = trackImg.rectTransform;
            trackRt.anchorMin = new Vector2(0f, 0.5f);
            trackRt.anchorMax = new Vector2(0f, 0.5f);
            trackRt.pivot = new Vector2(0f, 0.5f);
            trackRt.anchoredPosition = new Vector2(12f, 0f);
            trackRt.sizeDelta = new Vector2(34f, 18f);

            var knobGo = new GameObject("SwitchActive");
            knobGo.transform.SetParent(trackGo.transform, false);
            var knobImg = knobGo.AddComponent<Image>();
            knobImg.sprite = GetPillFillSprite();
            knobImg.type = Image.Type.Sliced;
            knobImg.color = IonCyan;
            StretchFull(knobImg.rectTransform, 2f, 2f);

            var lbl = CreateTMPText("ToggleLabel", go.transform, 14f, FontStyles.Bold, PorcelainWhite, TextAlignmentOptions.MidlineLeft);
            lbl.text = label;
            lbl.rectTransform.anchorMin = Vector2.zero;
            lbl.rectTransform.anchorMax = Vector2.one;
            lbl.rectTransform.offsetMin = new Vector2(54f, 0f);
            lbl.rectTransform.offsetMax = new Vector2(-10f, 0f);

            var toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = trackImg;
            toggle.graphic = knobImg;
            toggle.isOn = false;
            toggle.onValueChanged.AddListener(v => onChanged?.Invoke(v));

            var motion = go.AddComponent<GlassInteractiveMotion>();
            motion.Configure(borderImg, bg, HairlineBorder, IonCyan, 1.02f, true);
            return toggle;
        }

        public static Slider CreateGlassSlider(string name, Transform parent, Action<float> onChanged)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();

            var bg = new GameObject("Background");
            bg.transform.SetParent(go.transform, false);
            var bgImg = bg.AddComponent<Image>();
            bgImg.sprite = GetPillFillSprite();
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.18f, 0.23f, 0.33f, 0.95f);
            StretchFull(bgImg.rectTransform, 0f, 8f);

            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(go.transform, false);
            StretchFull(fillArea.AddComponent<RectTransform>(), 0f, 8f);

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fillImg = fill.AddComponent<Image>();
            fillImg.sprite = GetPillFillSprite();
            fillImg.type = Image.Type.Sliced;
            fillImg.color = IonCyan;
            StretchFull(fillImg.rectTransform);

            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(go.transform, false);
            StretchFull(handleArea.AddComponent<RectTransform>(), 10f, 0f);

            var handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            var handleImg = handle.AddComponent<Image>();
            handleImg.sprite = GetCircleSprite();
            handleImg.color = PorcelainWhite;
            handleImg.rectTransform.sizeDelta = new Vector2(20f, 20f);

            var slider = go.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fillImg.rectTransform;
            slider.handleRect = handleImg.rectTransform;
            slider.targetGraphic = handleImg;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return slider;
        }

        public static TMP_Text CreateTMPText(string name, Transform parent, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<TextMeshProUGUI>();
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.textWrappingMode = TextWrappingModes.Normal;
            return txt;
        }

        private static Sprite CreateRoundedRectSprite(int size, float radiusPx, float borderThicknessPx, bool fillWithEdgeHighlight, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float half = size * 0.5f;
            float r = Mathf.Min(radiusPx, half - 2f);
            Vector2 innerHalf = new Vector2(half - r - 1f, half - r - 1f);
            float aa = 1.35f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - innerHalf;
                    float sd = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;

                    float outerAlpha = Mathf.Clamp01(0.5f - sd / aa);
                    if (borderThicknessPx > 0.01f)
                    {
                        float innerEdge = Mathf.Clamp01(0.5f - (sd + borderThicknessPx) / aa);
                        float ringAlpha = Mathf.Clamp01(outerAlpha - innerEdge);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, ringAlpha));
                    }
                    else
                    {
                        float highlight = 1f;
                        if (fillWithEdgeHighlight && sd > -2.2f && sd <= 0.5f)
                        {
                            // Subtle translucent top/edge rim shimmer inside fill sprite
                            float rim = Mathf.Clamp01(1f - Mathf.Abs(sd + 1.0f) / 1.4f);
                            float topBias = p.y > 0f ? 1.15f : 0.7f;
                            highlight = 1f + 0.16f * rim * topBias;
                        }
                        tex.SetPixel(x, y, new Color(Mathf.Min(1f, highlight), Mathf.Min(1f, highlight), Mathf.Min(1f, highlight), outerAlpha));
                    }
                }
            }

            tex.Apply();
            int b = Mathf.Clamp(Mathf.RoundToInt(radiusPx + 2f), 4, size / 2 - 2);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite CreateCircleSprite(int size, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float half = size * 0.5f;
            float radius = half - 1.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                    float alpha = Mathf.Clamp01(0.5f - (dist - radius) / 1.4f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
