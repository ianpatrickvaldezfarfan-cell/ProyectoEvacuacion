using System.Collections;
using FICCT.Core;
using UnityEngine;

namespace FICCT.Alarma
{
    /// <summary>
    /// Comportamiento de una sirena física del edificio ("Sirena_*", generada por FICCTBuilder con caja, lente,
    /// Light y AudioSource 3D). Se agrega en tiempo de ejecución desde SistemaAlarma.
    /// - Escucha OnEmergenciaIniciada / OnEvacuacionFinalizada del GameManager.
    /// - Arranca con un pequeño desfase, posición del clip y tono aleatorios (no suenan como un solo parlante).
    /// - Estrobo rojo/blanco (Light + emisión de la lente) solo durante la emergencia.
    /// - Oclusión simple: cuenta paredes/losas entre la sirena y el AudioListener y baja volumen + pasa-bajos.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SirenaAlarma : MonoBehaviour
    {
        [Header("Arranque")]
        public float desfaseMaximo = 0.6f;
        [Range(0f, 0.1f)] public float variacionTono = 0.03f;

        [Header("Estrobo")]
        public float periodoEstrobo = 0.6f;     // un destello cada medio periodo, alternando rojo y blanco
        public float duracionDestello = 0.07f;
        public Color colorA = new Color(1f, 0.08f, 0.05f);
        public Color colorB = Color.white;
        public float emisionLente = 6f;

        [Header("Oclusión (raycast sirena → oyente)")]
        public float intervaloOclusion = 0.1f;
        public LayerMask capasOclusion = ~0;
        [Tooltip("Volumen relativo con 1 y con 2+ obstáculos")]
        public float volumenUnObstaculo = 0.45f, volumenVariosObstaculos = 0.22f;
        [Tooltip("Corte del pasa-bajos (Hz) sin obstáculos, con 1 y con 2+")]
        public float corteLibre = 22000f, corteUnObstaculo = 1400f, corteVariosObstaculos = 600f;
        public float suavizado = 6f;

        public bool Activa { get; private set; }
        public int Obstaculos { get; private set; }
        public AudioSource Fuente => _src;
        public AudioLowPassFilter Filtro => _lpf;
        public Light Luz => _luz;
        /// <summary>Factor de oclusión aplicado al volumen (1 = sin obstáculos).</summary>
        public float FactorOclusion => _factor;

        AudioSource _src;
        AudioLowPassFilter _lpf;
        Light _luz;
        Renderer _lente;
        MaterialPropertyBlock _mpb;
        GameManager _gm;
        float _volBase, _ganancia, _factor = 1f, _corte, _fase, _proximaOclusion;
        Coroutine _rutina;
        readonly RaycastHit[] _hits = new RaycastHit[8];
        static readonly int IdEmision = Shader.PropertyToID("_EmissionColor");
        static AudioListener _oyente;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => _oyente = null;

        void Awake()
        {
            _src = GetComponent<AudioSource>();
            _lpf = GetComponent<AudioLowPassFilter>();
            if (_lpf == null) _lpf = gameObject.AddComponent<AudioLowPassFilter>();
            _luz = GetComponentInChildren<Light>(true);
            var l = transform.Find("Lente");
            _lente = l != null ? l.GetComponent<Renderer>() : null;
            _mpb = new MaterialPropertyBlock();

            _volBase = _src.volume;
            _src.clip = SintetizadorSirena.Compartido;
            _src.loop = true;
            _src.playOnAwake = false;
            _src.pitch = 1f + Random.Range(-variacionTono, variacionTono);
            _corte = corteLibre;
            _lpf.cutoffFrequency = _corte;
            _fase = Random.value * periodoEstrobo;
            Estrobo(false, colorA);
        }

        void Start()
        {
            _gm = GameManager.Instance;
            if (_gm == null) return;
            _gm.OnEmergenciaIniciada += Activar;
            _gm.OnEvacuacionFinalizada += AlFinalizar;
            if (_gm.Estado == EstadoSimulacro.Emergencia) Activar();
        }

        void OnDestroy()
        {
            if (_gm == null) return;
            _gm.OnEmergenciaIniciada -= Activar;
            _gm.OnEvacuacionFinalizada -= AlFinalizar;
        }

        void AlFinalizar(bool exito, float tiempo) => Desactivar();

        public void Activar()
        {
            if (Activa) return;
            Activa = true;
            if (_rutina != null) StopCoroutine(_rutina);
            _rutina = StartCoroutine(Arrancar());
        }

        public void Desactivar()
        {
            if (!Activa) return;
            Activa = false;
            Estrobo(false, colorA);
            if (_rutina != null) StopCoroutine(_rutina);
            _rutina = StartCoroutine(Fundido(2f));
        }

        IEnumerator Arrancar()
        {
            yield return new WaitForSeconds(Random.Range(0f, desfaseMaximo));
            _ganancia = 1f;
            ActualizarOclusion(true);
            _src.time = Random.Range(0f, _src.clip.length * 0.95f);
            _src.Play();
            _rutina = null;
        }

        IEnumerator Fundido(float seg)
        {
            float g0 = _ganancia;
            for (float t = 0; t < seg; t += Time.deltaTime)
            {
                _ganancia = Mathf.Lerp(g0, 0f, t / seg);
                yield return null;
            }
            _ganancia = 0f;
            _src.Stop();
            _rutina = null;
        }

        void Update()
        {
            if (Activa)
            {
                float t = Time.time + _fase, medio = periodoEstrobo / 2f;
                bool encendida = t % medio < duracionDestello;
                Estrobo(encendida, Mathf.FloorToInt(t / medio) % 2 == 0 ? colorA : colorB);
            }
            if (_src.isPlaying)
            {
                if (Time.time >= _proximaOclusion) ActualizarOclusion(false);
                float k = 1f - Mathf.Exp(-suavizado * Time.deltaTime);
                float volObjetivo = Obstaculos == 0 ? 1f : Obstaculos == 1 ? volumenUnObstaculo : volumenVariosObstaculos;
                float corteObjetivo = Obstaculos == 0 ? corteLibre : Obstaculos == 1 ? corteUnObstaculo : corteVariosObstaculos;
                _factor = Mathf.Lerp(_factor, volObjetivo, k);
                // interpolar el corte en escala logarítmica (como lo percibe el oído)
                _corte = Mathf.Exp(Mathf.Lerp(Mathf.Log(_corte), Mathf.Log(corteObjetivo), k));
                _src.volume = _volBase * _ganancia * _factor;
                _lpf.cutoffFrequency = _corte;
            }
        }

        void ActualizarOclusion(bool inmediato)
        {
            _proximaOclusion = Time.time + intervaloOclusion;
            if (_oyente == null || !_oyente.isActiveAndEnabled) _oyente = FindAnyObjectByType<AudioListener>();
            if (_oyente == null) { Obstaculos = 0; return; }
            Obstaculos = ContarObstaculos(_oyente.transform);
            if (inmediato)
            {
                _factor = Obstaculos == 0 ? 1f : Obstaculos == 1 ? volumenUnObstaculo : volumenVariosObstaculos;
                _corte = Obstaculos == 0 ? corteLibre : Obstaculos == 1 ? corteUnObstaculo : corteVariosObstaculos;
                _src.volume = _volBase * _ganancia * _factor;
                _lpf.cutoffFrequency = _corte;
            }
        }

        /// <summary>Número de colisores (paredes, losas, puertas cerradas...) entre la sirena y el oyente, máx. 3.</summary>
        public int ContarObstaculos(Transform oyente)
        {
            Vector3 desde = transform.position + transform.forward * 0.25f;
            Vector3 hacia = oyente.position;
            Vector3 d = hacia - desde;
            float dist = d.magnitude;
            if (dist < 0.01f) return 0;
            int n = Physics.RaycastNonAlloc(desde, d / dist, _hits, dist, capasOclusion, QueryTriggerInteraction.Ignore);
            Transform raizOyente = oyente.root;
            int c = 0;
            for (int i = 0; i < n; i++)
            {
                var col = _hits[i].collider;
                if (col.transform.IsChildOf(raizOyente) || col.transform.IsChildOf(transform)) continue;
                c++;
            }
            return Mathf.Min(c, 3);
        }

        void Estrobo(bool encendida, Color color)
        {
            if (_luz != null)
            {
                _luz.enabled = encendida;
                _luz.color = color;
            }
            if (_lente != null)
            {
                _lente.GetPropertyBlock(_mpb);
                _mpb.SetColor(IdEmision, encendida ? color * emisionLente : Color.black);
                _lente.SetPropertyBlock(_mpb);
            }
        }
    }
}
