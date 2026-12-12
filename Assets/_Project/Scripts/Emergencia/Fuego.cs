using System;
using System.Collections.Generic;
using FICCT.Core;
using FICCT.Interaccion;
using FICCT.Jugador;
using UnityEngine;
using UnityEngine.AI;

namespace FICCT.Emergencia
{
    /// <summary>
    /// Un foco de fuego (lo crea GestorFuego). Dos tipos:
    ///  · Pequeño: llamas + luz naranja parpadeante + crepitar 3D. Tiene "vida" que baja con el chorro del extintor
    ///    (Rociar); si nadie lo apaga crece y a los 'segundosHastaGrande' pasa a grande.
    ///  · Grande: más alto y ancho, NO se apaga con el extintor, daña al acercarse (GestorFuego) y recorta el NavMesh
    ///    (NavMeshObstacle con carve) para que las personas lo rodeen.
    /// </summary>
    public class Fuego : MonoBehaviour, IAvisoMira
    {
        public string sala;
        [Tooltip("Si nadie lo apaga, pasa a grande al cabo de estos segundos")] public float segundosHastaGrande = 35f;
        public bool crece = true;
        [Tooltip("Los fuegos de propagación generan fuegos nuevos; los sueltos no")] public bool propaga = true;
        [Tooltip("Distancia por el NavMesh desde el origen del incendio (orden de propagación)")] public float distanciaOrigen;
        /// <summary>Humo que echa respecto a un fuego normal (plástico, tóner: más de 1).</summary>
        [System.NonSerialized] public float factorHumo = 1f;
        [Tooltip("Vida que se recupera por segundo cuando no se le echa el chorro")] public float recuperacion = 0.05f;

        public bool EsGrande { get; private set; }
        public bool Apagado { get; private set; }
        /// <summary>Solo fuegos pequeños: 1 = entero, 0 = apagado.</summary>
        public float Vida { get; private set; } = 1f;
        /// <summary>0..1, tamaño visual (pequeño ≈ 0.25-0.55, grande = 1).</summary>
        public float Intensidad { get; private set; } = 0.2f;
        public float Crecimiento => crece ? Mathf.Clamp01(_crecido / Mathf.Max(0.01f, segundosHastaGrande)) : 0f;
        /// <summary>Radio aproximado del fuego en el suelo.</summary>
        public float Radio => Mathf.Lerp(0.2f, 1.25f, Intensidad);

        static readonly List<Fuego> _activos = new List<Fuego>();
        public static IReadOnlyList<Fuego> Activos => _activos;
        public static event Action<Fuego> OnCreado, OnApagado, OnVolvioseGrande;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() { _activos.Clear(); OnCreado = OnApagado = OnVolvioseGrande = null; }

        ParticleSystem _llamas, _humo;
        Light _luz;
        AudioSource _audio;
        CapsuleCollider _col;
        NavMeshObstacle _obs;
        float _crecido, _tRociado = 99f, _ruido, _tApagado;

        public string TextoAviso
        {
            get
            {
                if (Apagado) return null;
                if (EsGrande) return "Fuego demasiado grande: ¡evacúa!";
                var j = GameObject.FindGameObjectWithTag("Player");
                var ext = j != null ? j.GetComponent<ExtintorJugador>() : null;
                return ext != null && ext.Tiene && ext.Carga > 0f
                    ? "Fuego pequeño: mantén clic izquierdo para apagarlo"
                    : "Fuego pequeño: busca un extintor (junto a la escalera)";
            }
        }

        /// <summary>Crea un fuego en 'pos' (a nivel del piso).</summary>
        public static Fuego Crear(Vector3 pos, Transform padre, string nombre, string sala, float hastaGrande, bool propaga, bool crece = true)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            go.transform.position = pos;
            var f = go.AddComponent<Fuego>();
            f.sala = sala;
            f.segundosHastaGrande = hastaGrande;
            f.propaga = propaga;
            f.crece = crece;
            f.Montar();
            return f;
        }

