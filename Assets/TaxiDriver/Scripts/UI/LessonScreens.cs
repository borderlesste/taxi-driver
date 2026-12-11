using UnityEngine;
using UnityEngine.UIElements;
using static TaxiDriver.UIKit;

namespace TaxiDriver
{
    // 6 · Lección teórica
    public class TheoryScreen : UIScreen
    {
        readonly LessonDef lesson;
        int page;
        VisualElement body;
        public TheoryScreen(LessonDef l) { lesson = l; }

        public override VisualElement Build()
        {
            var c = Column(0);
            c.Kids(Common.Header(this, L(lesson.titleKey)));
            body = Column(0).Grow();
            c.Kids(body);
            Render();
            return c;
        }

        void Render()
        {
            body.Clear();
            int total = lesson.theoryKeys.Length;
            var sv = Common.Scroll(14);
            var prog = HRow(6);
            for (int i = 0; i < total; i++) prog.Kids(new VisualElement().Size(null, 6).Grow().Radius(3).Bg(i <= page ? Theme.Accent : Theme.Surface2));
            sv.Kids(prog, Caps(L(lesson.zoneKey) + " · " + L("theory.page", page + 1, total)));
            // ilustración: señales relacionadas
            if (lesson.signIds.Length > 0)
            {
                var signs = HRow(12).Pad(16).Radius(18).Bg(Theme.Surface);
                signs.style.justifyContent = Justify.Center;
                foreach (var id in lesson.signIds) signs.Kids(Image(ProceduralTextures.Sign(id), 72, 72));
                sv.Kids(signs);
            }
            else
            {
                var art = new VisualElement().Size(null, 120).Radius(18).Bg(Theme.Surface).Center();
                art.Kids(Icon(Common.VehicleIcon(SaveSystem.Vehicle), 64, Theme.Accent));
                sv.Kids(art);
            }
            sv.Kids(Text(L(lesson.theoryKeys[page]), 17, Theme.Text));
            if (page == total - 1)
            {
                var goal = Card(14).Gap(6);
                goal.Kids(Caps(L("predrive.goal"), Theme.Accent), Text(L("goal." + lesson.id), 15, Theme.Text));
                sv.Kids(goal);
            }
            body.Add(sv);
            var foot = HRow(10).Pad(12, 20);
            if (page > 0) foot.Kids(Button(L("btn.back"), BtnKind.Secondary, () => { page--; Render(); }).Size(120));
            foot.Kids(Button(L("btn.next"), BtnKind.Primary, () =>
            {
                if (page < total - 1) { page++; Render(); }
                else ui.Push(new PreDriveScreen(lesson));
            }).Grow());
            body.Add(foot);
        }
    }

    // 7 · Antes de conducir
    public class PreDriveScreen : UIScreen
    {
        readonly LessonDef lesson;
        public PreDriveScreen(LessonDef l) { lesson = l; }

        public override VisualElement Build()
        {
            var v = SaveSystem.Vehicle;
            var c = Column(0);
            c.Kids(Common.Header(this, L("predrive.title")));
            var sv = Common.Scroll(12);
            sv.Kids(Caps(L("predrive.check")));
            var checks = Card(14).Gap(10);
            foreach (var k in new[] { v == VehicleKind.Motorcycle ? "predrive.c1_moto" : "predrive.c1", v == VehicleKind.Motorcycle ? "predrive.c2_moto" : "predrive.c2", "predrive.c3" })
            {
                var r = HRow(10);
                var box = new VisualElement().Size(26, 26).Radius(8).Border(2, Theme.Border).Center().NoShrink();
                var tick = Icon("check", 16, Theme.AccentDark).Show(false);
                box.Kids(tick);
                bool on = false;
                r.Kids(box, Text(L(k), 15, Theme.Text).Grow());
                r.OnClick(() => { on = !on; tick.Show(on); box.Bg(on ? Theme.Accent : Color.clear); });
                checks.Kids(r);
            }
            sv.Kids(checks);

            sv.Kids(Caps(L("predrive.controls")).Margin(6, 0, 0, 0));
            var ctl = Card(14).Gap(8);
            ctl.Kids(Text(L(v == VehicleKind.Motorcycle ? "ctrl.moto" : v == VehicleKind.CarManual ? "ctrl.manual" : "ctrl.auto"), 15, Theme.Text));
            ctl.Kids(Text(L(App.Settings.controlMode == (int)ControlMode.Tilt ? "ctrl.tilt" : "ctrl.wheel"), 14, Theme.TextDim));
            ctl.Kids(Text(L("ctrl.signals"), 14, Theme.TextDim));
            sv.Kids(ctl);

            sv.Kids(Caps(L("predrive.tips")).Margin(6, 0, 0, 0));
            foreach (var t in lesson.tipKeys)
            {
                var r = HRow(10).Pad(12).Radius(14).Bg(Theme.Surface);
                r.style.alignItems = Align.FlexStart;
                r.Kids(Icon("check", 16, Theme.Good), Text(L(t), 14, Theme.Text).Grow());
                sv.Kids(r);
            }
            var goal = HRow(10).Pad(12).Radius(14).Bg(Theme.AccentTint).Border(1, Theme.Accent);
            goal.Kids(Icon("trophy", 18, Theme.Accent), Text(L("predrive.pass", LessonCatalog.PassScore), 14, Theme.Text).Grow());
            sv.Kids(goal);
            c.Kids(sv);
            var foot = Column(0).Pad(12, 20);
            foot.Kids(Button(L("btn.drive"), BtnKind.Primary, () => App.Instance.StartLesson(lesson), "play"));
            c.Kids(foot);
            return c;
        }
    }

