using ElectricRide.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>Small helpers to build the uGUI hierarchy from code with generated sprites.</summary>
    public static class UIFactory
    {
        public static readonly Color Accent = new Color(0.24f, 0.86f, 0.52f, 1f);
        public static readonly Color Panel = new Color(0.04f, 0.05f, 0.06f, 0.62f);
        public static readonly Color ButtonIdle = new Color(0f, 0f, 0f, 0.45f);

        public static readonly Color TextDim = new Color(1f, 1f, 1f, 0.62f);
        public static readonly Color Card = new Color(0.07f, 0.08f, 0.1f, 0.92f);
        public static readonly Color CardLight = new Color(0.13f, 0.15f, 0.18f, 0.95f);

        static Sprite circle, ring, rounded, roundedSmall;
        static Font font, fontRegular, fontSemi, fontBold, fontBlack, fontDisplay;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            circle = ring = rounded = roundedSmall = null;
            font = fontRegular = fontSemi = fontBold = fontBlack = fontDisplay = null;
        }

        static Font LoadFont(ref Font cache, string name)
        {
            if (cache == null) cache = Resources.Load<Font>("ElectricRide/Fonts/" + name);
            return cache != null ? cache : DefaultFont;
        }

        /// <summary>Montserrat (OFL) in four weights, Anton for titles; Unity's font as fallback.</summary>
        public static Font Regular => LoadFont(ref fontRegular, "Montserrat-Regular");
        public static Font SemiBold => LoadFont(ref fontSemi, "Montserrat-SemiBold");
        public static Font Bold => LoadFont(ref fontBold, "Montserrat-Bold");
        public static Font ExtraBold => LoadFont(ref fontBlack, "Montserrat-ExtraBold");
        public static Font Display => LoadFont(ref fontDisplay, "Anton-Regular");

        public static Sprite RoundedSmall
        {
            get
            {
                if (roundedSmall == null)
                {
                    var t = ProceduralTextures.RoundedRect(48, 14);
                    roundedSmall = Sprite.Create(t, new Rect(0, 0, 48, 48), new Vector2(0.5f, 0.5f), 100f, 0,
                        SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));
                }
                return roundedSmall;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle == null)
                {
                    var t = ProceduralTextures.Circle(256, 0.02f);
                    circle = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
                }
                return circle;
            }
        }

        public static Sprite Ring
        {
            get
            {
                if (ring == null)
                {
                    var t = ProceduralTextures.Circle(256, 0.02f, true, 0.06f);
                    ring = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
                }
                return ring;
            }
        }

        public static Sprite Rounded
        {
            get
            {
                if (rounded == null)
                {
                    var t = ProceduralTextures.RoundedRect(96, 32);
                    rounded = Sprite.Create(t, new Rect(0, 0, 96, 96), new Vector2(0.5f, 0.5f), 100f, 0,
                        SpriteMeshType.FullRect, new Vector4(34, 34, 34, 34));
                }
                return rounded;
            }
        }

        public static Font DefaultFont
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static RectTransform NewRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image AddImage(RectTransform rt, Sprite sprite, Color color, bool raycast = true)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite == Rounded || sprite == RoundedSmall) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        static Font FontFor(FontStyle style)
        {
            switch (style)
            {
                case FontStyle.Normal: return Regular;
                case FontStyle.Italic: return SemiBold;
                case FontStyle.BoldAndItalic: return ExtraBold;
                default: return Bold;
            }
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter,
            FontStyle style = FontStyle.Bold)
        {
            var rt = Stretch("Label", parent);
            var t = rt.gameObject.AddComponent<Text>();
            var f = FontFor(style);
            t.font = f;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            // Montserrat ships real weights: only fall back to synthetic bold with Unity's font
            t.fontStyle = f == DefaultFont ? style : FontStyle.Normal;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        /// <summary>Round touch button with a coloured ring and a caption.</summary>
        public static HoldButton RoundButton(Transform parent, string name, string caption, Vector2 anchor, Vector2 pos, float size, Color ringColor, int fontSize = 30)
        {
            var rt = NewRect(name, parent, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            var bg = AddImage(rt, Circle, ButtonIdle);
            var ringRt = Stretch("Ring", rt);
            AddImage(ringRt, Ring, ringColor, false);
            Label(rt, caption, fontSize, Color.white);
            var btn = rt.gameObject.AddComponent<HoldButton>();
            btn.visual = bg;
            btn.idle = ButtonIdle;
            btn.held = new Color(ringColor.r, ringColor.g, ringColor.b, 0.7f);
            return btn;
        }

        /// <summary>Pill-shaped button (rounded rectangle).</summary>
        public static HoldButton PillButton(Transform parent, string name, string caption, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize = 30)
        {
            var rt = NewRect(name, parent, anchor, new Vector2(0.5f, 0.5f), pos, size);
            var bg = AddImage(rt, Rounded, new Color(Accent.r * 0.5f, Accent.g * 0.5f, Accent.b * 0.5f, 0.85f));
            Label(rt, caption, fontSize, Color.white);
            var btn = rt.gameObject.AddComponent<HoldButton>();
            btn.visual = bg;
            btn.idle = bg.color;
            btn.held = new Color(Accent.r, Accent.g, Accent.b, 0.95f);
            return btn;
        }
    }
}
