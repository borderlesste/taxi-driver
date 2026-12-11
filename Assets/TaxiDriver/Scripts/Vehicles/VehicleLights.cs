using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Enciende luces de freno, marcha atrás e intermitentes según el estado del vehículo.</summary>
    public class VehicleLights : MonoBehaviour
    {
        public VehicleController vehicle;     // jugador
        public TrafficCar traffic;            // o vehículo del tráfico
        public List<Material> brake = new List<Material>();
        public List<Material> reverse = new List<Material>();
        public List<Material> left = new List<Material>();
        public List<Material> right = new List<Material>();
        public List<Material> head = new List<Material>();

        static readonly Color BrakeOn = new Color(4f, 0.15f, 0.1f), BrakeIdle = new Color(0.6f, 0.02f, 0.02f);
        static readonly Color IndOn = new Color(4f, 1.6f, 0.1f);
        static readonly Color RevOn = new Color(2.5f, 2.5f, 2.5f);
        static readonly Color HeadOn = new Color(3f, 3f, 2.7f), HeadOff = new Color(0.4f, 0.4f, 0.38f);

        bool lastBrake, lastRev, lastL, lastR, lastHead, first = true;

        void Update()
        {
            bool b, rv, l, r, h;
            if (vehicle != null)
            {
                bool blink = vehicle.IndicatorBlinkOn;
                b = vehicle.BrakeLightsOn; rv = vehicle.ReverseLightsOn;
                l = blink && (vehicle.Indicator < 0 || vehicle.Hazard);
                r = blink && (vehicle.Indicator > 0 || vehicle.Hazard);
                h = vehicle.Headlights;
            }
            else if (traffic != null)
            {
                bool blink = Mathf.Repeat(Time.time + traffic.blinkPhase, 0.8f) < 0.45f;
                b = traffic.Braking; rv = false; h = traffic.headlights;
                l = blink && traffic.IndicatorDir < 0; r = blink && traffic.IndicatorDir > 0;
            }
            else return;

            if (first || b != lastBrake) Set(brake, b ? BrakeOn : BrakeIdle);
            if (first || rv != lastRev) Set(reverse, rv ? RevOn : Color.black);
            if (first || l != lastL) Set(left, l ? IndOn : Color.black);
            if (first || r != lastR) Set(right, r ? IndOn : Color.black);
            if (first || h != lastHead) Set(head, h ? HeadOn : HeadOff);
            lastBrake = b; lastRev = rv; lastL = l; lastR = r; lastHead = h; first = false;
        }

        static void Set(List<Material> mats, Color c)
        {
            foreach (var m in mats)
            {
                MaterialFactory.SetEmission(m, c);
                if (m != null && m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", c);
            }
        }
    }
}
