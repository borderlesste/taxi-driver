using UnityEngine;
using UnityEngine.UIElements;
using static TaxiDriver.UIKit;

namespace TaxiDriver
{
    // 12 · Perfil y progreso
    public class ProfileScreen : UIScreen
    {
        public override VisualElement Build()
        {
            var s = App.Settings;
            var v = SaveSystem.Vehicle;
            var c = Column(0);
            c.Kids(Common.Header(this, L("profile.title"), false));
            var sv = Common.Scroll(12);

            // tarjeta de usuario
            var who = HRow(14).Pad(16).Radius(18).Bg(Theme.Surface).Border(1, Theme.Border);
            var av = new VisualElement().Size(56, 56).Radius(28).Bg(Theme.Accent).Center().NoShrink();
            string initial = string.IsNullOrEmpty(s.displayName) ? "?" : s.displayName.Substring(0, 1).ToUpperInvariant();
            av.Kids(Text(initial, 24, Theme.AccentDark, Weight.Bold));
            var wc = Column(2).Grow();
            wc.Kids(Text(s.registered ? s.displayName : L("profile.guest"), 18, Theme.Text, Weight.Bold),
                    Text(s.registered ? s.email : L("register.note"), 12, Theme.TextDim));
            who.Kids(av, wc);
            sv.Kids(who);
            if (!s.registered) sv.Kids(Button(L("profile.register"), BtnKind.Secondary, () => ui.Push(new RegisterScreen()), "user"));

            // estadísticas
            var mine = LessonCatalog.For(v);
            int passed = 0;
            foreach (var l in mine) if (SaveSystem.IsPassed(l.id, v)) passed++;
            var stats = HRow(10);
            stats.Kids(Stat(passed + "/" + mine.Count, L("profile.passed"), "check", Theme.Good),
                       Stat(SaveSystem.TotalStars(v).ToString(), L("profile.stars"), "star", Theme.Accent),
                       Stat(s.streakDays + " " + L("profile.days"), L("profile.streak"), "flame", Theme.Warn));
            sv.Kids(Caps(Common.VehicleName(v)).Margin(6, 0, 0, 0), stats);
            sv.Kids(ProgressBar(passed / (float)mine.Count, Theme.Accent));

            // certificados
            sv.Kids(Caps(L("profile.certs")).Margin(10, 0, 0, 0));
            if (s.certificates.Count == 0) sv.Kids(Text(L("exam.locked"), 13, Theme.TextDim));
            for (int i = 0; i < s.certificates.Count; i++)
            {
                var parts = s.certificates[i].Split('|');
                int vk = 0; int.TryParse(parts[0], out vk);
                var row = HRow(12).Pad(12, 14).Radius(14).Bg(Theme.AccentTint).Border(1, Theme.Accent);
                var col = Column(2).Grow();
                col.Kids(Text(L("exam.cert_title"), 15, Theme.Text, Weight.Medium),
                         Text(Common.VehicleName((VehicleKind)vk) + " · " + (parts.Length > 1 ? parts[1] : ""), 12, Theme.TextDim));
                row.Kids(Icon("trophy", 22, Theme.Accent), col, Icon("arrow_right", 16, Theme.TextDim));
                int ci = i;
                row.OnClick(() => ui.Push(new CertificateScreen(ci)));
                sv.Kids(row);
            }

            // historial
            sv.Kids(Caps(L("profile.history")).Margin(10, 0, 0, 0));
            if (s.history.Count == 0) sv.Kids(Text(L("profile.no_history"), 13, Theme.TextDim));
            for (int i = s.history.Count - 1, n = 0; i >= 0 && n < 15; i--, n++)
            {
                var h = s.history[i];
                var def = LessonCatalog.Get(h.lessonId);
                var row = HRow(12).Pad(10, 14).Radius(12).Bg(Theme.Surface);
                var col = Column(2).Grow();
                col.Kids(Text(def != null ? L(def.titleKey) : h.lessonId, 14, Theme.Text, Weight.Medium),
                         Text(Common.VehicleName((VehicleKind)h.vehicle) + " · " + (h.dateIso ?? "").Split('T')[0], 12, Theme.TextDim));
                row.Kids(col, Text(h.score + "/100", 14, h.passed ? Theme.Good : Theme.Bad, Weight.Bold));
                sv.Kids(row);
            }
            c.Kids(sv);
            c.Kids(BottomNav.Build(ui, Tab.Profile));
            return c;
        }

