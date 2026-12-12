using System.Collections.Generic;
using System.Linq;
using FICCT.Core;
using FICCT.Interaccion;
using FICCT.Jugador;
using UnityEngine;

namespace FICCT.Emergencia
{
    /// <summary>
    /// Humo del incendio (va bajo "Gameplay/Humo"). Cada sala del edificio (su hijo "Limites") se divide en celdas
    /// de ~'largoCelda' m con una densidad de humo 0..1. Las celdas se conectan:
    ///  · dentro de una misma sala y entre espacios abiertos contiguos (pasillo, hall, vestíbulo) → libre;
    ///  · a través de puertas "Puerta_*": libre si está abierta, casi nada si está cerrada ('fugaPuertaCerrada');
    ///  · por la escalera entre los halls de pisos consecutivos (sube rápido, baja lento).
    /// Los fuegos activos inyectan humo en su celda y el humo se difunde. En cada celda el humo forma una capa
    /// bajo el techo cuyo espesor crece con la densidad: de pie (ojos dentro de la capa) se pierde vida rápido;
    /// agachado, mucho más lento. Al estar en humo la pantalla se oscurece, hay niebla y el jugador tose.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class GestorHumo : MonoBehaviour
    {
        public static GestorHumo Instance { get; private set; }

        [Header("Simulación")]
        public float largoCelda = 8f;
        [Tooltip("Velocidad de mezcla horizontal (1/s)")] public float difusion = 0.5f;
        [Tooltip("Mezcla hacia el piso de arriba por la escalera (1/s)")] public float subida = 0.6f;
        [Tooltip("Mezcla hacia el piso de abajo por la escalera (1/s)")] public float bajada = 0.12f;
        [Tooltip("Fracción que pasa por una puerta cerrada")] [Range(0, 1)] public float fugaPuertaCerrada = 0.04f;
        [Tooltip("Pérdida por ventilación (densidad/s)")] public float ventilacion = 0.002f;
        [Tooltip("m³ de humo denso por segundo")] public float humoFuegoPequeno = 2.5f;
        public float humoFuegoGrande = 10f;
        public float pasoSimulacion = 0.2f;

        [Header("Efecto en el jugador")]
        [Tooltip("Vida/s con los ojos dentro de la capa de humo denso")] public float danoEnCapa = 14f;
        [Tooltip("Vida/s por estar en una celda con humo (aunque la capa esté arriba)")] public float danoBase = 0.6f;
        [Tooltip("Espesor máximo de la capa (fracción del alto de la sala) con densidad 1")] [Range(0.2f, 1f)] public float espesorMaximo = 0.75f;
        public float densidadNieblaMax = 0.3f;
        public Color colorHumo = new Color(0.3f, 0.3f, 0.31f);
        [Range(0, 1)] public float alfaParticulas = 0.5f;

        public class Celda
        {
            public string sala;
            public int indice;
            public Bounds limites;
            public float volumen, densidad;
            public bool abierta;            // la sala es un espacio abierto (sin puertas propias)
            public ParticleSystem ps;
            public float Suelo => limites.min.y;
            public float Alto => limites.size.y;
            public override string ToString() => $"{sala}#{indice}";
        }

        public class Enlace
        {
            public Celda a, b;
            public bool vertical;           // a abajo, b arriba
            public List<Transform> puertas; // null = abierto
            public float Factor(float fuga)
            {
                if (puertas == null || puertas.Count == 0) return 1f;
                foreach (var t in puertas)
                {
                    var p = t != null ? t.GetComponent<PuertaInteractiva>() : null;
                    if (p == null || p.Abierta) return 1f;
                }
                return fuga;
            }
        }

        readonly List<Celda> _celdas = new List<Celda>();
        readonly List<Enlace> _enlaces = new List<Enlace>();
        public IReadOnlyList<Celda> Celdas => _celdas;
        public IReadOnlyList<Enlace> Enlaces => _enlaces;

        /// <summary>0..1: cuánto humo denso respira el jugador (ojos dentro de la capa).</summary>
        public float ExposicionJugador { get; private set; }
        public float DensidadJugador { get; private set; }
        /// <summary>0..1 para oscurecer la pantalla (HUD).</summary>
        public float Oscurecimiento { get; private set; }
        public Celda CeldaJugador { get; private set; }

        GameManager _gm;
        SaludJugador _salud;
        JugadorFPS _fps;
        AudioSource _tos;
        float _acum, _tTos, _niebla;
        bool _fogOrig; Color _fogColorOrig; float _fogDensOrig; FogMode _fogModeOrig;
        readonly HashSet<Transform> _puertasContraHumo = new HashSet<Transform>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => Instance = null;

        void Awake() => Instance = this;

        void Start()
        {
            _gm = GameManager.Instance;
            var j = GameObject.FindGameObjectWithTag("Player");
            if (j != null)
            {
                _salud = j.GetComponent<SaludJugador>();
                _fps = j.GetComponent<JugadorFPS>();
                var cam = _fps != null && _fps.camara != null ? _fps.camara : j.transform;
                _tos = cam.gameObject.AddComponent<AudioSource>();
                _tos.playOnAwake = false;
                _tos.spatialBlend = 0f;
                _tos.volume = 0.7f;
                _tos.clip = SintetizadorEfectos.Tos;
            }
            _fogOrig = RenderSettings.fog; _fogColorOrig = RenderSettings.fogColor;
            _fogDensOrig = RenderSettings.fogDensity; _fogModeOrig = RenderSettings.fogMode;
            Construir();
            PuertaInteractiva.OnPuertaCambiada += AlCambiarPuerta;
        }

        void OnDestroy()
        {
            PuertaInteractiva.OnPuertaCambiada -= AlCambiarPuerta;
            RenderSettings.fog = _fogOrig; RenderSettings.fogColor = _fogColorOrig;
            RenderSettings.fogDensity = _fogDensOrig; RenderSettings.fogMode = _fogModeOrig;
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ Construcción del grafo

        void Construir()
        {
            _celdas.Clear();
            _enlaces.Clear();
            var puertasDeSala = new Dictionary<string, List<Transform>>();
            foreach (var nombre in EdificioFICCT.NombresSalas.ToList())
            {
                if (EdificioFICCT.PisoDeSala(nombre) == null || nombre.Contains("Balcon")) continue;
                var sala = EdificioFICCT.BuscarSala(nombre);
                var lim = sala != null ? sala.Find("Limites") : null;
                if (lim == null) continue;
                var puertas = new List<Transform>();
                foreach (Transform h in sala)
                    if (h.name.StartsWith("Puerta_") && h.Find("Hoja") != null) puertas.Add(h);
                puertasDeSala[nombre] = puertas;

                var b = new Bounds(lim.position, lim.lossyScale);
                bool ejeX = b.size.x >= b.size.z;
                float largo = ejeX ? b.size.x : b.size.z;
                int n = Mathf.Max(1, Mathf.CeilToInt(largo / largoCelda - 0.15f));
                for (int i = 0; i < n; i++)
                {
                    var size = b.size;
                    var c = b.center;
                    if (ejeX) { size.x = b.size.x / n; c.x = b.min.x + size.x * (i + 0.5f); }
                    else { size.z = b.size.z / n; c.z = b.min.z + size.z * (i + 0.5f); }
                    _celdas.Add(new Celda
                    {
                        sala = nombre, indice = i, limites = new Bounds(c, size),
                        volumen = size.x * size.y * size.z, abierta = puertas.Count == 0
                    });
                }
            }

            // Enlaces horizontales (mismo piso)
            for (int i = 0; i < _celdas.Count; i++)
                for (int k = i + 1; k < _celdas.Count; k++)
                {
                    var a = _celdas[i]; var b = _celdas[k];
                    if (Mathf.Abs(a.Suelo - b.Suelo) > 0.5f) continue;
                    if (!ContactoXZ(a.limites, b.limites, 0.3f)) continue;
                    if (a.sala == b.sala || (a.abierta && b.abierta))
                    {
                        _enlaces.Add(new Enlace { a = a, b = b });
                        continue;
                    }
                    // Puertas (de cualquiera de las dos salas) cuyo centro está en el borde común.
                    var ps = new List<Transform>();
                    foreach (var t in Enumerable.Concat(puertasDeSala[a.sala], puertasDeSala[b.sala]))
                    {
                        var cpu = CentroPuerta(t);
                        if (ContieneXZ(a.limites, cpu, 0.3f) && ContieneXZ(b.limites, cpu, 0.3f)) ps.Add(t);
                    }
                    if (ps.Count > 0) _enlaces.Add(new Enlace { a = a, b = b, puertas = ps });
                }

            // Enlaces verticales por la escalera: en cada piso, la celda de "*_Hall_Escalera" más cercana a la escalera
            // (centro de los tramos "Escalera_*" que genera el builder).
            var puntoEscalera = CentroEscalera();
            float DistEsc(Celda c) => Vector2.Distance(new Vector2(c.limites.center.x, c.limites.center.z), new Vector2(puntoEscalera.x, puntoEscalera.z));
            var halls = _celdas.Where(c => c.sala.EndsWith("_Hall_Escalera"))
                               .GroupBy(c => Mathf.RoundToInt(c.Suelo))
                               .Select(g => g.OrderBy(DistEsc).First())
                               .OrderBy(c => c.Suelo).ToList();
            for (int i = 0; i + 1 < halls.Count; i++)
                _enlaces.Add(new Enlace { a = halls[i], b = halls[i + 1], vertical = true });

            Debug.Log($"[GestorHumo] {_celdas.Count} celdas de humo, {_enlaces.Count} conexiones " +
                      $"({_enlaces.Count(e => e.puertas != null)} por puertas, {_enlaces.Count(e => e.vertical)} por la escalera).");
        }

        /// <summary>Centro (XZ) de la escalera del núcleo, a partir de los renderers del grupo "Escalera".</summary>
        static Vector3 CentroEscalera()
        {
            var raiz = EdificioFICCT.Raiz;
            var esc = raiz != null ? raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Escalera") : null;
            if (esc != null)
            {
                Bounds b = default; bool hay = false;
                foreach (var c in esc.GetComponentsInChildren<Collider>(true))
                {
                    if (!hay) { b = c.bounds; hay = true; } else b.Encapsulate(c.bounds);
                }
                if (hay) return b.center;
            }
            Debug.LogWarning("[GestorHumo] No se encontró la escalera del edificio: el humo no subirá de piso.");
            return Vector3.positiveInfinity;
        }

        static bool ContactoXZ(Bounds a, Bounds b, float m) =>
            a.min.x - m <= b.max.x && b.min.x - m <= a.max.x && a.min.z - m <= b.max.z && b.min.z - m <= a.max.z;

        static bool ContieneXZ(Bounds b, Vector3 p, float m) =>
            p.x >= b.min.x - m && p.x <= b.max.x + m && p.z >= b.min.z - m && p.z <= b.max.z + m;

        /// <summary>Centro del vano de una puerta (pivote + hoja en posición cerrada).</summary>
        static Vector3 CentroPuerta(Transform pivote)
        {
            var hoja = pivote.Find("Hoja");
            var cerrada = pivote.Find("Cerrada");
            var rot = cerrada != null ? cerrada.rotation : pivote.rotation;
            return hoja != null ? pivote.position + rot * hoja.localPosition : pivote.position;
        }

        // ------------------------------------------------------------------ Consultas

        /// <summary>Celda que contiene el punto (la más pequeña si se solapan), o null.</summary>
        public Celda CeldaEn(Vector3 p)
        {
            Celda mejor = null;
            foreach (var c in _celdas)
            {
                var b = c.limites;
                if (p.y < b.min.y - 0.3f || p.y > b.max.y + 0.3f || !ContieneXZ(b, p, 0f)) continue;
                if (mejor == null || c.volumen < mejor.volumen) mejor = c;
            }
            return mejor;
        }

        public float DensidadEn(Vector3 p) => CeldaEn(p)?.densidad ?? 0f;

        public Celda BuscarCelda(string sala, int indice = 0) => _celdas.FirstOrDefault(c => c.sala == sala && c.indice == indice);

        /// <summary>Altura (Y mundial) del borde inferior de la capa de humo de la celda.</summary>
        public float BaseCapa(Celda c) => c.limites.max.y - c.Alto * espesorMaximo * Mathf.Clamp01(c.densidad);

        public void AgregarHumo(Vector3 p, float m3)
        {
            var c = CeldaEn(p);
            if (c != null) c.densidad = Mathf.Min(1f, c.densidad + m3 / c.volumen);
        }

        // ------------------------------------------------------------------ Simulación

        void Update()
        {
            _acum += Time.deltaTime;
            while (_acum >= pasoSimulacion)
            {
                _acum -= pasoSimulacion;
                Simular(pasoSimulacion);
            }
            EfectoJugador(Time.deltaTime);
        }

        void Simular(float dt)
        {
            foreach (var f in Fuego.Activos)
                AgregarHumo(f.transform.position + Vector3.up * 0.5f,
                    (f.EsGrande ? humoFuegoGrande : humoFuegoPequeno * Mathf.Lerp(0.5f, 1f, f.Intensidad)) * f.factorHumo * dt);

            foreach (var e in _enlaces)
            {
                float da = e.a.densidad, db = e.b.densidad;
                if (Mathf.Abs(da - db) < 1e-5f) continue;
                float k = e.vertical ? (da > db ? subida : bajada) : difusion;
                float f = e.Factor(fugaPuertaCerrada);
                float vmin = Mathf.Min(e.a.volumen, e.b.volumen);
                float q = Mathf.Clamp(k * f * dt, 0f, 0.45f) * (da - db) * vmin;
                e.a.densidad = Mathf.Clamp01(da - q / e.a.volumen);
                e.b.densidad = Mathf.Clamp01(db + q / e.b.volumen);
            }

            foreach (var c in _celdas)
            {
                if (c.densidad > 0f) c.densidad = Mathf.Max(0f, c.densidad - ventilacion * dt);
                ActualizarParticulas(c);
            }
        }

        void ActualizarParticulas(Celda c)
        {
            if (c.ps == null)
            {
                if (c.densidad < 0.03f) return;
                c.ps = CrearParticulas(c);
            }
            var b = c.limites;
            float espesor = Mathf.Max(0.3f, b.max.y - BaseCapa(c));
            c.ps.transform.position = new Vector3(b.center.x, b.max.y - espesor / 2f, b.center.z);
            var sh = c.ps.shape;
            sh.scale = new Vector3(Mathf.Max(0.5f, b.size.x - 0.6f), espesor, Mathf.Max(0.5f, b.size.z - 0.6f));
            float area = b.size.x * b.size.z;
            var em = c.ps.emission;
            em.rateOverTime = c.densidad < 0.02f ? 0f : Mathf.Min(40f, area * 0.12f * Mathf.Sqrt(c.densidad));
            var m = c.ps.main;
            var col = colorHumo; col.a = alfaParticulas * Mathf.Clamp01(c.densidad * 1.6f);
            m.startColor = col;
            float tam = Mathf.Lerp(1.2f, 2.6f, Mathf.Clamp01(espesor / 2f));
            m.startSize = new ParticleSystem.MinMaxCurve(tam * 0.7f, tam);
        }

        ParticleSystem CrearParticulas(Celda c)
        {
            var b = c.limites;
            int max = Mathf.Clamp(Mathf.RoundToInt(b.size.x * b.size.z * 0.5f), 30, 220);
            var ps = EfectosVisuales.CrearSistema($"Humo_{c.sala}_{c.indice}", transform, EfectosVisuales.Humo, max);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.2f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = EfectosVisuales.Degradado((0f, new Color(1, 1, 1, 0f)), (0.25f, Color.white), (0.75f, Color.white), (1f, new Color(1, 1, 1, 0f)));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.15f;
            noise.frequency = 0.3f;
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------ Jugador

        void EfectoJugador(float dt)
        {
            if (_fps == null) return;
            var pies = _fps.transform.position;
            var c = CeldaEn(pies + Vector3.up * 0.9f);
            CeldaJugador = c;
            float d = c?.densidad ?? 0f;
            float e = 0f;
            if (c != null && d > 0.01f)
            {
                float ojos = _fps.camara != null ? _fps.camara.position.y : pies.y + 1.6f;
                e = d * Mathf.Clamp01((ojos - BaseCapa(c)) / 0.5f);
            }
            DensidadJugador = d;
            ExposicionJugador = e;

            bool vivo = _salud != null && !_salud.Muerto;
            if (_gm != null && _gm.Estado == EstadoSimulacro.Emergencia && vivo && d > 0.01f)
                _salud.Danar((danoEnCapa * e + danoBase * d) * dt, "humo");

            // Pantalla y niebla
            float objetivoOsc = Mathf.Clamp01(0.8f * e + 0.2f * d);
            Oscurecimiento = Mathf.MoveTowards(Oscurecimiento, objetivoOsc, dt * 1.5f);
            float objetivoNiebla = densidadNieblaMax * Mathf.Clamp01(e + 0.3f * d);
            _niebla = Mathf.MoveTowards(_niebla, objetivoNiebla, dt * 0.4f);
            if (_niebla > 0.001f)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = colorHumo;
                RenderSettings.fogDensity = _niebla;
            }
            else if (RenderSettings.fog != _fogOrig || RenderSettings.fogDensity != _fogDensOrig)
            {
                RenderSettings.fog = _fogOrig; RenderSettings.fogColor = _fogColorOrig;
                RenderSettings.fogDensity = _fogDensOrig; RenderSettings.fogMode = _fogModeOrig;
            }

            // Tos
            _tTos -= dt;
            if (_tos != null && vivo && e > 0.2f && _tTos <= 0f)
            {
                _tos.pitch = Random.Range(0.92f, 1.08f);
                _tos.Play();
                _tTos = Random.Range(1.6f, 3.5f) / Mathf.Lerp(0.8f, 1.6f, e);
            }
        }

        // ------------------------------------------------------------------ Misión: cerrar puertas

        void AlCambiarPuerta(PuertaInteractiva p, bool abierta)
        {
            if (abierta || _gm == null || _gm.Estado != EstadoSimulacro.Emergencia) return;
            foreach (var e in _enlaces)
            {
                if (e.puertas == null || !e.puertas.Contains(p.transform)) continue;
                if (Mathf.Max(e.a.densidad, e.b.densidad) < 0.05f) continue;
                if (_puertasContraHumo.Add(p.transform))
                {
                    _gm.RegistrarPuertaCerradaHumo();
                    _gm.Avisar("Puerta cerrada: frenas el humo");
                }
                return;
            }
        }
    }
}
