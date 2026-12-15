using UnityEngine;
using UnityEngine.UIElements;
using static TaxiDriver.UIKit;

namespace TaxiDriver
{
    // 8 · Simulación (HUD)
    public class HudScreen : UIScreen
    {
        public override bool Landscape => true;
        LessonRunner run;
        VehicleController veh;
        Label pointsLbl, lessonLbl, speedLbl, gearLbl, instrLbl, distLbl, engineHint;
        VisualElement instrIcon, wheel, mapImg, mapArrow, limitSign, keyBtn, leftInd, rightInd, rpmFill;
        VisualElement[] autoChips;
        float wheelAngle;
        int wheelPointer = -1;
        string lastInstr, lastLimit;
        int lastScore = -1;
        Texture2D mapTexture;
        TripTracker tracker;
        int lastKmh = -1, lastMode = -1, lastGear = int.MinValue;
        readonly Label[] modeLabels = new Label[4];

        public override VisualElement Build()
        {
            run = App.Instance.Runner;
            veh = run.Vehicle;
            bool free = run.Lesson.kind == LessonKind.FreeDrive;
            run.OnPenalty += p => { ui.Toast(p.points > 0 ? L(p.key) + " · −" + p.points : L(p.key), Theme.Bad); Sfx.Alert(); };
            veh.OnStall += () => ui.Toast(L("hud.stalled"), Theme.Warn, "key", 3.5f);

            var root = new VisualElement().Grow();
            root.pickingMode = PickingMode.Ignore;

            // --- arriba izquierda: pausa y puntos
            var tl = HRow(10).Absolute(16, 12);
            tl.Kids(IconButton("pause", 44, Theme.HudBg, Theme.Text, () => ui.ShowPause()));
            var pts = Column(0).Pad(6, 12).Radius(12).Bg(Theme.HudBg);
            lessonLbl = Text(free ? L("hud.free") : L("hud.lesson", LessonCatalog.NumberFor(run.Lesson, SaveSystem.Vehicle)), 11, Theme.TextDim);
            pointsLbl = Text(free ? "0:00" : "100 pts", 16, Theme.Accent, Weight.Bold);
            pts.Kids(lessonLbl, pointsLbl);
            tl.Kids(pts);
            root.Add(tl);

            // --- izquierda, bajo la pausa: bocina, cámara y emergencia (fuera de la franja de los pedales)
            var aux = HRow(10).Absolute(16, 68);
            var horn = IconButton("horn", 44, Theme.HudBg, Theme.Text, () => { }, 22);
            Hold(horn, on => App.Instance.Runner?.Vehicle?.GetComponent<EngineAudio>()?.SetHorn(on));
            aux.Kids(horn,
                     IconButton("camera", 44, Theme.HudBg, Theme.Text, () => App.Instance.Camera.NextMode(), 22),
                     IconButton("hazard", 44, Theme.HudBg, Theme.Bad, () => veh.ToggleHazard()));
            root.Add(aux);
            var rear = IconButton("back", 44, Theme.HudBg, Theme.Text, () => { });
            rear.style.rotate = new Rotate(new Angle(-90, AngleUnit.Degree));
            Hold(rear, on => App.Instance.Camera.SetLookBack(on));
            root.Add(rear.Absolute(16, 122));

            // --- arriba centro: instrucción
            var tc = new VisualElement().Absolute(0, 12, 0, null);
            tc.style.alignItems = Align.Center; tc.pickingMode = PickingMode.Ignore;
            var instr = HRow(10).Pad(8, 14).Radius(12).Bg(new Color(0.055f, 0.067f, 0.086f, 0.88f)).Border(1, Theme.Accent);
            instr.pickingMode = PickingMode.Ignore;
            instrIcon = Icon("arrow_up", 20, Theme.Accent);
            var ic = Column(0);
            instrLbl = Text("", 13, Theme.Text, Weight.Medium);
            instrLbl.style.maxWidth = 320;
            distLbl = Text("", 11, Theme.TextDim);
            ic.Kids(instrLbl, distLbl);
            instr.Kids(instrIcon, ic);
            tc.Add(instr);
            root.Add(tc);

            // --- arriba derecha: minimapa y límite
            var tr = Column(8).Absolute(null, 12, 16, null);
            tr.style.alignItems = Align.FlexEnd;
            var map = new VisualElement().Size(130, 96).Radius(12).Border(1, Theme.Border).Bg(Theme.HudBg);
            map.style.overflow = Overflow.Hidden;
            map.pickingMode = PickingMode.Ignore;
            mapTexture = MiniMap.Build(run.RoutePoints);
            mapImg = new VisualElement().Size(MiniMap.W, MiniMap.H).Absolute(0, 0);
            mapImg.style.backgroundImage = new StyleBackground(mapTexture);
            mapImg.pickingMode = PickingMode.Ignore;
            mapArrow = Icon("arrow_up", 18, Theme.Accent).Absolute(56, 39);
            map.Kids(mapImg);
            map.Add(mapArrow);
            limitSign = Image(ProceduralTextures.Sign("limit30"), 46, 46);
            if (free) tracker = new TripTracker(root, map, tr, limitSign, veh.transform);
            else tr.Kids(map, limitSign);
            root.Add(tr);

            // --- abajo izquierda: volante o calibrar inclinación
            if (App.Settings.controlMode == (int)ControlMode.TouchWheel)
            {
                root.Add(BuildWheel());
            }
            else
            {
                var cal = Button(L("btn.calibrate"), BtnKind.Secondary, () => { App.Instance.Input.CalibrateTilt(); ui.Toast(L("hud.calibrated"), Theme.Good, "check"); }).Absolute(20, null, null, 20);
                cal.style.height = 44;
                root.Add(cal);
            }

            // Indicadores compactos para dejar la carrocería y la calzada a la vista.
            // Se ancla al hueco libre (no al centro de la pantalla) para no montarse sobre los pedales.
            const float leftEdge = 26 + 150 + 8;                     // volante
            float rightEdge = PedalsRight + PedalsWidth + 8 - (veh.spec.automatic ? ClutchW + PedalGap : 0);
            var bc = new VisualElement().Absolute(leftEdge, null, rightEdge, 14);
            bc.style.alignItems = Align.Center; bc.pickingMode = PickingMode.Ignore;
            var cluster = HRow(8);
            cluster.style.alignItems = Align.FlexEnd;
            leftInd = IconButton("arrow_left", 44, Theme.HudBg, Theme.TextDim, () => veh.SetIndicator(-1));
            rightInd = IconButton("arrow_right", 44, Theme.HudBg, Theme.TextDim, () => veh.SetIndicator(1));
            var speedo = Column(1).Pad(6, 10).Radius(14).Bg(new Color(0.055f, 0.067f, 0.086f, 0.9f)).Center();
            speedo.style.minWidth = 112;
            var sp = HRow(4); sp.style.alignItems = Align.FlexEnd;
            speedLbl = Text("0", 28, Theme.Text, Weight.Bold);
            gearLbl = Text("P", 16, Theme.Accent, Weight.Bold).Margin(0, 0, 4, 4);
            sp.Kids(speedLbl, Text(L("hud.kmh"), 11, Theme.TextDim).Margin(0, 0, 5, 0), gearLbl);
            var rpm = new VisualElement().Size(100, 4).Radius(2).Bg(Theme.Surface2);
            rpmFill = new VisualElement().Pct(0, 100).Radius(2).Bg(Theme.Good);
            rpm.Add(rpmFill);
            speedo.Kids(sp, rpm);
            cluster.Kids(leftInd, speedo, rightInd);
            keyBtn = HRow(8).Pad(0, 16).Size(null, 42).Radius(21).Bg(Theme.Accent).Margin(6, 0, 0, 0);
            keyBtn.Kids(Icon("key", 18, Theme.AccentDark), Text(L("hud.start_engine"), 14, Theme.AccentDark, Weight.Bold));
            keyBtn.OnClick(() =>
            {
                if (!veh.TryStartEngine())
                    ui.Toast(L(veh.spec.automatic ? "hud.need_p" : "hud.need_clutch"), Theme.Warn, "key");
            });
            engineHint = Text("", 11, Theme.TextDim);
            tc.Kids(keyBtn);
            bc.Kids(cluster);
            root.Add(bc);

            // --- abajo derecha: cambio y pedales
            var br = HRow(PedalGap).Absolute(null, null, PedalsRight, 16);
            br.style.alignItems = Align.FlexEnd;

            if (veh.spec.automatic)
            {
                var sel = Column(6).Pad(6).Radius(14).Bg(Theme.HudBg);
                autoChips = new VisualElement[4];
                var modes = new[] { AutoMode.P, AutoMode.R, AutoMode.N, AutoMode.D };
                for (int i = 0; i < 4; i++)
                {
                    var m = modes[i];
                    var chip = new VisualElement().Size(40, 30).Radius(8).Center();
                    modeLabels[i] = Text(m.ToString(), 15, Theme.TextDim, Weight.Bold);
                    chip.Kids(modeLabels[i]);
                    chip.OnClick(() => { veh.SetAutoMode(m); if (veh.Mode != m) ui.Toast(L("hud.stop_to_shift"), Theme.Warn, "warning"); });
                    autoChips[i] = chip;
                    sel.Kids(chip);
                }
                br.Kids(sel);
            }
            else
            {
                var gb = Column(8);
                gb.Kids(GearBtn("+", 1), GearBtn("−", -1));
                br.Kids(gb);
                var clutch = Pedal(L(veh.spec.isBike ? "hud.clutch_lever" : "hud.clutch"), Theme.Info, ClutchW, 96, on => TouchControls.clutch = on, null);
                br.Kids(clutch);
            }
            br.Kids(Pedal(L("hud.brake"), Theme.Bad, BrakeW, 96, on => TouchControls.brake = on, a => TouchControls.brakeAmount = a));
            br.Kids(Pedal(L("hud.gas"), Theme.Good, GasW, 130, on => TouchControls.throttle = on, a => TouchControls.throttleAmount = a));
            root.Add(br);

            return root;
        }

