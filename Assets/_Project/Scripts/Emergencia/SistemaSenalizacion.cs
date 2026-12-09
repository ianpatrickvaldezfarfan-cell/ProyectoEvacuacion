using System.Collections.Generic;
using FICCT.Core;
using UnityEngine;

namespace FICCT.Emergencia
{
    /// <summary>
    /// Busca las señales "Senal_Salida_*" que genera FICCTBuilder y les agrega SenalSalida, indicando a qué salida
    /// guían (las de la salida principal se ponen en rojo cuando el derrumbe la bloquea). Va bajo "Gameplay/Senalizacion".
    /// </summary>
    public class SistemaSenalizacion : MonoBehaviour
    {
        [Tooltip("Señales que guían a la salida principal (pasan a Bloqueada con el derrumbe): la de la puerta y las dos del hall de PB")]
        public List<string> senalesSalidaPrincipal = new List<string> { "Senal_Salida_Principal", "Senal_Salida_Hall", "Senal_Salida_Hall_Pasillo" };
        [Tooltip("Señales que guían a la salida de emergencia")]
        public List<string> senalesSalidaEmergencia = new List<string> { "Senal_Salida_Emergencia", "Senal_Salida_Pasillo_Emergencia" };

        public List<SenalSalida> Senales { get; } = new List<SenalSalida>();

        void Awake()
        {
            foreach (var t in EdificioFICCT.BuscarPorPrefijo("Senal_Salida_"))
            {
                var s = t.GetComponent<SenalSalida>();
                if (s == null) s = t.gameObject.AddComponent<SenalSalida>();
                if (senalesSalidaPrincipal.Contains(t.name)) s.salida = EdificioFICCT.SalidaPrincipal;
                else if (senalesSalidaEmergencia.Contains(t.name)) s.salida = EdificioFICCT.SalidaEmergencia;
                else s.salida = "";
                Senales.Add(s);
            }
            if (Senales.Count == 0)
                Debug.LogWarning("[SistemaSenalizacion] No hay señales de salida en el edificio (regenera FICCT_Edificio).", this);
        }
    }
}
