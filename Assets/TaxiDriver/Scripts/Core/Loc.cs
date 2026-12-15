using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Textos de la app en español e inglés. Clave → texto, con string.Format para {0}, {1}...</summary>
    public static class Loc
    {
        public static string Lang { get; private set; } = "es";
        static readonly Dictionary<string, string> Es = new Dictionary<string, string>();
        static readonly Dictionary<string, string> En = new Dictionary<string, string>();

        public static string SystemLanguage() => Application.systemLanguage == UnityEngine.SystemLanguage.Spanish ? "es" : "en";

        public static void SetLanguage(string lang) => Lang = lang == "en" ? "en" : "es";

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            var d = Lang == "en" ? En : Es;
            if (d.TryGetValue(key, out var s)) return s;
            if (Es.TryGetValue(key, out s)) return s;
            return key;
        }

        public static string T(string key, params object[] args)
        {
            string f = T(key);
            if (args == null || args.Length == 0 || f.IndexOf('{') < 0) return f;
            try { return string.Format(f, args); } catch (System.FormatException) { return f; }
        }

        public static bool Has(string key) => Es.ContainsKey(key);
        public static IEnumerable<string> Keys => Es.Keys;

        static void E(string key, string es, string en) { Es[key] = es; En[key] = en; }

        static Loc()
        {
            // ---------- general ----------
            E("app.name", "Taxi-Driver", "Taxi-Driver");
            E("btn.start", "Empezar", "Get started");
            E("btn.have_account", "Ya tengo cuenta", "I already have an account");
            E("btn.continue", "Continuar", "Continue");
            E("btn.skip", "Ahora no", "Not now");
            E("btn.create_account", "Crear cuenta", "Create account");
            E("btn.back", "Atrás", "Back");
            E("btn.next", "Siguiente", "Next");
            E("btn.drive", "Conducir", "Drive");
            E("btn.retry", "Reintentar", "Try again");
            E("btn.next_lesson", "Siguiente lección", "Next lesson");
            E("btn.home", "Inicio", "Home");
            E("btn.resume", "Continuar", "Resume");
            E("btn.restart", "Reiniciar", "Restart");
            E("btn.quit_lesson", "Salir de la lección", "Quit lesson");
            E("btn.buy", "Comprar", "Buy");
            E("btn.restore", "Restaurar compra", "Restore purchase");
            E("btn.start_exam", "Empezar examen", "Start exam");
            E("btn.save", "Guardar", "Save");
            E("btn.reset", "Borrar progreso", "Reset progress");
            E("btn.close", "Cerrar", "Close");
            E("btn.ok", "Aceptar", "OK");
            E("btn.cancel", "Cancelar", "Cancel");
            E("btn.calibrate", "Calibrar", "Calibrate");
            E("btn.retry_net", "Volver a intentar", "Try again");

            // ---------- bienvenida / registro / configuración ----------
            E("welcome.title", "Aprende a manejar sin riesgos", "Learn to drive, risk-free");
            E("welcome.body", "Practica en una ciudad 3D con tráfico real, semáforos y peatones antes de salir a la calle.", "Practice in a 3D city with traffic, lights and pedestrians before hitting the road.");
            E("welcome.f1", "Auto automático, auto manual y moto", "Automatic car, manual car and motorcycle");
            E("welcome.f2", "Lecciones con puntuación y examen final", "Scored lessons and a final exam");
            E("welcome.f3", "Normas internacionales de tráfico", "International traffic rules");
            E("register.title", "Crea tu cuenta", "Create your account");
            E("register.body", "El nombre y el correo se guardan solo en este dispositivo. Como invitado también conservas tu progreso.", "Your name and email stay on this device. Your progress is also saved if you play as a guest.");
            E("register.name", "Nombre", "Name");
            E("register.email", "Correo", "Email");
            E("register.note", "Puedes usar la app sin cuenta.", "You can use the app without an account.");
            E("register.invalid", "Revisa el nombre y el correo.", "Check your name and email.");
            E("setup.title", "Configuración", "Setup");
            E("setup.language", "Idioma", "Language");
            E("setup.controls", "Controles", "Controls");
            E("setup.ctrl_wheel", "Volante táctil", "Touch wheel");
            E("setup.ctrl_wheel_hint", "Gira el volante en pantalla con el dedo.", "Turn the on-screen wheel with your finger.");
            E("setup.ctrl_tilt", "Inclinación", "Tilt");
            E("setup.ctrl_tilt_hint", "Inclina el teléfono para girar.", "Tilt your phone to steer.");
            E("setup.rules", "Normas", "Rules");
            E("setup.rules_value", "Internacionales (Convención de Viena)", "International (Vienna Convention)");
            E("setup.rules_hint", "Se circula por la derecha. Los paquetes por país llegarán después.", "Drive on the right. Country packs will come later.");
            E("setup.graphics", "Calidad gráfica", "Graphics quality");
            E("vehicle.title", "Elige tu vehículo", "Choose your vehicle");
            E("vehicle.car_auto", "Auto automático", "Automatic car");
            E("vehicle.car_manual", "Auto manual", "Manual car");
            E("vehicle.moto", "Moto 125cc", "125cc motorcycle");
            E("vehicle.car_auto_desc", "Sin embrague. Ideal para empezar.", "No clutch. Best to start with.");
            E("vehicle.car_manual_desc", "Embrague y 5 marchas. Aprende a no calarte.", "Clutch and 5 gears. Learn not to stall.");
            E("vehicle.moto_desc", "Embrague de maneta, equilibrio y casco.", "Clutch lever, balance and helmet.");
            E("vehicle.req", "Requisitos: Android 8.0 o superior, 3 GB de RAM, giroscopio o acelerómetro para la inclinación e internet.", "Requirements: Android 8.0 or later, 3 GB RAM, accelerometer for tilt, and internet.");
            E("vehicle.change_hint", "Puedes cambiar de vehículo cuando quieras; cada uno guarda su progreso.", "You can switch anytime; each vehicle keeps its own progress.");
            E("vehicle.progress", "{0} de {1} lecciones", "{0} of {1} lessons");

            // ---------- inicio ----------
            E("home.next", "Lección {0} de {1}", "Lesson {0} of {1}");
            E("home.free", "Conducción libre", "Free drive");
            E("garage.open", "Garaje 3D", "3D garage");
            E("garage.orbit", "Desliza para girar", "Drag to rotate");
            E("garage.drive", "Conducir", "Drive");
            E("home.practice", "Ciudad · Sin puntuación", "City · Unscored");
            E("hud.free", "PRÁCTICA", "PRACTICE");
            E("hud.follow", "Seguir", "Follow");
            E("hud.unfollow", "Soltar", "Unfollow");
            E("hud.car", "Auto", "Car");
            E("hud.walker", "Peatón", "Walker");
            E("hud.arrived", "Llegó", "Arrived");
            E("hud.parked", "Estacionado", "Parked");
            E("hud.away", "A {0} m de ti", "{0} m from you");
            E("place.Home", "Casa", "Home");
            E("place.Cafe", "Café", "Cafe");
            E("place.Market", "Mercado", "Market");
            E("place.Pharmacy", "Farmacia", "Pharmacy");
            E("place.Office", "Oficinas", "Offices");
            E("place.School", "Colegio", "School");
            E("place.Bakery", "Panadería", "Bakery");
            E("hud.exit", "Volver al inicio", "Back to home");
            E("home.all_done", "¡CURSO COMPLETADO!", "COURSE COMPLETE!");
            E("home.minutes", "{0} min", "{0} min");
            E("home.ad_space", "Espacio publicitario", "Advertisement");
            E("home.remove_ads", "Quitar anuncios", "Remove ads");
            E("home.locked", "Aprueba la lección anterior para desbloquearla.", "Pass the previous lesson to unlock it.");
            E("nav.home", "Inicio", "Home");
            E("nav.signs", "Señales", "Signs");
            E("nav.profile", "Perfil", "Profile");
            E("nav.settings", "Ajustes", "Settings");

            // ---------- zonas y lecciones ----------
            E("zone.yard", "Patio de prácticas", "Practice yard");
            E("zone.residential", "Zona residencial", "Residential area");
            E("zone.avenue", "Avenida", "Avenue");
            E("zone.roundabout", "Rotonda", "Roundabout");
            E("zone.city", "Centro", "Downtown");
            E("lesson.start_stop", "Arrancar y detenerse", "Start and stop");
            E("lesson.cones", "Control entre conos", "Cone control");
            E("lesson.reverse", "Marcha atrás", "Reversing");
            E("lesson.stop_yield", "PARE y ceda el paso", "Stop and yield");
            E("lesson.pedestrians", "Peatones y zona escolar", "Pedestrians and school zone");
            E("lesson.turns", "Giros con intermitente", "Signalled turns");
            E("lesson.lights", "Semáforos", "Traffic lights");
            E("lesson.lane_change", "Cambio de carril", "Lane change");
            E("lesson.roundabout", "Rotonda", "Roundabout");
            E("lesson.traffic", "Tráfico y distancia", "Traffic and following distance");
            E("lesson.city_route", "Ruta por la ciudad", "City route");
            E("lesson.exam", "Examen final", "Final exam");

            E("theory.page", "Teoría {0}/{1}", "Theory {0}/{1}");
            E("theory.start_stop.1", "Antes de mover el vehículo: ajusta asiento y espejos, ponte el cinturón (o el casco) y arranca el motor. En automático, pisa el freno y pon D. En manual, pisa el embrague y mete primera.", "Before moving: adjust seat and mirrors, buckle up (or wear your helmet) and start the engine. Automatic: hold the brake and select D. Manual: press the clutch and select first gear.");
            E("theory.start_stop.2", "Acelera con suavidad y frena de forma progresiva. Para detenerte en un punto exacto, reduce la velocidad con antelación y termina de frenar despacio.", "Accelerate smoothly and brake progressively. To stop at an exact spot, slow down early and finish braking gently.");
            E("theory.cones.1", "Mira hacia donde quieres ir, no al cono. Las manos siguen a la vista.", "Look where you want to go, not at the cone. Your hands follow your eyes.");
            E("theory.cones.2", "Entra despacio y acelera suave al salir de cada curva. Cada cono derribado resta puntos.", "Go in slowly and accelerate gently out of each curve. Every cone knocked down costs points.");
            E("theory.reverse.1", "Detén el vehículo por completo antes de poner marcha atrás. Mira por los espejos y por encima del hombro.", "Stop completely before selecting reverse. Check your mirrors and look over your shoulder.");
            E("theory.reverse.2", "Marcha atrás el volante se invierte: gira hacia donde quieres que vaya la parte trasera. Ve muy despacio.", "In reverse, steer toward where you want the rear to go. Go very slowly.");
            E("theory.stop.1", "La señal PARE obliga a detenerse por completo en la línea, aunque no venga nadie. Después cede el paso y continúa cuando sea seguro.", "A STOP sign means a full stop at the line, even if nobody is coming. Then yield and go when it's safe.");
            E("theory.stop.2", "Ceda el paso: reduce y detente solo si hace falta para no estorbar a quien tiene prioridad.", "Yield: slow down and stop only if needed so you don't hinder traffic with priority.");
            E("theory.peds.1", "En el paso de cebra el peatón tiene prioridad. Si alguien cruza o va a cruzar, detente antes de la línea.", "Pedestrians have priority at crosswalks. If someone is crossing or about to, stop before the line.");
            E("theory.peds.2", "En zona residencial y escolar el límite es 30 km/h. Los niños pueden aparecer sin aviso.", "In residential and school zones the limit is 30 km/h. Children can appear without warning.");
            E("theory.turns.1", "Pon el intermitente unos 30 m antes del giro, reduce la velocidad y colócate en el lado del carril hacia el que vas a girar.", "Signal about 30 m before the turn, slow down and position yourself on the side you're turning to.");
            E("theory.turns.2", "Gira a baja velocidad, cede a los peatones que cruzan la calle de destino y termina en el carril derecho.", "Turn slowly, yield to pedestrians crossing the street you enter and end in the right lane.");
            E("theory.lights.1", "Rojo: detente antes de la línea. Verde: avanza si el cruce está libre. Ámbar: detente si puedes hacerlo con seguridad.", "Red: stop before the line. Green: go if the junction is clear. Amber: stop if you can do so safely.");
            E("theory.lights.2", "Pasar con el semáforo en rojo es una de las faltas más graves.", "Running a red light is one of the most serious faults.");
            E("theory.lane.1", "Para cambiar de carril: espejo, intermitente, ángulo muerto y cambio suave. Nunca cambies dentro de un cruce.", "To change lanes: mirror, signal, blind spot, then move smoothly. Never change lanes inside a junction.");
            E("theory.lane.2", "Si hay un vehículo averiado, cambia de carril con tiempo y vuelve a tu carril cuando lo hayas dejado atrás.", "If a vehicle has broken down, change lanes early and return once you're past it.");
            E("theory.round.1", "En la rotonda tiene prioridad quien ya circula dentro. Se gira en sentido antihorario.", "Traffic already in the roundabout has priority. Go round counterclockwise.");
            E("theory.round.2", "Pon el intermitente derecho justo después de pasar la salida anterior a la tuya.", "Signal right just after passing the exit before yours.");
            E("theory.traffic.1", "Deja al menos 2 segundos con el vehículo de delante: cuando pase un punto fijo, cuenta hasta dos.", "Keep at least 2 seconds behind the vehicle in front: when it passes a fixed point, count to two.");
            E("theory.traffic.2", "En la avenida el límite es 50 km/h. Anticípate a las frenadas mirando más allá del auto de delante.", "On the avenue the limit is 50 km/h. Anticipate braking by looking beyond the car ahead.");
            E("theory.route.1", "Sigue las indicaciones de la ruta. Combina todo lo aprendido: señales, semáforos, rotonda y peatones.", "Follow the route directions, combining everything you've learned: signs, lights, roundabout and pedestrians.");
            E("theory.route.2", "Planifica el próximo giro con tiempo y respeta los límites de cada zona.", "Plan the next turn early and respect each zone's limit.");
            E("theory.exam.1", "El examen recorre la ciudad con tráfico. Necesitas 80 puntos para aprobar.", "The exam crosses the city with traffic. You need 80 points to pass.");
            E("theory.exam.2", "Una falta grave puede suspenderte. Conduce con calma y sin prisa.", "A serious fault can fail you. Drive calmly and without rushing.");

            E("goal.l01", "Arranca, recorre el patio y detente dentro del recuadro amarillo.", "Start, cross the yard and stop inside the yellow box.");
            E("goal.l02", "Haz el slalom entre los conos sin derribarlos.", "Slalom through the cones without knocking them down.");
            E("goal.l03", "Entra marcha atrás en el recuadro.", "Reverse into the box.");
            E("goal.l04", "Recorre las calles respetando cada PARE.", "Drive the streets obeying every STOP sign.");
            E("goal.l05", "Cede el paso a los peatones y no pases de 30 km/h.", "Yield to pedestrians and stay under 30 km/h.");
            E("goal.l06", "Haz cada giro con el intermitente puesto.", "Make every turn with your signal on.");
            E("goal.l07", "Recorre la avenida respetando los semáforos.", "Drive along the avenue obeying the lights.");
            E("goal.l08", "Esquiva el auto averiado cambiando de carril correctamente.", "Pass the broken-down car with a correct lane change.");
            E("goal.l09", "Entra en la rotonda, cede el paso y toma la salida indicada.", "Enter the roundabout, yield and take the indicated exit.");
            E("goal.l10", "Circula con tráfico y guarda la distancia de seguridad.", "Drive in traffic keeping a safe following distance.");
            E("goal.l11", "Completa la ruta por la ciudad.", "Complete the city route.");
            E("goal.l12", "Aprueba el examen con 80 puntos o más.", "Pass the exam with 80 points or more.");

            E("tip.mirrors", "Ajusta los espejos antes de arrancar.", "Adjust your mirrors before you start.");
            E("tip.smooth", "Acelera y frena con suavidad.", "Accelerate and brake smoothly.");
            E("tip.look_ahead", "Mira lejos, no justo delante del capó.", "Look far ahead, not just over the bonnet.");
            E("tip.slow_in", "Entra despacio, sal acelerando.", "Slow in, accelerate out.");
            E("tip.reverse_look", "Marcha atrás, mira por encima del hombro.", "When reversing, look over your shoulder.");
            E("tip.full_stop", "En el PARE, detención total: 0 km/h.", "At a STOP sign, come to a full stop: 0 km/h.");
            E("tip.look_both", "Mira a ambos lados antes de cruzar.", "Look both ways before crossing.");
            E("tip.speed30", "Zona residencial: máximo 30 km/h.", "Residential area: 30 km/h max.");
            E("tip.crosswalk", "Si hay alguien en el paso de cebra, detente.", "If someone is on the crosswalk, stop.");
            E("tip.signal_early", "Pon el intermitente con tiempo.", "Signal early.");
            E("tip.amber", "En ámbar, detente si puedes hacerlo con seguridad.", "On amber, stop if you can do it safely.");
            E("tip.stop_line", "Detente antes de la línea de detención.", "Stop before the stop line.");
            E("tip.mirror_signal", "Espejo, intermitente, maniobra.", "Mirror, signal, manoeuvre.");
            E("tip.blind_spot", "Revisa el ángulo muerto.", "Check your blind spot.");
            E("tip.yield_inside", "Cede a quien ya está en la rotonda.", "Yield to traffic already in the roundabout.");
            E("tip.signal_exit", "Intermitente derecho para salir.", "Signal right to exit.");
            E("tip.two_seconds", "Guarda al menos 2 segundos de distancia.", "Keep at least a 2-second gap.");
            E("tip.plan_route", "Mira el minimapa para anticipar el giro.", "Check the minimap to plan your next turn.");
            E("tip.exam_calm", "Respira y conduce sin prisa.", "Breathe and take your time.");

            // ---------- antes de conducir ----------
            E("predrive.title", "Antes de conducir", "Before you drive");
            E("predrive.check", "Comprobaciones", "Checks");
            E("predrive.c1", "Asiento y espejos ajustados", "Seat and mirrors adjusted");
            E("predrive.c1_moto", "Casco abrochado", "Helmet fastened");
            E("predrive.c2", "Cinturón puesto", "Seat belt on");
            E("predrive.c2_moto", "Guantes y espejos listos", "Gloves on, mirrors set");
            E("predrive.c3", "Freno de mano y punto muerto", "Handbrake on, in neutral");
            E("predrive.controls", "Controles", "Controls");
            E("predrive.tips", "Consejos", "Tips");
            E("predrive.goal", "Objetivo", "Goal");
            E("predrive.pass", "Aprobado con {0} de 100 puntos.", "Pass with {0} out of 100 points.");
            E("ctrl.auto", "Automático: P aparcar, R marcha atrás, N punto muerto, D conducir. Pedal derecho acelera, izquierdo frena.", "Automatic: P park, R reverse, N neutral, D drive. Right pedal accelerates, left pedal brakes.");
            E("ctrl.manual", "Manual: mantén el embrague y usa + / − para cambiar de marcha. Suelta el embrague con gas para no calarte.", "Manual: hold the clutch and use + / − to change gear. Release the clutch with some throttle so you don't stall.");
            E("ctrl.moto", "Moto: maneta de embrague y + / − para las marchas. La moto se inclina al girar.", "Motorcycle: clutch lever and + / − for gears. The bike leans into turns.");
            E("ctrl.wheel", "Gira el volante con el dedo.", "Turn the wheel with your finger.");
            E("ctrl.tilt", "Inclina el teléfono para girar. Pulsa Calibrar con el teléfono recto.", "Tilt your phone to steer. Press Calibrate while holding it level.");
            E("ctrl.signals", "Intermitentes con las flechas de arriba; el triángulo es la luz de emergencia.", "Indicators are the arrows at the top; the triangle is the hazard light.");

            // ---------- HUD ----------
            E("hud.points", "{0} pts", "{0} pts");
            E("hud.lesson", "LECCIÓN {0}", "LESSON {0}");
            E("hud.start_engine", "Arrancar", "Start");
            E("hud.brake", "FRENO", "BRAKE");
            E("hud.gas", "GAS", "GAS");
            E("hud.clutch", "EMBRAGUE", "CLUTCH");
            E("hud.clutch_lever", "EMBRAGUE", "CLUTCH");
            E("hud.kmh", "km/h", "km/h");
            E("hud.engine_off", "Arranca el motor con la llave", "Start the engine with the key");
            E("hud.stalled", "Se caló el motor. Pisa el embrague y arranca.", "The engine stalled. Press the clutch and restart.");
            E("hud.dist", "en {0} m", "in {0} m");
            E("hud.need_p", "Pon P o N para arrancar", "Select P or N to start");
            E("hud.need_clutch", "Pisa el embrague para arrancar", "Press the clutch to start");
            E("hud.stop_to_shift", "Detente antes de cambiar a P o R", "Stop before selecting P or R");
            E("hud.grind", "¡Rascada! Pisa el embrague para cambiar", "Grinding! Press the clutch to shift");
            E("hud.calibrated", "Inclinación calibrada", "Tilt calibrated");

            E("instr.left", "Gira a la izquierda", "Turn left");
            E("instr.right", "Gira a la derecha", "Turn right");
            E("instr.straight", "Sigue recto", "Go straight");
            E("instr.round_exit", "En la rotonda, toma la salida {0}", "At the roundabout, take exit {0}");
            E("instr.stop_box", "Detente en el recuadro", "Stop in the box");
            E("instr.cones", "Pasa entre los conos", "Weave through the cones");
            E("instr.reverse", "Entra marcha atrás en el recuadro", "Reverse into the box");
            E("instr.finish", "Llega al destino", "Reach the destination");
            E("instr.lane_left", "Cambia al carril izquierdo", "Move to the left lane");
            E("instr.lane_right", "Vuelve al carril derecho", "Return to the right lane");

            // ---------- faltas ----------
            E("penalty.speeding", "Exceso de velocidad", "Speeding");
            E("penalty.red_light", "Semáforo en rojo", "Ran a red light");
            E("penalty.stop_sign", "No se detuvo en el PARE", "Didn't stop at STOP sign");
            E("penalty.no_signal", "Giro sin intermitente", "Turned without signalling");
            E("penalty.lane_no_signal", "Cambio de carril sin intermitente", "Lane change without signalling");
            E("penalty.crash_car", "Choque con otro vehículo", "Hit another vehicle");
            E("penalty.crash_object", "Choque con un objeto", "Hit an object");
            E("penalty.pedestrian_hit", "Atropello a un peatón", "Hit a pedestrian");
            E("penalty.pedestrian_yield", "No cedió el paso al peatón", "Didn't yield to a pedestrian");
            E("penalty.wrong_way", "Circulación por el carril contrario", "Driving in the wrong lane");
            E("penalty.sidewalk", "Subió a la acera", "Drove onto the sidewalk");
            E("penalty.stall", "Motor calado", "Engine stalled");
            E("penalty.roundabout_dir", "Sentido contrario en la rotonda", "Wrong way in the roundabout");
            E("penalty.roundabout_yield", "No cedió el paso en la rotonda", "Didn't yield at the roundabout");
            E("penalty.tailgating", "Sin distancia de seguridad", "Following too closely");
            E("penalty.cone", "Cono derribado", "Cone knocked down");
            E("penalty.overshoot", "Se pasó del recuadro", "Overshot the box");

            E("tipfor.speeding", "Mira la señal de límite arriba a la derecha y suelta el gas a tiempo.", "Watch the limit sign at the top right and lift off early.");
            E("tipfor.red_light", "Con ámbar, prepárate para frenar; con rojo, detente antes de la línea.", "On amber, get ready to brake; on red, stop before the line.");
            E("tipfor.stop_sign", "Llega a 0 km/h en la línea antes de seguir.", "Reach 0 km/h at the line before going on.");
            E("tipfor.no_signal", "Pon el intermitente antes de llegar al cruce.", "Signal before you reach the junction.");
            E("tipfor.lane_no_signal", "Intermitente primero, luego cambia de carril.", "Signal first, then change lanes.");
            E("tipfor.crash_car", "Reduce la velocidad y guarda más distancia.", "Slow down and keep more distance.");
            E("tipfor.crash_object", "Mira hacia donde quieres ir y gira con antelación.", "Look where you want to go and steer earlier.");
            E("tipfor.pedestrian_hit", "Cerca de pasos de cebra, ve despacio y listo para frenar.", "Near crosswalks, go slowly and be ready to brake.");
            E("tipfor.pedestrian_yield", "Si alguien cruza, espera a que termine.", "If someone is crossing, wait until they finish.");
            E("tipfor.wrong_way", "Circula siempre por tu carril, a la derecha.", "Always keep to your lane, on the right.");
            E("tipfor.sidewalk", "Abre más el giro y ve más despacio.", "Take the turn wider and slower.");
            E("tipfor.stall", "Suelta el embrague poco a poco mientras das gas.", "Release the clutch slowly while adding throttle.");
            E("tipfor.roundabout_dir", "En la rotonda se gira en sentido antihorario.", "Go round the roundabout counterclockwise.");
            E("tipfor.roundabout_yield", "Espera un hueco antes de entrar.", "Wait for a gap before entering.");
            E("tipfor.tailgating", "Cuenta 2 segundos con el auto de delante.", "Count 2 seconds behind the car ahead.");
            E("tipfor.cone", "Entra más despacio en cada curva.", "Enter each curve more slowly.");
            E("tipfor.overshoot", "Empieza a frenar antes.", "Start braking earlier.");

            // ---------- pausa y resultados ----------
            E("pause.title", "Pausa", "Paused");
            E("pause.camera", "Cámara", "Camera");
            E("result.passed", "¡Aprobado!", "Passed!");
            E("result.failed", "No aprobado", "Not passed");
            E("result.aborted", "Lección terminada", "Lesson ended");
            E("result.need", "Necesitas {0} puntos para aprobar", "You need {0} points to pass");
            E("result.faults", "Faltas", "Faults");
            E("result.no_faults", "Sin faltas. ¡Excelente!", "No faults. Excellent!");
            E("result.time", "Tiempo", "Time");
            E("result.maxspeed", "Vel. máx.", "Top speed");

            // ---------- examen ----------
            E("exam.title", "Examen final", "Final exam");
            E("exam.body", "Un recorrido completo por la ciudad con tráfico. Apruébalo para obtener tu certificado.", "A full drive through the city with traffic. Pass it to earn your certificate.");
            E("exam.r1", "Necesitas 80 de 100 puntos", "You need 80 out of 100 points");
            E("exam.r2", "Un atropello termina el examen", "Hitting a pedestrian ends the exam");
            E("exam.r3", "Respeta límites, señales y semáforos", "Obey limits, signs and lights");
            E("exam.r4", "Usa el intermitente en cada giro", "Signal at every turn");
            E("exam.locked", "Aprueba todas las lecciones para desbloquear el examen.", "Pass every lesson to unlock the exam.");
            E("exam.cert_title", "Certificado de práctica", "Practice certificate");
            E("exam.cert_body", "{0} aprobó el examen de práctica de {1} con {2} puntos.", "{0} passed the {1} practice exam with {2} points.");
            E("exam.disclaimer", "Este certificado es de práctica y no sustituye a la licencia oficial de conducir.", "This practice certificate does not replace an official driving licence.");
            E("exam.see_cert", "Ver certificado", "View certificate");

            // ---------- perfil ----------
            E("profile.title", "Perfil", "Profile");
            E("profile.guest", "Invitado", "Guest");
            E("profile.passed", "Aprobadas", "Passed");
            E("profile.stars", "Estrellas", "Stars");
            E("profile.streak", "Racha", "Streak");
            E("profile.days", "días", "days");
            E("profile.history", "Historial", "History");
            E("profile.no_history", "Todavía no hay intentos.", "No attempts yet.");
            E("profile.certs", "Certificados", "Certificates");
            E("profile.register", "Crear cuenta para guardar historial", "Create an account to keep your history");

            // ---------- señales ----------
            E("signs.title", "Señales", "Signs");
            E("signs.body", "Señales internacionales que encontrarás en la ciudad.", "International signs you'll find in the city.");
            E("sign.stop", "PARE", "STOP");
            E("sign.stop.desc", "Detención obligatoria en la línea. Después cede el paso.", "Mandatory stop at the line, then yield.");
            E("sign.yield", "Ceda el paso", "Yield");
            E("sign.yield.desc", "Cede el paso a quien tiene prioridad; detente si hace falta.", "Give way to traffic with priority; stop if needed.");
            E("sign.no_entry", "Prohibido el paso", "No entry");
            E("sign.no_entry.desc", "No se puede entrar en esa calle por este lado.", "You can't enter that street from this side.");
            E("sign.roundabout", "Rotonda", "Roundabout");
            E("sign.roundabout.desc", "Circulación giratoria en sentido antihorario.", "Circular traffic, counterclockwise.");
            E("sign.keep_right", "Paso obligatorio por la derecha", "Keep right");
            E("sign.keep_right.desc", "Pasa por la derecha del obstáculo.", "Pass on the right of the obstacle.");
            E("sign.turn_left", "Giro a la izquierda", "Turn left");
            E("sign.turn_left.desc", "Dirección obligatoria a la izquierda.", "Mandatory direction: left.");
            E("sign.turn_right", "Giro a la derecha", "Turn right");
            E("sign.turn_right.desc", "Dirección obligatoria a la derecha.", "Mandatory direction: right.");
            E("sign.crosswalk", "Paso de peatones", "Pedestrian crossing");
            E("sign.crosswalk.desc", "Los peatones tienen prioridad al cruzar.", "Pedestrians have priority when crossing.");
            E("sign.children", "Niños", "Children");
            E("sign.children.desc", "Zona escolar: extrema la precaución.", "School zone: take extra care.");
            E("sign.light", "Semáforo", "Traffic light");
            E("sign.light.desc", "Aviso de semáforo más adelante.", "Traffic light ahead.");
            E("sign.limit", "Velocidad máxima", "Speed limit");
            E("sign.limit.desc", "No superes {0} km/h.", "Don't exceed {0} km/h.");

            // ---------- anuncios ----------
            E("ads.title", "Quitar anuncios", "Remove ads");
            E("ads.body", "Un pago único y conduces sin interrupciones para siempre.", "One payment and drive without interruptions forever.");
            E("ads.b1", "Sin anuncios entre lecciones", "No ads between lessons");
            E("ads.b2", "Sin banner en el inicio", "No banner on the home screen");
            E("ads.b3", "Apoyas el desarrollo de la app", "You support the app's development");
            E("ads.price", "Precio: {0}", "Price: {0}");
            E("ads.done", "Anuncios eliminados. ¡Gracias!", "Ads removed. Thank you!");
            E("ads.test", "Modo de prueba: no se cobra nada.", "Test mode: no charge is made.");
            E("ads.restored", "Compra restaurada", "Purchase restored");
            E("ads.not_found", "No se encontró ninguna compra", "No purchase found");
            E("ads.interstitial", "Anuncio", "Advertisement");
            E("ads.test_banner", "Anuncio de prueba", "Test ad");
            E("ads.closing", "Se cierra en {0} s", "Closes in {0} s");

            // ---------- ajustes ----------
            E("settings.title", "Ajustes", "Settings");
            E("settings.language", "Idioma", "Language");
            E("settings.controls", "Controles", "Controls");
            E("settings.sensitivity", "Sensibilidad de la inclinación", "Tilt sensitivity");
            E("settings.graphics", "Calidad gráfica", "Graphics quality");
            E("settings.low", "Baja", "Low");
            E("settings.medium", "Media", "Medium");
            E("settings.high", "Alta", "High");
            E("settings.general", "General", "General");
            E("settings.sound", "Sonido", "Sound");
            E("settings.vibration", "Vibración", "Vibration");
            E("settings.sign_out", "Cerrar sesión", "Sign out");
            E("settings.reset_confirm", "Se borrarán tus lecciones, historial y certificados. La compra para quitar anuncios se conserva.", "Your lessons, history and certificates will be deleted. Your remove-ads purchase is kept.");
            E("settings.credits", "Créditos y licencias", "Credits and licences");
            E("settings.credits_body", "Modelo 3D \"Car Concept\" © Khronos Group, CC BY 4.0, basado en un modelo CC0 de Unity Fan (logotipos retirados). Fuentes Inter y Space Grotesk, SIL Open Font License 1.1. Hecho con Unity.", "3D model \"Car Concept\" © Khronos Group, CC BY 4.0, based on a CC0 model by Unity Fan (logos removed). Inter and Space Grotesk fonts, SIL Open Font License 1.1. Made with Unity.");
            E("settings.version", "Versión {0}", "Version {0}");

            // ---------- red ----------
            E("net.offline_title", "Sin conexión", "You're offline");
            E("net.offline_body", "Taxi-Driver necesita internet para funcionar. Revisa tu conexión y vuelve a intentarlo.", "Taxi-Driver needs internet to work. Check your connection and try again.");
        }
    }
}