        static VisualElement Stat(string value, string label, string icon, Color tint)
        {
            var b = Column(4).Grow().Pad(12).Radius(14).Bg(Theme.Surface).Border(1, Theme.Border);
            b.style.flexBasis = 0;
            var r = HRow(6); r.Kids(Icon(icon, 16, tint), Text(value, 17, Theme.Text, Weight.Bold));
            b.Kids(r, Text(label, 11, Theme.TextDim));
            return b;
        }

        public override bool OnBack() => BottomNav.BackToHome(ui);
    }

    // 13 · Señales de tráfico
    public class SignsScreen : UIScreen
    {
        static readonly string[] Ids = { "stop", "yield", "no_entry", "roundabout", "keep_right", "turn_left", "turn_right", "crosswalk", "children", "light", "limit30", "limit50" };

        public override VisualElement Build()
        {
            var c = Column(0);
            c.Kids(Common.Header(this, L("signs.title"), false));
            var sv = Common.Scroll(10);
            sv.Kids(Text(L("signs.body"), 14, Theme.TextDim));
            foreach (var id in Ids)
            {
                string key = id.StartsWith("limit") ? "limit" : id;
                var row = HRow(14).Pad(12).Radius(14).Bg(Theme.Surface).Border(1, Theme.Border);
                var col = Column(3).Grow();
                col.Kids(Text(L("sign." + key), 16, Theme.Text, Weight.Medium), Text(L("sign." + key + ".desc", id.Replace("limit", "")), 13, Theme.TextDim));
                row.Kids(Image(ProceduralTextures.Sign(id), 64, 64).NoShrink(), col);
                sv.Kids(row);
            }
            c.Kids(sv);
            c.Kids(BottomNav.Build(ui, Tab.Signs));
            return c;
        }

        public override bool OnBack() => BottomNav.BackToHome(ui);
    }

    // 14 · Quitar anuncios (pago único)
    public class RemoveAdsScreen : UIScreen
    {
        public override VisualElement Build()
        {
            var c = Column(0);
            c.Kids(Common.Header(this, L("ads.title")));
            var body = Column(14).Pad(4, 24).Grow();
            var badge = new VisualElement().Size(72, 72).Radius(22).Bg(Theme.Accent).Center();
            badge.Kids(Icon("star", 36, Theme.AccentDark));
            body.Kids(badge, Text(L("ads.body"), 16, Theme.TextDim));
            foreach (var k in new[] { "ads.b1", "ads.b2", "ads.b3" })
            {
                var r = HRow(10); r.Kids(Icon("check", 18, Theme.Good), Text(L(k), 15, Theme.Text).Grow());
                body.Kids(r);
            }
            body.Kids(Spacer());
            if (App.Settings.adsRemoved)
            {
                var done = HRow(10).Pad(14).Radius(14).Bg(Theme.AccentTint).Border(1, Theme.Good);
                done.Kids(Icon("check", 20, Theme.Good), Text(L("ads.done"), 15, Theme.Text, Weight.Medium).Grow());
                body.Kids(done);
            }
            else
            {
                body.Kids(Text(L("ads.price", PurchaseService.Provider.LocalizedPrice), 22, Theme.Text, Weight.Bold));
                if (PurchaseService.Provider.IsTest) body.Kids(Text(L("ads.test"), 12, Theme.TextMute));
                body.Kids(Button(L("btn.buy"), BtnKind.Primary, () => PurchaseService.BuyRemoveAds(ok =>
                {
                    if (ok) { Sfx.Success(); ui.Toast(L("ads.done"), Theme.Good, "check"); ui.Replace(new RemoveAdsScreen()); }
                })));
                body.Kids(Button(L("btn.restore"), BtnKind.Ghost, () => PurchaseService.Restore(ok =>
                {
                    ui.Toast(ok ? L("ads.restored") : L("ads.not_found"), ok ? Theme.Good : Theme.TextDim, ok ? "check" : "warning");
                    if (ok) ui.Replace(new RemoveAdsScreen());
                })));
            }
            body.style.paddingBottom = 24;
            c.Kids(body);
            return c;
        }
    }

