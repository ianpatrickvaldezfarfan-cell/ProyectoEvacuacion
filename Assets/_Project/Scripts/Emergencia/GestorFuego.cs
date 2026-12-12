using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FICCT.Core;
using FICCT.Jugador;
using FICCT.NPC;
using UnityEngine;
using UnityEngine.AI;

namespace FICCT.Emergencia
{
    /// <summary>
    /// Incendio del simulacro (va bajo "Gameplay/Fuego"). Al iniciar la emergencia:
    ///  1. Empieza un fuego en 'salaOrigen' (P4_Lab_43: cortocircuito en las computadoras).
    ///  2. Cada fuego pequeño que nadie apaga crece y pasa a grande ('...HastaGrande').
    ///  3. Cada 'intervaloPropagacion' aparecen fuegos nuevos en los Destinos de las salas y pasillo cercanos,
    ///     en orden de distancia por el NavMesh desde el origen: el laboratorio, el pasillo de P4, la escalera
    ///     y luego P3. El frente solo avanza desde fuegos activos (si los apagas, se detiene).
    ///  4. Aparecen fuegos pequeños sueltos en otros pisos (para usar el extintor).
    ///  5. Zona del Decanato (P3): a su hora se encienden los 'fuegosProgramados' (hall del P3 y oficina del Decano), para
    ///     que el rescate tenga riesgo. Ningún fuego se enciende a menos de 'margenRutaOficinas' de la ruta de las
    ///     personas de esas oficinas a la escalera: siempre pueden salir.
    ///  6. Antes de encender un fuego se comprueba (MapaPaso) que, ya crecido y junto con los demás, no deje sin salida
    ///     ningún puesto del piso ni a nadie que siga ahí: dos fuegos en paredes opuestas cerraban el pasillo.
    /// También aplica el daño por cercanía al fuego sobre el jugador. Todo se busca por nombre de sala.
    /// </summary>
    public class GestorFuego : MonoBehaviour
    {
        [Tooltip("Shader de partículas (referencia para que entre en la build). Lo asigna GameplaySetup.")]
        public Shader shaderParticulas;

        [Header("Origen")]
        public string salaOrigen = "P4_Lab_43";
        [Min(0)] public float retrasoOrigen = 0f;
        [Tooltip("Segundos hasta que el fuego de origen pasa a grande (si nadie lo apaga)")]
        [Min(1)] public float origenHastaGrande = 25f;

        [Header("Propagación")]
        [Tooltip("Pisos por los que se propaga, en orden (los fuegos bajan por la escalera)")]
        public string[] pisosPropagacion = { "P4", "P3" };
        [Tooltip("Segundos tras la emergencia en que empieza a propagarse")] [Min(0)] public float inicioPropagacion = 30f;
        [Min(1)] public float intervaloPropagacion = 15f;
        [Min(1)] public int fuegosPorPropagacion = 2;
        [Min(0)] public int maxFuegosPropagacion = 20;
        [Tooltip("Segundos hasta que un fuego nuevo pasa a grande")] [Min(1)] public float hastaGrande = 35f;
        [Tooltip("Máximo salto (m, por el NavMesh) desde un fuego activo hasta el siguiente")] public float pasoMaximo = 14f;
        public float separacionMinima = 3f;
        [Tooltip("Fuegos máximos por aula/oficina/laboratorio")] public int maxFuegosPorSala = 1;
        [Tooltip("Fuegos máximos por pasillo, hall o vestíbulo")] public int maxFuegosPorPasillo = 4;
        [Tooltip("En cada paso, este número de fuegos va por la ruta hacia la escalera (el resto, a las salas vecinas)")]
        [Min(0)] public int fuegosRumboEscalera = 1;
        [Tooltip("Distancia (m) a la ruta origen→escalera para considerar un punto 'en la ruta'")] public float desvioRuta = 3.5f;
        [Tooltip("Máximo salto (m, por el NavMesh) al bajar por la escalera a otro piso")] public float saltoEscalera = 26f;
        [Tooltip("No se encienden fuegos a menos de esta distancia (m) de los tramos de escalera, para no bloquearla")]
        public float margenEscalera = 2.2f;

        [Header("Fuegos sueltos (en otros pisos, para el extintor)")]
        public List<string> salasFuegosSueltos = new List<string>(FuegosSueltosPorDefecto);
        public static readonly string[] FuegosSueltosPorDefecto = { "PB_Centro_Sistemas", "P1_CPD", "P2_Direccion_Carrera" };
        [Min(0)] public float retrasoSueltos = 6f;
        public bool sueltosCrecen = false;
        [Min(1)] public float sueltosHastaGrande = 120f;

