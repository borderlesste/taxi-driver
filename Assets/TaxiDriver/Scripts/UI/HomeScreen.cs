using UnityEngine;
using UnityEngine.UIElements;
using static TaxiDriver.UIKit;

namespace TaxiDriver
{
    public enum Tab { Home, Signs, Profile, Settings }

    public static class BottomNav
    {
        public static VisualElement Build(UIRoot ui, Tab active)
        {
            var nav = HRow(0).Size(null, 62).NoShrink().Bg(Theme.Hex("#12151B"));
            nav.style.borderTopWidth = 1; nav.style.borderTopColor = Theme.Hex("#222834");
            foreach (var (tab, icon, key) in new[] { (Tab.Home, "home", "nav.home"), (Tab.Signs, "warning", "nav.signs"), (Tab.Profile, "user", "nav.profile"), (Tab.Settings, "gear", "nav.settings") })
            {
                bool on = tab == active;
                var item = Column(4).Grow().Center();
                item.style.height = Length.Percent(100);
                item.Kids(Icon(icon, 22, on ? Theme.Accent : Theme.TextDim), Text(Loc.T(key), 11, on ? Theme.Accent : Theme.TextDim, Weight.Medium));
                item.OnClick(() =>
                {
                    if (tab == active) return;
                    switch (tab)
                    {
                        case Tab.Home: ui.Go(new HomeScreen()); break;
                        case Tab.Signs: ui.Go(new SignsScreen()); break;
                        case Tab.Profile: ui.Go(new ProfileScreen()); break;
                        default: ui.Go(new SettingsScreen()); break;
                    }
                });
                nav.Kids(item);
            }
            return nav;
        }

        public static bool BackToHome(UIRoot ui) { ui.Go(new HomeScreen()); return true; }
    }

    // 5 · Inicio (mapa de lecciones)
    public class HomeScreen : UIScreen
    {
        public override VisualElement Build()
        {
            AdsService.ShowBanner();
            var v = SaveSystem.Vehicle;
            var c = Column(0);

            // barra superior
            var top = HRow(10).Pad(10, 20).NoShrink();
            var chip = HRow(8).Pad(0, 14).Size(null, 44).Radius(12).Bg(Theme.Surface);
            chip.Kids(Icon(Common.VehicleIcon(v), 20, Theme.Accent), Text(Common.VehicleName(v), 14, Theme.Text, Weight.Medium), Icon("chevron_down", 14, Theme.TextDim));
            chip.OnClick(() => ui.Push(new VehicleScreen()));
            var streak = HRow(4); streak.Kids(Icon("flame", 18, Theme.Warn), Text(App.Settings.streakDays.ToString(), 14, Theme.Warn, Weight.Bold));
            var stars = HRow(4); stars.Kids(Icon("star", 18, Theme.Accent), Text(SaveSystem.TotalStars(v).ToString(), 14, Theme.Accent, Weight.Bold));
            top.Kids(chip, Spacer(), streak, stars);
            c.Kids(top);

            // La cámara del menú muestra la avenida de la simulación, sin descargar imágenes.
            var free = new VisualElement().Size(null, 138).NoShrink().Radius(16).Margin(0, 20, 12, 20).Bg(Theme.Surface);
            free.style.overflow = Overflow.Hidden;
            var scene = new VisualElement().Absolute(0, 0, 0, 0);
            scene.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(App.Instance.Camera.PreviewCity()));
            var action = HRow(12).Absolute(0, null, 0, 0).Pad(8, 14).Bg(new Color(0.035f, 0.045f, 0.065f, 0.86f));
            action.Kids(Column(1).Grow().Kids(Text(L("home.free"), 18, Theme.Text, Weight.Bold),
                Text(L("home.practice"), 12, Theme.TextDim)),
                new VisualElement().Size(38, 38).Radius(19).Bg(Theme.Accent).Center().Kids(Icon("play", 17, Theme.AccentDark)));
            free.Kids(scene, action);
            free.Kids(new VisualElement().Absolute(0, 0, 0, 0).OnClick(() => App.Instance.StartLesson(LessonCatalog.FreeDrive)));
            if (v != VehicleKind.Motorcycle)
            {
                var garage = HRow(6).Absolute(null, 6, 8, null).Pad(0, 12).Size(null, 40).Radius(12).Bg(Theme.HudBg);
                garage.Kids(Icon("camera", 17, Theme.Accent), Text(L("garage.open"), 14, Theme.Text, Weight.Medium));
                free.Kids(garage.OnClick(() => ui.Push(new GarageScreen())));
            }
            c.Kids(free);