        // Medidas del grupo de pedales (manual: cambio + embrague + freno + gas), en unidades de UI.
        const float PedalsRight = 16, PedalGap = 10, GearW = 52, ClutchW = 76, BrakeW = 68, GasW = 64;
        const float PedalsWidth = GearW + ClutchW + BrakeW + GasW + PedalGap * 3;

        VisualElement GearBtn(string label, int delta)
        {
            var b = new VisualElement().Size(GearW, 44).Radius(12).Bg(Theme.HudBg).Center().Border(1, Theme.Border);
            b.Kids(Text(label, 22, Theme.Text, Weight.Bold));
            b.OnClick(() =>
            {
                veh.ShiftManual(delta);
                if (veh.Grind > 0.4f) ui.Toast(L("hud.grind"), Theme.Warn, "warning");
            });
            return b;
        }

        static VisualElement Pedal(string label, Color c, float w, float h, System.Action<bool> set, System.Action<float> amount)
        {
            var p = new VisualElement().Size(w, h).Radius(14).Border(2, c).Bg(Theme.HudBg).Center();
            var lbl = Text(label, 11, c, Weight.Bold);
            lbl.style.whiteSpace = WhiteSpace.NoWrap;   // "EMBRAGUE" en una sola línea
            lbl.pickingMode = PickingMode.Ignore;
            for (int k = 0; k < 3; k++)
            {
                var rib = new VisualElement().Size(w * 0.52f, 3).Radius(1.5f).Bg(new Color(0.75f, 0.79f, 0.84f, 0.28f)).Margin(0, 0, 5, 0);
                rib.pickingMode = PickingMode.Ignore;
                p.Add(rib);
            }
            p.Add(lbl);
            void Amount(Vector2 local)
            {
                if (amount == null) return;
                float a = Mathf.Clamp01(1f - local.y / Mathf.Max(1f, p.resolvedStyle.height));
                amount(Mathf.Lerp(0.35f, 1f, a));
            }
            p.RegisterCallback<PointerDownEvent>(e => { p.CapturePointer(e.pointerId); set(true); Amount(e.localPosition); p.Bg(new Color(c.r, c.g, c.b, 0.35f)); });
            p.RegisterCallback<PointerMoveEvent>(e => { if (p.HasPointerCapture(e.pointerId)) Amount(e.localPosition); });
            p.RegisterCallback<PointerUpEvent>(e => { p.ReleasePointer(e.pointerId); set(false); p.Bg(Theme.HudBg); });
            p.RegisterCallback<PointerCaptureOutEvent>(e => { set(false); p.Bg(Theme.HudBg); });
            return p;
        }