    // 10 · Resultado de la lección
    public class ResultScreen : UIScreen
    {
        readonly LessonResult r;
        public ResultScreen(LessonResult r) { this.r = r; }

        public override VisualElement Build()
        {
            if (r.passed) Sfx.Success(); else Sfx.Alert();
            var c = Column(0);
            var sv = Common.Scroll(12);
            sv.style.paddingTop = 16;
            var head = Column(8).Center().Pad(18, 0);
            var ring = new VisualElement().Size(150, 150).Radius(75).Border(10, r.passed ? Theme.Good : Theme.Bad).Center();
            ring.Kids(Text(r.score.ToString(), 52, Theme.Text, Weight.Bold), Text("/100", 14, Theme.TextDim));
            head.Kids(ring);
            head.Kids(Title(r.aborted ? L("result.aborted") : r.passed ? L("result.passed") : L("result.failed"), 28));
            if (r.passed) head.Kids(StarRow(r.Stars, 28));
            else head.Kids(Text(L("result.need", LessonCatalog.PassScore), 14, Theme.TextDim));
            head.Kids(Text(L(r.lesson.titleKey) + " · " + Common.VehicleName(r.vehicle), 14, Theme.TextDim));
            sv.Kids(head);

            var stats = HRow(10);
            stats.Kids(Stat(L("result.time"), Mathf.FloorToInt(r.seconds / 60f) + ":" + Mathf.FloorToInt(r.seconds % 60f).ToString("00")), Stat(L("result.maxspeed"), Mathf.RoundToInt(r.maxSpeedKmh) + " km/h"), Stat(L("result.faults"), r.penalties.Count.ToString()));
            sv.Kids(stats);

            sv.Kids(Caps(L("result.faults")).Margin(8, 0, 0, 0));
            if (r.penalties.Count == 0)
            {
                var ok = HRow(10).Pad(14).Radius(14).Bg(Theme.Surface);
                ok.Kids(Icon("check", 18, Theme.Good), Text(L("result.no_faults"), 15, Theme.Text));
                sv.Kids(ok);
            }
            else
            {
                // agrupar por tipo
                var groups = new System.Collections.Generic.Dictionary<string, (int count, int pts)>();
                foreach (var p in r.penalties)
                {
                    groups.TryGetValue(p.key, out var g);
                    groups[p.key] = (g.count + 1, g.pts + p.points);
                }
                foreach (var kv in groups)
                {
                    var row = HRow(10).Pad(12, 14).Radius(14).Bg(Theme.Surface);
                    row.Kids(Icon("warning", 18, Theme.Bad));
                    var col = Column(2).Grow();
                    col.Kids(Text(L(kv.Key) + (kv.Value.count > 1 ? " ×" + kv.Value.count : ""), 15, Theme.Text, Weight.Medium), Text(L("tipfor." + kv.Key.Replace("penalty.", "")), 12, Theme.TextDim));
                    row.Kids(col, Text("−" + kv.Value.pts, 15, Theme.Bad, Weight.Bold));
                    sv.Kids(row);
                }
            }
            c.Kids(sv);

            var foot = Column(10).Pad(12, 20);
            var mine = LessonCatalog.For(r.vehicle);
            int idx = mine.IndexOf(r.lesson);
            bool hasNext = idx >= 0 && idx + 1 < mine.Count;
            if (r.passed && hasNext)
            {
                var nextL = mine[idx + 1];
                foot.Kids(Button(L("btn.next_lesson"), BtnKind.Primary, () => { if (nextL.kind == LessonKind.Exam) ui.Go(new ExamScreen()); else ui.Go(new TheoryScreen(nextL)); }, "play"));
            }
            else if (r.passed && r.lesson.kind == LessonKind.Exam)
                foot.Kids(Button(L("exam.see_cert"), BtnKind.Primary, () => ui.Go(new CertificateScreen(App.Settings.certificates.Count - 1)), "trophy"));
            var row2 = HRow(10);
            row2.Kids(Button(L("btn.retry"), r.passed ? BtnKind.Secondary : BtnKind.Primary, () => App.Instance.StartLesson(r.lesson), "replay").Grow(),
                      Button(L("btn.home"), BtnKind.Secondary, () => ui.Go(new HomeScreen())).Grow());
            foot.Kids(row2);
            c.Kids(foot);
            return c;
        }