            // siguiente lección
            var next = LessonCatalog.NextFor(v);
            var list = LessonCatalog.For(v);
            int idx = list.IndexOf(next);
            bool allDone = SaveSystem.IsPassed(LessonCatalog.All[LessonCatalog.All.Count - 1].id, v);
            var hero = HRow(14).Pad(12, 16).NoShrink().Radius(16).Bg(Theme.Accent).Margin(0, 20, 0, 20);
            var hc = Column(4).Grow();
            hc.Kids(
                Text(allDone ? L("home.all_done") : L("home.next", idx + 1, list.Count).ToUpperInvariant(), 12, Theme.AccentDark, Weight.Bold),
                Text(L(next.titleKey), 20, Theme.AccentDark, Weight.Bold),
                Text(L(next.zoneKey) + " · " + L("home.minutes", next.minutes), 13, Theme.AccentDark));
            var play = new VisualElement().Size(52, 52).Radius(26).Bg(Theme.AccentDark).Center();
            play.Kids(Icon("play", 22, Theme.Accent));
            hero.Kids(hc, play);
            hero.OnClick(() => OpenLesson(next));
            c.Kids(hero);

            // lista de lecciones
            var sv = Common.Scroll(10);
            sv.style.flexBasis = 0;
            sv.style.minHeight = 0;
            sv.style.marginTop = 10;
            for (int i = 0, num = 0; i < LessonCatalog.All.Count; i++)
            {
                var l = LessonCatalog.All[i];
                if (!LessonCatalog.AppliesTo(l, v)) continue;
                num++;
                var rec = SaveSystem.GetRecord(l.id, v);
                bool passed = rec != null && rec.bestScore >= LessonCatalog.PassScore;
                bool unlocked = LessonCatalog.IsUnlocked(i, v);
                bool current = l == next && !allDone;
                var row = HRow(14).Pad(10, 12).Radius(14);
                row.Border(1, current ? Theme.Accent : Theme.Surface2);
                if (current) row.Bg(Theme.AccentTint);
                var circ = new VisualElement().Size(40, 40).Radius(20).Center().NoShrink();
                circ.Bg(passed ? Theme.Good : current ? Theme.Accent : Theme.Surface2);
                circ.Kids(Icon(passed ? "check" : current ? "play" : unlocked ? "play" : "lock", 18, passed ? Theme.Bg : current ? Theme.AccentDark : Theme.TextMute));
                var col = Column(2).Grow();
                col.Kids(Text(num + ". " + L(l.titleKey), 15, unlocked ? Theme.Text : Theme.TextDim, Weight.Medium), Text(L(l.zoneKey), 12, Theme.TextDim));
                row.Kids(circ, col);
                if (passed) row.Kids(StarRow(rec.stars, 14));
                else if (rec != null) row.Kids(Text(rec.bestScore + "/100", 12, Theme.TextDim, Weight.Medium));
                var lesson = l; bool ok = unlocked;
                row.OnClick(() => { if (ok) OpenLesson(lesson); else ui.Toast(L("home.locked"), Theme.TextDim, "lock"); });
                sv.Kids(row);
            }
            c.Kids(sv);

            // espacio para anuncio
            if (!App.Settings.adsRemoved)
            {
                var ad = HRow(0).Size(null, 38).NoShrink().Radius(12).Border(1, Theme.Hex("#3A4252")).Pad(0, 14).Margin(6, 20, 10, 20);
                ad.style.justifyContent = Justify.SpaceBetween;
                ad.Kids(Text(L("home.ad_space"), 12, Theme.TextDim), Text(L("home.remove_ads"), 13, Theme.Accent, Weight.Bold).OnClick(() => ui.Push(new RemoveAdsScreen())));
                c.Kids(ad);
            }
            c.Kids(BottomNav.Build(ui, Tab.Home));
            return c;
        }

        void OpenLesson(LessonDef l)
        {
            if (l.kind == LessonKind.Exam) ui.Push(new ExamScreen());
            else ui.Push(new TheoryScreen(l));
        }

        public override bool OnBack() { Application.Quit(); return true; }
    }
}