        static void Hold(VisualElement el, System.Action<bool> set)
        {
            el.RegisterCallback<PointerDownEvent>(e => { el.CapturePointer(e.pointerId); set(true); });
            el.RegisterCallback<PointerUpEvent>(e => { el.ReleasePointer(e.pointerId); set(false); });
            el.RegisterCallback<PointerCaptureOutEvent>(e => set(false));
        }

        /// <summary>
        /// Volante táctil. La zona que responde es más grande que el dibujo (se puede agarrar por fuera del aro).
        /// Se gira arrastrando el dedo alrededor del centro; cerca del centro, donde el ángulo es inestable,
        /// cuenta el desplazamiento horizontal. Así responde igual desde cualquier punto donde se apoye el pulgar.
        /// </summary>
        VisualElement BuildWheel()
        {
            var zone = new VisualElement().Size(206, 206).Absolute(0, null, null, 0);
            var grip = Theme.Hex("#242830");
            var alloy = Theme.Hex("#9299A2");
            var w = new VisualElement().Size(150, 150).Radius(75).Border(14, grip).Center().Absolute(26, null, null, 18);
            w.pickingMode = PickingMode.Ignore;
            var outer = new VisualElement().Absolute(-14, -14, -14, -14).Radius(75).Border(1.6f, alloy);
            var inner = new VisualElement().Absolute(-1, -1, -1, -1).Radius(62).Border(1, Theme.Hex("#565C64"));
            var bar = new VisualElement().Size(126, 13).Bg(alloy);
            bar.pickingMode = PickingMode.Ignore;
            var spoke = new VisualElement().Size(13, 56).Bg(alloy).Absolute(54.5f, 68);
            spoke.pickingMode = PickingMode.Ignore;
            var hub = new VisualElement().Size(48, 48).Radius(24).Bg(grip).Border(2, alloy).Center().Absolute(37, 37);
            hub.Kids(Icon("car", 21, Theme.Accent));
            hub.pickingMode = PickingMode.Ignore;
            var mark = new VisualElement().Size(8, 14).Radius(3).Bg(Theme.Accent).Absolute(57, -14);
            mark.pickingMode = PickingMode.Ignore;
            w.Add(outer); w.Add(inner); w.Add(bar); w.Add(spoke); w.Add(hub); w.Add(mark);
            zone.Add(w);
            wheel = w;
            Vector2 last = default;
            zone.RegisterCallback<PointerDownEvent>(e =>
            {
                if (wheelPointer >= 0) return;
                zone.CapturePointer(e.pointerId);
                wheelPointer = e.pointerId;
                last = e.position;
            });
            zone.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (e.pointerId != wheelPointer) return;
                Vector2 p = e.position;
                var c = w.worldBound.center;
                float radius = Mathf.Max(1f, w.worldBound.width * 0.5f);
                float dist = Vector2.Distance(p, c);
                // giro alrededor del centro (en grados, horario positivo)
                float rot = Mathf.DeltaAngle(AngleOf(c, last), AngleOf(c, p));
                // desplazamiento horizontal: medio aro recorrido = 160°
                float drag = (p.x - last.x) / radius * 160f;
                float t = Mathf.InverseLerp(0.25f, 0.6f, dist / radius);
                float delta = Mathf.Lerp(drag, rot, t);
                wheelAngle = Mathf.Clamp(wheelAngle + delta, -180f, 180f);
                last = p;
            });
            zone.RegisterCallback<PointerUpEvent>(e => { if (e.pointerId == wheelPointer) { zone.ReleasePointer(e.pointerId); wheelPointer = -1; } });
            zone.RegisterCallback<PointerCaptureOutEvent>(e => wheelPointer = -1);
            return zone;
        }

        static float AngleOf(Vector2 c, Vector2 pos)
        {
            // ángulo en sentido horario desde arriba (y de la UI crece hacia abajo)
            return Mathf.Atan2(pos.x - c.x, -(pos.y - c.y)) * Mathf.Rad2Deg;
        }

        public override void Tick()
        {
            if (run == null || veh == null) return;
            // volante: vuelve al centro al soltarlo
            if (wheel != null)
            {
                // al soltarlo vuelve al centro con suavidad, más rápido cuanto más girado está (como la autoalineación real)
                if (wheelPointer < 0) wheelAngle = Mathf.MoveTowards(wheelAngle, 0f, (180f + Mathf.Abs(wheelAngle) * 3f) * Time.unscaledDeltaTime);
                wheel.style.rotate = new Rotate(new Angle(wheelAngle, AngleUnit.Degree));
                TouchControls.wheel = Mathf.Clamp(wheelAngle / 150f, -1f, 1f);
            }
            if (run.Lesson.kind == LessonKind.FreeDrive)
            {
                int seconds = (int)run.Elapsed;
                if (lastScore != seconds) { lastScore = seconds; pointsLbl.text = seconds / 60 + ":" + (seconds % 60).ToString("00"); }
            }
            else if (run.Score != lastScore) { lastScore = run.Score; pointsLbl.text = L("hud.points", run.Score); pointsLbl.style.color = run.Score >= LessonCatalog.PassScore ? Theme.Accent : Theme.Bad; }
            int kmh = Mathf.RoundToInt(veh.SpeedKmh);
            if (lastKmh != kmh) { speedLbl.text = kmh.ToString(); lastKmh = kmh; }
            speedLbl.style.color = kmh > run.SpeedLimit + 4 ? Theme.Bad : Theme.Text;
            if (lastMode != (int)veh.Mode || lastGear != veh.Gear)
            {
                lastGear = veh.Gear;
                gearLbl.text = GearText();
            }
            rpmFill.style.width = Length.Percent(Mathf.Clamp01(veh.Rpm / veh.spec.redlineRpm) * 100f);
            rpmFill.Bg(veh.Rpm > veh.spec.redlineRpm * 0.9f ? Theme.Bad : veh.Rpm < veh.spec.idleRpm * 0.8f && veh.EngineOn ? Theme.Warn : Theme.Good);
            keyBtn.Show(!veh.EngineOn);
            bool blink = veh.IndicatorBlinkOn;
            Tint(leftInd, (veh.Indicator < 0 || veh.Hazard) ? (blink ? Theme.Good : Theme.Hex("#1F6B52")) : Theme.TextDim);
            Tint(rightInd, (veh.Indicator > 0 || veh.Hazard) ? (blink ? Theme.Good : Theme.Hex("#1F6B52")) : Theme.TextDim);
            if (autoChips != null && lastMode != (int)veh.Mode)
            {
                for (int i = 0; i < 4; i++)
                {
                    bool on = (int)veh.Mode == i;
                    autoChips[i].Bg(on ? Theme.Accent : Color.clear);
                    modeLabels[i].style.color = on ? Theme.AccentDark : Theme.TextDim;
                }
            }
            // instrucción
            lastMode = (int)veh.Mode;
            tracker?.Update();
            string instr = tracker?.Title ?? (!veh.EngineOn ? L("hud.engine_off") : tracker != null ? L("home.free") : L(run.InstructionKey, run.InstructionArg));
            if (instr != lastInstr)
            {
                lastInstr = instr;
                instrLbl.text = instr;
                string icon = tracker?.Title != null ? "arrow_up" : !veh.EngineOn ? "key" : run.InstructionKey == "instr.left" || run.InstructionKey == "instr.lane_left" ? "arrow_left"
                    : run.InstructionKey == "instr.right" || run.InstructionKey == "instr.lane_right" ? "arrow_right"
                    : run.InstructionKey == "instr.round_exit" ? "replay" : run.InstructionKey == "instr.finish" || run.InstructionKey == "instr.stop_box" ? "trophy" : "arrow_up";
                instrIcon.style.backgroundImage = new StyleBackground(Icons.Get(icon));
            }
            distLbl.text = tracker?.Title != null ? tracker.Status : run.DistanceToNext > 1f ? L("hud.dist", Mathf.RoundToInt(run.DistanceToNext)) : "";
            // límite
            string lim = "limit" + run.SpeedLimit;
            if (lim != lastLimit) { lastLimit = lim; limitSign.style.backgroundImage = new StyleBackground(ProceduralTextures.Sign(lim)); }
            // minimapa centrado en el vehículo
            var px = MiniMap.ToPixel(veh.transform.position);
            mapImg.style.left = 65f - px.x;
            mapImg.style.top = 48f - (MiniMap.H - px.y);
            float yaw = veh.transform.eulerAngles.y;
            mapArrow.style.rotate = new Rotate(new Angle(yaw, AngleUnit.Degree));
        }

        string GearText()
        {
            if (veh.spec.automatic) return veh.Mode == AutoMode.D ? "D" + veh.Gear : veh.Mode.ToString();
            return veh.Gear < 0 ? "R" : veh.Gear == 0 ? "N" : veh.Gear.ToString();
        }

        static void Tint(VisualElement btn, Color c)
        {
            var ic = btn.childCount > 0 ? btn[0] : null;
            if (ic != null) ic.style.unityBackgroundImageTintColor = c;
        }

        public override void OnHide()
        {
            if (mapTexture != null) Object.Destroy(mapTexture);
        }
        public override bool OnBack() { ui.ShowPause(); return true; }
    }

    // 9 · Pausa
    public class PauseScreen : UIScreen
    {
        public override bool Landscape => true;
        public override bool Overlay => true;

        public override VisualElement Build()
        {
            var dim = new VisualElement().Grow().Bg(new Color(0.03f, 0.04f, 0.05f, 0.78f)).Center();
            var card = Column(10).Pad(20).Radius(20).Bg(Theme.Surface).Border(1, Theme.Border);
            card.style.width = 360;
            card.Kids(Title(L("pause.title"), 26));
            var run = App.Instance.Runner;
            bool free = run != null && run.Lesson.kind == LessonKind.FreeDrive;
            if (run != null) card.Kids(Text(L(run.Lesson.titleKey) + " · " + (free ? L("home.practice") : L("hud.points", run.Score)), 14, Theme.TextDim));
            card.Kids(Button(L("btn.resume"), BtnKind.Primary, Resume, "play"));
            var row = HRow(10);
            row.Kids(Button(L("btn.restart"), BtnKind.Secondary, () => { App.Instance.SetPaused(false); App.Instance.RestartLesson(); }, "replay").Grow(),
                     Button(L("pause.camera"), BtnKind.Secondary, () => App.Instance.Camera.NextMode(), "camera").Grow());
            card.Kids(row);
            card.Kids(Toggle(L("settings.sound"), App.Settings.sound, v => { App.Settings.sound = v; EngineAudio.Muted = !v; AudioListener.volume = v ? 1 : 0; SaveSystem.Save(); }));
            card.Kids(Button(L(free ? "hud.exit" : "btn.quit_lesson"), BtnKind.Danger, () => { App.Instance.SetPaused(false); App.Instance.QuitLesson(); }));
            dim.Add(card);
            return dim;
        }

        void Resume()
        {
            App.Instance.SetPaused(false);
            ui.Pop();
        }

        public override bool OnBack() { Resume(); return true; }
    }
}
