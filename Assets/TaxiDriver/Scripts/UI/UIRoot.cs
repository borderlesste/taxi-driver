using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace TaxiDriver
{
    /// <summary>Pantalla de la app. Cada una construye su árbol de UI Toolkit por código.</summary>
    public abstract class UIScreen
    {
        public UIRoot ui;
        public virtual bool Landscape => false;
        public virtual bool Overlay => false;      // se dibuja sobre la anterior (pausa)
        public abstract VisualElement Build();
        public virtual void Tick() { }
        public virtual void OnHide() { }
        /// <summary>Botón atrás de Android. Devuelve true si lo gestionó.</summary>
        public virtual bool OnBack() { ui.Pop(); return true; }
        protected static string L(string key) => Loc.T(key);
        protected static string L(string key, params object[] args) => Loc.T(key, args);
    }

    /// <summary>Raíz de la interfaz: documento UI Toolkit, navegación con pila, diálogos y avisos.</summary>
    public class UIRoot : MonoBehaviour
    {
        UIDocument doc;
        PanelSettings panel;
        VisualElement root, screenLayer, overlayLayer, toastLayer;
        readonly Stack<UIScreen> stack = new Stack<UIScreen>();
        readonly Dictionary<UIScreen, VisualElement> built = new Dictionary<UIScreen, VisualElement>();
        bool landscapeLayout;

        public UIScreen Current => stack.Count > 0 ? stack.Peek() : null;

        public static UIRoot Create()
        {
            var go = new GameObject("Interfaz");
            DontDestroyOnLoad(go);
            var ui = go.AddComponent<UIRoot>();
            ui.Init();
            return ui;
        }

        void Init()
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.referenceResolution = new Vector2Int(390, 844);
            panel.match = 0f;
            panel.clearColor = false;
            panel.sortingOrder = 10;
            var theme = Resources.Load<ThemeStyleSheet>("UI/TaxiDriverTheme");
            if (theme == null) theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
            panel.themeStyleSheet = theme;
            doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            root = doc.rootVisualElement;
            root.style.flexGrow = 1;
            root.Font(UIKit.Weight.Regular);
            screenLayer = new VisualElement().Grow().Absolute(0, 0, 0, 0);
            overlayLayer = new VisualElement().Absolute(0, 0, 0, 0);
            overlayLayer.pickingMode = PickingMode.Ignore;
            toastLayer = new VisualElement().Absolute(0, 0, 0, 0);
            toastLayer.pickingMode = PickingMode.Ignore;
            root.Add(screenLayer); root.Add(overlayLayer); root.Add(toastLayer);
            UpdateLayout(true);
        }

        void UpdateLayout(bool force)
        {
            bool land = Screen.width > Screen.height;
            if (!force && land == landscapeLayout) return;
            landscapeLayout = land;
            panel.referenceResolution = land ? new Vector2Int(844, 390) : new Vector2Int(390, 844);
            panel.match = land ? 1f : 0f;
            // Al girar la pantalla el margen seguro (muesca) cambia de lado
            foreach (var e in built.Values) ApplyInsets(e);
        }

        void ApplyInsets(VisualElement el)
        {
            var ins = SafeInsets();
            el.style.paddingLeft = ins.x; el.style.paddingTop = ins.y; el.style.paddingRight = ins.z; el.style.paddingBottom = ins.w;
        }

        /// <summary>
        /// Una pantalla horizontal (el HUD) no se muestra mientras el teléfono sigue en vertical: en 390 de ancho
        /// los controles no caben y se amontonan (pasaba al girar la pantalla y detrás de los anuncios).
        /// </summary>
        void UpdateOrientationGate()
        {
            var c = Current;
            bool wrong = c != null && (c.Landscape != landscapeLayout) && !(c is PauseScreen);
            screenLayer.style.visibility = wrong ? Visibility.Hidden : Visibility.Visible;
        }

        /// <summary>Margen seguro (muesca/cámara) en unidades de la interfaz.</summary>
        public Vector4 SafeInsets()
        {
            var sa = Screen.safeArea;
            float scale = landscapeLayout ? 390f / Mathf.Max(1, Screen.height) : 390f / Mathf.Max(1, Screen.width);
            return new Vector4(sa.xMin * scale, (Screen.height - sa.yMax) * scale, (Screen.width - sa.xMax) * scale, sa.yMin * scale);
        }

        // ---------- navegación ----------

        public void Go(UIScreen s)
        {
            while (stack.Count > 0) HideTop(true);
            Push(s);
        }

        public void Push(UIScreen s)
        {
            if (!s.Overlay && stack.Count > 0) { var top = stack.Peek(); top.OnHide(); if (built.TryGetValue(top, out var e)) e.Show(false); }
            s.ui = this;
            stack.Push(s);
            var content = s.Build();
            content.style.flexGrow = 1;
            var el = new VisualElement().Absolute(0, 0, 0, 0);
            if (!s.Overlay && !s.Landscape) el.Bg(Theme.Bg);
            ApplyInsets(el);
            el.Add(content);
            built[s] = el;
            screenLayer.Add(el);
            UpdateOrientationGate();
        }

        public void Pop()
        {
            if (stack.Count <= 1) return;
            HideTop(true);
            if (stack.Count > 0 && built.TryGetValue(stack.Peek(), out var e)) e.Show(true);
        }

        public void Replace(UIScreen s)
        {
            if (stack.Count > 0) HideTop(true);
            Push(s);
        }

        void HideTop(bool destroy)
        {
            var s = stack.Pop();
            s.OnHide();
            if (built.TryGetValue(s, out var e)) { e.RemoveFromHierarchy(); built.Remove(s); }
        }

        public void Back()
        {
            if (overlayLayer.childCount > 0) { overlayLayer.Clear(); overlayLayer.pickingMode = PickingMode.Ignore; return; }
            var c = Current;
            if (c != null) c.OnBack();
        }

        public void ShowPause()
        {
            if (Current is PauseScreen) return;
            App.Instance.SetPaused(true);
            Push(new PauseScreen());
        }

        void Update()
        {
            UpdateLayout(false);
            UpdateOrientationGate();
            Current?.Tick();
        }

        // ---------- avisos y diálogos ----------

        public void Toast(string text, Color accent, string icon = "warning", float seconds = 2.6f)
        {
            var t = UIKit.HRow(10).Pad(10, 14).Radius(12).Bg(new Color(0.055f, 0.067f, 0.086f, 0.92f)).Border(1, accent);
            t.Kids(UIKit.Icon(icon, 18, accent), UIKit.Text(text, 14, Theme.Text, UIKit.Weight.Medium));
            t.pickingMode = PickingMode.Ignore;
            var wrap = new VisualElement().Absolute(0, landscapeLayout ? 66 : 70, 0, null);
            wrap.style.alignItems = Align.Center;
            wrap.pickingMode = PickingMode.Ignore;
            wrap.Add(t);
            toastLayer.Clear();
            toastLayer.Add(wrap);
            wrap.schedule.Execute(() => wrap.RemoveFromHierarchy()).ExecuteLater((long)(seconds * 1000));
        }

        public void Dialog(string title, string body, string okText, Action ok, string cancelText = null, Action cancel = null, bool danger = false)
        {
            overlayLayer.Clear();
            overlayLayer.pickingMode = PickingMode.Position;
            var dim = new VisualElement().Absolute(0, 0, 0, 0).Bg(new Color(0, 0, 0, 0.6f)).Center();
            var card = UIKit.Card(22).Gap(12);
            card.style.width = landscapeLayout ? 420 : 330;
            card.Kids(UIKit.Title(title, 22), UIKit.Text(body, 15, Theme.TextDim));
            var row = UIKit.HRow(10);
            row.style.marginTop = 8;
            if (cancelText != null) row.Kids(UIKit.Button(cancelText, UIKit.BtnKind.Secondary, () => { Close(); cancel?.Invoke(); }).Grow());
            row.Kids(UIKit.Button(okText, danger ? UIKit.BtnKind.Danger : UIKit.BtnKind.Primary, () => { Close(); ok?.Invoke(); }).Grow());
            card.Kids(row);
            dim.Add(card);
            overlayLayer.Add(dim);
        }

        void Close() { overlayLayer.Clear(); overlayLayer.pickingMode = PickingMode.Ignore; }

        /// <summary>Anuncio intersticial de prueba (marcador con cuenta atrás).</summary>
        public void ShowTestInterstitial(Action closed)
        {
            overlayLayer.Clear();
            overlayLayer.pickingMode = PickingMode.Position;
            var full = new VisualElement().Absolute(0, 0, 0, 0).Bg(new Color(0.04f, 0.05f, 0.07f, 0.98f)).Center().Gap(14);
            var lbl = UIKit.Caps(Loc.T("ads.interstitial"));
            var box = new VisualElement().Size(300, 250).Radius(16).Border(2, Theme.Border).Center();
            box.Kids(UIKit.Text(Loc.T("ads.test_banner"), 14, Theme.TextDim));
            var countdown = UIKit.Text(Loc.T("ads.closing", 5), 14, Theme.TextDim);
            full.Kids(lbl, box, countdown);
            overlayLayer.Add(full);
            int left = 5;
            full.schedule.Execute(() =>
            {
                left--;
                if (left > 0) countdown.text = Loc.T("ads.closing", left);
                else
                {
                    countdown.text = Loc.T("btn.close");
                    countdown.style.color = Theme.Accent;
                    countdown.OnClick(() => { Close(); closed?.Invoke(); });
                }
            }).Every(1000).Until(() => left <= 0);
        }
    }
}