        static VisualElement Stat(string label, string value)
        {
            var s = Card(12).Gap(4).Grow();
            s.Kids(Text(label, 12, Theme.TextDim), Text(value, 18, Theme.Text, Weight.Bold));
            return s;
        }

        public override bool OnBack() { ui.Go(new HomeScreen()); return true; }
    }

    // 11 · Examen final
    public class ExamScreen : UIScreen
    {
        public override VisualElement Build()
        {
            var v = SaveSystem.Vehicle;
            var exam = LessonCatalog.All[LessonCatalog.All.Count - 1];
            int idx = LessonCatalog.All.Count - 1;
            bool unlocked = LessonCatalog.IsUnlocked(idx, v);
            var c = Column(0);
            c.Kids(Common.Header(this, L("exam.title")));
            var sv = Common.Scroll(12);
            var hero = Column(10).Pad(20).Radius(20).Bg(Theme.Surface).Center();
            hero.Kids(Icon("trophy", 56, Theme.Accent), Title(L("exam.title"), 26), Text(L("exam.body"), 15, Theme.TextDim));
            sv.Kids(hero);
            foreach (var k in new[] { "exam.r1", "exam.r2", "exam.r3", "exam.r4" })
            {
                var r = HRow(10).Pad(12).Radius(14).Bg(Theme.Surface);
                r.Kids(Icon("check", 16, Theme.Accent), Text(L(k), 14, Theme.Text).Grow());
                sv.Kids(r);
            }
            if (!unlocked)
            {
                var lk = HRow(10).Pad(12).Radius(14).Border(1, Theme.Border);
                lk.Kids(Icon("lock", 16, Theme.TextDim), Text(L("exam.locked"), 14, Theme.TextDim).Grow());
                sv.Kids(lk);
            }
            for (int i = 0; i < App.Settings.certificates.Count; i++)
            {
                int ci = i;
                var parts = App.Settings.certificates[i].Split('|');
                if (parts.Length < 2 || parts[0] != ((int)v).ToString()) continue;
                var cert = HRow(10).Pad(12).Radius(14).Bg(Theme.AccentTint).Border(1, Theme.Accent);
                cert.Kids(Icon("trophy", 18, Theme.Accent), Text(L("exam.cert_title") + " · " + parts[1], 14, Theme.Text).Grow(), Icon("play", 14, Theme.Accent));
                cert.OnClick(() => ui.Push(new CertificateScreen(ci)));
                sv.Kids(cert);
            }
            c.Kids(sv);
            var foot = Column(0).Pad(12, 20);
            var btn = Button(L("btn.start_exam"), unlocked ? BtnKind.Primary : BtnKind.Secondary, () =>
            {
                if (unlocked) ui.Push(new PreDriveScreen(exam));
                else ui.Toast(L("exam.locked"), Theme.TextDim, "lock");
            }, "play");
            foot.Kids(btn);
            c.Kids(foot);
            return c;
        }
    }

    public class CertificateScreen : UIScreen
    {
        readonly int index;
        public CertificateScreen(int i) { index = i; }

        public override VisualElement Build()
        {
            var c = Column(0);
            c.Kids(Common.Header(this, L("exam.cert_title")));
            var parts = index >= 0 && index < App.Settings.certificates.Count ? App.Settings.certificates[index].Split('|') : new[] { "0", "", "0" };
            var v = (VehicleKind)int.Parse(parts[0]);
            var cert = Column(12).Pad(24).Radius(20).Bg(Theme.Hex("#FFF8E6")).Center().Margin(10, 20, 0, 20);
            cert.Kids(Common.Logo(36));
            cert.Q<Label>().style.color = Theme.AccentDark;
            cert.Kids(Text(L("exam.cert_title").ToUpperInvariant(), 13, Theme.Hex("#8A6A10"), Weight.Bold));
            string name = string.IsNullOrEmpty(App.Settings.displayName) ? L("profile.guest") : App.Settings.displayName;
            cert.Kids(Text(name, 28, Theme.AccentDark, Weight.Bold));
            cert.Kids(Text(L("exam.cert_body", name, Common.VehicleName(v), parts.Length > 2 ? parts[2] : "—"), 15, Theme.Hex("#3A3320")));
            cert.Kids(Text(parts.Length > 1 ? parts[1] : "", 13, Theme.Hex("#6B5E3A")));
            cert.Kids(Text(L("exam.disclaimer"), 11, Theme.Hex("#6B5E3A")));
            c.Kids(cert, Spacer());
            var foot = Column(0).Pad(12, 20);
            foot.Kids(Button(L("btn.home"), BtnKind.Secondary, () => ui.Go(new HomeScreen())));
            c.Kids(foot);
            return c;
        }
    }
}
