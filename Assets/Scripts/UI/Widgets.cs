using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>Reusable menu controls built from code: buttons, segmented choices, sliders, text fields, stat cards.</summary>
    public static class Widgets
    {
        public static Texture2D Icon(string name) => Resources.Load<Texture2D>("ElectricRide/Art/ui_" + name);

        public static HoldButton Button(RectTransform parent, string caption, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
            Color color, Action onTap, int fontSize = 26)
        {
            var rt = UIFactory.NewRect("Button_" + caption, parent, anchor, pivot, pos, size);
            var bg = UIFactory.AddImage(rt, UIFactory.RoundedSmall, color);
            UIFactory.Label(rt, caption, fontSize, Color.white);
            var btn = rt.gameObject.AddComponent<HoldButton>();
            btn.visual = bg;
            btn.idle = color;
            btn.held = Color.Lerp(color, Color.white, 0.25f);
            if (onTap != null) btn.Pressed += onTap;
            return btn;
        }

        /// <summary>Red of every close button.</summary>
        public static readonly Color CloseRed = new Color(0.9f, 0.14f, 0.18f, 1f);

        /// <summary>
        /// Red round close button with a white cross and a white rim, easy to see on any
        /// background. The touch area is a bit larger than the drawn button.
        /// </summary>
        public static HoldButton CloseButton(RectTransform parent, Vector2 anchor, Vector2 pos, float size, Action onTap)
        {
            var c = new Vector2(0.5f, 0.5f);
            var rt = UIFactory.NewRect("Close", parent, anchor, c, pos, new Vector2(size * 1.3f, size * 1.3f));
            UIFactory.AddImage(rt, UIFactory.Circle, new Color(0f, 0f, 0f, 0f));   // touch area
            var shadow = UIFactory.NewRect("Shadow", rt, c, c, new Vector2(0f, -size * 0.06f), new Vector2(size * 1.1f, size * 1.1f));
            UIFactory.AddImage(shadow, UIFactory.Circle, new Color(0f, 0f, 0f, 0.4f), false);
            var rim = UIFactory.NewRect("Rim", rt, c, c, Vector2.zero, new Vector2(size, size));
            UIFactory.AddImage(rim, UIFactory.Circle, Color.white, false);
            var face = UIFactory.NewRect("Face", rim, c, c, Vector2.zero, new Vector2(size * 0.84f, size * 0.84f));
            var bg = UIFactory.AddImage(face, UIFactory.Circle, CloseRed, false);
            foreach (float angle in new[] { 45f, -45f })
            {
                var bar = UIFactory.NewRect("Bar", face, c, c, Vector2.zero, new Vector2(size * 0.46f, Mathf.Max(5f, size * 0.1f)));
                UIFactory.AddImage(bar, UIFactory.RoundedSmall, Color.white, false);
                bar.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            var btn = rt.gameObject.AddComponent<HoldButton>();
            btn.visual = bg;
            btn.idle = CloseRed;
            btn.held = new Color(0.62f, 0.06f, 0.1f, 1f);
            if (onTap != null) btn.Pressed += onTap;
            return btn;
        }

        public static HoldButton IconButton(RectTransform parent, string icon, Vector2 anchor, Vector2 pos, float size, Action onTap)
        {
            var rt = UIFactory.NewRect("Icon_" + icon, parent, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            var bg = UIFactory.AddImage(rt, UIFactory.Circle, UIFactory.CardLight);
            var iconRt = UIFactory.NewRect("Glyph", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.5f, size * 0.5f));
            var img = iconRt.gameObject.AddComponent<RawImage>();
            img.texture = Icon(icon);
            img.raycastTarget = false;
            var btn = rt.gameObject.AddComponent<HoldButton>();
            btn.visual = bg;
            btn.idle = UIFactory.CardLight;
            btn.held = UIFactory.Accent;
            if (onTap != null) btn.Pressed += onTap;
            return btn;
        }

        /// <summary>Row of mutually exclusive choices; the selected one is filled with the accent colour.</summary>
        public sealed class Segmented
        {
            readonly List<Image> backgrounds = new List<Image>();
            readonly List<Text> labels = new List<Text>();
            readonly Action<int> changed;
            public int Selected { get; private set; }
            public RectTransform Root { get; }

            public Segmented(RectTransform parent, string[] options, int selected, Vector2 anchor, Vector2 pivot, Vector2 pos, float width, float height,
                Action<int> onChanged, int fontSize = 22)
            {
                changed = onChanged;
                Root = UIFactory.NewRect("Segmented", parent, anchor, pivot, pos, new Vector2(width, height));
                UIFactory.AddImage(Root, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.07f), false);
                float w = (width - 8f) / options.Length;
                for (int i = 0; i < options.Length; i++)
                {
                    var rt = UIFactory.NewRect("Opt" + i, Root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f + i * w, 0f), new Vector2(w - 4f, height - 8f));
                    var bg = UIFactory.AddImage(rt, UIFactory.RoundedSmall, Color.clear);
                    var label = UIFactory.Label(rt, options[i], fontSize, Color.white);
                    var btn = rt.gameObject.AddComponent<HoldButton>();
                    int index = i;
                    btn.Pressed += () => Select(index, true);
                    backgrounds.Add(bg);
                    labels.Add(label);
                }
                Select(selected, false);
            }

            public void Select(int index, bool notify)
            {
                Selected = Mathf.Clamp(index, 0, backgrounds.Count - 1);
                for (int i = 0; i < backgrounds.Count; i++)
                {
                    backgrounds[i].color = i == Selected ? UIFactory.Accent : Color.clear;
                    labels[i].color = i == Selected ? new Color(0.02f, 0.06f, 0.04f) : UIFactory.TextDim;
                }
                if (notify) changed?.Invoke(Selected);
            }
        }

        public static Slider MakeSlider(RectTransform parent, Vector2 anchor, Vector2 pos, float width, float min, float max, float value,
            Action<float> onChange, bool whole = false)
        {
            var rt = UIFactory.NewRect("Slider", parent, anchor, new Vector2(0f, 0.5f), pos, new Vector2(width, 56f));
            UIFactory.AddImage(rt, null, Color.clear); // touch area
            var bg = UIFactory.NewRect("Track", rt, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 10f));
            bg.anchorMin = new Vector2(0f, 0.5f);
            bg.anchorMax = new Vector2(1f, 0.5f);
            bg.sizeDelta = new Vector2(0f, 10f);
            UIFactory.AddImage(bg, UIFactory.RoundedSmall, new Color(1f, 1f, 1f, 0.15f), false);
            var fillArea = UIFactory.NewRect("FillArea", rt, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(0f, 10f);
            var fill = UIFactory.NewRect("Fill", fillArea, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            UIFactory.AddImage(fill, UIFactory.RoundedSmall, UIFactory.Accent, false);
            var handleArea = UIFactory.Stretch("HandleArea", rt);
            handleArea.offsetMin = new Vector2(16f, 0f);
            handleArea.offsetMax = new Vector2(-16f, 0f);
            var handle = UIFactory.NewRect("Handle", handleArea, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38f, 38f));
            var handleImg = UIFactory.AddImage(handle, UIFactory.Circle, Color.white, false);
            var slider = rt.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = whole;
            slider.value = Mathf.Clamp(value, min, max);
            var colors = slider.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = UIFactory.Accent;
            slider.colors = colors;
            slider.onValueChanged.AddListener(v => onChange?.Invoke(v));
            return slider;
        }

        public static InputField TextField(RectTransform parent, string value, string placeholder, Vector2 anchor, Vector2 pivot, Vector2 pos,
            Vector2 size, int limit, Action<string> onDone)
        {
            var rt = UIFactory.NewRect("Field", parent, anchor, pivot, pos, size);
            UIFactory.AddImage(rt, UIFactory.RoundedSmall, UIFactory.CardLight);
            var ph = FieldText(rt, "Placeholder", placeholder, new Color(1f, 1f, 1f, 0.35f));
            var text = FieldText(rt, "Text", "", Color.white);
            var field = rt.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = ph;
            field.characterLimit = limit;
            field.lineType = InputField.LineType.SingleLine;
            field.text = value;
            field.onEndEdit.AddListener(v => onDone?.Invoke(v));
            return field;
        }

        static Text FieldText(RectTransform rt, string name, string content, Color color)
        {
            var tr = UIFactory.Stretch(name, rt);
            tr.offsetMin = new Vector2(20f, 4f);
            tr.offsetMax = new Vector2(-20f, -4f);
            var t = tr.gameObject.AddComponent<Text>();
            t.font = UIFactory.SemiBold;
            t.fontSize = 28;
            t.color = color;
            t.alignment = TextAnchor.MiddleLeft;
            t.supportRichText = false;
            t.text = content;
            return t;
        }

        public static Text StatCard(RectTransform parent, string title, Vector2 pos, Vector2 size)
        {
            var rt = UIFactory.NewRect("Stat_" + title, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
            UIFactory.AddImage(rt, UIFactory.RoundedSmall, UIFactory.CardLight, false);
            var titleRt = UIFactory.NewRect("Title", rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -12f), new Vector2(size.x - 30f, 30f));
            UIFactory.Label(titleRt, title.ToUpperInvariant(), 18, UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            var valueRt = UIFactory.NewRect("Value", rt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 12f), new Vector2(size.x - 30f, 50f));
            return UIFactory.Label(valueRt, "", 34, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
        }

        public static Text RowLabel(RectTransform parent, string text, float y, float x = 40f, int size = 26)
        {
            var rt = UIFactory.NewRect("Row_" + text, parent, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(x, y), new Vector2(420f, 44f));
            return UIFactory.Label(rt, text, size, Color.white, TextAnchor.MiddleLeft, FontStyle.Italic);
        }

        public static Text ValueLabel(RectTransform parent, float y, float x, float width = 140f)
        {
            var rt = UIFactory.NewRect("Value", parent, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(x, y), new Vector2(width, 44f));
            return UIFactory.Label(rt, "", 24, UIFactory.Accent, TextAnchor.MiddleRight);
        }
    }
}
