using System;
using FICCT.Jugador;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FICCT.Core
{
    public enum EstadoSimulacro { Normal, Emergencia, Finalizado }

    /// <summary>
    /// Estado global del simulacro: Normal → Emergencia → Finalizado.
    /// La emergencia empieza sola a los 'segundosHastaEmergencia' o con F1.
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
                    if (_teclaEmergencia.WasPressedThisFrame() ||
                        (iniciarAutomaticamente && TiempoEnNormal >= segundosHastaEmergencia))
                        IniciarEmergencia();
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

        public void IniciarEmergencia()
        {
            if (Estado != EstadoSimulacro.Normal) return;
            TiempoEvacuacion = 0f;
            CambiarEstado(EstadoSimulacro.Emergencia);
            Debug.Log("[GameManager] ¡Emergencia iniciada!");
            OnEmergenciaIniciada?.Invoke();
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
