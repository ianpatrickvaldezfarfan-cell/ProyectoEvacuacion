using FICCT.Core;
using UnityEngine;

namespace FICCT.Emergencia
{
    /// <summary>
    /// Señal luminosa de SALIDA. Cambia la propiedad "Estado" del Shader Graph SenalSalida con un
    /// MaterialPropertyBlock (sin crear copias del material):
    ///   Normal (0) antes de la alarma → brillo fijo verde;
    ///   Emergencia (1) al iniciarla → verde brillante con parpadeo suave;
    ///   Bloqueada (2) si su salida se bloquea (derrumbe) → rojo con parpadeo rápido.
    /// La agrega SistemaSenalizacion a cada "Senal_Salida_*" del edificio.
    /// </summary>
    public class SenalSalida : MonoBehaviour
    {
        public enum EstadoSenal { Normal = 0, Emergencia = 1, Bloqueada = 2 }

        [Tooltip("Salida a la que guía esta señal (p. ej. Salida_Principal). Si se bloquea, la señal pasa a Bloqueada.")]
        public string salida = EdificioFICCT.SalidaPrincipal;

        public EstadoSenal Estado { get; private set; } = EstadoSenal.Normal;
        public Renderer Panel => _panel;

        static readonly int IdEstado = Shader.PropertyToID("_Estado");
        Renderer _panel;
        MaterialPropertyBlock _mpb;
        GameManager _gm;

        void Awake()
        {
            var t = transform.Find("Panel");
            _panel = t != null ? t.GetComponent<Renderer>() : GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
            Aplicar();
        }

        void Start()
        {
            _gm = GameManager.Instance;
            if (_gm == null) return;
            _gm.OnEmergenciaIniciada += AlIniciarEmergencia;
            _gm.OnSalidaBloqueada += AlBloquearse;
            if (_gm.SalidaBloqueada(salida)) Fijar(EstadoSenal.Bloqueada);
            else if (_gm.Estado == EstadoSimulacro.Emergencia) Fijar(EstadoSenal.Emergencia);
        }

        void OnDestroy()
        {
            if (_gm == null) return;
            _gm.OnEmergenciaIniciada -= AlIniciarEmergencia;
            _gm.OnSalidaBloqueada -= AlBloquearse;
        }

        void AlIniciarEmergencia()
        {
            if (Estado == EstadoSenal.Normal) Fijar(EstadoSenal.Emergencia);
        }

        void AlBloquearse(string s)
        {
            if (s == salida) Fijar(EstadoSenal.Bloqueada);
        }

        public void Fijar(EstadoSenal e)
        {
            Estado = e;
            Aplicar();
        }

        void Aplicar()
        {
            if (_panel == null) return;
            _panel.GetPropertyBlock(_mpb);
            _mpb.SetFloat(IdEstado, (float)Estado);
            _panel.SetPropertyBlock(_mpb);
        }

        /// <summary>Valor de "Estado" que tiene el renderer ahora mismo (para pruebas).</summary>
        public float EstadoEnRenderer()
        {
            if (_panel == null) return -1f;
            _panel.GetPropertyBlock(_mpb);
            return _mpb.GetFloat(IdEstado);
        }
    }
}
