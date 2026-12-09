using System.Collections;
using UnityEngine;

namespace FICCT.Core
{
    /// <summary>
    /// Sirena de alarma generada por código (sin archivos de audio). Suena al iniciar la emergencia
    /// y se apaga con un fundido al finalizar la evacuación.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class Alarma : MonoBehaviour
    {
        [Header("Sirena (barrido tipo 'wail')")]
        public float frecuenciaMin = 600f;
        public float frecuenciaMax = 1250f;
        [Tooltip("Segundos de un ciclo completo subida + bajada")]
        public float periodo = 2.2f;
        [Range(0f, 1f)] public float fraccionSubida = 0.7f;
        [Range(0f, 1f)] public float volumen = 0.55f;
        [Range(0f, 5f)] public float distorsion = 2.2f; // >0 la vuelve más "bocina"

        [Header("Comportamiento")]
        public bool detenerAlFinalizar = true;
        public float fundidoSalida = 2f;

        public bool Sonando => _src != null && _src.isPlaying;
        public AudioSource Fuente => _src;

        AudioSource _src;
        Coroutine _fundido;
        GameManager _gm;

        void Awake()
        {
            _src = GetComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.loop = true;
            _src.spatialBlend = 0f; // se oye igual en todo el edificio
            _src.volume = volumen;
            _src.clip = GenerarSirena(frecuenciaMin, frecuenciaMax, periodo, fraccionSubida, distorsion, 2);
        }

        void Start()
        {
            _gm = GameManager.Instance;
            if (_gm == null) { Debug.LogWarning("[Alarma] No hay GameManager en la escena.", this); return; }
            _gm.OnEmergenciaIniciada += Sonar;
            _gm.OnEvacuacionFinalizada += AlFinalizar;
        }

        void OnDestroy()
        {
            if (_gm == null) return;
            _gm.OnEmergenciaIniciada -= Sonar;
            _gm.OnEvacuacionFinalizada -= AlFinalizar;
        }

        void AlFinalizar(bool exito, float tiempo) { if (detenerAlFinalizar) Detener(); }

        public void Sonar()
        {
            if (_fundido != null) { StopCoroutine(_fundido); _fundido = null; }
            _src.volume = volumen;
            if (!_src.isPlaying) _src.Play();
        }

        public void Detener()
        {
            if (!_src.isPlaying) return;
            if (_fundido != null) StopCoroutine(_fundido);
            _fundido = StartCoroutine(Fundido());
        }

        IEnumerator Fundido()
        {
            float v0 = _src.volume;
            for (float t = 0; t < fundidoSalida; t += Time.unscaledDeltaTime)
            {
                _src.volume = Mathf.Lerp(v0, 0f, t / fundidoSalida);
                yield return null;
            }
            _src.Stop();
            _src.volume = volumen;
            _fundido = null;
        }

        /// <summary>
        /// Genera 'ciclos' barridos de sirena. La frecuencia sube suave durante 'fraccionSubida' del periodo y baja en
        /// el resto; las frecuencias se escalan levemente para que la fase cierre en un número entero de ondas y el clip
        /// haga loop sin chasquidos.
        /// </summary>
        public static AudioClip GenerarSirena(float fMin, float fMax, float periodo, float fraccionSubida, float distorsion,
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
