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

            var rojo = new Color(0.78f, 0.06f, 0.05f);
            var negro = new Color(0.07f, 0.07f, 0.08f);
            var piel = new Color(0.87f, 0.67f, 0.51f);
            Parte(PrimitiveType.Cylinder, "Cuerpo", new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(0.12f, 0.17f, 0.12f), rojo);
            Parte(PrimitiveType.Cylinder, "Cabezal", new Vector3(0f, 0.19f, 0f), Vector3.zero, new Vector3(0.05f, 0.025f, 0.05f), negro);
            Parte(PrimitiveType.Cube, "Palanca", new Vector3(0f, 0.225f, -0.02f), new Vector3(-12f, 0f, 0f), new Vector3(0.03f, 0.015f, 0.12f), negro);
            _boquilla = Parte(PrimitiveType.Cylinder, "Boquilla", new Vector3(0f, 0.2f, 0.07f), new Vector3(90f, 0f, 0f), new Vector3(0.03f, 0.06f, 0.03f), negro);
            Parte(PrimitiveType.Cube, "Mano", new Vector3(0f, 0.25f, -0.03f), new Vector3(10f, 0f, 0f), new Vector3(0.09f, 0.06f, 0.12f), piel);

            // Chorro (partículas blancas) en la punta de la boquilla
            var punta = new GameObject("Punta").transform;
            punta.SetParent(_modelo, false);
            punta.localPosition = new Vector3(0f, 0.2f, 0.14f);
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
            r.sharedMaterial = EfectosVisuales.Lit;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", color);
            mpb.SetColor("_Color", color);
            r.SetPropertyBlock(mpb);
            return go.transform;
        }
    }
}
