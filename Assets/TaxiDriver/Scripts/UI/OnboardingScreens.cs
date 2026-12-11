using UnityEngine;
using UnityEngine.UIElements;
using static TaxiDriver.UIKit;

namespace TaxiDriver
{
    public static class Common
    {
        /// <summary>Cabecera con botón atrás y título.</summary>
        public static VisualElement Header(UIScreen s, string title, bool back = true)
        {
            var h = HRow(12).Pad(16, 20);
            if (back) h.Kids(IconButton("back", 44, Theme.Surface, Theme.Text, () => s.OnBack()));
            h.Kids(Title(title, 22).Grow());
            return h;
        }

        public static ScrollView Scroll(float gap = 12f)
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.style.flexGrow = 1;
            sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sv.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            sv.userData = gap;
            sv.contentContainer.Pad(4, 20);
            sv.contentContainer.style.paddingBottom = 24;
            return sv;
        }

        public static string VehicleName(VehicleKind v) => Loc.T(v == VehicleKind.Motorcycle ? "vehicle.moto" : v == VehicleKind.CarManual ? "vehicle.car_manual" : "vehicle.car_auto");
        public static string VehicleIcon(VehicleKind v) => v == VehicleKind.Motorcycle ? "moto" : "car";

        public static VisualElement Logo(float size)
        {
            var r = HRow(10);
            var badge = new VisualElement().Size(size, size).Radius(size * 0.28f).Bg(Theme.Accent).Center();
            badge.Kids(Icon("car", size * 0.6f, Theme.AccentDark));
            r.Kids(badge, Text("Taxi-Driver", size * 0.55f, Theme.Text, Weight.Bold));
            return r;
        }
    }

    // 1 · Bienvenida
    public class WelcomeScreen : UIScreen
    {
        public override VisualElement Build()
        {
            var c = Column(0).Pad(28, 24);
            c.Kids(Common.Logo(44), Spacer());
            var hero = Column(14);
            hero.Kids(Title(L("welcome.title"), 34), Text(L("welcome.body"), 16, Theme.TextDim));
            var feats = Column(10).Margin(18, 0, 0, 0);
            foreach (var (icon, key) in new[] { ("car", "welcome.f1"), ("trophy", "welcome.f2"), ("globe", "welcome.f3") })
            {
                var row = HRow(12);
                var b = new VisualElement().Size(40, 40).Radius(12).Bg(Theme.Surface).Center();
                b.Kids(Icon(icon, 20, Theme.Accent));
                row.Kids(b, Text(L(key), 15, Theme.Text).Grow());
                feats.Kids(row);
            }
            hero.Kids(feats);
            c.Kids(hero, Spacer());
            var btns = Column(10);
            btns.Kids(
                Button(L("btn.start"), BtnKind.Primary, () => ui.Push(new RegisterScreen())),
                Button(L("btn.have_account"), BtnKind.Ghost, () => ui.Push(new RegisterScreen())));
            c.Kids(btns);
            return c;
        }
        public override bool OnBack() { Application.Quit(); return true; }
    }

    // 2 · Registro opcional
    public class RegisterScreen : UIScreen
    {
        string name = App.Settings.displayName, email = App.Settings.email;
        Label error;

        public override VisualElement Build()
        {
            var c = Column(0);
            c.Kids(Common.Header(this, L("register.title")));
            var body = Column(14).Pad(4, 24).Grow();
            body.Kids(Text(L("register.body"), 15, Theme.TextDim));
            body.Kids(Caps(L("register.name")), Field(L("register.name"), name, v => name = v));
            body.Kids(Caps(L("register.email")), Field("nombre@correo.com", email, v => email = v, true));
            error = Text("", 13, Theme.Bad);
            body.Kids(error, Text(L("register.note"), 13, Theme.TextMute), Spacer());
            body.Kids(Button(L("btn.create_account"), BtnKind.Primary, Create), Button(L("btn.skip"), BtnKind.Secondary, Skip));
            body.style.paddingBottom = 24;
            c.Kids(body);
            return c;
        }

        void Create()
        {
            name = (name ?? "").Trim(); email = (email ?? "").Trim();
            if (name.Length < 2 || !email.Contains("@") || !email.Contains(".")) { error.text = L("register.invalid"); return; }
            App.Settings.displayName = name; App.Settings.email = email; App.Settings.registered = true;
            SaveSystem.Save();
            AccountService.Register(name, email);
            Next();
        }

        void Skip() => Next();

        void Next()
        {
            if (App.Settings.onboardingDone) ui.Pop();
            else ui.Push(new SetupScreen());
        }
    }

    // 3 · Configuración inicial
    public class SetupScreen : UIScreen
    {
        VisualElement content;

        public override VisualElement Build()
        {
            var c = Column(0);
            c.Kids(Common.Header(this, L("setup.title")));
            content = Column(0).Grow();
            c.Kids(content);
            Refresh();
            return c;
        }

        void Refresh()
        {
            content.Clear();
            var sv = Common.Scroll(12);
            var s = App.Settings;
            sv.Kids(Caps(L("setup.language")));
            var langs = HRow(10);
            langs.Kids(Chip("Español", Loc.Lang == "es", () => SetLang("es")), Chip("English", Loc.Lang == "en", () => SetLang("en")));
            sv.Kids(langs);
            sv.Kids(Caps(L("setup.controls")).Margin(10, 0, 0, 0));
            sv.Kids(Option("car", L("setup.ctrl_wheel"), L("setup.ctrl_wheel_hint"), s.controlMode == (int)ControlMode.TouchWheel, () => { s.controlMode = (int)ControlMode.TouchWheel; Refresh(); }));
            sv.Kids(Option("arrow_up", L("setup.ctrl_tilt"), L("setup.ctrl_tilt_hint"), s.controlMode == (int)ControlMode.Tilt, () => { s.controlMode = (int)ControlMode.Tilt; Refresh(); }));
            sv.Kids(Caps(L("setup.rules")).Margin(10, 0, 0, 0));
            var rules = Card(14).Gap(4);
            rules.Kids(Text(L("setup.rules_value"), 15, Theme.Text, Weight.Medium), Text(L("setup.rules_hint"), 13, Theme.TextDim));
            sv.Kids(rules);
            sv.Kids(Caps(L("setup.graphics")).Margin(10, 0, 0, 0));
            var g = HRow(8);
            foreach (var (q, key) in new[] { (GraphicsQuality.Low, "settings.low"), (GraphicsQuality.Medium, "settings.medium"), (GraphicsQuality.High, "settings.high") })
                g.Kids(Chip(L(key), s.graphics == (int)q, () => { s.graphics = (int)q; App.Instance.ApplyGraphics(); Refresh(); }));
            sv.Kids(g);
            content.Add(sv);
            var foot = Column(0).Pad(12, 20);
            foot.Kids(Button(L("btn.continue"), BtnKind.Primary, () => { SaveSystem.Save(); ui.Push(new VehicleScreen(true)); }));
            content.Add(foot);
        }

        void SetLang(string l)
        {
            Loc.SetLanguage(l);
            App.Settings.language = l;
            SaveSystem.Save();
            ui.Replace(new SetupScreen());
        }

        public static VisualElement Option(string icon, string title, string hint, bool selected, System.Action onClick)
        {
            var r = HRow(12).Pad(14).Radius(16);
            if (selected) r.Bg(Theme.AccentTint).Border(1.5f, Theme.Accent); else r.Bg(Theme.Surface).Border(1, Theme.Border);
            var b = new VisualElement().Size(44, 44).Radius(12).Bg(selected ? Theme.Accent : Theme.Surface2).Center();
            b.Kids(Icon(icon, 22, selected ? Theme.AccentDark : Theme.TextDim));
            var col = Column(2).Grow();
            col.Kids(Text(title, 16, Theme.Text, Weight.Medium), Text(hint, 13, Theme.TextDim));
            r.Kids(b, col);
            if (selected) r.Kids(Icon("check", 20, Theme.Accent));
            r.OnClick(onClick);
            return r;
        }
    }

    // 4 · Elegir vehículo
    public class VehicleScreen : UIScreen
    {
        readonly bool onboarding;
        public VehicleScreen(bool onboarding = false) { this.onboarding = onboarding; }

        public override VisualElement Build()
        {
            var c = Column(0);
            c.Kids(Common.Header(this, L("vehicle.title")));
            var sv = Common.Scroll(12);
            foreach (var v in new[] { VehicleKind.CarAutomatic, VehicleKind.CarManual, VehicleKind.Motorcycle })
            {
                bool sel = SaveSystem.Vehicle == v;
                var card = Column(10).Pad(16).Radius(18);
                if (sel) card.Bg(Theme.AccentTint).Border(1.5f, Theme.Accent); else card.Bg(Theme.Surface).Border(1, Theme.Border);
                var top = HRow(12);
                var b = new VisualElement().Size(56, 56).Radius(14).Bg(sel ? Theme.Accent : Theme.Surface2).Center();
                b.Kids(Icon(Common.VehicleIcon(v), 32, sel ? Theme.AccentDark : Theme.Text));
                var col = Column(2).Grow();
                var mine = LessonCatalog.For(v); int done = 0; foreach (var l in mine) if (SaveSystem.IsPassed(l.id, v)) done++;
                col.Kids(Text(Common.VehicleName(v), 18, Theme.Text, Weight.Bold), Text(L("vehicle.progress", done, mine.Count), 13, Theme.TextDim));
                top.Kids(b, col);
                if (sel) top.Kids(Icon("check", 22, Theme.Accent));
                card.Kids(top, Text(L(v == VehicleKind.Motorcycle ? "vehicle.moto_desc" : v == VehicleKind.CarManual ? "vehicle.car_manual_desc" : "vehicle.car_auto_desc"), 14, Theme.TextDim));
                card.OnClick(() => Choose(v));
                sv.Kids(card);
            }
            var req = HRow(10).Pad(12).Radius(14).Bg(Theme.Surface);
            req.style.alignItems = Align.FlexStart;
            req.Kids(Icon("warning", 18, Theme.Info), Text(L("vehicle.req"), 13, Theme.TextDim).Grow());
            sv.Kids(req);
            sv.Kids(Text(L("vehicle.change_hint"), 13, Theme.TextMute));
            c.Kids(sv);
            return c;
        }

        void Choose(VehicleKind v)
        {
            App.Settings.vehicle = (int)v;
            if (onboarding) { App.Settings.onboardingDone = true; SaveSystem.Save(); ui.Go(new HomeScreen()); }
            else { SaveSystem.Save(); ui.Go(new HomeScreen()); }
        }
    }

    // Sin conexión
    public class OfflineScreen : UIScreen
    {
        public override VisualElement Build()
        {
            var c = Column(14).Pad(28, 24).Center();
            c.Kids(Icon("globe", 64, Theme.TextDim), Title(L("net.offline_title"), 26), Text(L("net.offline_body"), 15, Theme.TextDim));
            c.Kids(Button(L("btn.retry_net"), BtnKind.Primary, () =>
            {
                if (Application.internetReachability != NetworkReachability.NotReachable)
                    ui.Go(App.Settings.onboardingDone ? (UIScreen)new HomeScreen() : new WelcomeScreen());
            }).Size(220));
            return c;
        }
        public override bool OnBack() { Application.Quit(); return true; }
    }
}
