using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ProjectTest.Menu
{
    public enum MenuIcon
    {
        None,
        Play,
        Gear,
        Settings,
        Exit,
        Back,
        Server,
        Reset,
        Head,
        Glasses,
        Shirt,
        Pants,
        Shoes,
        Backpack,
        Graphics,
        Audio,
        Controls,
        Hud,
        General
    }

    public static class MenuUI
    {
        public static readonly Color SlabLight = new Color32(233, 232, 223, 255);
        public static readonly Color SlabDark = new Color32(16, 17, 14, 255);
        public static readonly Color SlabSelected = new Color32(69, 70, 59, 255);
        public static readonly Color SlabSide = new Color32(37, 38, 33, 230);
        public static readonly Color SlabTop = new Color32(56, 58, 50, 230);
        public static readonly Color SlabBottom = new Color32(8, 9, 7, 230);

        public static readonly Color Ink = new Color(0.086f, 0.102f, 0.122f, 0.94f);
        public static readonly Color PanelDark = new Color(0.086f, 0.102f, 0.122f, 0.94f);
        public static readonly Color PanelGlass = new Color(0.055f, 0.068f, 0.082f, 0.74f);
        public static readonly Color CardBg = new Color(0.115f, 0.135f, 0.160f, 0.92f);
        public static readonly Color Border = new Color(1f, 1f, 1f, 0.13f);
        public static readonly Color BorderActive = new Color(0.722f, 0.682f, 0.424f, 0.90f);
        public static readonly Color TextColor = new Color(0.945f, 0.953f, 0.965f, 1f);
        public static readonly Color TextDark = new Color(0.078f, 0.094f, 0.114f, 1f);
        public static readonly Color Muted = new Color(0.604f, 0.639f, 0.686f, 1f);
        public static readonly Color Accent = new Color(0.918f, 0.925f, 0.937f, 1f);
        public static readonly Color AccentBright = new Color(0.957f, 0.965f, 0.976f, 1f);
        public static readonly Color StatusGreen = new Color(0.36f, 0.78f, 0.50f, 1f);
        public static readonly Color StatusIce = new Color(0.66f, 0.76f, 0.82f, 1f);
        public static readonly Color Danger = new Color(0.761f, 0.255f, 0.231f, 1f);
        public static readonly Color DangerDeep = new Color(0.549f, 0.169f, 0.149f, 1f);

        private static Font font;
        private static AudioClip clickClip;
        private static AudioSource clickSource;
        private static Sprite roundedSprite;
        private static Sprite roundedOutlineSprite;
        private static Sprite pillSprite;
        private static readonly Dictionary<MenuIcon, Sprite> iconCache = new Dictionary<MenuIcon, Sprite>();

        public static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Sprite RoundedSprite => roundedSprite != null ? roundedSprite : roundedSprite = BuildRoundedRectSprite(64, 14f, 0f);
        public static Sprite RoundedOutlineSprite => roundedOutlineSprite != null ? roundedOutlineSprite : roundedOutlineSprite = BuildRoundedRectSprite(64, 14f, 2.2f);
        public static Sprite PillSprite => pillSprite != null ? pillSprite : pillSprite = BuildRoundedRectSprite(64, 30f, 0f);

        public static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent && parent.gameObject.layer == 5) go.layer = 5;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static RectTransform Box(string name, Transform parent, Vector2 min, Vector2 max, Color color, bool rounded = true)
        {
            RectTransform rect = Rect(name, parent, min, max);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (rounded)
            {
                image.sprite = RoundedSprite;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1.6f;
            }
            return rect;
        }

        public static RectTransform OutlineBox(string name, Transform parent, Vector2 min, Vector2 max, Color fill,
            Color? border = null, float thickness = 1f)
        {
            RectTransform rect = Box(name, parent, min, max, fill, true);
            RectTransform borderRect = Rect("Border", rect, Vector2.zero, Vector2.one);
            Image borderImg = borderRect.gameObject.AddComponent<Image>();
            borderImg.sprite = RoundedOutlineSprite;
            borderImg.type = Image.Type.Sliced;
            borderImg.pixelsPerUnitMultiplier = Mathf.Clamp(1.6f / Mathf.Max(0.5f, thickness), 0.8f, 2.2f);
            borderImg.color = border ?? Border;
            borderImg.raycastTarget = false;
            return rect;
        }

        public static Image AddIcon(Transform parent, MenuIcon icon, Vector2 min, Vector2 max, Color color)
        {
            if (icon == MenuIcon.None) return null;
            RectTransform rect = Rect("Icon", parent, min, max);
            Image img = rect.gameObject.AddComponent<Image>();
            img.sprite = GetIcon(icon);
            img.preserveAspect = true;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, Vector2 min, Vector2 max,
            Color? color = null, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var rect = Rect(name, parent, min, max);
            Text label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = color ?? TextColor;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        public static Button Button(string name, Transform parent, string text, Vector2 min, Vector2 max,
            UnityAction clicked, bool primary = false, MenuIcon icon = MenuIcon.None)
        {
            RectTransform rect = OutlineBox(name, parent, min, max,
                primary ? Accent : Ink,
                primary ? AccentBright : Border,
                primary ? 1.2f : 1f);
            Image image = rect.GetComponent<Image>();
            image.raycastTarget = true;

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = primary ? new Color(1f, 1f, 1f, 1f) : new Color(1.38f, 1.40f, 1.44f, 1f);
            colors.pressedColor = primary ? new Color(0.82f, 0.84f, 0.82f, 1f) : new Color(0.75f, 0.78f, 0.80f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                PlayClick();
                clicked?.Invoke();
            });

            Color fg = primary ? TextDark : TextColor;
            float textStartX = icon != MenuIcon.None ? 0.16f : 0.07f;

            if (icon != MenuIcon.None)
            {
                AddIcon(rect, icon, new Vector2(0.045f, 0.22f), new Vector2(0.135f, 0.78f),
                    primary ? TextDark : new Color(0.86f, 0.88f, 0.90f, 0.95f));
            }

            Text label = Label("Label", rect, text, primary ? 19 : 16,
                new Vector2(textStartX, 0f), new Vector2(0.94f, 1f), fg);
            label.fontStyle = primary ? FontStyle.Bold : FontStyle.Normal;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 11;
            label.resizeTextMaxSize = primary ? 20 : 17;

            return button;
        }

        internal static RectTransform Place(string name, Transform parent, float x, float y, float w, float h, float z = 0f)
        {
            var rect = Rect(name, parent, Vector2.up, Vector2.up);
            rect.pivot = Vector2.up;
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition3D = new Vector3(x, -y, z);
            return rect;
        }

        internal static (Image side, Image top, Image bottom) Extrude(RectTransform root, float depth, Color sideColor)
        {
            Image Wall(string name, float y, float w, float h, Quaternion rotation, Color color)
            {
                var t = Place(name, root, 0, y, w, h);
                t.localRotation = rotation;
                var image = t.gameObject.AddComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
                return image;
            }
            var size = root.rect.size;
            var fold = Quaternion.Euler(-90, 0, 0);
            return (Wall("Side", 0, depth, size.y, Quaternion.Euler(0,-90,0), sideColor),
                Wall("Top", 0, size.x, depth, fold, SlabTop),
                Wall("Bottom", size.y, size.x, depth, fold, SlabBottom));
        }

        internal sealed class Slab : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, IPointerUpHandler
        {
            private RectTransform plate;
            private RawImage face;
            private Image side, top, bottom;
            private Text label;
            private CanvasGroup group;
            private MainMenuController menu;
            private int index;
            private bool pressed;
            private float lift;
            public bool Selected { get; set; }
            public Button Button { get; private set; }

            public void Init(string text, Texture paint, MainMenuController owner, int row)
            {
                menu = owner;
                index = row;
                Selected = row == 0;
                var rect = (RectTransform)transform;
                plate = Place("Plate", rect, 0, 0, rect.rect.width, rect.rect.height);
                group = plate.gameObject.AddComponent<CanvasGroup>();
                var shade = Box("Shadow", plate, Vector2.zero, Vector2.one, new Color(.02f,.03f,.05f,.4f));
                shade.anchoredPosition3D = new Vector3(-10,-8,26);
                (side, top, bottom) = Extrude(plate, 17.3f, SlabSide);
                face = Rect("Ink", plate, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
                face.texture = paint;
                if(row==4){
                    var snow=Rect("Solstice",plate,new Vector2(.024f,.09f),new Vector2(.142f,.91f)).gameObject.AddComponent<RawImage>();
                    snow.texture=Resources.Load<Texture2D>("Frost/6");snow.raycastTarget=false;
                }else AddIcon(plate,new[]{MenuIcon.Play,MenuIcon.Gear,MenuIcon.Settings,MenuIcon.Exit}[row],new Vector2(.043f,.24f),new Vector2(.117f,.76f),StatusIce);
                label = Label("Label", plate, text, row==4?18:20, new Vector2(.16f,0), new Vector2(.98f,1));
                label.fontStyle = FontStyle.Bold;
                label.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0,-1);
                Button = gameObject.AddComponent<Button>();
                Button.targetGraphic = face;
                Button.navigation = new Navigation { mode = Navigation.Mode.None };
                Button.transition = Selectable.Transition.None;
                Paint(Selected ? 1f : 0f);
            }

            public void OnPointerEnter(PointerEventData e) => menu.Select(index);
            public void OnPointerDown(PointerEventData e) { menu.Select(index); pressed = true; }
            public void OnPointerUp(PointerEventData e) => pressed = false;
            private void OnDisable() => pressed = false;

            private void Update()
            {
                float target = pressed ? .45f : Selected ? 1f : 0f;
                if (lift == target) return;
                Paint(Mathf.Abs(target - lift) < .002f ? target : Mathf.Lerp(lift, target, 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime)));
            }

            private void Paint(float amount)
            {
                lift = amount;
                // Keep the hit row fixed; only its extruded face travels towards the eye.
                plate.anchoredPosition3D = new Vector3(11.5f,0,-26.9f) * lift;
                group.alpha = .85f + .15f * lift;
                face.color = index==4?Color.Lerp(new Color32(116,35,48,236),new Color32(170,52,61,250),lift):Color.Lerp(new Color32(16,17,14,135), new Color32(69,70,59,227), lift);
                label.color = Color.Lerp(new Color32(213,213,207,255), new Color32(238,224,165,255), lift);
                side.color = Color.Lerp(SlabSide, new Color32(119,121,110,230), lift);
                top.color = Color.Lerp(SlabTop, new Color32(197,198,187,230), lift);
                bottom.color = Color.Lerp(SlabBottom, new Color32(87,89,79,230), lift);
            }
        }

        public static Slider Slider(string name, Transform parent, Vector2 min, Vector2 max, float minimum,
            float maximum, float value, UnityAction<float> changed, bool wholeNumbers = false)
        {
            var rect = Rect(name, parent, min, max);
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.minValue = minimum;
            slider.maxValue = maximum;
            slider.wholeNumbers = wholeNumbers;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };

            RectTransform track = Box("Track", rect, new Vector2(0f, 0.39f), new Vector2(1f, 0.61f), new Color(0.14f, 0.16f, 0.18f, 0.95f), true);
            track.GetComponent<Image>().sprite = PillSprite;

            var fillArea = Rect("Fill area", rect, new Vector2(0.01f, 0.41f), new Vector2(0.99f, 0.59f));
            RectTransform fill = Box("Fill", fillArea, Vector2.zero, Vector2.one, Accent, true);
            fill.GetComponent<Image>().sprite = PillSprite;
            slider.fillRect = fill;

            var handleArea = Rect("Handle area", rect, new Vector2(0.02f, 0f), new Vector2(0.98f, 1f));
            RectTransform handle = Box("Handle", handleArea, new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), AccentBright, true);
            handle.sizeDelta = new Vector2(14f, 0f);
            Image handleImage = handle.GetComponent<Image>();
            handleImage.sprite = PillSprite;
            handleImage.raycastTarget = true;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;

            Image hitArea = rect.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(changed);
            return slider;
        }

        public static Button Toggle(string name, Transform parent, Vector2 min, Vector2 max, bool value,
            UnityAction<bool> changed, string onText = "ВКЛ", string offText = "ВЫКЛ")
        {
            RectTransform rect = OutlineBox(name, parent, min, max, CardBg, Border, 1f);
            Image bg = rect.GetComponent<Image>();
            bg.raycastTarget = true;

            RectTransform offSide = Box("Off", rect, new Vector2(0.03f, 0.11f), new Vector2(0.49f, 0.89f),
                value ? Color.clear : new Color(0.22f, 0.25f, 0.28f, 0.95f), true);
            RectTransform onSide = Box("On", rect, new Vector2(0.51f, 0.11f), new Vector2(0.97f, 0.89f),
                value ? Accent : Color.clear, true);
            Text offLabel = Label("OffLabel", offSide, offText, 12, Vector2.zero, Vector2.one, value ? Muted : TextColor, TextAnchor.MiddleCenter);
            Text onLabel = Label("OnLabel", onSide, onText, 12, Vector2.zero, Vector2.one, value ? TextDark : Muted, TextAnchor.MiddleCenter);
            offLabel.fontStyle = value ? FontStyle.Normal : FontStyle.Bold;
            onLabel.fontStyle = value ? FontStyle.Bold : FontStyle.Normal;

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            bool state = value;
            button.onClick.AddListener(() =>
            {
                PlayClick();
                state = !state;
                offSide.GetComponent<Image>().color = state ? Color.clear : new Color(0.22f, 0.25f, 0.28f, 0.95f);
                onSide.GetComponent<Image>().color = state ? Accent : Color.clear;
                offLabel.color = state ? Muted : TextColor;
                onLabel.color = state ? TextDark : Muted;
                offLabel.fontStyle = state ? FontStyle.Normal : FontStyle.Bold;
                onLabel.fontStyle = state ? FontStyle.Bold : FontStyle.Normal;
                changed?.Invoke(state);
            });
            return button;
        }

        public static RectTransform Segmented(string name, Transform parent, Vector2 min, Vector2 max,
            string[] options, int selected, UnityAction<int> changed)
        {
            RectTransform group = OutlineBox(name, parent, min, max, CardBg, Border, 1f);
            int count = options.Length;
            var backgrounds = new Image[count];
            var labels = new Text[count];
            int current = Mathf.Clamp(selected, 0, count - 1);

            for (int i = 0; i < count; i++)
            {
                int idx = i;
                float x0 = i / (float)count;
                float x1 = (i + 1) / (float)count;
                RectTransform cell = Box("Option " + i, group,
                    new Vector2(x0 + 0.009f, 0.10f), new Vector2(x1 - 0.009f, 0.90f),
                    idx == current ? Accent : Color.clear, true);
                Image img = cell.GetComponent<Image>();
                img.raycastTarget = true;
                backgrounds[i] = img;

                Text lbl = Label("Label", cell, options[i], 12, Vector2.zero, Vector2.one,
                    idx == current ? TextDark : TextColor, TextAnchor.MiddleCenter);
                lbl.fontStyle = idx == current ? FontStyle.Bold : FontStyle.Normal;
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 10;
                lbl.resizeTextMaxSize = 12;
                labels[i] = lbl;

                Button btn = cell.gameObject.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                btn.onClick.AddListener(() =>
                {
                    if (current == idx) return;
                    PlayClick();
                    current = idx;
                    for (int j = 0; j < count; j++)
                    {
                        bool active = j == current;
                        backgrounds[j].color = active ? Accent : Color.clear;
                        labels[j].color = active ? TextDark : TextColor;
                        labels[j].fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                    }
                    changed?.Invoke(idx);
                });
            }
            return group;
        }

        public static void FadeIn(GameObject target, float duration = 0.15f)
        {
            if (target == null) return;
            var fader = target.GetComponent<UiFade>();
            if (fader == null) fader = target.AddComponent<UiFade>();
            fader.Begin(duration);
        }

        public static void PlayClick()
        {
            float vol = GamePreferences.Volume;
            if (vol <= 0.001f || (!GamePreferences.MenuSound && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu")) return;
            EnsureClickAudio();
            if (clickSource != null && clickClip != null)
                clickSource.PlayOneShot(clickClip, 0.22f * vol);
        }

        private static void EnsureClickAudio()
        {
            if (clickClip == null)
            {
                const int sampleRate = 22050;
                int length = sampleRate / 55;
                clickClip = AudioClip.Create("UI_Click", length, 1, sampleRate, false);
                var data = new float[length];
                for (int i = 0; i < length; i++)
                {
                    float t = i / (float)length;
                    float env = Mathf.Pow(1f - t, 3.2f);
                    float freq = Mathf.Lerp(950f, 280f, t);
                    float tone = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sampleRate));
                    data[i] = tone * env * 0.55f;
                }
                clickClip.SetData(data, 0);
            }
            if (clickSource == null)
            {
                var go = new GameObject("UI Audio");
                Object.DontDestroyOnLoad(go);
                clickSource = go.AddComponent<AudioSource>();
                clickSource.playOnAwake = false;
                clickSource.spatialBlend = 0f;
            }
        }

        public static Canvas Canvas(string name, Transform parent, Camera camera = null, int order = 20)
        {
            var rect = Rect(name, parent, Vector2.zero, Vector2.one);
            Canvas canvas = rect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = camera != null ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            canvas.sortingOrder = order;
            CanvasScaler scaler = rect.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            rect.gameObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("Menu EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var input = go.GetComponent<InputSystemUIInputModule>();
            input.AssignDefaultActions();
            input.pointerBehavior = UIPointerBehavior.SingleMouseOrPenButMultiTouchAndTrack;
        }

        // --- Procedural 9-slice rounded sprites & vector SDF icons ---

        private static Sprite BuildRoundedRectSprite(int size, float radius, float borderThickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = borderThickness > 0f ? "MenuUI_RoundedOutline" : "MenuUI_RoundedFill",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = size * 0.5f;
            Vector2 b = new Vector2(half - radius - 1f, half - radius - 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float d = SdRoundedBox(p, b, radius);
                    float a;
                    if (borderThickness <= 0f)
                    {
                        a = Mathf.Clamp01(0.5f - d);
                    }
                    else
                    {
                        float outer = Mathf.Clamp01(0.5f - d);
                        float inner = Mathf.Clamp01(0.5f - (d + borderThickness));
                        a = Mathf.Clamp01(outer - inner);
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            float pad = Mathf.Min(radius + 2f, size * 0.45f);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(pad, pad, pad, pad));
        }

        private static Sprite GetIcon(MenuIcon icon)
        {
            if (iconCache.TryGetValue(icon, out Sprite cached) && cached != null) return cached;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "MenuIcon_" + icon,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    // Normalized [-1, 1] coordinates
                    Vector2 p = new Vector2((x + 0.5f) / S * 2f - 1f, (y + 0.5f) / S * 2f - 1f);
                    float d = EvaluateIconSdf(icon, p);
                    float a = Mathf.Clamp01(0.5f - d * (S * 0.45f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            iconCache[icon] = sp;
            return sp;
        }

        private static float EvaluateIconSdf(MenuIcon icon, Vector2 p)
        {
            switch (icon)
            {
                case MenuIcon.Play:
                    return SdTriangle(p - new Vector2(0.08f, 0f), new Vector2(-0.52f, -0.58f), new Vector2(-0.52f, 0.58f), new Vector2(0.58f, 0f)) - 0.06f;

                case MenuIcon.Gear:
                case MenuIcon.Backpack:
                {
                    float body = SdRoundedBox(p - new Vector2(0f, -0.06f), new Vector2(0.46f, 0.54f), 0.14f);
                    float handle = Mathf.Abs(SdRoundedBox(p - new Vector2(0f, 0.52f), new Vector2(0.20f, 0.16f), 0.08f)) - 0.055f;
                    float pocketCut = SdRoundedBox(p - new Vector2(0f, -0.24f), new Vector2(0.30f, 0.20f), 0.06f);
                    float pocketLine = Mathf.Abs(pocketCut) - 0.035f;
                    float lidLine = SdSegment(p, new Vector2(-0.40f, 0.16f), new Vector2(0.40f, 0.16f)) - 0.035f;
                    float shape = Mathf.Min(body, handle);
                    return Mathf.Max(shape, -Mathf.Min(pocketLine, lidLine));
                }

                case MenuIcon.Settings:
                {
                    float r = p.magnitude;
                    float ang = Mathf.Atan2(p.y, p.x);
                    float teeth = 0.56f + 0.13f * Mathf.Clamp(Mathf.Cos(ang * 8f) * 3.2f, -1f, 1f);
                    float outer = r - teeth;
                    float hole = 0.25f - r;
                    return Mathf.Max(outer, hole);
                }

                case MenuIcon.Exit:
                {
                    float frameOuter = SdRoundedBox(p - new Vector2(-0.18f, 0f), new Vector2(0.42f, 0.64f), 0.10f);
                    float frameInner = SdRoundedBox(p - new Vector2(-0.18f, 0f), new Vector2(0.28f, 0.50f), 0.05f);
                    float doorFrame = Mathf.Max(frameOuter, -frameInner);
                    float cutRight = SdBox(p - new Vector2(0.24f, 0f), new Vector2(0.28f, 0.36f));
                    doorFrame = Mathf.Max(doorFrame, -cutRight);
                    float shaft = SdSegment(p, new Vector2(-0.08f, 0f), new Vector2(0.62f, 0f)) - 0.075f;
                    float head1 = SdSegment(p, new Vector2(0.36f, 0.26f), new Vector2(0.64f, 0f)) - 0.075f;
                    float head2 = SdSegment(p, new Vector2(0.36f, -0.26f), new Vector2(0.64f, 0f)) - 0.075f;
                    return Mathf.Min(doorFrame, Mathf.Min(shaft, Mathf.Min(head1, head2)));
                }

                case MenuIcon.Back:
                {
                    float shaft = SdSegment(p, new Vector2(-0.48f, 0f), new Vector2(0.56f, 0f)) - 0.08f;
                    float top = SdSegment(p, new Vector2(-0.52f, 0f), new Vector2(-0.04f, 0.44f)) - 0.08f;
                    float bot = SdSegment(p, new Vector2(-0.52f, 0f), new Vector2(-0.04f, -0.44f)) - 0.08f;
                    return Mathf.Min(shaft, Mathf.Min(top, bot));
                }

                case MenuIcon.Server:
                {
                    float row1 = SdRoundedBox(p - new Vector2(0f, 0.44f), new Vector2(0.62f, 0.16f), 0.06f);
                    float row2 = SdRoundedBox(p, new Vector2(0.62f, 0.16f), 0.06f);
                    float row3 = SdRoundedBox(p - new Vector2(0f, -0.44f), new Vector2(0.62f, 0.16f), 0.06f);
                    float d = Mathf.Min(row1, Mathf.Min(row2, row3));
                    float dot1 = (p - new Vector2(-0.40f, 0.44f)).magnitude - 0.06f;
                    float dot2 = (p - new Vector2(-0.40f, 0f)).magnitude - 0.06f;
                    float dot3 = (p - new Vector2(-0.40f, -0.44f)).magnitude - 0.06f;
                    return Mathf.Max(d, -Mathf.Min(dot1, Mathf.Min(dot2, dot3)));
                }

                case MenuIcon.Reset:
                {
                    float ring = Mathf.Abs(p.magnitude - 0.48f) - 0.085f;
                    float gap = SdBox(p - new Vector2(0.36f, 0.36f), new Vector2(0.24f, 0.24f));
                    float arc = Mathf.Max(ring, -gap);
                    float a1 = SdSegment(p, new Vector2(0.14f, 0.56f), new Vector2(0.48f, 0.48f)) - 0.075f;
                    float a2 = SdSegment(p, new Vector2(0.42f, 0.18f), new Vector2(0.48f, 0.48f)) - 0.075f;
                    return Mathf.Min(arc, Mathf.Min(a1, a2));
                }

                case MenuIcon.Head:
                {
                    float dome = (p - new Vector2(0f, -0.05f)).magnitude - 0.56f;
                    float cut = -p.y - 0.12f;
                    float rim = SdRoundedBox(p - new Vector2(0f, -0.14f), new Vector2(0.62f, 0.09f), 0.04f);
                    return Mathf.Min(Mathf.Max(dome, cut), rim);
                }

                case MenuIcon.Glasses:
                {
                    float l = SdRoundedBox(p - new Vector2(-0.36f, 0f), new Vector2(0.26f, 0.22f), 0.10f);
                    float r = SdRoundedBox(p - new Vector2(0.36f, 0f), new Vector2(0.26f, 0.22f), 0.10f);
                    float bridge = SdSegment(p, new Vector2(-0.14f, 0.06f), new Vector2(0.14f, 0.06f)) - 0.065f;
                    return Mathf.Min(Mathf.Min(l, r), bridge);
                }

                case MenuIcon.Shirt:
                {
                    float torso = SdRoundedBox(p - new Vector2(0f, -0.08f), new Vector2(0.38f, 0.52f), 0.07f);
                    float sleeves = SdRoundedBox(p - new Vector2(0f, 0.24f), new Vector2(0.68f, 0.20f), 0.08f);
                    float neck = (p - new Vector2(0f, 0.50f)).magnitude - 0.20f;
                    return Mathf.Max(Mathf.Min(torso, sleeves), -neck);
                }

                case MenuIcon.Pants:
                {
                    float waist = SdRoundedBox(p - new Vector2(0f, 0.44f), new Vector2(0.42f, 0.14f), 0.05f);
                    float legL = SdRoundedBox(p - new Vector2(-0.22f, -0.12f), new Vector2(0.18f, 0.52f), 0.06f);
                    float legR = SdRoundedBox(p - new Vector2(0.22f, -0.12f), new Vector2(0.18f, 0.52f), 0.06f);
                    return Mathf.Min(waist, Mathf.Min(legL, legR));
                }

                case MenuIcon.Shoes:
                {
                    float shaft = SdRoundedBox(p - new Vector2(-0.22f, 0.14f), new Vector2(0.22f, 0.40f), 0.07f);
                    float foot = SdRoundedBox(p - new Vector2(0.08f, -0.26f), new Vector2(0.54f, 0.18f), 0.09f);
                    return Mathf.Min(shaft, foot);
                }

                case MenuIcon.Graphics:
                {
                    float outer = SdRoundedBox(p - new Vector2(0f, 0.10f), new Vector2(0.66f, 0.44f), 0.08f);
                    float inner = SdRoundedBox(p - new Vector2(0f, 0.10f), new Vector2(0.52f, 0.30f), 0.04f);
                    float stand = SdSegment(p, new Vector2(0f, -0.34f), new Vector2(0f, -0.56f)) - 0.07f;
                    float foot = SdSegment(p, new Vector2(-0.30f, -0.56f), new Vector2(0.30f, -0.56f)) - 0.065f;
                    return Mathf.Min(Mathf.Max(outer, -inner), Mathf.Min(stand, foot));
                }

                case MenuIcon.Audio:
                {
                    float box = SdRoundedBox(p - new Vector2(-0.42f, 0f), new Vector2(0.18f, 0.24f), 0.05f);
                    float cone = SdTriangle(p, new Vector2(-0.30f, 0.22f), new Vector2(-0.30f, -0.22f), new Vector2(0.12f, 0.50f));
                    float cone2 = SdTriangle(p, new Vector2(-0.30f, -0.22f), new Vector2(0.12f, -0.50f), new Vector2(0.12f, 0.50f));
                    float w1 = Mathf.Max(Mathf.Abs((p - new Vector2(0.10f, 0f)).magnitude - 0.30f) - 0.055f, -(p.x - 0.18f));
                    float w2 = Mathf.Max(Mathf.Abs((p - new Vector2(0.10f, 0f)).magnitude - 0.52f) - 0.055f, -(p.x - 0.26f));
                    return Mathf.Min(Mathf.Min(box, Mathf.Min(cone, cone2)), Mathf.Min(w1, w2));
                }

                case MenuIcon.Controls:
                {
                    float ring = Mathf.Abs(p.magnitude - 0.44f) - 0.07f;
                    float h1 = SdSegment(p, new Vector2(-0.68f, 0f), new Vector2(-0.24f, 0f)) - 0.06f;
                    float h2 = SdSegment(p, new Vector2(0.24f, 0f), new Vector2(0.68f, 0f)) - 0.06f;
                    float v1 = SdSegment(p, new Vector2(0f, -0.68f), new Vector2(0f, -0.24f)) - 0.06f;
                    float v2 = SdSegment(p, new Vector2(0f, 0.24f), new Vector2(0f, 0.68f)) - 0.06f;
                    return Mathf.Min(ring, Mathf.Min(Mathf.Min(h1, h2), Mathf.Min(v1, v2)));
                }

                case MenuIcon.Hud:
                {
                    float b1 = SdRoundedBox(p - new Vector2(-0.32f, 0.32f), new Vector2(0.24f, 0.20f), 0.06f);
                    float b2 = SdRoundedBox(p - new Vector2(0.32f, 0.32f), new Vector2(0.24f, 0.20f), 0.06f);
                    float b3 = SdRoundedBox(p - new Vector2(0f, -0.32f), new Vector2(0.56f, 0.20f), 0.06f);
                    return Mathf.Min(b1, Mathf.Min(b2, b3));
                }

                case MenuIcon.General:
                {
                    float l1 = SdSegment(p, new Vector2(-0.56f, 0.36f), new Vector2(0.56f, 0.36f)) - 0.055f;
                    float l2 = SdSegment(p, new Vector2(-0.56f, 0f), new Vector2(0.56f, 0f)) - 0.055f;
                    float l3 = SdSegment(p, new Vector2(-0.56f, -0.36f), new Vector2(0.56f, -0.36f)) - 0.055f;
                    float k1 = (p - new Vector2(-0.18f, 0.36f)).magnitude - 0.13f;
                    float k2 = (p - new Vector2(0.22f, 0f)).magnitude - 0.13f;
                    float k3 = (p - new Vector2(-0.10f, -0.36f)).magnitude - 0.13f;
                    return Mathf.Min(Mathf.Min(l1, Mathf.Min(l2, l3)), Mathf.Min(k1, Mathf.Min(k2, k3)));
                }

                default:
                    return 1f;
            }
        }

        private static float SdBox(Vector2 p, Vector2 b)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x) - b.x, Mathf.Abs(p.y) - b.y);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        }

        private static float SdRoundedBox(Vector2 p, Vector2 b, float r)
        {
            return SdBox(p, b) - r;
        }

        private static float SdSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        private static float SdTriangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Mathf.Max(1e-6f, Vector2.Dot(e0, e0)));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Mathf.Max(1e-6f, Vector2.Dot(e1, e1)));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Mathf.Max(1e-6f, Vector2.Dot(e2, e2)));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(Vector2.Min(
                new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private sealed class UiFade : MonoBehaviour
        {
            private CanvasGroup group;
            private float duration;
            private float elapsed;

            public void Begin(float time)
            {
                group = GetComponent<CanvasGroup>();
                if (group == null) group = gameObject.AddComponent<CanvasGroup>();
                duration = Mathf.Max(0.01f, time);
                elapsed = 0f;
                group.alpha = 0f;
                enabled = true;
            }

            private void Update()
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                group.alpha = t * (2f - t);
                if (t >= 1f) enabled = false;
            }
        }
    }
}
