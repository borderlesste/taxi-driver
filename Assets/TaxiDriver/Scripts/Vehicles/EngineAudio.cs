using UnityEngine;

namespace TaxiDriver
{
    /// <summary>
    /// Sonido del motor sintetizado (sin archivos de audio): armónicos del giro del cigüeñal cuyo tono sigue las rpm.
    /// También bocina, clic de intermitente, golpe y raspado de marchas.
    /// </summary>
    public class EngineAudio : MonoBehaviour
    {
        public VehicleController vehicle;
        AudioSource engine, horn, fx, tick;
        AudioClip clickOn, clickOff, thud, grind;
        bool lastBlink;
        public static bool Muted;

        void Start()
        {
            bool bike = vehicle != null && vehicle.spec.isBike;
            engine = Make(0.5f);
            engine.clip = EngineLoop(bike);
            engine.loop = true;
            engine.Play();
            horn = Make(0.6f);
            horn.clip = Horn(bike);
            horn.loop = true;
            fx = Make(0.8f);
            tick = Make(0.35f);
            tick.spatialBlend = 0f;
            clickOn = Click(2400f); clickOff = Click(1700f);
            thud = Thud(); grind = Grind();
            if (vehicle != null)
            {
                vehicle.OnHit += c => { if (!Muted) fx.PlayOneShot(thud, Mathf.Clamp01(c.relativeVelocity.magnitude / 10f)); };
                vehicle.OnStall += () => { if (!Muted) fx.PlayOneShot(thud, 0.4f); };
            }
        }

        AudioSource Make(float vol)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.volume = vol; a.spatialBlend = 0.6f; a.playOnAwake = false; a.dopplerLevel = 0f;
            return a;
        }

        public void SetHorn(bool on)
        {
            if (horn == null) return;
            if (on && !horn.isPlaying && !Muted) horn.Play();
            else if (!on && horn.isPlaying) horn.Stop();
        }

        void Update()
        {
            if (vehicle == null || engine == null) return;
            engine.mute = Muted;
            float baseRpm = vehicle.spec.isBike ? 3000f : 1800f;
            float rpm = vehicle.Rpm;
            bool on = vehicle.EngineOn || rpm > 80f;
            float targetVol = on ? Mathf.Lerp(0.18f, 0.55f, Mathf.Clamp01(vehicle.input.throttle * 0.7f + rpm / vehicle.spec.redlineRpm * 0.5f)) : 0f;
            engine.volume = Mathf.MoveTowards(engine.volume, targetVol, Time.deltaTime * 2f);
            engine.pitch = Mathf.Clamp(rpm / baseRpm, 0.3f, 3f);

            bool blink = vehicle.IndicatorBlinkOn;
            if (blink != lastBlink && (vehicle.Indicator != 0 || vehicle.Hazard) && !Muted) tick.PlayOneShot(blink ? clickOn : clickOff);
            lastBlink = blink;
            if (vehicle.Grind > 0.45f && !fx.isPlaying && !Muted) fx.PlayOneShot(grind, 0.5f);
        }

        const int Rate = 44100;

        static AudioClip EngineLoop(bool bike)
        {
            // Un ciclo base de ~1 s con frecuencias enteras para que el bucle no tenga saltos
            int n = Rate;
            var data = new float[n];
            float f0 = bike ? 100f : 60f; // frecuencia de encendido a las rpm base
            var rnd = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = 0.55f * Mathf.Sin(2 * Mathf.PI * f0 * t)
                        + 0.30f * Mathf.Sin(2 * Mathf.PI * f0 * 2 * t + 0.6f)
                        + 0.18f * Mathf.Sin(2 * Mathf.PI * f0 * 3 * t + 1.3f)
                        + 0.10f * Mathf.Sin(2 * Mathf.PI * f0 * 0.5f * t)
                        + (bike ? 0.12f * Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f0 * 4 * t)) : 0.05f * Mathf.Sin(2 * Mathf.PI * f0 * 5 * t));
                // pulsos de combustión
                float pulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * f0 * t)), 8f);
                float noise = (float)(rnd.NextDouble() * 2 - 1);
                lp += (noise - lp) * 0.08f;
                s = s * (0.6f + 0.4f * pulse) + lp * 0.25f;
                data[i] = Mathf.Clamp(s * 0.45f, -1f, 1f);
            }
            var clip = AudioClip.Create(bike ? "motor_moto" : "motor_auto", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Horn(bool bike)
        {
            int n = Rate;
            var d = new float[n];
            float a = bike ? 520f : 410f, b = bike ? 650f : 500f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * a * t)) * 0.5f + Mathf.Sign(Mathf.Sin(2 * Mathf.PI * b * t)) * 0.5f;
                d[i] = s * 0.25f;
            }
            var c = AudioClip.Create("bocina", n, 1, Rate, false); c.SetData(d, 0); return c;
        }

        static AudioClip Click(float freq)
        {
            int n = Rate / 40;
            var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; d[i] = Mathf.Sin(2 * Mathf.PI * freq * t) * Mathf.Exp(-t * 300f) * 0.8f; }
            var c = AudioClip.Create("clic", n, 1, Rate, false); c.SetData(d, 0); return c;
        }

        static AudioClip Thud()
        {
            int n = Rate / 3;
            var d = new float[n];
            var rnd = new System.Random(3); float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += ((float)(rnd.NextDouble() * 2 - 1) - lp) * 0.05f;
                d[i] = (Mathf.Sin(2 * Mathf.PI * 70f * t) * 0.7f + lp * 2f) * Mathf.Exp(-t * 14f);
            }
            var c = AudioClip.Create("golpe", n, 1, Rate, false); c.SetData(d, 0); return c;
        }

        static AudioClip Grind()
        {
            int n = Rate / 2;
            var d = new float[n];
            var rnd = new System.Random(11);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = (float)(rnd.NextDouble() * 2 - 1) * 0.5f + Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 180f * t)) * 0.3f;
                d[i] = s * (1f - t * 2f) * 0.6f;
            }
            var c = AudioClip.Create("raspado", n, 1, Rate, false); c.SetData(d, 0); return c;
        }
    }
}
