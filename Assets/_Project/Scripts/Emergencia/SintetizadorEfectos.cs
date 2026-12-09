using UnityEngine;

namespace FICCT.Emergencia
{
    /// <summary>Efectos de sonido generados por código (sin archivos de audio).</summary>
    public static class SintetizadorEfectos
    {
        static AudioClip _derrumbe;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() => _derrumbe = null;

        /// <summary>Estruendo de derrumbe: golpe grave + ruido filtrado que decae + golpes secundarios de escombros.</summary>
        public static AudioClip Derrumbe
        {
            get
            {
                if (_derrumbe == null) _derrumbe = GenerarDerrumbe(3.2f, 12345);
                return _derrumbe;
            }
        }

        public static AudioClip GenerarDerrumbe(float duracion, int semilla, int fm = 44100)
        {
            int n = Mathf.RoundToInt(duracion * fm);
            var datos = new float[n];
            var rnd = new System.Random(semilla);

            // Golpes: el principal al inicio y varios secundarios (escombros que caen y rebotan).
            int golpes = 9;
            var tGolpe = new float[golpes];
            var aGolpe = new float[golpes];
            tGolpe[0] = 0f; aGolpe[0] = 1f;
            for (int g = 1; g < golpes; g++)
            {
                tGolpe[g] = 0.08f + (float)rnd.NextDouble() * duracion * 0.6f;
                aGolpe[g] = 0.25f + 0.45f * (float)rnd.NextDouble();
            }

            float lp1 = 0f, lp2 = 0f, lpGrave = 0f;
            double faseRetumbo = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / fm;
                float ruido = (float)(rnd.NextDouble() * 2.0 - 1.0);

                // Envolvente del ruido = suma de golpes con decaimiento exponencial.
                float env = 0f;
                for (int g = 0; g < golpes; g++)
                {
                    float dt = t - tGolpe[g];
                    if (dt < 0f) continue;
                    float ataque = Mathf.Clamp01(dt / 0.004f);
                    env += aGolpe[g] * ataque * Mathf.Exp(-dt * (g == 0 ? 2.2f : 9f));
                }

                // Ruido pasa-bajos (dos polos) → "crujido" de escombros.
                lp1 += 0.18f * (ruido - lp1);
                lp2 += 0.18f * (lp1 - lp2);
                // Ruido muy grave → retumbo.
                lpGrave += 0.01f * (ruido - lpGrave);

                // Golpe grave inicial (bombo descendente) para la sensación de impacto.
                float fGolpe = Mathf.Lerp(70f, 32f, Mathf.Clamp01(t / 0.6f));
                faseRetumbo += 2.0 * System.Math.PI * fGolpe / fm;
                float bombo = (float)System.Math.Sin(faseRetumbo) * Mathf.Exp(-t * 2.5f);

                float s = 0.9f * lp2 * env + 6f * lpGrave * Mathf.Exp(-t * 0.9f) + 0.7f * bombo;
                // Fundido final y saturación suave.
                float fin = Mathf.Clamp01((duracion - t) / 0.4f);
                datos[i] = (float)System.Math.Tanh(1.6f * s) * 0.9f * fin;
            }

            var clip = AudioClip.Create("Derrumbe_Procedural", n, 1, fm, false);
            clip.SetData(datos, 0);
            return clip;
        }
    }
}