        [System.Serializable]
        public class FuegoProgramado
        {
            public string sala;
            [Tooltip("Segundos tras iniciar la emergencia")] [Min(0)] public float segundos;
            [Tooltip("Segundos hasta que pasa a grande si nadie lo apaga")] [Min(1)] public float hastaGrande = 40f;
            [Tooltip("Aviso en pantalla al encenderse (vacío = ninguno)")] public string aviso = "";
            [Tooltip("Humo respecto a un fuego normal (plástico y tóner: más de 1)")] [Min(0)] public float factorHumo = 1f;
            public FuegoProgramado() { }
            public FuegoProgramado(string sala, float segundos, float hastaGrande, string aviso, float factorHumo = 1f)
            { this.sala = sala; this.segundos = segundos; this.hastaGrande = hastaGrande; this.aviso = aviso; this.factorHumo = factorHumo; }
        }

        [Header("Riesgo en las oficinas del Decanato (P3)")]
        [Tooltip("Fuegos que se encienden a una hora fija, en el punto de la sala más alejado de la ruta de salida de las oficinas")]
        public List<FuegoProgramado> fuegosProgramados = new List<FuegoProgramado>
        {
            new FuegoProgramado("P3_Hall_Escalera", 20f, 45f, "¡El fuego llegó al P3!"),
            new FuegoProgramado("P3_Oficina_Decano", 25f, 25f, "¡Fuego en la oficina del Decano (P3)!", 1.4f),
        };
        [Tooltip("Distancia mínima (m) de cualquier fuego a la ruta oficinas del P3 → escalera (recorte de un fuego grande: 1.3 m)")]
        [Min(0)] public float margenRutaOficinas = 2.4f;

        [Header("Daño al jugador")]
        public float radioDanoGrande = 2.6f;
        public float danoGrande = 35f;          // por segundo, junto al fuego
        public float radioDanoPequeno = 0.9f;
        public float danoPequeno = 12f;

        public List<Fuego> Fuegos { get; } = new List<Fuego>();
        public Fuego Origen { get; private set; }
        public int FuegosPropagados { get; private set; }
        public bool Iniciado { get; private set; }

        class Candidato { public Vector3 pos; public string sala; public float dist; public bool usado, rumbo; }
        readonly List<Candidato> _candidatos = new List<Candidato>();
        readonly List<Vector3[]> _rutasOficinas = new List<Vector3[]>();
        /// <summary>Rutas protegidas: del Decano y el personal de oficinas a la escalera (para las pruebas).</summary>
        public IReadOnlyList<Vector3[]> RutasOficinas => _rutasOficinas;

        readonly Dictionary<string, MapaPaso> _pasos = new Dictionary<string, MapaPaso>(); // por piso
        /// <summary>Fuegos que no se encendieron porque habrían encerrado a alguien (para las pruebas).</summary>
        public int FuegosEvitados { get; private set; }

        GameManager _gm;
        SaludJugador _salud;
        Transform _jugador;
        int _n;

        void Awake()
        {
            if (shaderParticulas != null) EfectosVisuales.ShaderParticulas = shaderParticulas;
        }

        void Start()
        {
            _gm = GameManager.Instance;
            var j = GameObject.FindGameObjectWithTag("Player");
            if (j != null) { _jugador = j.transform; _salud = j.GetComponent<SaludJugador>(); }
            if (_gm == null) { Debug.LogWarning("[GestorFuego] No hay GameManager.", this); return; }
            foreach (var piso in pisosPropagacion)
            {
                var mapa = new MapaPaso(piso);
                if (mapa.Valido) _pasos[piso] = mapa;
                else Debug.LogWarning($"[GestorFuego] Sin mapa de paso para {piso}: no se comprobará si el fuego encierra a alguien.", this);
            }
            _gm.OnEmergenciaIniciada += AlEmpezar;
            if (_gm.Estado == EstadoSimulacro.Emergencia) AlEmpezar();
        }

        void OnDestroy()
        {
            if (_gm != null) _gm.OnEmergenciaIniciada -= AlEmpezar;
        }

        void AlEmpezar()
        {
            if (Iniciado) return;
            Iniciado = true;
            PrepararRutasOficinas(); // antes de que ningún fuego recorte el NavMesh
            StartCoroutine(Incendio());
            foreach (var f in fuegosProgramados) StartCoroutine(EncenderProgramado(f));
            StartCoroutine(FuegosSueltos());
        }

