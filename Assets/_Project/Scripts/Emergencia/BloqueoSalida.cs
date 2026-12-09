using FICCT.Core;
using UnityEngine;
using UnityEngine.AI;

namespace FICCT.Emergencia
{
    /// <summary>
    /// Ruta bloqueada: 'segundosTrasEmergencia' después de empezar la emergencia se derrumba la salida indicada
    /// (por defecto la principal). Caen escombros con física, un colisor invisible cierra el paso al jugador y un
    /// NavMeshObstacle con carve corta el NavMesh, así los NPCs que iban hacia ella recalculan y usan la otra salida.
    /// La salida se busca por nombre (sala "Salida_Principal" y su "Umbral_Puerta"). Va bajo "Gameplay/RutaBloqueada".
    /// </summary>
    public class BloqueoSalida : MonoBehaviour
    {
        public bool activo = true;
        [Min(0)] public float segundosTrasEmergencia = 45f;
        public string salida = EdificioFICCT.SalidaPrincipal;

        [Header("Derrumbe")]
        public int cantidadEscombros = 16;
        [Tooltip("Ancho del bloqueo a lo largo de la fachada (la puerta principal mide 3 m)")]
        public float anchoBloqueo = 4.4f;
        public float profundidadBloqueo = 3.2f;
        [Tooltip("Segundos de física antes de congelar los escombros")]
        public float segundosFisica = 3f;

        public bool Ocurrio { get; private set; }
        public float SegundosRestantes => _contando ? Mathf.Max(0f, segundosTrasEmergencia - _t) : -1f;
        public Vector3 PosicionBloqueo { get; private set; }

        GameManager _gm;
        bool _contando;
        float _t;

        void Start()
        {
            _gm = GameManager.Instance;
            if (_gm == null) { Debug.LogWarning("[BloqueoSalida] No hay GameManager.", this); return; }
            _gm.OnEmergenciaIniciada += AlEmpezar;
            if (_gm.Estado == EstadoSimulacro.Emergencia) AlEmpezar();
        }

        void OnDestroy()
        {
            if (_gm != null) _gm.OnEmergenciaIniciada -= AlEmpezar;
        }

        void AlEmpezar()
        {
            if (!activo || Ocurrio) return;
            _contando = true;
            _t = 0f;
        }

        void Update()
        {
            if (!_contando || Ocurrio) return;
            if (_gm == null || _gm.Estado != EstadoSimulacro.Emergencia) { _contando = false; return; }
            _t += Time.deltaTime;
            if (_t >= segundosTrasEmergencia) Derrumbar();
        }

        /// <summary>Provoca el derrumbe ahora mismo.</summary>
        public void Derrumbar()
        {
            if (Ocurrio) return;
            var sala = EdificioFICCT.BuscarSala(salida);
            var umbral = sala != null ? sala.Find("Umbral_Puerta") : null;
            if (umbral == null)
            {
                Debug.LogWarning($"[BloqueoSalida] No se encontró '{salida}/Umbral_Puerta'.", this);
                _contando = false;
                return;
            }
            Ocurrio = true;
            _contando = false;

            // "Hacia afuera" = del umbral hacia la sala de la salida (en el plano XZ).
            var p = umbral.position;
            var afuera = sala.position - p; afuera.y = 0f;
            if (afuera.sqrMagnitude < 0.01f) afuera = Vector3.back;
            afuera.Normalize();
            var rot = Quaternion.LookRotation(afuera, Vector3.up);
            PosicionBloqueo = p;

            var raiz = new GameObject("Derrumbe_" + salida).transform;
            raiz.SetParent(transform, false);
            raiz.SetPositionAndRotation(p, rot);

            CrearEscombros(raiz);

            // Colisor invisible que cierra el vano al jugador (los escombros pueden dejar huecos).
            var bloqueo = new GameObject("Bloqueo_Colisor");
            bloqueo.transform.SetParent(raiz, false);
            var bc = bloqueo.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.3f, 0f);
            bc.size = new Vector3(anchoBloqueo - 0.4f, 2.6f, 1.2f);

            // Corte del NavMesh.
            var obsGo = new GameObject("Bloqueo_NavMesh");
            obsGo.transform.SetParent(raiz, false);
            var obs = obsGo.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = new Vector3(0f, 1f, 0.4f);
            obs.size = new Vector3(anchoBloqueo, 2f, profundidadBloqueo);
            obs.carving = true;
            obs.carveOnlyStationary = false;

            // Estruendo 3D.
            var audio = raiz.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.rolloffMode = AudioRolloffMode.Logarithmic;
            audio.minDistance = 5f;
            audio.maxDistance = 80f;
            audio.dopplerLevel = 0f;
            audio.PlayOneShot(SintetizadorEfectos.Derrumbe, 1f);

            Debug.Log($"[BloqueoSalida] ¡Derrumbe en {salida}! ({_t:0.0} s tras la emergencia)");
            _gm?.BloquearSalida(salida);
        }

        void CrearEscombros(Transform raiz)
        {
            var mat = MaterialEscombro;
            var mpb = new MaterialPropertyBlock();
            float y0 = 1.6f;
            for (int i = 0; i < cantidadEscombros; i++)
            {
                // La mitad cae por dentro y la mitad por fuera del vano (no dentro del muro, para no "explotar").
                bool dentro = i % 2 == 0;
                float x = Random.Range(-anchoBloqueo / 2f + 0.3f, anchoBloqueo / 2f - 0.3f);
                float z = dentro ? Random.Range(-1.4f, -0.45f) : Random.Range(0.45f, 1.8f);
                var tam = new Vector3(Random.Range(0.35f, 0.9f), Random.Range(0.25f, 0.6f), Random.Range(0.35f, 0.9f));
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Escombro";
                go.transform.SetParent(raiz, false);
                go.transform.localPosition = new Vector3(x, y0 + Random.Range(0f, 1.4f), z);
                go.transform.localRotation = Random.rotation;
                go.transform.localScale = tam;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                float g = Random.Range(0.42f, 0.7f);
                mpb.SetColor("_BaseColor", new Color(g, g * 0.97f, g * 0.92f));
                r.SetPropertyBlock(mpb);
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 40f + tam.x * tam.y * tam.z * 600f;
                rb.linearVelocity = Vector3.down * Random.Range(0.5f, 2f);
                rb.angularVelocity = Random.insideUnitSphere * 3f;
                Destroy(rb, segundosFisica); // quedan fijos (como colisores estáticos) tras asentarse
            }

            // Viga caída cruzando el vano.
            var viga = GameObject.CreatePrimitive(PrimitiveType.Cube);
            viga.name = "Viga_Caida";
            viga.transform.SetParent(raiz, false);
            viga.transform.localPosition = new Vector3(0f, 0.9f, -0.75f);
            viga.transform.localRotation = Quaternion.Euler(0f, 8f, 24f);
            viga.transform.localScale = new Vector3(anchoBloqueo - 0.3f, 0.35f, 0.4f);
            viga.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static Material _matEscombro;
        static Material MaterialEscombro
        {
            get
            {
                if (_matEscombro != null) return _matEscombro;
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Standard");
                _matEscombro = new Material(sh) { name = "Escombro_Runtime" };
                var c = new Color(0.55f, 0.53f, 0.5f);
                if (_matEscombro.HasProperty("_BaseColor")) _matEscombro.SetColor("_BaseColor", c);
                if (_matEscombro.HasProperty("_Smoothness")) _matEscombro.SetFloat("_Smoothness", 0.05f);
                return _matEscombro;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => _matEscombro = null;
    }
}