    // 15 · Ajustes
    public class SettingsScreen : UIScreen
    {
        VisualElement content;

        public override VisualElement Build()
        {
            var c = Column(0);
            c.Kids(Common.Header(this, L("settings.title"), false));
            content = Column(0).Grow();
            c.Kids(content);
            Refresh();
            c.Kids(BottomNav.Build(ui, Tab.Settings));
            return c;
        }

        void Refresh()
        {
            content.Clear();
            var s = App.Settings;
            var sv = Common.Scroll(12);

            sv.Kids(Caps(L("settings.language")));
            var langs = HRow(10);
            langs.Kids(Chip("Español", Loc.Lang == "es", () => SetLang("es")), Chip("English", Loc.Lang == "en", () => SetLang("en")));
            sv.Kids(langs);

            sv.Kids(Caps(L("settings.controls")).Margin(10, 0, 0, 0));
            sv.Kids(SetupScreen.Option("car", L("setup.ctrl_wheel"), L("setup.ctrl_wheel_hint"), s.controlMode == (int)ControlMode.TouchWheel, () => { s.controlMode = (int)ControlMode.TouchWheel; Save(); }));
            sv.Kids(SetupScreen.Option("arrow_up", L("setup.ctrl_tilt"), L("setup.ctrl_tilt_hint"), s.controlMode == (int)ControlMode.Tilt, () => { s.controlMode = (int)ControlMode.Tilt; Save(); }));
            if (s.controlMode == (int)ControlMode.Tilt)
            {
                sv.Kids(Text(L("settings.sensitivity"), 13, Theme.TextDim));
                var sens = HRow(8);
                foreach (var (val, key) in new[] { (0.7f, "settings.low"), (1f, "settings.medium"), (1.4f, "settings.high") })
                    sens.Kids(Chip(L(key), Mathf.Abs(s.tiltSensitivity - val) < 0.05f, () => { s.tiltSensitivity = val; Save(); }));
                sv.Kids(sens);
            }

            sv.Kids(Caps(L("settings.graphics")).Margin(10, 0, 0, 0));
            var g = HRow(8);
            foreach (var (q, key) in new[] { (GraphicsQuality.Low, "settings.low"), (GraphicsQuality.Medium, "settings.medium"), (GraphicsQuality.High, "settings.high") })
                g.Kids(Chip(L(key), s.graphics == (int)q, () => { s.graphics = (int)q; App.Instance.ApplyGraphics(); Save(); }));
            sv.Kids(g);

            sv.Kids(Caps(L("settings.general")).Margin(10, 0, 0, 0));
            sv.Kids(Toggle(L("settings.sound"), s.sound, v => { s.sound = v; EngineAudio.Muted = !v; AudioListener.volume = v ? 1 : 0; SaveSystem.Save(); }));
            sv.Kids(Toggle(L("settings.vibration"), s.vibration, v => { s.vibration = v; SaveSystem.Save(); }));

            if (!s.adsRemoved) sv.Kids(Button(L("home.remove_ads"), BtnKind.Secondary, () => ui.Push(new RemoveAdsScreen()), "star"));
            if (s.registered) sv.Kids(Button(L("settings.sign_out"), BtnKind.Ghost, () => { AccountService.SignOut(); Refresh(); }));

            sv.Kids(Caps(L("settings.credits")).Margin(10, 0, 0, 0));
            var cr = Card(14).Gap(6);
            cr.Kids(Text(L("settings.credits_body"), 12, Theme.TextDim));
            sv.Kids(cr);

            sv.Kids(Button(L("btn.reset"), BtnKind.Danger, () => ui.Dialog(L("btn.reset"), L("settings.reset_confirm"), L("btn.reset"), () =>
            {
                SaveSystem.ResetAll();
                ui.Go(new WelcomeScreen());
            }, L("btn.cancel"), null, true)));
            sv.Kids(Text(L("settings.version", Application.version), 12, Theme.TextMute).Margin(6, 0, 0, 0));
            content.Add(sv);
        }

        void Save() { SaveSystem.Save(); Refresh(); }

        void SetLang(string l)
        {
            Loc.SetLanguage(l);
            App.Settings.language = l;
            SaveSystem.Save();
            ui.Go(new SettingsScreen());
        }

        public override bool OnBack() => BottomNav.BackToHome(ui);
    }
}