        bool EnEmergencia => _gm != null && _gm.Estado == EstadoSimulacro.Emergencia;

        IEnumerator Incendio()
        {
            if (retrasoOrigen > 0f) yield return new WaitForSeconds(retrasoOrigen);
            var destinos = EdificioFICCT.Destinos(salaOrigen);
            if (destinos.Length == 0) { Debug.LogWarning($"[GestorFuego] Sala de origen '{salaOrigen}' no encontrada.", this); yield break; }

            // Punto de origen: un Destino de la sala (las mesas con computadoras) que no encierre a los demás.
            Vector3 origen = ElegirOrigen(destinos);
            PrepararCandidatos(origen); // antes de que el primer fuego recorte el NavMesh

            Origen = NuevoFuego(origen, salaOrigen, origenHastaGrande, true, true, 0f);
            Debug.Log($"[GestorFuego] ¡Incendio! Cortocircuito en {salaOrigen}.");
            _gm?.Avisar($"¡Incendio en {NombreLegible(salaOrigen)}!");

            float espera = Mathf.Max(0f, inicioPropagacion - retrasoOrigen);
            if (espera > 0f) yield return new WaitForSeconds(espera);
            while (EnEmergencia && FuegosPropagados < maxFuegosPropagacion)
            {
                Propagar();
                yield return new WaitForSeconds(intervaloPropagacion);
            }
        }

        IEnumerator FuegosSueltos()
        {
            if (retrasoSueltos > 0f) yield return new WaitForSeconds(retrasoSueltos);
            foreach (var sala in salasFuegosSueltos)
            {
                if (!EnEmergencia) yield break;
                var d = EdificioFICCT.DestinoAleatorio(sala);
                if (d == null) { Debug.LogWarning($"[GestorFuego] Sala '{sala}' no encontrada para fuego suelto.", this); continue; }
                var p = d.position;
                if (NavMesh.SamplePosition(p, out var hit, 1f, NavMesh.AllAreas)) p = hit.position;
                NuevoFuego(p, sala, sueltosHastaGrande, false, sueltosCrecen, -1f);
                yield return new WaitForSeconds(Random.Range(1f, 4f));
            }
        }

        // ------------------------------------------------------------------ oficinas del Decanato (P3)

        /// <summary>Guarda la ruta de cada persona de las oficinas (Decano y personal, ya quietos) al exterior, solo el tramo de su piso.</summary>
        void PrepararRutasOficinas()
        {
            _rutasOficinas.Clear();
            var meta = EdificioFICCT.Destinos(EdificioFICCT.SalidaEmergencia);
            if (meta.Length == 0 || !NavMesh.SamplePosition(meta[0].position, out var m, 2f, NavMesh.AllAreas)) return;
            var ruta = new NavMeshPath();
            foreach (var p in PersonaNPC.Todas)
            {
                if (p.rol != RolNPC.Decano && p.rol != RolNPC.PersonalOficina) continue;
                if (!NavMesh.SamplePosition(p.transform.position, out var h, 1.5f, NavMesh.AllAreas)) continue;
                if (NavMesh.CalculatePath(h.position, m.position, NavMesh.AllAreas, ruta) && ruta.status == NavMeshPathStatus.PathComplete)
                    _rutasOficinas.Add(ruta.corners);
                else Debug.LogWarning($"[GestorFuego] {p.name} no tiene ruta al exterior.", p);
            }
        }

        /// <summary>¿Un fuego aquí quedaría pegado a una persona, o dejaría sin salida a alguien o a algún puesto de su piso?</summary>
        bool Encierra(Vector3 pos, string sala)
        {
            if (!_pasos.TryGetValue(EdificioFICCT.PisoDeSala(sala) ?? "", out var mapa)) return false;
            var fuegos = Fuegos.Where(f => !f.Apagado).Select(f => f.transform.position).ToList();
            var personas = PersonaNPC.Todas.Where(p => !p.Salio).Select(p => p.transform.position).ToList();
            bool pegado = personas.Any(p => (p - pos).sqrMagnitude < MargenPersona * MargenPersona);
            if (_jugador != null) personas.Add(_jugador.position);
            if (!pegado && !mapa.Encierra(pos, fuegos, personas)) return false;
            FuegosEvitados++;
            return true;
        }

        const float MargenPersona = MapaPaso.RadioFuego + 0.4f; // 2.1 m

