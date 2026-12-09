using System;
using FICCT.Jugador;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FICCT.Core
{
    public enum EstadoSimulacro { Normal, Emergencia, Finalizado }

    /// <summary>
    /// Estado global del simulacro: Normal → Emergencia → Finalizado.
    /// La emergencia empieza sola a los 'segundosHastaEmergencia', con F1 o al activar un pulsador manual.
    /// Las sirenas del edificio escuchan OnEmergenciaIniciada / OnEvacuacionFinalizada (el GameManager no toca audio).
    /// La evacuación termina (con éxito) cuando el jugador llega a la zona marcada del punto de encuentro,
    /// o (sin éxito) si se agota 'tiempoLimiteEvacuacion' (0 = sin límite).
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

        /// <summary>(anterior, nuevo)</summary>
        public event Action<EstadoSimulacro, EstadoSimulacro> OnEstadoCambiado;
        public event Action OnEmergenciaIniciada;
        /// <summary>(éxito, tiempo de evacuación en segundos)</summary>
        public event Action<bool, float> OnEvacuacionFinalizada;

        InputAction _teclaEmergencia;
        Transform _jugador;
        Bounds _zonaSegura;
        bool _hayZona;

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
            switch (Estado)
            {
                case EstadoSimulacro.Normal:
                    TiempoEnNormal += Time.deltaTime;
                    if (_teclaEmergencia.WasPressedThisFrame()) IniciarEmergencia("Tecla F1");
                    else if (iniciarAutomaticamente && TiempoEnNormal >= segundosHastaEmergencia) IniciarEmergencia("Temporizador");
                    break;

                case EstadoSimulacro.Emergencia:
                    TiempoEvacuacion += Time.deltaTime;
                    if (_hayZona && _jugador != null && _zonaSegura.Contains(_jugador.position))
                        FinalizarEvacuacion(true);
                    else if (tiempoLimiteEvacuacion > 0f && TiempoEvacuacion >= tiempoLimiteEvacuacion)
                        FinalizarEvacuacion(false);
                    break;
            }
        }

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

        public void FinalizarEvacuacion(bool exito)
        {
            if (Estado != EstadoSimulacro.Emergencia) return;
            EvacuacionExitosa = exito;
            CambiarEstado(EstadoSimulacro.Finalizado);
            Debug.Log($"[GameManager] Evacuación finalizada ({(exito ? "éxito" : "fracaso")}) en {TiempoEvacuacion:0.0} s");
            OnEvacuacionFinalizada?.Invoke(exito, TiempoEvacuacion);
        }

        void CambiarEstado(EstadoSimulacro nuevo)
        {
            var anterior = Estado;
            Estado = nuevo;
            OnEstadoCambiado?.Invoke(anterior, nuevo);
        }
    }
}
