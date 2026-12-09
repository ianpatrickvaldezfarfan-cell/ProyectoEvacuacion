using UnityEngine;

namespace FICCT.NPC
{
    /// <summary>
    /// Voz sintetizada "¡Ayuda!" (sin archivos de audio). Síntesis por formantes al estilo Klatt:
    /// fuente glótica (pulsos de Rosenberg con vibrato, jitter y algo de aspiración) → tres resonadores en cascada
    /// que siguen las formantes de las vocales /a/ → /j/ → /u/ → (cierre de /d/ + explosión) → /a/ → radiación
    /// labial (derivada). La entonación es de grito: sube en "yu" y cae en "da".
    /// Variante 0 = voz grave, 1 = voz aguda (formantes un 15 % más altos).
    /// </summary>
    public static class SintetizadorVoz
    {
        const int Frecuencia = 22050;
        static AudioClip[] _ayuda = new AudioClip[2];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => _ayuda = new AudioClip[2];

        public static AudioClip Ayuda(int variante)
        {
            variante = Mathf.Clamp(variante, 0, 1);
            if (_ayuda[variante] == null)
                _ayuda[variante] = variante == 0 ? Generar("Voz_Ayuda_Grave", 185f, 1f, 11) : Generar("Voz_Ayuda_Aguda", 290f, 1.15f, 23);
            return _ayuda[variante];
        }

        // Claves: tiempo, F1, F2, F3 (Hz) y amplitud de la fuente.
        static readonly float[,] Claves =
        {
            { 0.00f, 700f, 1150f, 2500f, 0.00f },
            { 0.035f, 830f, 1260f, 2560f, 1.00f },  // a
            { 0.15f, 830f, 1260f, 2560f, 1.00f },
            { 0.21f, 300f, 2150f, 2950f, 0.70f },   // y (i)
            { 0.27f, 330f, 950f, 2300f, 0.90f },    // u
            { 0.40f, 340f, 860f, 2250f, 0.95f },
            { 0.44f, 380f, 1600f, 2600f, 0.10f },   // d (cierre)
            { 0.47f, 400f, 1650f, 2600f, 0.08f },
            { 0.50f, 780f, 1260f, 2560f, 1.00f },   // a
            { 0.70f, 760f, 1220f, 2500f, 0.80f },
            { 0.84f, 700f, 1150f, 2450f, 0.00f },
        };

        // Entonación (tiempo, factor sobre f0).
        static readonly float[,] Tono =
        {
            { 0.00f, 0.95f }, { 0.18f, 1.10f }, { 0.32f, 1.30f }, { 0.45f, 1.18f }, { 0.60f, 1.00f }, { 0.84f, 0.80f },
        };

        static AudioClip Generar(string nombre, float f0, float escalaFormantes, int semilla)
        {
            var rnd = new System.Random(semilla);
            float dur = Claves[Claves.GetLength(0) - 1, 0];
            int n = Mathf.CeilToInt(dur * Frecuencia);
            var datos = new float[n];
            float[] y1 = new float[3], y2 = new float[3];
            float[] anchos = { 90f, 120f, 170f };
            float fase = 0f, previo = 0f, pico = 0f;
            const float tExplosion = 0.475f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Frecuencia;
                Interpolar(t, out float f1, out float f2, out float f3, out float amp);
                float tono = f0 * Curva(Tono, t) * (1f + 0.012f * Mathf.Sin(2f * Mathf.PI * 5.5f * t)) * (1f + 0.004f * (float)(rnd.NextDouble() - 0.5));

                // Pulso glótico de Rosenberg (apertura 0..0.4, cierre 0.4..0.6 del período)
                fase += tono / Frecuencia;
                if (fase >= 1f) fase -= 1f;
                float g = fase < 0.4f ? 0.5f * (1f - Mathf.Cos(Mathf.PI * fase / 0.4f))
                        : fase < 0.6f ? Mathf.Cos(Mathf.PI * (fase - 0.4f) / 0.4f) : 0f;
                float ruido = (float)(rnd.NextDouble() * 2.0 - 1.0);
                float x = amp * (g + 0.06f * ruido);
                if (t > tExplosion && t < tExplosion + 0.012f) x += 0.5f * ruido * (1f - (t - tExplosion) / 0.012f); // explosión de la /d/

                // Resonadores en cascada (forma de Klatt, ganancia 1 en continua)
                float s = x;
                float[] fs = { f1 * escalaFormantes, f2 * escalaFormantes, f3 * escalaFormantes };
                for (int k = 0; k < 3; k++)
                {
                    float r = Mathf.Exp(-Mathf.PI * anchos[k] / Frecuencia);
                    float c = -r * r;
                    float b = 2f * r * Mathf.Cos(2f * Mathf.PI * fs[k] / Frecuencia);
                    float a = 1f - b - c;
                    float yk = a * s + b * y1[k] + c * y2[k];
                    y2[k] = y1[k]; y1[k] = yk;
                    s = yk;
                }
                float salida = s - previo; // radiación labial
                previo = s;
                datos[i] = salida;
                pico = Mathf.Max(pico, Mathf.Abs(salida));
            }

            // Normaliza y satura un poco (grito)
            float k1 = pico > 0f ? 1f / pico : 1f;
            const float drive = 1.6f;
            float norma = 0.9f / (float)System.Math.Tanh(drive);
            for (int i = 0; i < n; i++) datos[i] = (float)System.Math.Tanh(datos[i] * k1 * drive) * norma;

            var clip = AudioClip.Create(nombre, n, 1, Frecuencia, false);
            clip.SetData(datos, 0);
            return clip;
        }

        static void Interpolar(float t, out float f1, out float f2, out float f3, out float amp)
        {
            int last = Claves.GetLength(0) - 1;
            int i = 0;
            while (i < last - 1 && t > Claves[i + 1, 0]) i++;
            float t0 = Claves[i, 0], t1 = Claves[i + 1, 0];
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - t0) / Mathf.Max(1e-4f, t1 - t0)));
            f1 = Mathf.Lerp(Claves[i, 1], Claves[i + 1, 1], u);
            f2 = Mathf.Lerp(Claves[i, 2], Claves[i + 1, 2], u);
            f3 = Mathf.Lerp(Claves[i, 3], Claves[i + 1, 3], u);
            amp = Mathf.Lerp(Claves[i, 4], Claves[i + 1, 4], u);
        }

        static float Curva(float[,] c, float t)
        {
            int last = c.GetLength(0) - 1;
            if (t <= c[0, 0]) return c[0, 1];
            for (int i = 0; i < last; i++)
                if (t <= c[i + 1, 0])
                    return Mathf.Lerp(c[i, 1], c[i + 1, 1], Mathf.SmoothStep(0f, 1f, (t - c[i, 0]) / (c[i + 1, 0] - c[i, 0])));
            return c[last, 1];
        }
    }
}
