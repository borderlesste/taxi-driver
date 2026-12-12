using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    public enum LessonKind { StopInBox, Slalom, Reverse, Route, LaneChange, Exam, FreeDrive }

    public class LessonDef
    {
        public string id;
        public string titleKey;
        public string zoneKey;
        public int minutes;
        public LessonKind kind;
        public Vector2Int[] route;       // nodos de la ciudad (lecciones de ruta)
        public int trafficCars;
        public bool pedestrians;
        public bool parkedObstacle;      // auto averiado en el carril derecho (cambio de carril)
        public bool followDistance;      // evalúa distancia de seguridad
        public string[] theoryKeys;      // páginas de teoría
        public string[] tipKeys;         // consejos de "Antes de conducir"
        public string[] signIds;         // señales relacionadas
    }

    public static class LessonCatalog
    {
        public const int PassScore = 80;
        public static readonly List<LessonDef> All = new List<LessonDef>();

        // Fuera del catálogo puntuado. Los nodos sitúan el coche y los cruces peatonales.
        public static readonly LessonDef FreeDrive = new LessonDef
        {
            id = "free", kind = LessonKind.FreeDrive, titleKey = "home.free",
            route = R(2, 2, 3, 2, 4, 2, 4, 3, 3, 3, 2, 3, 2, 2, 2, 1, 3, 1, 3, 2),
            pedestrians = true, trafficCars = 14, followDistance = true
        };

        static LessonCatalog()
        {
            Add("l01", "lesson.start_stop", "zone.yard", 4, LessonKind.StopInBox, null, 0, false,
                new[] { "theory.start_stop.1", "theory.start_stop.2" }, new[] { "tip.mirrors", "tip.smooth" }, new[] { "stop" });
            Add("l02", "lesson.cones", "zone.yard", 4, LessonKind.Slalom, null, 0, false,
                new[] { "theory.cones.1", "theory.cones.2" }, new[] { "tip.look_ahead", "tip.slow_in" }, new string[0]);
            Add("l03", "lesson.reverse", "zone.yard", 4, LessonKind.Reverse, null, 0, false,
                new[] { "theory.reverse.1", "theory.reverse.2" }, new[] { "tip.reverse_look", "tip.slow_in" }, new string[0]);
            Add("l04", "lesson.stop_yield", "zone.residential", 5, LessonKind.Route,
                R(0, 0, 1, 0, 1, 1, 2, 1, 2, 0), 3, false,
                new[] { "theory.stop.1", "theory.stop.2" }, new[] { "tip.full_stop", "tip.look_both" }, new[] { "stop", "yield" });
            Add("l05", "lesson.pedestrians", "zone.residential", 5, LessonKind.Route,
                R(0, 3, 1, 3, 1, 4, 2, 4, 2, 5), 3, true,
                new[] { "theory.peds.1", "theory.peds.2" }, new[] { "tip.speed30", "tip.crosswalk" }, new[] { "limit30", "crosswalk", "children" });
            Add("l06", "lesson.turns", "zone.residential", 5, LessonKind.Route,
                R(0, 0, 0, 1, 1, 1, 1, 0, 2, 0, 2, 1), 3, false,
                new[] { "theory.turns.1", "theory.turns.2" }, new[] { "tip.signal_early", "tip.slow_in" }, new[] { "turn_left", "turn_right" });
            Add("l07", "lesson.lights", "zone.avenue", 5, LessonKind.Route,
                R(0, 3, 0, 2, 1, 2, 2, 2, 3, 2, 4, 2, 4, 3), 8, false,
                new[] { "theory.lights.1", "theory.lights.2" }, new[] { "tip.amber", "tip.stop_line" }, new[] { "light" });
            Add("l08", "lesson.lane_change", "zone.avenue", 5, LessonKind.LaneChange,
                R(0, 2, 1, 2, 2, 2, 3, 2), 6, false,
                new[] { "theory.lane.1", "theory.lane.2" }, new[] { "tip.mirror_signal", "tip.blind_spot" }, new[] { "keep_right" }, parked: true);
            Add("l09", "lesson.roundabout", "zone.roundabout", 5, LessonKind.Route,
                R(3, 3, 3, 4, 2, 4, 2, 5), 4, false,
                new[] { "theory.round.1", "theory.round.2" }, new[] { "tip.yield_inside", "tip.signal_exit" }, new[] { "roundabout", "yield" });
            Add("l10", "lesson.traffic", "zone.avenue", 6, LessonKind.Route,
                R(1, 1, 1, 2, 2, 2, 3, 2, 4, 2, 4, 1, 4, 0), 16, false,
                new[] { "theory.traffic.1", "theory.traffic.2" }, new[] { "tip.two_seconds", "tip.look_ahead" }, new[] { "light", "limit50" }, follow: true);
            Add("l11", "lesson.city_route", "zone.city", 7, LessonKind.Route,
                R(0, 5, 1, 5, 2, 5, 3, 5, 3, 4, 4, 4, 4, 3, 4, 2, 5, 2), 10, true,
                new[] { "theory.route.1", "theory.route.2" }, new[] { "tip.plan_route", "tip.signal_early" }, new[] { "limit50", "no_entry" });
            Add("l12", "lesson.exam", "zone.city", 10, LessonKind.Exam,
                R(0, 0, 1, 0, 1, 1, 1, 2, 2, 2, 3, 2, 3, 3, 3, 4, 2, 4, 2, 5), 12, true,
                new[] { "theory.exam.1", "theory.exam.2" }, new[] { "tip.exam_calm", "tip.full_stop" }, new[] { "stop", "light", "roundabout" }, follow: true);
        }

        static Vector2Int[] R(params int[] xy)
        {
            var r = new Vector2Int[xy.Length / 2];
            for (int k = 0; k < r.Length; k++) r[k] = new Vector2Int(xy[k * 2], xy[k * 2 + 1]);
            return r;
        }

        static void Add(string id, string title, string zone, int min, LessonKind kind, Vector2Int[] route, int traffic, bool peds,
            string[] theory, string[] tips, string[] signs, bool parked = false, bool follow = false)
        {
            All.Add(new LessonDef
            {
                id = id, titleKey = title, zoneKey = zone, minutes = min, kind = kind, route = route,
                trafficCars = traffic, pedestrians = peds, theoryKeys = theory, tipKeys = tips, signIds = signs,
                parkedObstacle = parked, followDistance = follow
            });
        }

        public static LessonDef Get(string id) => All.Find(l => l.id == id);
        public static int IndexOf(string id) => All.FindIndex(l => l.id == id);

        /// <summary>La moto no tiene marcha atrás: la lección de marcha atrás solo aplica a los autos.</summary>
        public static bool AppliesTo(LessonDef l, VehicleKind v) => !(l.kind == LessonKind.Reverse && v == VehicleKind.Motorcycle);

        /// <summary>Lecciones del vehículo, en orden.</summary>
        public static List<LessonDef> For(VehicleKind v) => All.FindAll(l => AppliesTo(l, v));

        /// <summary>Número de la lección (desde 1) dentro de las del vehículo.</summary>
        public static int NumberFor(LessonDef l, VehicleKind v) => For(v).IndexOf(l) + 1;

        /// <summary>Una lección se desbloquea al aprobar la anterior (del mismo vehículo).</summary>
        public static bool IsUnlocked(int index, VehicleKind v)
        {
            for (int k = index - 1; k >= 0; k--)
                if (AppliesTo(All[k], v)) return SaveSystem.IsPassed(All[k].id, v);
            return true;
        }

        public static LessonDef NextFor(VehicleKind v)
        {
            for (int k = 0; k < All.Count; k++)
                if (AppliesTo(All[k], v) && !SaveSystem.IsPassed(All[k].id, v)) return All[k];
            return All[All.Count - 1];
        }
    }
}