        void Montar()
        {
            _ruido = UnityEngine.Random.value * 100f;

            // Llamas (aditivas)
            _llamas = EfectosVisuales.CrearSistema("Llamas", transform, EfectosVisuales.Fuego, 400);
            var m = _llamas.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.55f, 0.15f));
            m.gravityModifier = -0.15f;
            var sh = _llamas.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 6f;
            sh.rotation = new Vector3(-90f, 0f, 0f); // hacia arriba
            var col = _llamas.colorOverLifetime;
            col.enabled = true;
            col.color = EfectosVisuales.Degradado((0f, new Color(1f, 0.95f, 0.7f, 0f)), (0.12f, new Color(1f, 0.8f, 0.35f, 0.9f)),
                (0.55f, new Color(1f, 0.35f, 0.05f, 0.6f)), (1f, new Color(0.4f, 0.05f, 0.02f, 0f)));
            var sz = _llamas.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.2f)));
            var noise = _llamas.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 1.2f;

            // Humo oscuro que sale del fuego (lo "grande" del humo lo simula GestorHumo)
            _humo = EfectosVisuales.CrearSistema("Humo_Fuego", transform, EfectosVisuales.Humo, 120);
            var mh = _humo.main;
            mh.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
            mh.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            mh.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            mh.startColor = new ParticleSystem.MinMaxGradient(new Color(0.12f, 0.12f, 0.12f, 0.55f), new Color(0.25f, 0.25f, 0.25f, 0.45f));
            var shh = _humo.shape;
            shh.shapeType = ParticleSystemShapeType.Cone;
            shh.angle = 15f;
            shh.rotation = new Vector3(-90f, 0f, 0f);
            _humo.transform.localPosition = Vector3.up * 0.8f;
            var colh = _humo.colorOverLifetime;
            colh.enabled = true;
            colh.color = EfectosVisuales.Degradado((0f, new Color(0.2f, 0.2f, 0.2f, 0f)), (0.2f, new Color(0.2f, 0.2f, 0.2f, 1f)), (1f, new Color(0.35f, 0.35f, 0.35f, 0f)));
            var szh = _humo.sizeOverLifetime;
            szh.enabled = true;
            szh.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.2f));

            // Luz naranja parpadeante
            var luzGo = new GameObject("Luz_Fuego");
            luzGo.transform.SetParent(transform, false);
            luzGo.transform.localPosition = Vector3.up * 0.7f;
            _luz = luzGo.AddComponent<Light>();
            _luz.type = LightType.Point;
            _luz.color = new Color(1f, 0.5f, 0.15f);
            _luz.shadows = LightShadows.None;

            // Crepitar 3D
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.clip = SintetizadorEfectos.Crepitar;
            _audio.loop = true;
            _audio.spatialBlend = 1f;
            _audio.rolloffMode = AudioRolloffMode.Logarithmic;
            _audio.minDistance = 1.5f;
            _audio.maxDistance = 18f;
            _audio.dopplerLevel = 0f;
            _audio.pitch = UnityEngine.Random.Range(0.9f, 1.1f);
            _audio.time = UnityEngine.Random.Range(0f, _audio.clip.length * 0.9f);
            _audio.Play();

            // Trigger para la mira (aviso) y el chorro del extintor
            _col = gameObject.AddComponent<CapsuleCollider>();
            _col.isTrigger = true;

            // Obstáculo del NavMesh: las personas lo rodean
            _obs = gameObject.AddComponent<NavMeshObstacle>();
            _obs.shape = NavMeshObstacleShape.Capsule;
            _obs.carving = true;
            _obs.carveOnlyStationary = true;

            AplicarTamano();
            _llamas.Play();
            _humo.Play();
        }

        void OnEnable() { if (!_activos.Contains(this)) _activos.Add(this); }
        void OnDisable() => _activos.Remove(this);

        void Start()
        {
            GameManager.Instance?.RegistrarFuego();
            OnCreado?.Invoke(this);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Apagado)
            {
                _tApagado += dt;
                if (_luz != null) _luz.intensity = Mathf.MoveTowards(_luz.intensity, 0f, dt * 3f);
                if (_audio != null) _audio.volume = Mathf.MoveTowards(_audio.volume, 0f, dt);
                return;
            }

            _tRociado += dt;
            if (!EsGrande)
            {
                if (_tRociado > 0.8f)
                {
                    Vida = Mathf.MoveTowards(Vida, 1f, recuperacion * dt);
                    if (crece) _crecido += dt;
                }
                if (crece && _crecido >= segundosHastaGrande) HacerGrande();
            }

            float objetivo = EsGrande ? 1f : Mathf.Lerp(0.28f, 0.55f, Crecimiento) * Mathf.Lerp(0.3f, 1f, Vida);
            Intensidad = Mathf.MoveTowards(Intensidad, objetivo, (EsGrande ? 0.35f : 0.6f) * dt);
            AplicarTamano();
        }

        void AplicarTamano()
        {
            float I = Intensidad;
            var m = _llamas.main;
            m.startSize = new ParticleSystem.MinMaxCurve(0.3f + 0.8f * I, 0.6f + 1.4f * I);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.7f + 1.6f * I, 1.3f + 2.6f * I);
            var em = _llamas.emission;
            em.rateOverTime = 20f + 140f * I;
            var sh = _llamas.shape;
            sh.radius = Radio * 0.8f;
            var emh = _humo.emission;
            emh.rateOverTime = 3f + 22f * I;
            var shh = _humo.shape;
            shh.radius = Radio * 0.6f;
            _humo.transform.localPosition = Vector3.up * (0.6f + 2f * I);

            float parpadeo = 0.7f + 0.6f * Mathf.PerlinNoise(_ruido, Time.time * 9f);
            _luz.range = 3.5f + 8f * I;
            _luz.intensity = (1.2f + 4.5f * I) * parpadeo;
            _audio.volume = 0.35f + 0.65f * I;

            float alto = 1f + 2.4f * I;
            _col.radius = Mathf.Max(0.35f, Radio);
            _col.height = Mathf.Max(alto, _col.radius * 2f);
            _col.center = new Vector3(0f, alto / 2f, 0f);
            // Rendimiento: cada cambio del obstáculo (carve) rehace losas del NavMesh y obliga a recalcular las rutas que
            // pasan por ellas; el radio va en pasos de 30 cm y solo se asigna si cambia.
            float radioObs = EsGrande ? 1.3f : Mathf.Max(0.4f, Mathf.Ceil((Radio + 0.1f) / 0.3f) * 0.3f);
            if (!Mathf.Approximately(_obs.radius, radioObs)) _obs.radius = radioObs;
            if (!Mathf.Approximately(_obs.height, 2f)) { _obs.height = 2f; _obs.center = Vector3.up; }
        }

        /// <summary>
        /// El chorro del extintor le quita 'cantidad' de vida. Devuelve true si le afectó (los grandes no se apagan).
        /// </summary>
        public bool Rociar(float cantidad)
        {
            if (Apagado || EsGrande) return false;
            _tRociado = 0f;
            Vida -= cantidad;
            if (Vida <= 0f) Apagar();
            return true;
        }

        public void HacerGrande()
        {
            if (EsGrande || Apagado) return;
            EsGrande = true;
            Vida = 1f;
            OnVolvioseGrande?.Invoke(this);
        }

        public void Apagar()
        {
            if (Apagado) return;
            Apagado = true;
            Vida = 0f;
            _llamas.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            var emh = _humo.emission;
            emh.rateOverTime = 6f; // humea un rato
            var mh = _humo.main;
            mh.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.75f, 0.75f, 0.35f));
            _humo.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            _humo.Play();
            Invoke(nameof(DetenerHumo), 4f);
            _col.enabled = false;
            _obs.enabled = false;
            _activos.Remove(this);
            GameManager.Instance?.RegistrarFuegoApagado();
            OnApagado?.Invoke(this);
        }

        void DetenerHumo() { if (_humo != null) _humo.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
    }
}
