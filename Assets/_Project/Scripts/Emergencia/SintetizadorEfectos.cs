using UnityEngine;

namespace FICCT.Emergencia
{
    /// <summary>Efectos de sonido generados por código (sin archivos de audio).</summary>
    public static class SintetizadorEfectos
    {
        static AudioClip _derrumbe, _crepitar, _tos, _chorro;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() => _derrumbe = _crepitar = _tos = _chorro = null;

        /// <summary>Crepitar de fuego en loop: soplido grave + chasquidos aleatorios.</summary>
        public static AudioClip Crepitar => _crepitar != null ? _crepitar : (_crepitar = GenerarCrepitar(4f, 777));

        /// <summary>Tos (tres golpes de tos).</summary>
        public static AudioClip Tos => _tos != null ? _tos : (_tos = GenerarTos(1.3f, 4242));

        /// <summary>Siseo del chorro del extintor en loop.</summary>
        public static AudioClip Chorro => _chorro != null ? _chorro : (_chorro = GenerarChorro(2f, 99));

        public static AudioClip GenerarCrepitar(float duracion, int semilla, int fm = 44100)
        {
            int n = Mathf.RoundToInt(duracion * fm);
            var d = new float[n];
            var rnd = new System.Random(semilla);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float r = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += 0.02f * (r - lp);
                lp2 += 0.2f * (r - lp2);
                float t = (float)i / fm;
                float ondula = 0.75f + 0.25f * Mathf.Sin(t * 2f * Mathf.PI * 0.5f) * Mathf.Sin(t * 2f * Mathf.PI * 1.25f); // cierra en el loop
                d[i] = 3.5f * lp * ondula + 0.06f * lp2;
            }
            // Chasquidos: ráfagas cortas de ruido con caída exponencial (sin cruzar el final del clip).
            int chasquidos = Mathf.RoundToInt(duracion * 28f);
            for (int c = 0; c < chasquidos; c++)
            {
                int ini = rnd.Next(0, n - fm / 20);
                float amp = 0.15f + 0.65f * (float)rnd.NextDouble() * (float)rnd.NextDouble();
                int largo = fm / 1000 * (2 + rnd.Next(0, 12));
                float hp = 0f, prev = 0f;
                for (int k = 0; k < largo; k++)
                {
                    float r = (float)(rnd.NextDouble() * 2.0 - 1.0);
                    hp = 0.6f * (hp + r - prev); prev = r; // pasa-altos: chasquido seco
                    d[ini + k] += amp * hp * Mathf.Exp(-6f * k / largo);
                }
            }
            for (int i = 0; i < n; i++) d[i] = (float)System.Math.Tanh(1.4f * d[i]) * 0.8f;
            var clip = AudioClip.Create("Crepitar_Procedural", n, 1, fm, false);
            clip.SetData(d, 0);
            return clip;
        }

        public static AudioClip GenerarTos(float duracion, int semilla, int fm = 44100)
        {
            int n = Mathf.RoundToInt(duracion * fm);
            var d = new float[n];
            var rnd = new System.Random(semilla);
            float[] inicios = { 0.02f, 0.38f, 0.78f };
            float[] amps = { 1f, 0.8f, 0.6f };
            // Filtro de estado variable (dos "formantes") sobre ruido con envolvente de golpe.
            float low1 = 0, band1 = 0, low2 = 0, band2 = 0;
            float f1 = 2f * Mathf.Sin(Mathf.PI * 520f / fm), f2 = 2f * Mathf.Sin(Mathf.PI * 1500f / fm);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / fm, env = 0f;
                for (int g = 0; g < inicios.Length; g++)
                {
                    float dt = t - inicios[g];
                    if (dt < 0f || dt > 0.3f) continue;
                    env += amps[g] * Mathf.Clamp01(dt / 0.012f) * Mathf.Exp(-dt * 13f);
                }
                float r = (float)(rnd.NextDouble() * 2.0 - 1.0) * env;
                float high1 = r - low1 - 0.35f * band1; band1 += f1 * high1; low1 += f1 * band1;
                float high2 = r - low2 - 0.5f * band2; band2 += f2 * high2; low2 += f2 * band2;
                d[i] = (float)System.Math.Tanh(1.2f * (0.9f * band1 + 0.5f * band2 + 0.15f * r));
            }
            var clip = AudioClip.Create("Tos_Procedural", n, 1, fm, false);
            clip.SetData(d, 0);
            return clip;
        }

        public static AudioClip GenerarChorro(float duracion, int semilla, int fm = 44100)
        {
            int n = Mathf.RoundToInt(duracion * fm);
            var d = new float[n];
            var rnd = new System.Random(semilla);
            float prev = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float r = (float)(rnd.NextDouble() * 2.0 - 1.0);
                float hp = r - prev; prev = r;          // siseo (agudos)
                lp += 0.3f * (hp - lp);                  // le quita lo más estridente
                float t = (float)i / fm;
                float am = 0.85f + 0.15f * Mathf.Sin(t * 2f * Mathf.PI * 3f); // 3 Hz → cierra en 2 s
                d[i] = 0.5f * lp * am;
            }
            var clip = AudioClip.Create("Chorro_Procedural", n, 1, fm, false);
            clip.SetData(d, 0);
            return clip;
        }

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
