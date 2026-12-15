using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    public static class JourneyChecks
    {
        static void Require(bool ok, string why)
        {
            if (!ok) throw new System.InvalidOperationException("JourneyChecks " + why);
        }

        public static void Run()
        {
            int roads = 0, walks = 0;
            var steps = new List<CityTrips.Step>();
            var directions = new[] { Vector2Int.left, Vector2Int.up, Vector2Int.right, Vector2Int.down };
            var bays = new HashSet<Vector3>();
            foreach (var p in CityTrips.Places)
            {
                Require(bays.Add(p.bay) && CityLayout.OnRoad(p.bay) && !CityLayout.OnRoad(p.Door), "plaza y portal");
                Require(CityLayout.Right(CityLayout.Dir(p.from, p.to)) == (p.walk - p.bay - Vector3.up * 0.15f).normalized, "lado del bordillo");
                for (int i = 0; i <= CityLayout.N; i++)
                    for (int j = 0; j <= CityLayout.N; j++)
                        foreach (var dir in directions)
                        {
                            var a = new Vector2Int(i, j); var b = a + dir;
                            if (!CityLayout.InGrid(b)) continue;
                            int left = CityTrips.Legs(a, b, p);
                            Require(left >= 0 && left < 16, "distancia por carretera");
                            while (left > 0)
                            {
                                var c = CityTrips.Next(a, b, p);
                                Require(CityLayout.InGrid(c) && c != a && (c - b).sqrMagnitude == 1, "giro ilegal");
                                a = b; b = c;
                                Require(CityTrips.Legs(a, b, p) == --left, "bucle de tráfico");
                            }
                            Require(a == p.from && b == p.to, "calle equivocada");
                            roads++;
                        }

                foreach (var q in CityTrips.Places)
                {
                    if (q == p) continue;
                    int start = CityTrips.StartWalk(q, p);
                    steps.Clear();
                    CityTrips.Walk(start, p, steps);
                    var prev = CityTrips.Point(start);
                    Require(steps.Count < 30 && steps[steps.Count - 1].point == p.Door, "portal equivocado");
                    foreach (var step in steps)
                    {
                        if (step.Cross)
                        {
                            Require(CityLayout.Control(step.node) != NodeControl.Roundabout, "cruce sin cebra");
                            var center = CityLayout.NodePos(step.node) - step.approach *
                                (CityLayout.HalfAlong(step.node, step.approach) + 2f);
                            var mid = (step.point + prev) * 0.5f;
                            Require(Vector3.Distance(mid, center) < 0.5f, "cruce fuera del paso");
                        }
                        else
                        {
                            for (int k = 0; k <= 24; k++)
                                Require(!CityLayout.OnRoad(Vector3.Lerp(prev, step.point, k / 24f)), "atajo por la calzada");
                        }
                        prev = step.point;
                    }
                    walks++;
                }
            }
            Require(roads == 6000 && walks == 2450, "cobertura incompleta");
            Debug.Log($"JourneyChecks OK {roads} trayectos de coche y {walks} a pie");
        }
    }
}
