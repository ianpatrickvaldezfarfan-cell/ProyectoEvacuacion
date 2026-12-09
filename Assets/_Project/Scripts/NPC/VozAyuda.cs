using FICCT.Alarma;
using UnityEngine;

namespace FICCT.NPC
{
    /// <summary>
    /// Voz 3D de una persona atrapada: grita "¡Ayuda!" cada pocos segundos mientras está atrapada (tumbada).
    /// Así se la puede encontrar aunque su marcador ya no se vea a través de las paredes.
    /// Oclusión igual que las sirenas (OclusionAudio): cada pared/losa entre la voz y el oyente baja el volumen y
    /// cierra el pasa-bajos (con 1 obstáculo se oye apagada; con 2 o más, muy lejana).
    /// GestorNPCs la crea en un hijo "Voz" a la altura de la cabeza.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class VozAyuda : MonoBehaviour
    {
        [Tooltip("Pausa (s) entre gritos, aleatoria en este rango")] public Vector2 intervalo = new Vector2(3.5f, 6f);
        [Range(0f, 1f)] public float volumen = 0.85f;
        public float distanciaMinima = 2f, distanciaMaxima = 32f;

        [Header("Oclusión (mismos valores que las sirenas)")]
        public float intervaloOclusion = 0.1f;
        public LayerMask capasOclusion = ~0;
        public float volumenUnObstaculo = 0.45f, volumenVariosObstaculos = 0.22f;
        public float corteLibre = 22000f, corteUnObstaculo = 1400f, corteVariosObstaculos = 600f;
        public float suavizado = 6f;

        public bool Activa => _npc != null && _npc.Estado == EstadoNPC.Atrapado;
        public int Obstaculos { get; private set; }
        public int Gritos { get; private set; }
        public float FactorOclusion => _factor;
        public AudioSource Fuente => _src;
        public AudioLowPassFilter Filtro => _lpf;

        static AudioListener _oyente;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => _oyente = null;

        PersonaNPC _npc;
        AudioSource _src;
        AudioLowPassFilter _lpf;
        readonly RaycastHit[] _hits = new RaycastHit[8];
        float _proximoGrito = -1f, _proximaOclusion, _factor = 1f, _corte = 22000f;
        bool _estabaActiva;

        void Awake()
        {
            _npc = GetComponentInParent<PersonaNPC>();
            _src = GetComponent<AudioSource>();
            _lpf = GetComponent<AudioLowPassFilter>();
            if (_lpf == null) _lpf = gameObject.AddComponent<AudioLowPassFilter>();
            int variante = Mathf.Abs((_npc != null ? _npc.name : name).GetHashCode()) % 2;
            _src.clip = SintetizadorVoz.Ayuda(variante);
            _src.playOnAwake = false;
            _src.loop = false;
            _src.spatialBlend = 1f;
            _src.rolloffMode = AudioRolloffMode.Logarithmic;
            _src.minDistance = distanciaMinima;
            _src.maxDistance = distanciaMaxima;
            _src.dopplerLevel = 0f;
            _src.pitch = Random.Range(0.95f, 1.06f);
            _src.volume = 0f;
        }

        /// <summary>Grita ya (pruebas).</summary>
        public void GritarAhora() => _proximoGrito = 0f;

        void Update()
        {
            bool activa = Activa;
            if (activa != _estabaActiva)
            {
                _estabaActiva = activa;
                if (activa) { ActualizarOclusion(true); if (_proximoGrito < 0f) _proximoGrito = Time.time + Random.Range(0.5f, 2f); }
                else { _src.Stop(); _proximoGrito = -1f; }
            }
            if (!activa) return;

            if (Time.time >= _proximaOclusion) ActualizarOclusion(false);
            float k = 1f - Mathf.Exp(-suavizado * Time.deltaTime);
            _factor = Mathf.Lerp(_factor, VolumenPara(Obstaculos), k);
            _corte = Mathf.Exp(Mathf.Lerp(Mathf.Log(_corte), Mathf.Log(CortePara(Obstaculos)), k));
            _src.volume = volumen * _factor;
            _lpf.cutoffFrequency = _corte;

            if (_proximoGrito >= 0f && Time.time >= _proximoGrito)
            {
                _src.Play();
                Gritos++;
                _proximoGrito = Time.time + _src.clip.length / Mathf.Max(0.1f, _src.pitch) + Random.Range(intervalo.x, intervalo.y);
            }
        }

        float VolumenPara(int o) => o == 0 ? 1f : o == 1 ? volumenUnObstaculo : volumenVariosObstaculos;
        float CortePara(int o) => o == 0 ? corteLibre : o == 1 ? corteUnObstaculo : corteVariosObstaculos;

        void ActualizarOclusion(bool inmediato)
        {
            _proximaOclusion = Time.time + intervaloOclusion;
            if (_oyente == null || !_oyente.isActiveAndEnabled) _oyente = FindAnyObjectByType<AudioListener>();
            Obstaculos = _oyente != null ? OclusionAudio.Contar(transform.position, _oyente.transform, _npc != null ? _npc.transform : transform, _hits, capasOclusion) : 0;
            if (inmediato)
            {
                _factor = VolumenPara(Obstaculos);
                _corte = CortePara(Obstaculos);
                _src.volume = volumen * _factor;
                _lpf.cutoffFrequency = _corte;
            }
        }
    }
}
