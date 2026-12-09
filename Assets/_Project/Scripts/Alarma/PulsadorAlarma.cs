using System;
using System.Collections;
using FICCT.Core;
using FICCT.Interaccion;
using UnityEngine;

namespace FICCT.Alarma
{
    /// <summary>
    /// Pulsador manual de alarma ("Pulsador_*", generado por FICCTBuilder). Con E baja la palanca y avisa al
    /// GameManager: si la emergencia aún no había empezado, empieza en ese momento (misión extra).
    /// </summary>
    public class PulsadorAlarma : MonoBehaviour, IInteractable
    {
        public float anguloPalanca = 70f;
        public float duracion = 0.15f;

        public bool Activado { get; private set; }

        /// <summary>(pulsador, inició la emergencia)</summary>
        public static event Action<PulsadorAlarma, bool> OnPulsadorActivado;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => OnPulsadorActivado = null;

        Transform _palanca;

        void Awake() => _palanca = transform.Find("Palanca");

        public string TextoInteraccion => "Activar alarma";

        public bool PuedeInteractuar =>
            !Activado && (GameManager.Instance == null || GameManager.Instance.Estado != EstadoSimulacro.Finalizado);

        public void Interactuar(GameObject quien)
        {
            if (!PuedeInteractuar) return;
            Activado = true;
            if (_palanca != null) StartCoroutine(BajarPalanca());
            bool inicio = GameManager.Instance != null && GameManager.Instance.ActivarAlarmaManual(name);
            Debug.Log($"[PulsadorAlarma] {name} activado{(inicio ? " → emergencia iniciada" : "")}");
            OnPulsadorActivado?.Invoke(this, inicio);
        }

        IEnumerator BajarPalanca()
        {
            var r0 = _palanca.localRotation;
            var r1 = r0 * Quaternion.Euler(anguloPalanca, 0f, 0f);
            for (float t = 0; t < duracion; t += Time.deltaTime)
            {
                _palanca.localRotation = Quaternion.Slerp(r0, r1, t / duracion);
                yield return null;
            }
            _palanca.localRotation = r1;
        }
    }
}