        bool EnRutaOficinas(Vector3 p) => _rutasOficinas.Any(r => DistanciaARuta(p, r) < margenRutaOficinas);

        IEnumerator EncenderProgramado(FuegoProgramado f)
        {
            if (f.segundos > 0f) yield return new WaitForSeconds(f.segundos);
            if (!EnEmergencia) yield break;
            // El Destino de la sala más alejado de la ruta de las oficinas, que no esté junto a la escalera ni a otro fuego.
            var tramos = TramosEscalera();
            Vector3? mejor = null;
            float lejos = margenRutaOficinas;
            foreach (var d in EdificioFICCT.Destinos(f.sala))
            {
                if (!NavMesh.SamplePosition(d.position, out var h, 1f, NavMesh.AllAreas) || JuntoAEscalera(h.position, tramos)) continue;
                var pos = EsCirculacion(f.sala) ? ContraLaPared(h.position) : h.position;
                if (Fuegos.Any(o => !o.Apagado && (o.transform.position - pos).sqrMagnitude < separacionMinima * separacionMinima)) continue;
                float dist = _rutasOficinas.Count == 0 ? margenRutaOficinas + 1f : _rutasOficinas.Min(r => DistanciaARuta(pos, r));
                if (dist > lejos && !Encierra(pos, f.sala)) { lejos = dist; mejor = pos; }
            }
            if (mejor == null) { Debug.Log($"[GestorFuego] Fuego programado en {f.sala}: sin un punto seguro (o ya hay fuego ahí)."); yield break; }
            // No propaga: la propagación general sigue dependiendo del frente que baja del P4.
            NuevoFuego(mejor.Value, f.sala, f.hastaGrande, false, true, -1f).factorHumo = f.factorHumo;
            Debug.Log($"[GestorFuego] Fuego en {f.sala} a {lejos:0.0} m de la ruta de las oficinas.");
            if (!string.IsNullOrEmpty(f.aviso)) _gm?.Avisar(f.aviso);
        }

        void PrepararCandidatos(Vector3 origen)
        {
            _candidatos.Clear();
            var tramos = TramosEscalera();
            int excluidos = 0, enOficinas = 0;
            var ruta = new NavMeshPath();
            foreach (var piso in pisosPropagacion)
                foreach (var sala in EdificioFICCT.SalasConPrefijo(piso + "_"))
                {
                    if (sala.name.Contains("Balcon")) continue;
                    foreach (var d in EdificioFICCT.Destinos(sala.name))
                    {
                        if (!NavMesh.SamplePosition(d.position, out var h, 1f, NavMesh.AllAreas)) continue;
                        if (JuntoAEscalera(h.position, tramos)) { excluidos++; continue; }
                        var pos = EsCirculacion(sala.name) ? ContraLaPared(h.position) : h.position;
                        if (EnRutaOficinas(pos)) { enOficinas++; continue; }
                        if (!NavMesh.CalculatePath(origen, pos, NavMesh.AllAreas, ruta) || ruta.status != NavMeshPathStatus.PathComplete) continue;
                        float l = 0f;
                        var c = ruta.corners;
                        for (int i = 1; i < c.Length; i++) l += Vector3.Distance(c[i - 1], c[i]);
                        _candidatos.Add(new Candidato { pos = pos, sala = sala.name, dist = l });
                    }
                }
            _candidatos.Sort((a, b) => a.dist.CompareTo(b.dist));

            // Ruta del frente: del origen al hall de la escalera del último piso (baja por la escalera).
            if (pisosPropagacion.Length < 2) return;
            string hallDestino = pisosPropagacion[pisosPropagacion.Length - 1] + "_Hall_Escalera";
            var meta = _candidatos.FirstOrDefault(c => c.sala == hallDestino);
            if (meta == null) { Debug.LogWarning($"[GestorFuego] Sin ruta hasta {hallDestino}.", this); return; }
            if (!NavMesh.CalculatePath(origen, meta.pos, NavMesh.AllAreas, ruta)) return;
            var esquinas = ruta.corners;
            foreach (var c in _candidatos)
                c.rumbo = c.dist <= meta.dist + 0.1f && DistanciaARuta(c.pos, esquinas) <= desvioRuta;
            Debug.Log($"[GestorFuego] {_candidatos.Count} puntos de propagación ({_candidatos.Count(c => c.rumbo)} en la ruta a {hallDestino}, " +
                      $"{excluidos} descartados junto a la escalera, {enOficinas} en la ruta de las oficinas del P3). Primeros: " +
                      string.Join(", ", _candidatos.Take(10).Select(c => $"{c.sala}({c.dist:0}m{(c.rumbo ? ",R" : "")})")));
        }

