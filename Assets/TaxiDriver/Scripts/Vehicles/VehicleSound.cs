using System;

namespace TaxiDriver
{
    // Síntesis al crear el vehículo. Durante la conducción solo se ajustan tono y ganancia.
    internal static class VehicleSound
    {
        public const int Rate = 44100;
        public static float BaseRpm(bool bike) => bike ? 3600f : 2400f;

        public static float[] Engine(bool bike)
        {
            // Cuatro tiempos: cada cilindro enciende una vez cada dos vueltas.
            // A las rpm de referencia caben 20 ciclos del sedán o 30 de la 125 en un segundo.
            int cylinders = bike ? 1 : 4;
            int samples = Rate * 120 / (int)BaseRpm(bike);
            var cycle = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float angle = 2f * MathF.PI * i / samples;
                float firing = angle * cylinders;
                float s = 0f;
                // Pulsos más espaciados y con más armónicos en el monocilíndrico.
                int harmonics = bike ? 24 : 12;
                for (int h = 1; h <= harmonics; h++)
                {
                    float weight = bike ? 0.45f / (h + 1f) : 0.48f / h;
                    s += weight * MathF.Sin(firing * h + 0.035f * h * h);
                }
                cycle[i] = s * (bike ? 0.58f : 0.5f + 0.035f * MathF.Sin(angle) + 0.04f * MathF.Sin(2f * angle));
            }
            var data = new float[Rate];
            var random = new Random(7);
            float hiss = 0;
            for (int i = 0; i < data.Length; i++)
            {
                hiss += ((float)random.NextDouble() * 2f - 1f - hiss) * 0.11f;
                float exhaust = cycle[i % samples];
                data[i] = exhaust + hiss * (0.045f + Math.Abs(exhaust) * 0.55f);
            }
            return data;
        }

        public enum Noise { Road, Wind, Skid }

        public static float[] Surface(Noise kind)
        {
            // Filtrado en dos bandas y fundido de 20 ms entre la cola y el inicio del bucle.
            const int overlap = Rate / 50;
            var data = new float[Rate];
            var random = new Random(13 + (int)kind);
            float low = 0, high = 0, phase = 0;
            float cutoff = kind == Noise.Road ? 0.055f : kind == Noise.Wind ? 0.18f : 0.42f;
            for (int i = 0; i < Rate + overlap; i++)
            {
                float white = (float)random.NextDouble() * 2f - 1f;
                high += (white - high) * cutoff;
                low += (high - low) * 0.015f;
                float s = (high - low) * (kind == Noise.Road ? 2.2f : 1.1f);
                if (kind == Noise.Skid)
                {
                    phase += 2f * MathF.PI * (890f + 450f * low) / Rate;
                    s = 0.58f * s + 0.16f * MathF.Sin(phase) + 0.09f * MathF.Sin(1.43f * phase);
                }
                s = Math.Clamp(s, -0.95f, 0.95f);
                if (i < Rate) data[i] = s;
                else
                {
                    int k = i - Rate;
                    data[k] += (s - data[k]) * (1f - k / (float)overlap);
                }
            }
            return data;
        }
    }
}
