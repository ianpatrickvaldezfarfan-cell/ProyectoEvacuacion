using System;
using System.Collections.Generic;
using FICCT.Jugador;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace FICCT.Core
{
    public enum EstadoSimulacro { Normal, Emergencia, Finalizado }

    /// <summary>Qué es cada persona para el conteo y los puntos (la informa PersonaNPC según su rol).</summary>
    public enum CategoriaPersona { Normal, Desorientada, Atrapada, PersonalOficina, Decano }

    /// <summary>Resumen del simulacro para la futura pantalla de resultados (se calcula al finalizar).</summary>
    [Serializable]
    public struct ResultadoSimulacro
    {
        public bool exito;
        public float tiempoEvacuacion;
        public string origenEmergencia;
        public bool alarmaManual;          // misión extra: el jugador activó un pulsador
        public int personas;               // NPCs que podían evacuar por sí mismos (incluye desorientados)
        public int evacuados;              // de esas, cuántas llegaron al punto de encuentro
        public int noLlegaron;             // personas - evacuados
        public int atrapadas;              // personas atrapadas/heridas
        public int salvadas;               // atrapadas que el jugador llevó al punto de encuentro
        public int atrapadasSinRescatar;   // atrapadas - salvadas
        public int desorientadosGuiados;   // desorientados que el jugador guió y llegaron
        public int redirigidos;            // NPCs que cambiaron de salida por la ruta bloqueada
        public List<string> salidasBloqueadas;
        [NonSerialized] public Dictionary<string, int> personasPorSalida;   // evacuados por cada salida (suma = evacuados)
        [NonSerialized] public Dictionary<string, int> rescatadasPorSalida; // atrapadas salvadas por cada salida (suma = salvadas)
        public int fuegosIniciados;        // focos de fuego que llegaron a encenderse
        public int fuegosApagados;         // apagados con el extintor
        public int puertasCerradasHumo;    // misión: puertas cerradas para frenar el humo
        public bool jugadorMurio;
        public bool jugadorLlego;          // el jugador llegó al punto de encuentro
        public int desorientados;          // personas desorientadas en el edificio
        public int minimoSalvadas;         // atrapadas que había que salvar para el éxito
        // Puntos (modificación del docente)
        public bool hayDecano, decanoRescatado;
        public int personalOficina;        // personal de las oficinas del Decanato
        public int personalRescatado;      // cuántos llevó el jugador al punto de encuentro
        public int puntosPorDecano;        // valor de cada rescate (configurable en el GameManager)
        public int puntosPorPersonal;
        public int puntos;                 // total
        public string causaMuerte;         // "humo" / "fuego"
        public string motivoFin;           // texto legible de por qué terminó
    }

    /// <summary>
    /// Estado global del simulacro: Normal → Emergencia → Finalizado.
    /// La emergencia empieza sola a los 'segundosHastaEmergencia', con F1 o al activar un pulsador manual.
    /// Las sirenas del edificio escuchan OnEmergenciaIniciada / OnEvacuacionFinalizada (el GameManager no toca audio).
    /// La evacuación termina cuando el jugador llega a la zona marcada del punto de encuentro —esperando un poco a
    /// quienes lo siguen o siguen en camino—, si muere o si se agota 'tiempoLimiteEvacuacion'.
    /// Criterio de ÉXITO: jugador vivo + llegó al punto de encuentro + salvó al menos 'minimoSalvadas' personas atrapadas.
    /// También lleva la cuenta de personas (NPCs) y los PUNTOS para la pantalla de resultados: rescatar al Decano y al
    /// personal de sus oficinas suma 'puntosDecano' / 'puntosPersonalOficina' cuando llegan guiados por el jugador.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Inicio de la emergencia")]
        public bool iniciarAutomaticamente = true;
        [Min(0)] public float segundosHastaEmergencia = 60f;

        [Header("Evacuación")]
        [Tooltip("0 = sin límite")] [Min(0)] public float tiempoLimiteEvacuacion = 0f;
        [Tooltip("Cuando el jugador llega al punto de encuentro, segundos máximos que se espera a quienes lo siguen " +
                 "o aún están en camino antes de cerrar el conteo.")]
        [Min(0)] public float esperaMaximaConteo = 15f;
        [Tooltip("Espera máxima si en camino viene alguien a quien el jugador rescató: un herido del P3 o P4 camina más lento " +
                 "que el jugador y no debe perderse (ni sus puntos) por llegar unos segundos después.")]
        [Min(0)] public float esperaMaximaEscoltas = 45f;
        [Tooltip("Personas atrapadas que el jugador debe llevar al punto de encuentro para que el simulacro sea un éxito " +
                 "(se limita al total de atrapadas).")]
        [Min(0)] public int minimoSalvadas = 2;

        [Header("Puntos (al llegar al punto de encuentro guiados por el jugador)")]
        [Tooltip("Puntos por rescatar al Decano")] [Min(0)] public int puntosDecano = 100;
        [Tooltip("Puntos por cada persona de las oficinas del Decanato (Vicedecano, secretaría)")] [Min(0)] public int puntosPersonalOficina = 10;

        public EstadoSimulacro Estado { get; private set; } = EstadoSimulacro.Normal;
        public float TiempoEnNormal { get; private set; }
        /// <summary>Segundos desde que empezó la emergencia (se congela al finalizar).</summary>
        public float TiempoEvacuacion { get; private set; }
        public bool EvacuacionExitosa { get; private set; }
        public float SegundosParaEmergencia => Mathf.Max(0f, segundosHastaEmergencia - TiempoEnNormal);
        /// <summary>Qué inició la emergencia: "Temporizador", "Tecla F1", "Pulsador_P2"...</summary>
        public string OrigenEmergencia { get; private set; }
        /// <summary>Misión extra: el jugador activó un pulsador manual antes de que empezara la emergencia.</summary>
        public bool AlarmaActivadaPorJugador { get; private set; }
        /// <summary>Pausa la lógica del simulacro (pantallas de inicio / resultados).</summary>
        public bool Pausado { get; set; }
        /// <summary>El jugador llegó a la zona del punto de encuentro (antes de finalizar).</summary>
        public bool JugadorLlego { get; private set; }
        /// <summary>Atrapadas que hay que salvar para el éxito (minimoSalvadas limitado al total).</summary>
        public int SalvadasRequeridas => Mathf.Min(minimoSalvadas, TotalAtrapadas);

        // --- Conteo de personas ---
        public int TotalPersonas { get; private set; }
        public int TotalAtrapadas { get; private set; }
        public int TotalDesorientados { get; private set; }
        public int Evacuados { get; private set; }
        public int Salvadas { get; private set; }
        public int DesorientadosGuiados { get; private set; }
        public int Redirigidos { get; private set; }
        /// <summary>Personas que siguen al jugador en este momento.</summary>
        public int EscoltasEnCamino { get { Limpiar(_escoltas); return _escoltas.Count; } }
        /// <summary>Personas evacuando que aún no llegaron (incluye escoltas).</summary>
        public int PersonasEnCamino { get { Limpiar(_enCamino); return _enCamino.Count; } }
        /// <summary>El jugador ya está en el punto de encuentro y se espera a los demás.</summary>
        public bool EsperandoConteo { get; private set; }
        public float SegundosEsperandoConteo => _esperaConteo;
        /// <summary>Segundos que se espera en el punto de encuentro: más si aún viene alguien a quien rescató el jugador.</summary>
        public float EsperaConteoActual => EscoltasEnCamino > 0 ? Mathf.Max(esperaMaximaConteo, esperaMaximaEscoltas) : esperaMaximaConteo;

        // --- Decano, personal de oficinas y puntos ---
        public int Puntos { get; private set; }
        public bool HayDecano { get; private set; }
        public bool DecanoRescatado { get; private set; }
        /// <summary>Piso donde está el Decano ("P3"), para los objetivos.</summary>
        public string PisoDecano { get; private set; } = "P3";
        public int TotalPersonalOficina { get; private set; }
        public int PersonalOficinaRescatado { get; private set; }
        /// <summary>Time.unscaledTime de los últimos puntos ganados (-∞ si ninguno).</summary>
        public float MomentoUltimosPuntos { get; private set; } = float.NegativeInfinity;
        public IReadOnlyCollection<string> SalidasBloqueadas => _bloqueadas;
        public ResultadoSimulacro Resultado { get; private set; }

        // --- Fuego, humo y jugador ---
        public int FuegosIniciados { get; private set; }
        public int FuegosApagados { get; private set; }
        public int PuertasCerradasHumo { get; private set; }
        public bool JugadorMurio { get; private set; }
        public string CausaMuerte { get; private set; }
        public string MotivoFin { get; private set; }

        /// <summary>(anterior, nuevo)</summary>
        public event Action<EstadoSimulacro, EstadoSimulacro> OnEstadoCambiado;
        public event Action OnEmergenciaIniciada;
        /// <summary>(éxito, tiempo de evacuación en segundos)</summary>
        public event Action<bool, float> OnEvacuacionFinalizada;
        /// <summary>Nombre de la salida bloqueada (p. ej. "Salida_Principal").</summary>
        public event Action<string> OnSalidaBloqueada;
        /// <summary>Una persona llegó al punto de encuentro (true = era una persona atrapada, salvada).</summary>
        public event Action<bool> OnPersonaLlego;
        /// <summary>(puntos ganados, motivo): "+100 Decano rescatado".</summary>
        public event Action<int, string> OnPuntos;
        /// <summary>Mensaje corto para mostrar en pantalla (HUD): "¡Incendio en ...!", "Puerta cerrada: frenas el humo"...</summary>
        public event Action<string> OnAviso;

        InputAction _teclaEmergencia;
        Transform _jugador;
        Bounds _zonaSegura;
        bool _hayZona;
        float _esperaConteo;
        readonly HashSet<Object> _escoltas = new HashSet<Object>();
        readonly HashSet<Object> _enCamino = new HashSet<Object>();
        readonly HashSet<string> _bloqueadas = new HashSet<string>();

        // Compatible con "Enter Play Mode Options" sin recarga de dominio.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => Instance = null;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[GameManager] Ya existe otro GameManager; se destruye el duplicado.", this);
                Destroy(this);
                return;
            }
            Instance = this;
            _teclaEmergencia = new InputAction("IniciarEmergencia", InputActionType.Button, "<Keyboard>/f1");
        }

        void OnEnable() => _teclaEmergencia?.Enable();
        void OnDisable() => _teclaEmergencia?.Disable();

        void OnDestroy()
        {
            _teclaEmergencia?.Dispose();
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            var j = FindAnyObjectByType<JugadorFPS>();
            _jugador = j != null ? j.transform : null;
            _hayZona = EdificioFICCT.TryZonaPuntoEncuentro(out _zonaSegura);
            if (!_hayZona) Debug.LogWarning("[GameManager] No se encontró la zona del punto de encuentro en " + EdificioFICCT.NombreRaiz);
        }

        void Update()
        {
            if (Pausado) return;
            switch (Estado)
            {
                case EstadoSimulacro.Normal:
                    TiempoEnNormal += Time.deltaTime;
                    if (_teclaEmergencia.WasPressedThisFrame()) IniciarEmergencia("Tecla F1");
                    else if (iniciarAutomaticamente && TiempoEnNormal >= segundosHastaEmergencia) IniciarEmergencia("Temporizador");
                    break;

                case EstadoSimulacro.Emergencia:
                    TiempoEvacuacion += Time.deltaTime;
                    if (JugadorEnZona())
                    {
                        // Espera a quienes lo siguen / siguen en camino (con un máximo) antes de cerrar el conteo.
                        EsperandoConteo = PersonasEnCamino > 0 || EscoltasEnCamino > 0;
                        if (EsperandoConteo) _esperaConteo += Time.deltaTime;
                        if (!EsperandoConteo || _esperaConteo >= EsperaConteoActual) FinalizarPorLlegada();
                    }
                    else
                    {
                        EsperandoConteo = false;
                        _esperaConteo = 0f;
                    }
                    if (Estado == EstadoSimulacro.Emergencia && tiempoLimiteEvacuacion > 0f && TiempoEvacuacion >= tiempoLimiteEvacuacion)
                        FinalizarEvacuacion(false);
                    break;
            }
        }

        public bool JugadorEnZona() => _hayZona && _jugador != null && _zonaSegura.Contains(_jugador.position);

        /// <summary>¿Está este punto dentro de la zona marcada del punto de encuentro?</summary>
        public bool EnZonaSegura(Vector3 p) => _hayZona && _zonaSegura.Contains(p);

        public void IniciarEmergencia(string origen = "Manual")
        {
            if (Estado != EstadoSimulacro.Normal) return;
            TiempoEvacuacion = 0f;
            OrigenEmergencia = origen;
            CambiarEstado(EstadoSimulacro.Emergencia);
            Debug.Log("[GameManager] ¡Emergencia iniciada! Origen: " + origen);
            OnEmergenciaIniciada?.Invoke();
        }

        /// <summary>Llamado por un pulsador manual. Devuelve true si con esto empezó la emergencia.</summary>
        public bool ActivarAlarmaManual(string pulsador)
        {
            if (Estado != EstadoSimulacro.Normal) return false;
            AlarmaActivadaPorJugador = true;
            IniciarEmergencia(pulsador);
            return true;
        }

        /// <summary>El jugador está en el punto de encuentro y se cerró el conteo: éxito si salvó a las necesarias.</summary>
        void FinalizarPorLlegada()
        {
            JugadorLlego = true;
            int req = SalvadasRequeridas;
            bool exito = !JugadorMurio && Salvadas >= req;
            if (TotalAtrapadas == 0) MotivoFin = "Llegaste al punto de encuentro";
            else if (exito) MotivoFin = $"Llegaste al punto de encuentro y salvaste a {Salvadas} de {TotalAtrapadas} personas atrapadas";
            else MotivoFin = $"Llegaste al punto de encuentro, pero solo salvaste a {Salvadas} de {TotalAtrapadas} personas atrapadas " +
                             $"(hacían falta {req})";
            FinalizarEvacuacion(exito);
        }

        public void FinalizarEvacuacion(bool exito)
        {
            if (Estado != EstadoSimulacro.Emergencia) return;
            EvacuacionExitosa = exito;
            EsperandoConteo = false;
            if (string.IsNullOrEmpty(MotivoFin))
                MotivoFin = exito ? "Llegaste al punto de encuentro" : "Se agotó el tiempo de evacuación";
            Resultado = CalcularResultado();
            CambiarEstado(EstadoSimulacro.Finalizado);
            var r = Resultado;
            Debug.Log($"[GameManager] Evacuación finalizada ({(exito ? "éxito" : "fracaso")}) en {TiempoEvacuacion:0.0} s · " +
                      $"evacuados {r.evacuados}/{r.personas} (no llegaron {r.noLlegaron}) · salvadas {r.salvadas}/{r.atrapadas} · " +
                      $"desorientados guiados {r.desorientadosGuiados} · redirigidos {r.redirigidos} · fuegos apagados {r.fuegosApagados}/{r.fuegosIniciados} · " +
                      $"puertas contra humo {r.puertasCerradasHumo} · puntos {r.puntos} (Decano {(r.decanoRescatado ? "sí" : "no")}, " +
                      $"personal {r.personalRescatado}/{r.personalOficina}) · {r.motivoFin}");
            OnEvacuacionFinalizada?.Invoke(exito, TiempoEvacuacion);
        }

        // ------------------------------------------------------------------ Personas

        /// <summary>Atrapada/herida que hay que rescatar (el Decano es una de ellas).</summary>
        static bool EsAtrapada(CategoriaPersona c) => c == CategoriaPersona.Atrapada || c == CategoriaPersona.Decano;

        /// <summary>Cada NPC se registra al aparecer, con su categoría y el piso donde está.</summary>
        public void RegistrarPersona(CategoriaPersona categoria, string piso = null)
        {
            if (EsAtrapada(categoria)) TotalAtrapadas++;
            else TotalPersonas++;
            switch (categoria)
            {
                case CategoriaPersona.Desorientada: TotalDesorientados++; break;
                case CategoriaPersona.PersonalOficina: TotalPersonalOficina++; break;
                case CategoriaPersona.Decano:
                    HayDecano = true;
                    if (!string.IsNullOrEmpty(piso)) PisoDecano = piso;
                    break;
            }
        }

        /// <summary>Un NPC llegó al punto de encuentro. Tras finalizar ya no cuenta.</summary>
        /// La salida por la que salió se cuenta aquí, a la vez que Evacuados/Salvadas: cada persona una sola vez y
        /// la suma por salida coincide siempre con esos totales.
        public void NotificarLlegada(Object quien, CategoriaPersona categoria, bool guiadoPorJugador, string salida = null)
        {
            bool atrapada = EsAtrapada(categoria);
            _escoltas.Remove(quien);
            _enCamino.Remove(quien);
            if (Estado == EstadoSimulacro.Finalizado) return;
            if (atrapada) Salvadas++;
            else
            {
                Evacuados++;
                if (guiadoPorJugador && categoria == CategoriaPersona.Desorientada) DesorientadosGuiados++;
            }
            if (!string.IsNullOrEmpty(salida))
            {
                var uso = atrapada ? _rescatadasSalidas : _usoSalidas;
                uso.TryGetValue(salida, out int n);
                uso[salida] = n + 1;
            }
            if (guiadoPorJugador) PuntuarRescate(categoria);
            OnPersonaLlego?.Invoke(atrapada);
        }

        /// <summary>Puntos por quien llegó guiado por el jugador (cada persona llega una sola vez).</summary>
        void PuntuarRescate(CategoriaPersona categoria)
        {
            switch (categoria)
            {
                case CategoriaPersona.Decano:
                    DecanoRescatado = true;
                    SumarPuntos(puntosDecano, "Decano rescatado");
                    break;
                case CategoriaPersona.PersonalOficina:
                    PersonalOficinaRescatado++;
                    SumarPuntos(puntosPersonalOficina, "Personal de oficina rescatado");
                    break;
            }
        }

        void SumarPuntos(int n, string motivo)
        {
            Puntos += n;
            MomentoUltimosPuntos = Time.unscaledTime;
            Debug.Log($"[GameManager] +{n} puntos: {motivo} (total {Puntos})");
            OnPuntos?.Invoke(n, motivo);
        }

        /// <summary>Un NPC cambió de salida porque la suya quedó bloqueada.</summary>
        public void NotificarRedireccion() { if (Estado == EstadoSimulacro.Emergencia) Redirigidos++; }

        readonly Dictionary<string, int> _usoSalidas = new Dictionary<string, int>();
        readonly Dictionary<string, int> _rescatadasSalidas = new Dictionary<string, int>();

        /// <summary>Personas evacuadas (no atrapadas) por cada salida; se cuentan al llegar al punto de encuentro.</summary>
        public IReadOnlyDictionary<string, int> PersonasPorSalida => _usoSalidas;
        /// <summary>Personas atrapadas que el jugador salvó, por la salida que usaron.</summary>
        public IReadOnlyDictionary<string, int> RescatadasPorSalida => _rescatadasSalidas;

        /// <summary>Marca/desmarca a un NPC que sigue al jugador.</summary>
        public void RegistrarEscolta(Object quien, bool activa)
        {
            if (activa) _escoltas.Add(quien); else _escoltas.Remove(quien);
        }

        /// <summary>Marca/desmarca a un NPC que está evacuando y aún no llegó.</summary>
        public void RegistrarEnCamino(Object quien, bool enCamino)
        {
            if (enCamino) _enCamino.Add(quien); else _enCamino.Remove(quien);
        }

        /// <summary>Una salida queda bloqueada (derrumbe). Avisa a quienes escuchan OnSalidaBloqueada.</summary>
        public void BloquearSalida(string salida)
        {
            if (!_bloqueadas.Add(salida)) return;
            Debug.Log("[GameManager] ¡Salida bloqueada!: " + salida);
            OnSalidaBloqueada?.Invoke(salida);
        }

        public bool SalidaBloqueada(string salida) => _bloqueadas.Contains(salida);

        // ------------------------------------------------------------------ Fuego, humo, jugador

        public void Avisar(string texto) => OnAviso?.Invoke(texto);

        public void RegistrarFuego() { if (Estado != EstadoSimulacro.Finalizado) FuegosIniciados++; }

        public void RegistrarFuegoApagado() { if (Estado != EstadoSimulacro.Finalizado) FuegosApagados++; }

        public void RegistrarPuertaCerradaHumo() { if (Estado == EstadoSimulacro.Emergencia) PuertasCerradasHumo++; }

        /// <summary>La vida del jugador llegó a 0: el simulacro termina en fracaso.</summary>
        public void RegistrarMuerteJugador(string causa)
        {
            if (Estado != EstadoSimulacro.Emergencia || JugadorMurio) return;
            JugadorMurio = true;
            CausaMuerte = causa;
            MotivoFin = causa == "humo" ? "Moriste por inhalar humo" : causa == "fuego" ? "Moriste por las llamas" : "Moriste (" + causa + ")";
            FinalizarEvacuacion(false);
        }

        ResultadoSimulacro CalcularResultado() => new ResultadoSimulacro
        {
            exito = EvacuacionExitosa,
            tiempoEvacuacion = TiempoEvacuacion,
            origenEmergencia = OrigenEmergencia,
            alarmaManual = AlarmaActivadaPorJugador,
            personas = TotalPersonas,
            evacuados = Evacuados,
            noLlegaron = Mathf.Max(0, TotalPersonas - Evacuados),
            atrapadas = TotalAtrapadas,
            salvadas = Salvadas,
            atrapadasSinRescatar = Mathf.Max(0, TotalAtrapadas - Salvadas),
            desorientadosGuiados = DesorientadosGuiados,
            redirigidos = Redirigidos,
            salidasBloqueadas = new List<string>(_bloqueadas),
            personasPorSalida = new Dictionary<string, int>(_usoSalidas),
            rescatadasPorSalida = new Dictionary<string, int>(_rescatadasSalidas),
            fuegosIniciados = FuegosIniciados,
            fuegosApagados = FuegosApagados,
            puertasCerradasHumo = PuertasCerradasHumo,
            jugadorMurio = JugadorMurio,
            jugadorLlego = JugadorLlego,
            desorientados = TotalDesorientados,
            minimoSalvadas = SalvadasRequeridas,
            hayDecano = HayDecano,
            decanoRescatado = DecanoRescatado,
            personalOficina = TotalPersonalOficina,
            personalRescatado = PersonalOficinaRescatado,
            puntosPorDecano = puntosDecano,
            puntosPorPersonal = puntosPersonalOficina,
            puntos = Puntos,
            causaMuerte = CausaMuerte,
            motivoFin = MotivoFin,
        };

        static void Limpiar(HashSet<Object> s) => s.RemoveWhere(o => o == null);

        void CambiarEstado(EstadoSimulacro nuevo)
        {
            var anterior = Estado;
            Estado = nuevo;
            OnEstadoCambiado?.Invoke(anterior, nuevo);
        }
    }
}
