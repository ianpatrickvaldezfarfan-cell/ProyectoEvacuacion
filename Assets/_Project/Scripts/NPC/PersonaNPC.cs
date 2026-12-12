using System.Collections.Generic;
using FICCT.Core;
using FICCT.Interaccion;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace FICCT.NPC
{
    public enum RolNPC { Normal, Desorientado, Atrapado, Decano, PersonalOficina } // se guarda por número en la escena: agregar al final

    public enum EstadoNPC
    {
        Rutina,          // caminando hacia un Destino
        Esperando,       // quieto un rato en un Destino
        Reaccionando,    // sonó la alarma: tarda un poco en reaccionar
        Evacuando,       // hacia una salida y luego al punto de encuentro
        Desorientado,    // quieto o dando vueltas; no evacúa solo
        Atrapado,        // en el suelo pidiendo ayuda
        EnShock,         // personal de oficina paralizado: no evacúa hasta que el jugador le habla
        Siguiendo,       // sigue al jugador hasta salir del edificio
        EnPuntoEncuentro
    }

    /// <summary>
    /// Persona del simulacro con NavMeshAgent. Antes de la alarma hace su rutina (Destinos de salas de su piso),
    /// al empezar la emergencia evacúa según su rol:
    ///  · Normal: tarda 'retrasoReaccion' y evacúa por una salida (la más corta casi siempre) y luego al punto de encuentro.
    ///  · Desorientado: no evacúa hasta que el jugador le habla (E); entonces lo sigue hasta salir del edificio.
    ///  · Atrapado: cae al suelo pidiendo ayuda; con E se levanta y sigue al jugador. Al llegar cuenta como "salvada".
    ///  · Decano: igual que un atrapado, en su oficina del P3; da puntos al llegar (GameManager.puntosDecano).
    ///  · PersonalOficina: se queda en shock en su oficina; con E sigue al jugador y da puntos al llegar.
    /// Todo se busca por nombre en el edificio (EdificioFICCT), nada con referencias del Inspector.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class PersonaNPC : MonoBehaviour, IInteractable
    {
        [Header("Configuración (la fija GestorNPCs)")]
        public RolNPC rol = RolNPC.Normal;
        public string salaInicial;
        [Tooltip("Cargo que se muestra en su etiqueta y en la interacción (\"Decano\", \"Secretaria\"...); vacío = sin etiqueta")] public string cargo;
        public float velocidadRutina = 1.3f;
        public float velocidadEvacuacion = 2.2f;
        public float velocidadSiguiendo = 3.6f;
        [Tooltip("El marcador (?, ¡AYUDA!, Te sigue) solo se muestra a menos de esta distancia de la cámara (m)")]
        public float distanciaIndicador = 12f;
        /// <summary>El marcador está activo y lo bastante cerca para verse.</summary>
        public bool IndicadorVisible { get; private set; }
        [Tooltip("Segundos que tarda en reaccionar a la alarma")] public float retrasoReaccion = 2f;
        [Tooltip("Si su salida preferida no sirve: probabilidad de elegir la salida con la ruta más corta (si no, la segunda)")]
        [Range(0, 1)] public float probRutaCorta = 0.7f;
        public Vector2 esperaEnDestino = new Vector2(3f, 9f);
        [Range(0, 1)] public float probCambiarPiso = 0.1f;

        public EstadoNPC Estado { get; private set; } = EstadoNPC.Rutina;
        /// <summary>La salida que esta persona suele usar (la asigna GestorNPCs). Solo la cambia si se bloquea o el fuego le corta el paso.</summary>
        public string SalidaPreferida { get; set; }
        /// <summary>Salida hacia la que evacúa ahora (Salida_Principal / _Lateral / _Emergencia), null si aún no eligió.</summary>
        public string SalidaElegida { get; private set; }
        /// <summary>Salida por la que realmente salió del edificio (null si no salió o ya estaba afuera).</summary>
        public string SalidaUsada { get; private set; }
        public bool Salio { get; private set; }
        public bool Llego { get; private set; }
        public bool Redirigido { get; private set; }
        public bool GuiadoPorJugador { get; private set; }
        public string SalaActual { get; private set; }
        public int DestinosVisitados { get; private set; }
        public NavMeshAgent Agente => _agente;
        /// <summary>Cae herida al empezar la emergencia (atrapados y Decano).</summary>
        public bool EsAtrapable => rol == RolNPC.Atrapado || rol == RolNPC.Decano;
        /// <summary>La etiqueta con el cargo está lo bastante cerca para verse.</summary>
        public bool EtiquetaVisible { get; private set; }
        CategoriaPersona Categoria =>
            rol == RolNPC.Decano ? CategoriaPersona.Decano :
            rol == RolNPC.PersonalOficina ? CategoriaPersona.PersonalOficina :
            rol == RolNPC.Atrapado ? CategoriaPersona.Atrapada :
            rol == RolNPC.Desorientado ? CategoriaPersona.Desorientada : CategoriaPersona.Normal;

        static readonly List<PersonaNPC> _todas = new List<PersonaNPC>();
        public static IReadOnlyList<PersonaNPC> Todas => _todas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() { _todas.Clear(); _bufPuertas = new Collider[48]; }

        static Collider[] _bufPuertas = new Collider[48];

        NavMeshAgent _agente;
        NavMeshObstacle _obstaculo;
        CapsuleCollider _colisor;
        Transform _modelo, _indicador, _etiqueta;
        TMP_Text _textoIndicador;
        Renderer _rendIndicador;
        Light _baliza;
        Camera _cam;
        GameManager _gm;
        Transform _jugador;
        Bounds _huella;
        bool _hayHuella;
        string _piso;
        Vector3 _origen;
        float _timer, _timerPuertas, _timerRuta, _anguloVuelta, _radioVuelta, _fase;
        bool _desorientadoGira;
        bool _suscrito;
        // Vigilancia de la ruta: destino actual y detección de "sin ruta" / atasco.
        Vector3 _objetivo;
        bool _conObjetivo;
        float _timerVigia, _tQuieto, _redirigirEn = -1f;
        // Ruta por tramos (evacuando y siguiendo al jugador): ver CalcularRuta.
        const float LargoTramo = 6f, CambioTramo = 2.5f, PeriodoRuta = 2f;
        readonly List<Vector3> _tramos = new List<Vector3>();
        NavMeshPath _ruta;
        int _tramo;
        bool _rutaCompleta;
        float _tRuta, _parada;
        Vector3 _posVigia;                       // desde dónde se mide el avance para detectar un atasco
        float _tPaso;                            // > 0: no esquiva a nadie, para pasar junto a quien le tapa el camino
        // Salvaguarda: en evacuación sin avanzar de verdad durante 'SegundosSalvaguarda' → salida alcanzable más cercana.
        public const float SegundosSalvaguarda = 20f;
        const float AvanceMinimo = 1.5f;
        Vector3 _posAvance;
        float _tSinAvance;
        public int VecesSalvaguarda { get; private set; }

        // ------------------------------------------------------------------ Ciclo de vida

        void Awake()
        {
            _agente = GetComponent<NavMeshAgent>();
            _obstaculo = GetComponent<NavMeshObstacle>();
            _colisor = GetComponent<CapsuleCollider>();
            _modelo = transform.Find("Modelo");
            _indicador = transform.Find("Indicador");
            if (_indicador != null)
            {
                _textoIndicador = _indicador.GetComponentInChildren<TMP_Text>(true);
                _rendIndicador = _textoIndicador != null ? _textoIndicador.GetComponent<Renderer>() : null;
                _baliza = _indicador.GetComponentInChildren<Light>(true);
            }
            _etiqueta = transform.Find("Etiqueta");
            _fase = Random.value * 10f;
            _timerVigia = Random.value * 0.5f; // desfasa las revisiones de ruta entre personas
        }

        void OnEnable() { if (!_todas.Contains(this)) _todas.Add(this); }
        void OnDisable() => _todas.Remove(this);

        void Start()
        {
            _gm = GameManager.Instance;
            _cam = Camera.main;
            _origen = transform.position;
            _hayHuella = EdificioFICCT.TryHuellaEdificio(out _huella);
            SalaActual = salaInicial;
            _piso = EdificioFICCT.PisoDeSala(salaInicial) ?? "PB";
            var j = GameObject.FindGameObjectWithTag("Player");
            _jugador = j != null ? j.transform : null;

            if (_gm != null)
            {
                _gm.RegistrarPersona(Categoria, _piso);
                _gm.OnEmergenciaIniciada += AlIniciarEmergencia;
                _gm.OnSalidaBloqueada += AlBloqueo;
                _suscrito = true;
            }

            MostrarIndicador(false);
            if (EsAtrapable)
            {
                // Antes de la emergencia está en su sitio (no camina).
                Estado = EstadoNPC.Esperando;
                _timer = float.PositiveInfinity;
                _agente.isStopped = true;
            }
            else
            {
                _agente.speed = velocidadRutina;
                // Empiezan esperando un poco (desfasados) para no salir todos a la vez.
                Estado = EstadoNPC.Esperando;
                _timer = Random.Range(0.5f, esperaEnDestino.y);
            }

            if (_gm != null && _gm.Estado == EstadoSimulacro.Emergencia) AlIniciarEmergencia();
        }

        void OnDestroy()
        {
            if (_suscrito && _gm != null)
            {
                _gm.OnEmergenciaIniciada -= AlIniciarEmergencia;
                _gm.OnSalidaBloqueada -= AlBloqueo;
                _gm.RegistrarEscolta(this, false);
                _gm.RegistrarEnCamino(this, false);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            switch (Estado)
            {
                case EstadoNPC.Rutina:
                    if (Llegado(0.25f))
                    {
                        Estado = EstadoNPC.Esperando;
                        _timer = Random.Range(esperaEnDestino.x, esperaEnDestino.y);
                        DestinosVisitados++;
                    }
                    break;

                case EstadoNPC.Esperando:
                    _timer -= dt;
                    if (_timer <= 0f) SiguienteDestinoRutina();
                    break;

                case EstadoNPC.Reaccionando:
                    _timer -= dt;
                    MirarAlrededor(dt);
                    if (_timer <= 0f) IniciarEvacuacion();
                    break;

                case EstadoNPC.Evacuando:
                    ActualizarEvacuacion(dt);
                    if (Estado == EstadoNPC.Evacuando) { VigilarRuta(dt); VigilarAvance(dt); }
                    break;

                case EstadoNPC.Desorientado:
                    ActualizarDesorientado(dt);
                    break;

                case EstadoNPC.Siguiendo:
                    ActualizarSiguiendo(dt);
                    VigilarRuta(dt);
                    break;
            }

            if (_tPaso > 0f)
            {
                _tPaso -= dt;
                if (_tPaso <= 0f) _agente.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            }
            if (_agente.enabled && _agente.velocity.sqrMagnitude > 0.05f)
            {
                _timerPuertas -= dt;
                if (_timerPuertas <= 0f) { _timerPuertas = 0.3f; AbrirPuertasCercanas(); }
            }
            AnimarModelo();
            AnimarIndicador();
            AnimarEtiqueta();
        }

        // ------------------------------------------------------------------ Rutina

        void SiguienteDestinoRutina()
        {
            if (rol == RolNPC.PersonalOficina)
            {
                // Trabaja en su oficina: no se va a otras salas (así se sabe dónde buscarlo en la emergencia).
                var propio = EdificioFICCT.DestinoAleatorio(salaInicial);
                if (propio == null || !IrA(PuntoCercano(propio.position, 0.3f), velocidadRutina)) { _timer = 1f; return; }
                Estado = EstadoNPC.Rutina;
                return;
            }
            string piso = _piso;
            if (Random.value < probCambiarPiso)
            {
                var pisos = new[] { "PB", "P1", "P2", "P3", "P4" };
                piso = pisos[Random.Range(0, pisos.Length)];
            }
            var salas = EdificioFICCT.SalasConPrefijo(piso + "_");
            if (salas.Count == 0) { _timer = 3f; return; }

            // Una de cada tres veces pasa por el pasillo; las demás entra a otra sala (o se queda en la suya).
            Transform sala = null;
            if (Random.value < 0.33f) sala = EdificioFICCT.BuscarSala(piso + "_Pasillo") ?? EdificioFICCT.BuscarSala(piso + "_Galeria");
            if (sala == null) sala = salas[Random.Range(0, salas.Count)];

            var d = EdificioFICCT.DestinoAleatorio(sala.name);
            if (d == null || !IrA(PuntoCercano(d.position, 0.4f), velocidadRutina))
            {
                _timer = 1f; // reintenta pronto
                return;
            }
            SalaActual = sala.name;
            _piso = piso;
            Estado = EstadoNPC.Rutina;
        }

        // ------------------------------------------------------------------ Emergencia

        void AlIniciarEmergencia()
        {
            switch (rol)
            {
                case RolNPC.Atrapado:
                case RolNPC.Decano:
                    Caer();
                    break;
                case RolNPC.PersonalOficina:
                    Estado = EstadoNPC.EnShock;
                    Detener();
                    MostrarIndicador(true, "¡En shock!", new Color(1f, 0.6f, 0.1f));
                    break;
                case RolNPC.Desorientado:
                    Estado = EstadoNPC.Desorientado;
                    _desorientadoGira = Random.value < 0.5f;
                    _origen = transform.position;
                    _radioVuelta = Random.Range(0.8f, 1.8f);
                    _anguloVuelta = Random.value * 360f;
                    _agente.speed = 0.9f;
                    Detener();
                    MostrarIndicador(true, "?", new Color(1f, 0.85f, 0.1f));
                    break;
                default:
                    Estado = EstadoNPC.Reaccionando;
                    _timer = retrasoReaccion;
                    Detener();
                    break;
            }
        }

        void IniciarEvacuacion()
        {
            Estado = EstadoNPC.Evacuando;
            _agente.speed = velocidadEvacuacion;
            _gm?.RegistrarEnCamino(this, true);
            _posVigia = _posAvance = transform.position;
            _tSinAvance = 0f;
            Salio = Fuera();
            if (Salio) IrAlPuntoEncuentro();
            else
            {
                SalidaElegida = ElegirSalida();
                IrASalida();
            }
        }

        void ActualizarEvacuacion(float dt)
        {
            if (_redirigirEn >= 0f)
            {
                // El derrumbe recorta el NavMesh este mismo frame: se pide la ruta nueva un instante después.
                _redirigirEn -= dt;
                if (_redirigirEn < 0f) IrASalida();
                return;
            }
            if (!Salio)
            {
                if (Fuera() || (_rutaCompleta && (transform.position - _objetivo).sqrMagnitude < 1f))
                {
                    MarcarSalida();
                    IrAlPuntoEncuentro();
                    return;
                }
                // Si no hay ruta completa, comprueba si el fuego le cortó el paso a su salida: solo entonces cambia.
                _timerRuta -= dt;
                if (_timerRuta <= 0f)
                {
                    _timerRuta = 1f;
                    if (!_rutaCompleta)
                    {
                        if (SalidaAlcanzable(SalidaElegida)) CalcularRuta();
                        else
                        {
                            // Solo cambia a una salida a la que SÍ se llega; si el fuego las corta todas, sigue con la
                            // suya (ruta parcial, lo más cerca posible) y vuelve a probar al segundo siguiente.
                            var otra = OtraSalida(SalidaElegida, soloAlcanzable: true);
                            if (otra != null)
                            {
                                Redirigir(otra);
                                IrASalida();
                            }
                        }
                    }
                }
            }
            else
            {
                if (_gm != null && _gm.EnZonaSegura(transform.position)) { Llegar(); return; }
                if ((transform.position - _objetivo).sqrMagnitude < 0.8f * 0.8f) IrAlPuntoEncuentro(); // por si el destino quedó fuera de la zona
            }
        }

        void Llegar()
        {
            if (Llego) return;
            Llego = true;
            Estado = EstadoNPC.EnPuntoEncuentro;
            // Termina de caminar hasta su Destino y se queda ahí.
            if (SalidaUsada == null) SalidaUsada = SalidaElegida; // llegó sin que se detectara el paso por la puerta
            _gm?.NotificarLlegada(this, Categoria, GuiadoPorJugador, SalidaUsada);
            _gm?.RegistrarEscolta(this, false);
            MostrarIndicador(false);
        }

        /// <summary>Salidas no bloqueadas ordenadas por largo de ruta (las inalcanzables al final).</summary>
        List<(string salida, float largo)> SalidasPorDistancia(string excepto = null)
        {
            var r = new List<(string, float)>();
            foreach (var s in EdificioFICCT.Salidas)
            {
                if (s == excepto || SalidaBloqueadaPor(s)) continue;
                var ds = EdificioFICCT.Destinos(s);
                if (ds.Length == 0) continue;
                r.Add((s, LargoRuta(ds[0].position)));
            }
            r.Sort((a, b) => a.Item2.CompareTo(b.Item2));
            return r;
        }

        string ElegirSalida()
        {
            // La de siempre, si no está bloqueada y se puede llegar.
            if (SalidaPreferida != null && !SalidaBloqueadaPor(SalidaPreferida) && SalidaAlcanzable(SalidaPreferida)) return SalidaPreferida;
            var opciones = SalidasPorDistancia();
            if (opciones.Count == 0) return null;
            if (float.IsInfinity(opciones[0].largo)) return opciones[Random.Range(0, opciones.Count)].salida;
            // La más corta casi siempre; a veces la que conoce (la segunda), si es alcanzable.
            if (opciones.Count == 1 || float.IsInfinity(opciones[1].largo) || Random.value < probRutaCorta) return opciones[0].salida;
            return opciones[1].salida;
        }

        void IrASalida()
        {
            _timerRuta = 1.5f;
            if (SalidaElegida == null) { IrAlPuntoEncuentro(); return; }
            var d = EdificioFICCT.DestinoAleatorio(SalidaElegida);
            if (d == null || !IrA(PuntoCercano(d.position, 0.6f), _agente.speed)) IrAlPuntoEncuentro();
        }

        void IrAlPuntoEncuentro()
        {
            var d = EdificioFICCT.DestinoAleatorio(EdificioFICCT.SalaPuntoEncuentro);
            if (d != null) IrA(PuntoCercano(d.position, 0.9f), _agente.speed);
        }

        /// <summary>La salida 'salida' quedó bloqueada: quienes iban hacia ella (y no salieron) usan la otra.</summary>
        void AlBloqueo(string salida)
        {
            if (Estado != EstadoNPC.Evacuando || Salio || SalidaElegida != salida) return;
            var otra = OtraSalida(salida);
            if (otra == null) return;
            Redirigir(otra);
            _redirigirEn = 0.3f;
        }

        /// <summary>Avanza por los tramos de la ruta, la recalcula cada poco (el fuego cambia el NavMesh) y resuelve los atascos.</summary>
        void VigilarRuta(float dt)
        {
            if (!_conObjetivo || !_agente.enabled || _redirigirEn >= 0f) return;
            AvanzarTramo();
            _tRuta -= dt;
            if (_tRuta <= 0f) CalcularRuta();

            _timerVigia -= dt;
            if (_timerVigia > 0f) return;
            _timerVigia = 0.5f;
            // Quieto = no se aleja del mismo punto. Se mide contra un punto fijo y no paso a paso: quien empuja contra otro
            // en un rincón se mueve de un lado a otro sin avanzar.
            float lejos = Mathf.Max(_parada + 0.6f, 1f);
            bool quieto = (transform.position - _objetivo).sqrMagnitude > lejos * lejos && (transform.position - _posVigia).sqrMagnitude < 0.6f * 0.6f;
            if (!quieto) { _tQuieto = 0f; _posVigia = transform.position; return; }
            _tQuieto += 0.5f;
            if (_tQuieto < 3f) return;
            // Atasco: aglomeración en una esquina o alguien quieto en un paso angosto (entre sillas y pared no caben dos), donde
            // otra ruta no sirve. Recalcula y por un momento no esquiva a nadie, para pasar a su lado.
            _tQuieto = 0f;
            Pasar();
            CalcularRuta();
        }

        void Pasar()
        {
            _tPaso = 2.5f;
            _agente.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
        }

        /// <summary>
        /// Salvaguarda: si en evacuación no avanza durante 'SegundosSalvaguarda' (por la causa que sea), vuelve al NavMesh si
        /// quedó fuera y recalcula hacia la salida alcanzable más cercana (o al punto de encuentro si ya salió).
        /// </summary>
        void VigilarAvance(float dt)
        {
            if ((transform.position - _posAvance).sqrMagnitude > AvanceMinimo * AvanceMinimo)
            {
                _posAvance = transform.position;
                _tSinAvance = 0f;
                return;
            }
            _tSinAvance += dt;
            if (_tSinAvance < SegundosSalvaguarda) return;
            _tSinAvance = 0f;
            VecesSalvaguarda++;

            if (Salio) IrAlPuntoEncuentro();
            else
            {
                var opciones = SalidasPorDistancia();
                if (opciones.Count == 0 || float.IsInfinity(opciones[0].largo))
                {
                    Debug.Log($"[PersonaNPC] {name} no avanza y no tiene ninguna salida alcanzable; sigue probando.");
                    return;
                }
                if (opciones[0].salida != SalidaElegida) Redirigir(opciones[0].salida);
                IrASalida();
            }
            Pasar();
            Debug.Log($"[PersonaNPC] {name} no avanzaba: nueva ruta hacia {(Salio ? "el punto de encuentro" : SalidaElegida)}.");
        }

        /// <summary>
        /// Calcula la ruta completa a '_objetivo' y la divide en tramos de 6 m que se le dan al agente uno por uno.
        /// Por qué no se le pide la ruta entera: cuando un fuego recorta el NavMesh, el agente rehace su ruta con una búsqueda
        /// corta; con la salida varios pisos más abajo no la encuentra y camina hasta el punto más cercano en línea recta (la
        /// esquina de un aula justo encima de la salida), diciendo que su ruta está completa. Un tramo corto siempre lo encuentra.
        /// </summary>
        bool CalcularRuta()
        {
            _tRuta = PeriodoRuta;
            // Un fuego nuevo puede dejar a la persona fuera del NavMesh: vuelve al punto transitable más cercano.
            if (!NavMesh.SamplePosition(transform.position, out var h, 1f, _agente.areaMask)
                && !NavMesh.SamplePosition(transform.position, out h, 4f, _agente.areaMask)) { _rutaCompleta = false; return false; }
            if (!_agente.isOnNavMesh || (h.position - transform.position).sqrMagnitude > 1f) _agente.Warp(h.position);

            _ruta ??= new NavMeshPath();
            if (!NavMesh.CalculatePath(h.position, _objetivo, _agente.areaMask, _ruta) || _ruta.status == NavMeshPathStatus.PathInvalid)
            {
                _rutaCompleta = false;
                return false;
            }
            _rutaCompleta = _ruta.status == NavMeshPathStatus.PathComplete;
            _tramos.Clear();
            var esquinas = _ruta.corners;
            float falta = LargoTramo;
            for (int i = 1; i < esquinas.Length; i++)
            {
                Vector3 a = esquinas[i - 1], b = esquinas[i];
                float largo = Vector3.Distance(a, b), hecho = 0f;
                while (largo - hecho > falta)
                {
                    hecho += falta;
                    falta = LargoTramo;
                    var p = Vector3.Lerp(a, b, hecho / largo);
                    if (NavMesh.SamplePosition(p, out var m, 1f, _agente.areaMask)) _tramos.Add(m.position);
                }
                falta -= largo - hecho;
            }
            _tramos.Add(esquinas.Length > 0 ? esquinas[esquinas.Length - 1] : _objetivo);
            _tramo = 0;
            return IrAlTramo();
        }

        bool IrAlTramo()
        {
            bool ultimo = _tramo == _tramos.Count - 1;
            _agente.stoppingDistance = ultimo ? _parada : 0f;
            _agente.isStopped = false;
            return _agente.SetDestination(_tramos[_tramo]);
        }

        /// <summary>Pasa al tramo siguiente un poco antes de llegar, para no frenar.</summary>
        void AvanzarTramo()
        {
            int antes = _tramo;
            while (_tramo < _tramos.Count - 1)
            {
                var d = _tramos[_tramo] - transform.position;
                if (Mathf.Abs(d.y) > 1f || d.x * d.x + d.z * d.z > CambioTramo * CambioTramo) break;
                _tramo++;
            }
            if (_tramo != antes) IrAlTramo();
        }

        // ------------------------------------------------------------------ Desorientado / atrapado / siguiendo

        void ActualizarDesorientado(float dt)
        {
            if (_desorientadoGira)
            {
                if (!_agente.pathPending && _agente.remainingDistance < 0.4f)
                {
                    _anguloVuelta += Random.Range(50f, 80f);
                    float a = _anguloVuelta * Mathf.Deg2Rad;
                    var p = _origen + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * _radioVuelta;
                    if (NavMesh.SamplePosition(p, out var hit, 1f, NavMesh.AllAreas))
                        IrA(hit.position, 0.9f);
                }
            }
            else MirarAlrededor(dt);
        }

        void Caer()
        {
            Estado = EstadoNPC.Atrapado;
            Detener();
            _agente.enabled = false;

            // Se tumba hacia el lado con más espacio libre (para no atravesar paredes).
            float mejorYaw = transform.eulerAngles.y, mejorLibre = -1f;
            for (int i = 0; i < 8; i++)
            {
                float yaw = i * 45f;
                var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float libre = Physics.Raycast(transform.position + Vector3.up * 0.3f, dir, out var h, 2.2f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 2.2f;
                if (libre > mejorLibre + 0.01f) { mejorLibre = libre; mejorYaw = yaw; }
            }
            transform.rotation = Quaternion.Euler(0f, mejorYaw, 0f);

            if (_modelo != null)
            {
                _modelo.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _modelo.localPosition = new Vector3(0f, 0.2f, 0f);
            }
            if (_colisor != null)
            {
                _colisor.direction = 2;
                _colisor.center = new Vector3(0f, 0.3f, 0.85f);
                _colisor.height = 1.9f;
                _colisor.radius = 0.35f;
            }
            if (_obstaculo != null)
            {
                _obstaculo.shape = NavMeshObstacleShape.Box;
                _obstaculo.center = new Vector3(0f, 0.3f, 0.85f);
                _obstaculo.size = new Vector3(0.6f, 0.6f, 1.8f);
                _obstaculo.carving = false;
                _obstaculo.enabled = true;
            }
            MostrarIndicador(true, "¡AYUDA!", new Color(1f, 0.15f, 0.1f));
        }

        void Levantarse()
        {
            if (_obstaculo != null) _obstaculo.enabled = false;
            if (_modelo != null)
            {
                _modelo.localRotation = Quaternion.identity;
                _modelo.localPosition = Vector3.zero;
            }
            if (_colisor != null)
            {
                _colisor.direction = 1;
                _colisor.center = new Vector3(0f, 0.9f, 0f);
                _colisor.height = 1.8f;
                _colisor.radius = 0.3f;
            }
            _agente.enabled = true;
            if (NavMesh.SamplePosition(transform.position, out var hit, 2f, NavMesh.AllAreas)) _agente.Warp(hit.position);
        }

        void ActualizarSiguiendo(float dt)
        {
            if (Fuera() && Estado == EstadoNPC.Siguiendo)
            {
                // Ya fuera del edificio: va solo al punto de encuentro.
                Estado = EstadoNPC.Evacuando;
                MarcarSalida();
                _agente.speed = Mathf.Max(velocidadSiguiendo * 0.85f, 1.5f);
                _agente.stoppingDistance = 0.3f;
                IrAlPuntoEncuentro();
                return;
            }
            if (_jugador == null) return;
            _timerRuta -= dt;
            if (_timerRuta <= 0f)
            {
                _timerRuta = 0.25f;
                if (NavMesh.SamplePosition(_jugador.position, out var hit, 2.5f, NavMesh.AllAreas))
                {
                    _objetivo = hit.position;
                    _conObjetivo = true;
                    _parada = 1.6f;
                    CalcularRuta();
                }
            }
        }

        // ------------------------------------------------------------------ IInteractable

        public string TextoInteraccion =>
            Estado == EstadoNPC.Atrapado ? (rol == RolNPC.Decano ? "Ayudar al Decano a levantarse" : "Ayudar a levantarse") :
            Estado == EstadoNPC.EnShock ? $"Hablar ({cargo}): «¡Calma, sígueme a la salida!»" :
            Estado == EstadoNPC.Desorientado ? "Hablar: «¡Sígueme a la salida!»" : "";

        public bool PuedeInteractuar => Estado == EstadoNPC.Atrapado || Estado == EstadoNPC.Desorientado || Estado == EstadoNPC.EnShock;

        public void Interactuar(GameObject quien)
        {
            if (!PuedeInteractuar) return;
            if (Estado == EstadoNPC.Atrapado) Levantarse();
            _jugador = quien != null ? quien.transform : _jugador;
            GuiadoPorJugador = true;
            Estado = EstadoNPC.Siguiendo;
            _agente.speed = velocidadSiguiendo;
            _agente.stoppingDistance = 1.6f;
            _agente.isStopped = false;
            _timerRuta = 0f;
            _gm?.RegistrarEscolta(this, true);
            _gm?.RegistrarEnCamino(this, true);
            if (rol != RolNPC.Desorientado) MostrarIndicador(true, "Te sigue", new Color(0.3f, 1f, 0.4f));
            else MostrarIndicador(false);
            if (_baliza != null) _baliza.enabled = false;
        }

        // ------------------------------------------------------------------ Utilidades

        bool IrA(Vector3 destino, float velocidad)
        {
            if (!_agente.enabled || !_agente.isOnNavMesh) return false;
            _agente.speed = velocidad;
            _parada = Estado == EstadoNPC.Siguiendo ? 1.6f : 0.3f;
            _objetivo = destino;
            _conObjetivo = true;
            if (Estado == EstadoNPC.Evacuando || Estado == EstadoNPC.Siguiendo) return CalcularRuta();
            _agente.stoppingDistance = _parada;
            _agente.isStopped = false;
            return _agente.SetDestination(destino);
        }

        void Detener()
        {
            _conObjetivo = false;
            if (_agente.enabled && _agente.isOnNavMesh)
            {
                _agente.isStopped = true;
                _agente.ResetPath();
            }
        }

        bool Llegado(float margen)
        {
            if (!_agente.enabled || _agente.pathPending) return false;
            return !_agente.hasPath || _agente.remainingDistance <= _agente.stoppingDistance + margen;
        }

        float LargoRuta(Vector3 destino)
        {
            var ruta = new NavMeshPath();
            if (!_agente.isOnNavMesh || !NavMesh.SamplePosition(transform.position, out var h, 1f, NavMesh.AllAreas)
                || !NavMesh.CalculatePath(h.position, destino, NavMesh.AllAreas, ruta)
                || ruta.status != NavMeshPathStatus.PathComplete) return float.PositiveInfinity;
            float l = 0f;
            var c = ruta.corners;
            for (int i = 1; i < c.Length; i++) l += Vector3.Distance(c[i - 1], c[i]);
            return l;
        }

        static Vector3 PuntoCercano(Vector3 p, float radio)
        {
            var r = Random.insideUnitCircle * radio;
            var q = p + new Vector3(r.x, 0f, r.y);
            return NavMesh.SamplePosition(q, out var hit, 1f, NavMesh.AllAreas) ? hit.position : p;
        }

        /// <summary>La salida no bloqueada más cercana distinta de 's' (null si no hay). Con 'soloAlcanzable', solo una
        /// a la que haya ruta completa ahora mismo.</summary>
        string OtraSalida(string s, bool soloAlcanzable = false)
        {
            var opciones = SalidasPorDistancia(s);
            if (opciones.Count == 0 || (soloAlcanzable && float.IsInfinity(opciones[0].largo))) return null;
            return opciones[0].salida;
        }

        /// <summary>Cambia de salida. Para los resultados cada persona cuenta como redirigida una sola vez.</summary>
        void Redirigir(string otra)
        {
            SalidaElegida = otra;
            if (Redirigido) return;
            Redirigido = true;
            _gm?.NotificarRedireccion();
        }

        bool SalidaBloqueadaPor(string s) => _gm != null && _gm.SalidaBloqueada(s);

        bool SalidaAlcanzable(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            var ds = EdificioFICCT.Destinos(s);
            return ds.Length > 0 && !float.IsInfinity(LargoRuta(ds[0].position));
        }

        /// <summary>Acaba de salir del edificio: anota por qué salida (la más cercana a donde está). Se cuenta en los
        /// resultados al llegar al punto de encuentro (GameManager.NotificarLlegada), una sola vez por persona.</summary>
        void MarcarSalida()
        {
            if (Salio) return;
            Salio = true;
            SalidaUsada = EdificioFICCT.SalidaMasCercana(transform.position) ?? SalidaElegida;
        }

        /// <summary>¿Está fuera del edificio? (fuera de la huella de la PB y a nivel del suelo)</summary>
        public bool Fuera()
        {
            if (!_hayHuella) return false;
            var p = transform.position;
            bool dentroXZ = p.x > _huella.min.x && p.x < _huella.max.x && p.z > _huella.min.z && p.z < _huella.max.z;
            return !dentroXZ && p.y < _huella.max.y + 1.5f;
        }

        void AbrirPuertasCercanas()
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, 1.2f, _bufPuertas, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var puerta = _bufPuertas[i].GetComponentInParent<PuertaInteractiva>();
                if (puerta != null && !puerta.Abierta && puerta.PuedeInteractuar) puerta.Fijar(true);
            }
        }

        void MirarAlrededor(float dt)
        {
            transform.Rotate(0f, Mathf.Sin(Time.time * 1.3f + _fase) * 60f * dt, 0f);
        }

        void AnimarModelo()
        {
            if (_modelo == null || Estado == EstadoNPC.Atrapado) return;
            if (Estado == EstadoNPC.EnShock)
            {
                // Encogido y temblando en el sitio
                _modelo.localPosition = new Vector3(Mathf.Sin(Time.time * 38f + _fase) * 0.008f, 0f, 0f);
                _modelo.localRotation = Quaternion.Euler(9f + Mathf.Sin(Time.time * 2f + _fase) * 2f, 0f, 0f);
                return;
            }
            float v = _agente.enabled ? _agente.velocity.magnitude : 0f;
            float f = Mathf.Clamp01(v / 1.5f);
            float t = Time.time * (4f + v * 2.5f) + _fase;
            _modelo.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(t)) * 0.06f * f, 0f);
            _modelo.localRotation = Quaternion.Euler(f * 4f, 0f, Mathf.Sin(t) * 3f * f);
        }

        void MostrarIndicador(bool visible, string texto = null, Color color = default)
        {
            if (_indicador == null) return;
            _indicador.gameObject.SetActive(visible);
            if (!visible) return;
            if (_textoIndicador != null) { _textoIndicador.text = texto; _textoIndicador.color = color; }
            if (_baliza != null)
            {
                _baliza.enabled = Estado == EstadoNPC.Atrapado;
                _baliza.color = color;
            }
        }

        /// <summary>Etiqueta con el cargo ("Decano"): siempre puesta, se ve a menos de 'distanciaIndicador' (12 m).</summary>
        void AnimarEtiqueta()
        {
            if (_etiqueta == null) return;
            if (_cam == null) _cam = Camera.main;
            bool cerca = _cam != null && (_cam.transform.position - transform.position).sqrMagnitude < distanciaIndicador * distanciaIndicador;
            EtiquetaVisible = cerca;
            if (_etiqueta.gameObject.activeSelf != cerca) _etiqueta.gameObject.SetActive(cerca);
            if (!cerca) return;
            bool caido = Estado == EstadoNPC.Atrapado;
            _etiqueta.position = transform.position + (caido ? transform.forward * 0.85f + Vector3.up * 0.8f : Vector3.up * 2.08f);
            _etiqueta.rotation = Quaternion.LookRotation(_etiqueta.position - _cam.transform.position);
        }

        void AnimarIndicador()
        {
            if (_indicador == null || !_indicador.gameObject.activeSelf) return;
            if (_cam == null) _cam = Camera.main;
            // Solo se ve de cerca (el texto, además, respeta la profundidad: no atraviesa paredes).
            bool cerca = _cam != null && (_cam.transform.position - transform.position).sqrMagnitude < distanciaIndicador * distanciaIndicador;
            IndicadorVisible = cerca;
            if (_rendIndicador != null) _rendIndicador.enabled = cerca;
            if (_baliza != null) _baliza.enabled = cerca && Estado == EstadoNPC.Atrapado;
            if (!cerca) return;
            float alto = (Estado == EstadoNPC.Atrapado ? 1.2f : 2.25f) + (_etiqueta != null ? 0.12f : 0f); // encima de la etiqueta del cargo
            var baseInd = Estado == EstadoNPC.Atrapado ? transform.position + transform.forward * 0.85f : transform.position;
            _indicador.position = baseInd + Vector3.up * (alto + Mathf.Sin(Time.time * 3f + _fase) * 0.06f);
            if (_cam != null) _indicador.rotation = Quaternion.LookRotation(_indicador.position - _cam.transform.position);
            if (Estado == EstadoNPC.Atrapado)
            {
                float pulso = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
                _indicador.localScale = Vector3.one * (1f + 0.15f * pulso);
                if (_baliza != null) _baliza.intensity = 0.5f + 2.5f * pulso;
            }
            else _indicador.localScale = Vector3.one;
        }
    }
}
