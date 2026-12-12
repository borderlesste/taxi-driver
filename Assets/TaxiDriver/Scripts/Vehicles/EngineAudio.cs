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
        AudioSource engine, horn, fx, tick, road, wind, skid;
        AudioClip clickOn, clickOff, thud, grind;
        readonly System.Collections.Generic.List<AudioClip> clips = new System.Collections.Generic.List<AudioClip>(9);
        bool lastBlink, bike;
        public static bool Muted;
        const int Rate = VehicleSound.Rate;

        void Start()
        {
            if (vehicle == null) return;
            bike = vehicle.spec.isBike;
            engine = MakeLoop(bike ? "motor_moto" : "motor_auto", VehicleSound.Engine(bike));
            engine.pitch = vehicle.spec.idleRpm / VehicleSound.BaseRpm(bike);
            road = MakeLoop("rodadura", VehicleSound.Surface(VehicleSound.Noise.Road));
            wind = MakeLoop("viento", VehicleSound.Surface(VehicleSound.Noise.Wind));
            skid = MakeLoop("derrape", VehicleSound.Surface(VehicleSound.Noise.Skid));
            horn = Make(0.6f);
            horn.clip = Horn(bike);
            horn.loop = true;
            fx = Make(0.8f);
            tick = Make(0.35f);
            tick.spatialBlend = 0f;
            clickOn = Click(2400f); clickOff = Click(1700f);
            thud = Thud(); grind = Grind();
            vehicle.OnHit += Hit;
            vehicle.OnStall += Stall;
        }

        void Hit(Collision c) { if (!Muted) fx.PlayOneShot(thud, Mathf.Clamp01(c.relativeVelocity.magnitude / 10f)); }
        void Stall() { if (!Muted) fx.PlayOneShot(thud, 0.4f); }

        void OnDestroy()
        {
            if (vehicle != null)
            {
                vehicle.OnHit -= Hit;
                vehicle.OnStall -= Stall;
            }
            foreach (var clip in clips) if (clip != null) Destroy(clip);
        }

        AudioClip Clip(string label, float[] data)
        {
            var clip = AudioClip.Create(label, data.Length, 1, Rate, false);
            clips.Add(clip);
            clip.SetData(data, 0);
            return clip;
        }

        AudioSource Make(float vol)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.volume = vol; a.spatialBlend = 0.6f; a.playOnAwake = false; a.dopplerLevel = 0f;
            a.mute = Muted;
            return a;
        }

        AudioSource MakeLoop(string label, float[] data)
        {
            var source = Make(0f);
            source.clip = Clip(label, data);
            source.loop = true;
            source.Play();
            return source;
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
            if (engine.mute != Muted)
            {
                engine.mute = road.mute = wind.mute = skid.mute = horn.mute = fx.mute = tick.mute = Muted;
                if (Muted) horn.Stop();
            }
            bool blink = vehicle.IndicatorBlinkOn;
            if (!Muted && blink != lastBlink && (vehicle.Indicator != 0 || vehicle.Hazard))
                tick.PlayOneShot(blink ? clickOn : clickOff);
            lastBlink = blink;
            if (Muted || Time.deltaTime <= 0f) return;
            if (vehicle.Grind > 0.45f && !fx.isPlaying) fx.PlayOneShot(grind, 0.5f);

            float rpm = vehicle.Rpm;
            float load = Mathf.Clamp01(vehicle.input.throttle * 0.7f + rpm / vehicle.spec.redlineRpm * 0.5f);
            float targetVol = vehicle.EngineOn ? Mathf.Lerp(0.18f, 0.55f, load) : 0f;
            float blend = 1f - Mathf.Exp(-Time.deltaTime * 14f);
            engine.volume = Mathf.Lerp(engine.volume, targetVol, blend);
            engine.pitch = Mathf.Lerp(engine.pitch, Mathf.Clamp(rpm / VehicleSound.BaseRpm(bike), 0.2f, 3f), blend);

            // El viento depende del avance. La rodadura y el chirrido requieren contacto real.
            float speed = Vector3.ProjectOnPlane(vehicle.body.GetVelocity(), vehicle.transform.up).magnitude;
            bool grounded = false;
            float slide = 0f;
            foreach (var wheel in vehicle.wheels)
            {
                if (!wheel.GetGroundHit(out var hit)) continue;
                grounded = true;
                float lateral = Mathf.InverseLerp(0.26f, 0.65f, Mathf.Abs(hit.sidewaysSlip));
                float longitudinal = Mathf.InverseLerp(0.43f, 0.95f, Mathf.Abs(hit.forwardSlip));
                float rimSpeed = Mathf.Abs(wheel.rpm) * wheel.radius * (2f * Mathf.PI / 60f);
                float motion = Mathf.InverseLerp(2f, 7f, Mathf.Max(speed, rimSpeed));
                slide = Mathf.Max(slide, Mathf.Max(lateral, longitudinal) * motion);
            }
            float roll = grounded ? Mathf.InverseLerp(0.4f, 21f, speed) : 0f;
            float air = Mathf.InverseLerp(4f, 32f, speed);
            road.volume = Mathf.Lerp(road.volume, roll * (bike ? 0.075f : 0.11f), blend);
            road.pitch = Mathf.Lerp(0.55f, 1.32f, roll);
            wind.volume = Mathf.Lerp(wind.volume, air * air * (bike ? 0.19f : 0.095f), blend);
            skid.volume = Mathf.Lerp(skid.volume, slide * 0.24f, blend);
            skid.pitch = Mathf.Lerp(skid.pitch, (bike ? 1.18f : 0.91f) + 0.14f * slide, blend);
        }

        AudioClip Horn(bool bike)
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
            return Clip("bocina", d);
        }

        AudioClip Click(float freq)
        {
            int n = Rate / 40;
            var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; d[i] = Mathf.Sin(2 * Mathf.PI * freq * t) * Mathf.Exp(-t * 300f) * 0.8f; }
            return Clip("clic", d);
        }

        AudioClip Thud()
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
            return Clip("golpe", d);
        }

        AudioClip Grind()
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
            return Clip("raspado", d);
        }
    }
}
