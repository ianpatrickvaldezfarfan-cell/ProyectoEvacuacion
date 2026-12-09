using UnityEngine;

namespace FICCT.Alarma
{
    /// <summary>Genera por código el sonido de una sirena tipo "wail" (sin archivos de audio).</summary>
    public static class SintetizadorSirena
    {
        static AudioClip _compartido;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() => _compartido = null;

        /// <summary>Clip compartido por todas las sirenas (se genera una vez).</summary>
        public static AudioClip Compartido
        {
            get
            {
                if (_compartido == null) _compartido = Generar(600f, 1250f, 2.2f, 0.7f, 2.2f, 2);
                return _compartido;
            }
        }

        /// <summary>
        /// 'ciclos' barridos: la frecuencia sube suave durante 'fraccionSubida' del periodo y baja en el resto.
        /// Las frecuencias se escalan levemente para que la fase cierre en un número entero de ondas y el loop no chasquee.
        /// </summary>
        public static AudioClip Generar(float fMin, float fMax, float periodo, float fraccionSubida, float distorsion,
            int ciclos, int frecuenciaMuestreo = 44100)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(frecuenciaMuestreo * periodo * ciclos));
            var f = new float[n];
            double totalOndas = 0;
            float sub = Mathf.Clamp(fraccionSubida, 0.05f, 0.95f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / frecuenciaMuestreo % periodo / periodo;
                float env = t < sub ? Mathf.SmoothStep(0f, 1f, t / sub) : 1f - Mathf.SmoothStep(0f, 1f, (t - sub) / (1f - sub));
                f[i] = Mathf.Lerp(fMin, fMax, env);
                totalOndas += f[i] / (double)frecuenciaMuestreo;
            }
            double k = System.Math.Max(1, System.Math.Round(totalOndas)) / totalOndas;

            var datos = new float[n];
            double fase = 0;
            float norm = distorsion > 0.01f ? 1f / (float)System.Math.Tanh(distorsion) : 1f;
            for (int i = 0; i < n; i++)
            {
                fase += 2.0 * System.Math.PI * f[i] * k / frecuenciaMuestreo;
                float s = (float)System.Math.Sin(fase);
                float tono = distorsion > 0.01f ? (float)System.Math.Tanh(distorsion * s) * norm : s;
                datos[i] = 0.85f * (0.8f * tono + 0.2f * (float)System.Math.Sin(2.0 * fase));
            }

            var clip = AudioClip.Create("Sirena_Procedural", n, 1, frecuenciaMuestreo, false);
            clip.SetData(datos, 0);
            return clip;
        }
    }
}
