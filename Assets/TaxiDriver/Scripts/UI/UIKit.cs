using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace TaxiDriver
{
    /// <summary>Ayudas para construir la interfaz con UI Toolkit desde código, con el estilo de las pantallas aprobadas.</summary>
    public static class UIKit
    {
        static Font regular, medium, bold;
        public static Font Regular => regular ??= Load("Fonts/Inter-Variable");
        public static Font Medium => medium ??= Load("Fonts/SpaceGrotesk-Medium");
        public static Font Bold => bold ??= Load("Fonts/SpaceGrotesk-Bold");

        static Font Load(string path)
        {
            var f = Resources.Load<Font>(path);
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return f;
        }

        public enum Weight { Regular, Medium, Bold }

        public static T Font<T>(this T e, Weight w) where T : VisualElement
        {
            var f = w == Weight.Bold ? Bold : w == Weight.Medium ? Medium : Regular;
            e.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
            e.style.unityFontStyleAndWeight = FontStyle.Normal;
            return e;
        }

        // ---------- estilo ----------

        public static T Bg<T>(this T e, Color c) where T : VisualElement { e.style.backgroundColor = c; return e; }
        public static T Fg<T>(this T e, Color c) where T : VisualElement { e.style.color = c; return e; }
        public static T Size<T>(this T e, float? w = null, float? h = null) where T : VisualElement
        {
            if (w.HasValue) e.style.width = w.Value;
            if (h.HasValue) e.style.height = h.Value;
            return e;
        }
        public static T Pct<T>(this T e, float? wPct = null, float? hPct = null) where T : VisualElement
        {
            if (wPct.HasValue) e.style.width = Length.Percent(wPct.Value);
            if (hPct.HasValue) e.style.height = Length.Percent(hPct.Value);
            return e;
        }
        public static T Radius<T>(this T e, float r) where T : VisualElement
        {
            e.style.borderTopLeftRadius = r; e.style.borderTopRightRadius = r; e.style.borderBottomLeftRadius = r; e.style.borderBottomRightRadius = r;
            return e;
        }
        public static T Border<T>(this T e, float w, Color c) where T : VisualElement
        {
            e.style.borderTopWidth = w; e.style.borderBottomWidth = w; e.style.borderLeftWidth = w; e.style.borderRightWidth = w;
            e.style.borderTopColor = c; e.style.borderBottomColor = c; e.style.borderLeftColor = c; e.style.borderRightColor = c;
            return e;
        }
        public static T Pad<T>(this T e, float v, float h) where T : VisualElement
        {
            e.style.paddingTop = v; e.style.paddingBottom = v; e.style.paddingLeft = h; e.style.paddingRight = h;
            return e;
        }
        public static T Pad<T>(this T e, float all) where T : VisualElement => e.Pad(all, all);
        public static T Margin<T>(this T e, float top, float right, float bottom, float left) where T : VisualElement
        {
            e.style.marginTop = top; e.style.marginRight = right; e.style.marginBottom = bottom; e.style.marginLeft = left;
            return e;
        }
        public static T Gap<T>(this T e, float g) where T : VisualElement
        {
            // UI Toolkit no tiene 'gap': se aplica margen a los hijos al añadirlos (ver Add)
            e.userData = g;
            return e;
        }
        public static T Row<T>(this T e) where T : VisualElement { e.style.flexDirection = FlexDirection.Row; e.style.alignItems = Align.Center; return e; }
        public static T Grow<T>(this T e, float g = 1f) where T : VisualElement { e.style.flexGrow = g; e.style.flexShrink = 1; return e; }
        public static T NoShrink<T>(this T e) where T : VisualElement { e.style.flexShrink = 0; return e; }
        public static T Center<T>(this T e) where T : VisualElement { e.style.alignItems = Align.Center; e.style.justifyContent = Justify.Center; return e; }
        public static T Absolute<T>(this T e, float? left = null, float? top = null, float? right = null, float? bottom = null) where T : VisualElement
        {
            e.style.position = Position.Absolute;
            if (left.HasValue) e.style.left = left.Value;
            if (top.HasValue) e.style.top = top.Value;
            if (right.HasValue) e.style.right = right.Value;
            if (bottom.HasValue) e.style.bottom = bottom.Value;
            return e;
        }
        public static T Opacity<T>(this T e, float o) where T : VisualElement { e.style.opacity = o; return e; }
        public static T Show<T>(this T e, bool on) where T : VisualElement { e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; return e; }

        /// <summary>Añade hijos respetando el 'gap' definido en el contenedor.</summary>
        public static T Kids<T>(this T parent, params VisualElement[] children) where T : VisualElement
        {
            float gap = parent.userData is float g ? g : 0f;
            bool row = parent.style.flexDirection.value == FlexDirection.Row;
            foreach (var c in children)
            {
                if (c == null) continue;
                if (gap > 0 && parent.childCount > 0)
                {
                    if (row) c.style.marginLeft = gap; else c.style.marginTop = gap;
                }
                parent.Add(c);
            }
            return parent;
        }

        // ---------- elementos ----------

        public static VisualElement Box(Color? bg = null)
        {
            var v = new VisualElement();
            if (bg.HasValue) v.style.backgroundColor = bg.Value;
            return v;
        }

        public static VisualElement Column(float gap = 0f) => new VisualElement().Gap(gap);
        public static VisualElement HRow(float gap = 0f) => new VisualElement().Row().Gap(gap);

        public static Label Text(string text, float size = 15f, Color? color = null, Weight w = Weight.Regular)
        {
            var l = new Label(text);
            l.style.fontSize = size;
            l.style.color = color ?? Theme.Text;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
            l.Font(w);
            return l;
        }

        public static Label Title(string text, float size = 28f) => Text(text, size, Theme.Text, Weight.Bold);
        public static Label Caps(string text, Color? c = null) { var l = Text(text.ToUpperInvariant(), 12f, c ?? Theme.TextDim, Weight.Bold); l.style.letterSpacing = 0.6f; return l; }

        public static VisualElement Icon(string name, float size, Color tint)
        {
            var i = new VisualElement();
            i.style.width = size; i.style.height = size;
            i.style.flexShrink = 0;
            i.style.backgroundImage = new StyleBackground(Icons.Get(name));
            i.style.unityBackgroundImageTintColor = tint;
            i.pickingMode = PickingMode.Ignore;
            return i;
        }

        public static VisualElement Image(Texture2D tex, float w, float h)
        {
            var i = new VisualElement();
            i.style.width = w; i.style.height = h; i.style.flexShrink = 0;
            i.style.backgroundImage = new StyleBackground(tex);
            i.pickingMode = PickingMode.Ignore;
            return i;
        }

        public static T OnClick<T>(this T e, Action a) where T : VisualElement
        {
            e.AddManipulator(new Clickable(() => { Sfx.Click(); a?.Invoke(); }));
            e.RegisterCallback<PointerDownEvent>(_ => e.style.opacity = 0.75f);
            e.RegisterCallback<PointerUpEvent>(_ => e.style.opacity = 1f);
            e.RegisterCallback<PointerLeaveEvent>(_ => e.style.opacity = 1f);
            return e;
        }

        public enum BtnKind { Primary, Secondary, Ghost, Danger }

        public static VisualElement Button(string text, BtnKind kind, Action onClick, string icon = null)
        {
            var b = new VisualElement().Row().Center().Radius(14f).Size(null, 54f).Pad(0, 18);
            Color fg;
            switch (kind)
            {
                case BtnKind.Primary: b.Bg(Theme.Accent); fg = Theme.AccentDark; break;
                case BtnKind.Secondary: b.Bg(Theme.Surface).Border(1, Theme.Border); fg = Theme.Text; break;
                case BtnKind.Danger: b.Bg(Theme.Surface).Border(1, Theme.Bad); fg = Theme.Bad; break;
                default: fg = Theme.Accent; break;
            }
            if (icon != null) { var ic = Icon(icon, 18, fg); ic.style.marginRight = 8; b.Add(ic); }
            b.Add(Text(text, 16, fg, Weight.Bold));
            b.OnClick(onClick);
            return b;
        }

        public static VisualElement IconButton(string icon, float size, Color bg, Color fg, Action onClick, float radius = 12f)
        {
            var b = new VisualElement().Center().Size(size, size).Radius(radius).Bg(bg);
            b.Add(Icon(icon, size * 0.42f, fg));
            b.OnClick(onClick);
            return b;
        }

        public static VisualElement Card(float pad = 16f) => new VisualElement().Bg(Theme.Surface).Radius(18f).Pad(pad).Border(1, Theme.Border);

        public static VisualElement Chip(string text, bool selected, Action onClick)
        {
            var c = new VisualElement().Row().Center().Radius(12).Pad(0, 14).Size(null, 44);
            if (selected) c.Bg(Theme.AccentTint).Border(1.5f, Theme.Accent); else c.Bg(Theme.Surface).Border(1, Theme.Border);
            c.Add(Text(text, 14, selected ? Theme.Accent : Theme.Text, Weight.Medium));
            c.OnClick(onClick);
            return c;
        }

        public static VisualElement Toggle(string label, bool value, Action<bool> onChange, string hint = null)
        {
            var row = HRow(12).Pad(12, 14).Radius(14).Bg(Theme.Surface).Border(1, Theme.Border);
            var col = Column(2).Grow();
            col.Kids(Text(label, 15, Theme.Text, Weight.Medium));
            if (hint != null) col.Kids(Text(hint, 12, Theme.TextDim));
            var track = new VisualElement().Size(48, 28).Radius(14).NoShrink();
            var knob = new VisualElement().Size(22, 22).Radius(11).Bg(Color.white).Absolute(3, 3);
            track.Add(knob);
            void Paint(bool v) { track.Bg(v ? Theme.Accent : Theme.Surface2); knob.style.left = v ? 23 : 3; knob.Bg(v ? Theme.AccentDark : Theme.TextDim); }
            Paint(value);
            bool state = value;
            row.Kids(col, track);
            row.OnClick(() => { state = !state; Paint(state); onChange?.Invoke(state); });
            return row;
        }

        public static TextField Field(string placeholder, string value, Action<string> onChange, bool email = false)
        {
            var f = new TextField { value = value };
            f.style.height = 52; f.style.marginLeft = 0; f.style.marginRight = 0;
            f.Font(Weight.Regular);
            f.style.fontSize = 16;
            f.style.color = Theme.Text;
            var input = f.Q(TextField.textInputUssName);
            if (input != null)
            {
                input.Bg(Theme.Surface).Radius(12).Border(1, Theme.Border).Pad(0, 14);
                input.style.color = Theme.Text;
                input.Font(Weight.Regular);
            }
            #if UNITY_2022_1_OR_NEWER
            if (email) f.keyboardType = TouchScreenKeyboardType.EmailAddress;
#endif
            var ph = Text(placeholder, 15, Theme.TextMute).Absolute(16, 15);
            ph.pickingMode = PickingMode.Ignore;
            f.Add(ph);
            ph.Show(string.IsNullOrEmpty(value));
            f.RegisterValueChangedCallback(e => { ph.Show(string.IsNullOrEmpty(e.newValue)); onChange?.Invoke(e.newValue); });
            return f;
        }

        public static VisualElement ProgressBar(float value01, Color fill, float height = 8f)
        {
            var track = new VisualElement().Size(null, height).Radius(height / 2).Bg(Theme.Surface2);
            var bar = new VisualElement().Radius(height / 2).Bg(fill).Pct(Mathf.Clamp01(value01) * 100f, 100f);
            track.Add(bar);
            return track;
        }

        public static VisualElement Spacer(float h = 0f) => h > 0 ? new VisualElement().Size(null, h).NoShrink() : new VisualElement().Grow();

        public static string Stars(int n) => new string('★', Mathf.Clamp(n, 0, 3)) + new string('☆', 3 - Mathf.Clamp(n, 0, 3));

        public static VisualElement StarRow(int n, float size)
        {
            var r = HRow(4);
            for (int i = 0; i < 3; i++) r.Kids(Icon("star", size, i < n ? Theme.Accent : Theme.Surface2));
            return r;
        }
    }
}
