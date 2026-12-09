using FICCT.Emergencia;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FICCT.Jugador
{
    /// <summary>
    /// Extintor en la mano del jugador (primera persona). Se obtiene al recoger uno del edificio (ExtintorRecogible).
    /// Clic izquierdo mantenido: chorro de partículas blancas + esfera desde la cámara que apaga fuegos pequeños
    /// (los grandes no). Tiene carga limitada (HUD).
    /// </summary>
    [RequireComponent(typeof(JugadorFPS))]
    public class ExtintorJugador : MonoBehaviour
    {
        [Tooltip("Segundos de chorro con la carga completa")] [Min(1)] public float duracionCarga = 14f;
        [Tooltip("Alcance del chorro (m)")] public float alcance = 4.5f;
        public float radioChorro = 0.35f;
        [Tooltip("Vida de fuego que quita por segundo (un fuego pequeño entero = 1)")] public float potencia = 0.45f;

        public bool Tiene { get; private set; }
        /// <summary>0..1</summary>
        public float Carga { get; private set; }
        public bool Rociando { get; private set; }
        /// <summary>Fuego al que llega el chorro ahora mismo (o null).</summary>
        public Fuego Objetivo { get; private set; }
        public int FuegosApagados { get; private set; }

        JugadorFPS _fps;
        InputAction _disparo;
        bool? _disparoExterno;
        Transform _modelo, _boquilla;
        ParticleSystem _chorro;
        AudioSource _audio;
        readonly RaycastHit[] _hits = new RaycastHit[16];
        float _retroceso;

        void Awake()
        {
            _fps = GetComponent<JugadorFPS>();
            _disparo = new InputAction("Rociar", InputActionType.Button, "<Mouse>/leftButton");
        }

        void OnEnable() => _disparo?.Enable();
        void OnDisable() => _disparo?.Disable();
        void OnDestroy() => _disparo?.Dispose();

        /// <summary>Pruebas / cinemáticas: true/false fuerza el disparo; null vuelve al ratón.</summary>
        public void EstablecerDisparoExterno(bool? disparar) => _disparoExterno = disparar;

        public void Equipar(float carga = 1f)
        {
            Tiene = true;
            Carga = Mathf.Clamp01(carga);
            if (_modelo == null) CrearModelo();
            _modelo.gameObject.SetActive(true);
        }

        void Update()
        {
            bool quiere = _disparoExterno ?? (_disparo.IsPressed() && Cursor.lockState == CursorLockMode.Locked);
            quiere &= Tiene && Carga > 0f && _fps.ControlHabilitado;
            Rociando = quiere;
            Objetivo = null;

            if (Rociando)
            {
                Carga = Mathf.Max(0f, Carga - Time.deltaTime / duracionCarga);
                var f = BuscarFuego();
                Objetivo = f;
                if (f != null && f.Rociar(potencia * Time.deltaTime) && f.Apagado) FuegosApagados++;
            }

            if (_chorro != null)
            {
                var em = _chorro.emission;
                em.enabled = Rociando;
                if (_fps.camara != null) _chorro.transform.rotation = Quaternion.LookRotation(_fps.camara.forward);
            }
            if (_audio != null)
            {
                if (Rociando && !_audio.isPlaying) _audio.Play();
                else if (!Rociando && _audio.isPlaying) _audio.Stop();
            }
            if (_modelo != null)
            {
                _retroceso = Mathf.MoveTowards(_retroceso, Rociando ? 1f : 0f, Time.deltaTime * 6f);
                float tiembla = Rociando ? Mathf.Sin(Time.time * 47f) * 0.003f : 0f;
                _modelo.localPosition = new Vector3(0.24f, -0.3f + tiembla, 0.48f - 0.03f * _retroceso);
            }
        }

        Fuego BuscarFuego()
        {
            var cam = _fps.camara;
            if (cam == null) return null;
            int n = Physics.SphereCastNonAlloc(cam.position, radioChorro, cam.forward, _hits, alcance, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(_hits, 0, n, Comparador);
            for (int i = 0; i < n; i++)
            {
                var col = _hits[i].collider;
                if (col.transform.IsChildOf(transform)) continue;
                var f = col.GetComponentInParent<Fuego>();
                if (f != null && !f.Apagado) return f;
                if (!col.isTrigger) return null; // una pared tapa el chorro
            }
            return null;
        }

        static readonly System.Collections.Generic.IComparer<RaycastHit> Comparador =
            System.Collections.Generic.Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        void CrearModelo()
        {
            var padre = _fps.camara != null ? _fps.camara : transform;
            _modelo = new GameObject("Extintor_Mano").transform;
            _modelo.SetParent(padre, false);
            _modelo.localPosition = new Vector3(0.24f, -0.3f, 0.48f);
            _modelo.localRotation = Quaternion.Euler(-6f, -8f, 0f);

            ConstruirExtintorYManos();

            // Chorro (partículas blancas) en la punta de la boquilla
            var punta = new GameObject("Punta").transform;
            punta.SetParent(_modelo, false);
            punta.localPosition = PuntaBoquilla;
            _chorro = EfectosVisuales.CrearSistema("Chorro", punta, EfectosVisuales.Chorro, 500);
            var m = _chorro.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(8f, 11f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            m.startColor = new Color(0.95f, 0.96f, 1f, 0.7f);
            m.gravityModifier = 0.35f;
            var sh = _chorro.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 6f;
            sh.radius = 0.015f;
            var em = _chorro.emission;
            em.rateOverTime = 180f;
            em.enabled = false;
            var sz = _chorro.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 7f));
            var col = _chorro.colorOverLifetime;
            col.enabled = true;
            col.color = EfectosVisuales.Degradado((0f, new Color(1, 1, 1, 0.9f)), (0.6f, new Color(1, 1, 1, 0.45f)), (1f, new Color(1, 1, 1, 0f)));
            _chorro.Play();

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.clip = SintetizadorEfectos.Chorro;
            _audio.loop = true;
            _audio.spatialBlend = 0f;
            _audio.volume = 0.35f;
            _audio.playOnAwake = false;
        }

        Transform Parte(PrimitiveType tipo, string nombre, Vector3 pos, Vector3 rot, Vector3 escala, Color color)
        {
            var go = GameObject.CreatePrimitive(tipo);
            go.name = nombre;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_modelo, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(rot);
            go.transform.localScale = escala;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = MaterialModelo;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", color);
            mpb.SetColor("_Color", color);
            // Un poco de emisión: en el apagón el extintor de la mano se sigue reconociendo (rojo, no "caja marrón").
            mpb.SetColor("_EmissionColor", color * 0.18f);
            r.SetPropertyBlock(mpb);
            return go.transform;
        }

        static Material _matModelo;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => _matModelo = null;

        static Material MaterialModelo
        {
            get
            {
                if (_matModelo != null) return _matModelo;
                _matModelo = new Material(EfectosVisuales.Lit) { name = "Extintor_Mano" };
                _matModelo.EnableKeyword("_EMISSION");
                if (_matModelo.HasProperty("_Smoothness")) _matModelo.SetFloat("_Smoothness", 0.55f);
                return _matModelo;
            }
        }

        /// <summary>Cilindro entre dos puntos (locales al modelo).</summary>
        Transform Tubo(string nombre, Vector3 a, Vector3 b, float diametro, Color color)
        {
            var d = b - a;
            var t = Parte(PrimitiveType.Cylinder, nombre, (a + b) / 2f, Vector3.zero, new Vector3(diametro, d.magnitude / 2f + diametro * 0.15f, diametro), color);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            return t;
        }

        static readonly Vector3 PuntaBoquilla = new Vector3(-0.1f, 0.115f, 0.275f);

        /// <summary>
        /// Extintor de polvo reconocible: cuerpo rojo con hombro redondeado, etiqueta blanca, base gris, válvula con
        /// manómetro, palanca y asa negras, pasador amarillo, manguera negra que baja y sube hasta la boquilla (que apunta
        /// al frente). Mano derecha con guante sobre la palanca y mano izquierda sujetando la boquilla.
        /// </summary>
        void ConstruirExtintorYManos()
        {
            var rojo = new Color(0.8f, 0.05f, 0.04f);
            var negro = new Color(0.06f, 0.06f, 0.07f);
            var metal = new Color(0.55f, 0.56f, 0.58f);
            var blanco = new Color(0.93f, 0.92f, 0.86f);
            var guante = new Color(0.95f, 0.58f, 0.12f);
            var manga = new Color(0.12f, 0.17f, 0.32f);

            // Cuerpo
            Parte(PrimitiveType.Cylinder, "Cuerpo", new Vector3(0f, -0.02f, 0f), Vector3.zero, new Vector3(0.12f, 0.18f, 0.12f), rojo);
            Parte(PrimitiveType.Sphere, "Hombro", new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.12f, 0.075f, 0.12f), rojo);
            Parte(PrimitiveType.Cylinder, "Base", new Vector3(0f, -0.195f, 0f), Vector3.zero, new Vector3(0.124f, 0.012f, 0.124f), metal);
            Parte(PrimitiveType.Cylinder, "Etiqueta", new Vector3(0f, -0.03f, 0f), Vector3.zero, new Vector3(0.1225f, 0.055f, 0.1225f), blanco);
            Parte(PrimitiveType.Cylinder, "Franja_Etiqueta", new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.123f, 0.008f, 0.123f), rojo);

            // Válvula, manómetro, palanca, asa y pasador
            Parte(PrimitiveType.Cylinder, "Cuello", new Vector3(0f, 0.205f, 0f), Vector3.zero, new Vector3(0.036f, 0.022f, 0.036f), metal);
            Parte(PrimitiveType.Cube, "Valvula", new Vector3(0f, 0.238f, 0.005f), Vector3.zero, new Vector3(0.045f, 0.04f, 0.065f), negro);
            Parte(PrimitiveType.Cylinder, "Manometro", new Vector3(-0.03f, 0.24f, -0.015f), new Vector3(0f, 0f, 90f), new Vector3(0.034f, 0.005f, 0.034f), blanco);
            Parte(PrimitiveType.Cylinder, "Manometro_Aro", new Vector3(-0.027f, 0.24f, -0.015f), new Vector3(0f, 0f, 90f), new Vector3(0.038f, 0.004f, 0.038f), metal);
            Parte(PrimitiveType.Cube, "Manometro_Aguja", new Vector3(-0.034f, 0.245f, -0.015f), new Vector3(30f, 0f, 0f), new Vector3(0.002f, 0.014f, 0.002f), rojo);
            Parte(PrimitiveType.Cube, "Palanca", new Vector3(0f, 0.272f, -0.045f), new Vector3(-14f, 0f, 0f), new Vector3(0.03f, 0.01f, 0.13f), negro);
            Parte(PrimitiveType.Cube, "Asa", new Vector3(0f, 0.25f, -0.045f), new Vector3(5f, 0f, 0f), new Vector3(0.028f, 0.01f, 0.11f), negro);
            Parte(PrimitiveType.Cylinder, "Pasador", new Vector3(0.03f, 0.258f, 0.01f), new Vector3(0f, 0f, 90f), new Vector3(0.022f, 0.003f, 0.022f), new Color(1f, 0.85f, 0.1f));

            // Manguera (curva de Bézier) y boquilla apuntando al frente
            Vector3 p0 = new Vector3(0.012f, 0.235f, 0.04f), p1 = new Vector3(0.03f, 0.19f, 0.17f),
                    p2 = new Vector3(-0.13f, -0.02f, 0.06f), p3 = new Vector3(-0.1f, 0.112f, 0.175f);
            const int tramos = 12;
            Vector3 prev = p0;
            for (int i = 1; i <= tramos; i++)
            {
                float t = i / (float)tramos, u = 1f - t;
                Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                Tubo("Manguera_" + i.ToString("00"), prev, p, 0.018f, negro);
                prev = p;
            }
            _boquilla = Tubo("Boquilla", p3, PuntaBoquilla - new Vector3(0f, 0f, 0.012f), 0.024f, negro);
            Tubo("Boquilla_Punta", PuntaBoquilla - new Vector3(0f, 0f, 0.016f), PuntaBoquilla, 0.032f, negro);

            // Mano derecha: guante sobre la palanca, dedos que rodean el asa por debajo, pulgar y antebrazo
            Parte(PrimitiveType.Sphere, "Guante_Palma", new Vector3(0.006f, 0.29f, -0.06f), new Vector3(-12f, 0f, 0f), new Vector3(0.072f, 0.034f, 0.1f), guante);
            Parte(PrimitiveType.Capsule, "Guante_Dorso", new Vector3(0.04f, 0.265f, -0.058f), new Vector3(84f, 0f, 0f), new Vector3(0.026f, 0.05f, 0.05f), guante);
            for (int i = 0; i < 4; i++)
                Parte(PrimitiveType.Capsule, "Guante_Dedo_" + (i + 1), new Vector3(0.008f, 0.236f, -0.022f - i * 0.024f), new Vector3(0f, 0f, 90f),
                    new Vector3(0.02f, 0.034f, 0.02f), guante);
            Parte(PrimitiveType.Capsule, "Guante_Pulgar", new Vector3(-0.034f, 0.282f, -0.012f), new Vector3(70f, 0f, 0f), new Vector3(0.02f, 0.028f, 0.02f), guante);
            Tubo("Guante_Puno", new Vector3(0.02f, 0.3f, -0.1f), new Vector3(0.06f, 0.27f, -0.2f), 0.075f, guante);
            Tubo("Brazo_Derecho", new Vector3(0.06f, 0.27f, -0.2f), new Vector3(0.17f, 0.16f, -0.5f), 0.085f, manga);

            // Mano izquierda sujetando la boquilla
            Parte(PrimitiveType.Sphere, "Guante_Izq_Palma", new Vector3(-0.1f, 0.09f, 0.205f), Vector3.zero, new Vector3(0.05f, 0.032f, 0.075f), guante);
            for (int i = 0; i < 3; i++)
                Parte(PrimitiveType.Capsule, "Guante_Izq_Dedo_" + (i + 1), new Vector3(-0.098f, 0.128f, 0.19f + i * 0.022f), new Vector3(0f, 0f, 90f),
                    new Vector3(0.019f, 0.03f, 0.019f), guante);
            Tubo("Guante_Izq_Puno", new Vector3(-0.11f, 0.075f, 0.18f), new Vector3(-0.16f, 0.02f, 0.08f), 0.07f, guante);
            Tubo("Brazo_Izquierdo", new Vector3(-0.16f, 0.02f, 0.08f), new Vector3(-0.32f, -0.12f, -0.2f), 0.08f, manga);
        }
    }
}