        /// <summary>
        /// Elige al azar un Destino de la sala de origen cuyo fuego (ya crecido) no corte la salida de los demás puestos:
        /// entre las filas de mesas de un laboratorio, un fuego junto al pasillo de la fila dejaba encerrados a los del fondo.
        /// Tampoco junto a quien esté ahora en la sala (quedaba atrapado entre el fuego y las mesas).
        /// </summary>
        Vector3 ElegirOrigen(Transform[] destinos)
        {
            const float radioCorte = 1.3f + 0.3f + 0.4f; // radio del recorte del fuego grande + agente + margen
            Vector3? meta = null;
            foreach (var s in EdificioFICCT.Salidas)
            {
                var ds = EdificioFICCT.Destinos(s);
                if (ds.Length > 0) { meta = ds[0].position; break; }
            }
            var puntos = new List<Vector3>();
            foreach (var d in destinos)
                if (NavMesh.SamplePosition(d.position, out var h, 1f, NavMesh.AllAreas)) puntos.Add(h.position);
            if (puntos.Count == 0) return destinos[Random.Range(0, destinos.Length)].position;
            var rutas = new List<Vector3[]>();
            if (meta.HasValue)
            {
                var r = new NavMeshPath();
                foreach (var p in puntos)
                    if (NavMesh.CalculatePath(p, meta.Value, NavMesh.AllAreas, r) && r.status == NavMeshPathStatus.PathComplete)
                        rutas.Add(r.corners);
            }
            Vector3 mejor = puntos[Random.Range(0, puntos.Count)];
            int menos = int.MaxValue;
            foreach (var c in puntos.OrderBy(_ => Random.value))
            {
                int cortadas = rutas.Count(r => Vector3.Distance(r[0], c) > 0.5f && DistanciaARuta(c, r) < radioCorte);
                if (Encierra(c, salaOrigen)) cortadas += 100; // solo si no hay otro sitio
                if (cortadas < menos) { menos = cortadas; mejor = c; }
                if (cortadas == 0) break;
            }
            return mejor;
        }

        static float DistanciaARuta(Vector3 p, Vector3[] esquinas)
        {
            float min = float.MaxValue;
            for (int i = 1; i < esquinas.Length; i++)
            {
                var a = esquinas[i - 1];
                var ab = esquinas[i] - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                min = Mathf.Min(min, Vector3.Distance(p, a + ab * t));
            }
            return esquinas.Length == 1 ? Vector3.Distance(p, esquinas[0]) : min;
        }

        /// <summary>Límites de cada tramo de escalera (grupos "Escalera_*"), para no encender fuegos que la bloqueen.</summary>
        static bool EsCirculacion(string sala) => sala.Contains("Pasillo") || sala.Contains("Hall");

        /// <summary>
        /// Arrima un fuego de pasillo/hall a la pared más cercana sin puertas al lado: en el eje de un pasillo de 3 m, el
        /// recorte del NavMesh de un fuego crecido lo cerraba entero y dejaba aisladas las aulas del fondo.
        /// </summary>
        static Vector3 ContraLaPared(Vector3 p)
        {
            Vector3 mejor = p;
            float mejorD = float.PositiveInfinity;
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                if (!NavMesh.Raycast(p, p + dir * 3f, out var hit, NavMesh.AllAreas) || hit.distance >= mejorD) continue;
                var c = hit.position - dir * 0.1f;
                bool puerta = false;
                foreach (var col in Physics.OverlapSphere(c + Vector3.up, 1.6f, ~0, QueryTriggerInteraction.Collide))
                    if (col.GetComponentInParent<FICCT.Interaccion.PuertaInteractiva>() != null) { puerta = true; break; }
                if (puerta) continue;
                mejor = c;
                mejorD = hit.distance;
            }
            return mejor;
        }

        static List<Bounds> TramosEscalera()
        {
            var lista = new List<Bounds>();
            var raiz = GameObject.Find("Escalera");
            if (raiz == null) return lista;
            foreach (Transform g in raiz.transform)
            {
                bool hay = false;
                var b = new Bounds();
                foreach (var col in g.GetComponentsInChildren<Collider>())
                {
                    if (!hay) { b = col.bounds; hay = true; }
                    else b.Encapsulate(col.bounds);
                }
                if (hay) lista.Add(b);
            }
            return lista;
        }

