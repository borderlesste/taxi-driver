using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Sonidos cortos de interfaz generados por código.</summary>
    public static class Sfx
    {
        static AudioSource src;
        static AudioClip click, alert, success;

        static AudioSource Src
        {
            get
            {
                if (src == null)
                {
                    var go = new GameObject("Sonidos UI");
                    Object.DontDestroyOnLoad(go);
                    src = go.AddComponent<AudioSource>();
                    src.ignoreListenerPause = true;
                    src.spatialBlend = 0;
                    click = Tone(new[] { 1800f }, 0.03f, 0.25f);
                    alert = Tone(new[] { 660f, 440f }, 0.12f, 0.35f);
                    success = Tone(new[] { 523f, 659f, 784f }, 0.11f, 0.3f);
                }
                return src;
            }
        }

        static AudioClip Tone(float[] notes, float each, float vol)
        {
            int rate = 44100, n = (int)(rate * each);
            var d = new float[n * notes.Length];
            for (int k = 0; k < notes.Length; k++)
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate;
                    d[k * n + i] = Mathf.Sin(2 * Mathf.PI * notes[k] * t) * vol * Mathf.Exp(-t * 18f / each * 0.1f) * (1f - i / (float)n);
                }
            var c = AudioClip.Create("ui", d.Length, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }

        static bool On => App.Settings == null || App.Settings.sound;
        public static void Click() { if (On) Src.PlayOneShot(click); }
        public static void Alert() { if (On) Src.PlayOneShot(alert); }
        public static void Success() { if (On) Src.PlayOneShot(success); }
    }
}
