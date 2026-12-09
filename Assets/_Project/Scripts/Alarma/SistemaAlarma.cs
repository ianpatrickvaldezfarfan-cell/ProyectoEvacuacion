using System.Collections.Generic;
using FICCT.Core;
using UnityEngine;

namespace FICCT.Alarma
{
    /// <summary>
    /// Vive bajo "Gameplay". Al iniciar busca por nombre en el edificio las sirenas ("Sirena_*" con AudioSource)
    /// y los pulsadores ("Pulsador_*" con hijo "Palanca") y les agrega SirenaAlarma / PulsadorAlarma.
    /// Cada sirena escucha directamente los eventos del GameManager.
    /// </summary>
    public class SistemaAlarma : MonoBehaviour
    {
        readonly List<SirenaAlarma> _sirenas = new List<SirenaAlarma>();
        readonly List<PulsadorAlarma> _pulsadores = new List<PulsadorAlarma>();

        public IReadOnlyList<SirenaAlarma> Sirenas => _sirenas;
        public IReadOnlyList<PulsadorAlarma> Pulsadores => _pulsadores;

        void Start()
        {
            foreach (var t in EdificioFICCT.BuscarPorPrefijo("Sirena_"))
            {
                if (t.GetComponent<AudioSource>() == null) continue;
                var s = t.GetComponent<SirenaAlarma>();
                _sirenas.Add(s != null ? s : t.gameObject.AddComponent<SirenaAlarma>());
            }
            foreach (var t in EdificioFICCT.BuscarPorPrefijo("Pulsador_"))
            {
                if (t.Find("Palanca") == null) continue;
                var p = t.GetComponent<PulsadorAlarma>();
                _pulsadores.Add(p != null ? p : t.gameObject.AddComponent<PulsadorAlarma>());
            }
            Debug.Log($"[SistemaAlarma] {_sirenas.Count} sirenas y {_pulsadores.Count} pulsadores.");
        }

        public SirenaAlarma BuscarSirena(string nombre) => _sirenas.Find(s => s != null && s.name == nombre);
        public PulsadorAlarma BuscarPulsador(string nombre) => _pulsadores.Find(p => p != null && p.name == nombre);
    }
}