        bool JuntoAEscalera(Vector3 p, List<Bounds> tramos)
        {
            foreach (var b in tramos)
            {
                if (p.y < b.min.y - 0.6f || p.y > b.max.y + 0.6f) continue;
                float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x);
                float dz = Mathf.Max(b.min.z - p.z, 0f, p.z - b.max.z);
                if (dx * dx + dz * dz < margenEscalera * margenEscalera) return true;
            }
            return false;
        }

        /// <summary>Un paso de propagación: enciende hasta 'fuegosPorPropagacion' fuegos nuevos junto al frente activo.</summary>
        public int Propagar()
        {
            // Primero avanza por la ruta hacia la escalera; luego se extiende a las salas vecinas.
            int creados = Encender(Mathf.Min(fuegosRumboEscalera, fuegosPorPropagacion), true, 1f);
            creados += Encender(fuegosPorPropagacion - creados, false, 1f);
            // Si el frente quedó atascado (p. ej. el origen está lejos de la puerta), se permite un salto mayor.
            if (creados == 0) creados = Encender(1, false, 1.6f);
            return creados;
        }

        int Encender(int cuantos, bool soloRumbo, float factorPaso)
        {
            int creados = 0;
            foreach (var c in _candidatos)
            {
                if (creados >= cuantos || FuegosPropagados >= maxFuegosPropagacion) break;
                if (c.usado || (soloRumbo && !c.rumbo)) continue;
                if (Fuegos.Any(f => (f.transform.position - c.pos).sqrMagnitude < separacionMinima * separacionMinima)
                    || Fuegos.Count(f => f.sala == c.sala) >= MaxEn(c.sala))
                {
                    c.usado = true;
                    continue;
                }
                // Solo avanza desde un fuego activo que propaga y está cerca (en el frente).
                if (!Fuegos.Any(f => !f.Apagado && f.propaga && Alcanza(f, c, factorPaso))) continue;
                c.usado = true;
                if (Encierra(c.pos, c.sala)) continue;
                NuevoFuego(c.pos, c.sala, hastaGrande, true, true, c.dist);
                FuegosPropagados++;
                creados++;
            }
            return creados;
        }

        bool Alcanza(Fuego f, Candidato c, float factorPaso)
        {
            var fp = f.transform.position;
            // Bajar por la escalera a otro piso es un salto más largo (no se encienden fuegos en los tramos).
            float paso = c.dist - f.distanciaOrigen;
            if (Mathf.Abs(fp.y - c.pos.y) > 1.5f)
                return paso >= 0f && paso <= saltoEscalera && Vector3.Distance(fp, c.pos) <= saltoEscalera; // nunca a través de la losa
            float max = pasoMaximo * factorPaso;
            return paso <= max && Vector3.Distance(fp, c.pos) <= max + 3f;
        }

        Fuego NuevoFuego(Vector3 pos, string sala, float hastaGrande, bool propaga, bool crece, float dist)
        {
            var f = Fuego.Crear(pos, transform, $"Fuego_{++_n:00}_{sala}", sala, hastaGrande, propaga, crece);
            f.distanciaOrigen = dist;
            Fuegos.Add(f);
            return f;
        }

        void Update()
        {
            if (!EnEmergencia || _salud == null || _salud.Muerto || _jugador == null) return;
            // Daño por cercanía (mismo piso).
            float dps = 0f;
            var pj = _jugador.position;
            foreach (var f in Fuego.Activos)
            {
                var p = f.transform.position;
                if (Mathf.Abs(pj.y - p.y) > 2f) continue;
                float d = new Vector2(pj.x - p.x, pj.z - p.z).magnitude;
                float radio = f.EsGrande ? radioDanoGrande : Mathf.Max(radioDanoPequeno, f.Radio + 0.4f);
                if (d >= radio) continue;
                float k = 1f - d / radio;
                dps += (f.EsGrande ? danoGrande : danoPequeno) * (0.25f + 0.75f * k);
            }
            if (dps > 0f) _salud.Danar(dps * Time.deltaTime, "fuego");
        }

        int MaxEn(string sala) =>
            sala.Contains("Pasillo") || sala.Contains("Hall") || sala.Contains("Galeria") ? maxFuegosPorPasillo : maxFuegosPorSala;

        static string NombreLegible(string sala)
        {
            var s = sala.Replace('_', ' ');
            return s.Replace("Lab ", "Laboratorio ");
        }
    }
}
