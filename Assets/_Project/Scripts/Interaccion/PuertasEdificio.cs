using System.Collections.Generic;
using FICCT.Core;
using UnityEngine;

namespace FICCT.Interaccion
{
    /// <summary>
    /// Vive bajo "Gameplay". Al iniciar, busca por nombre todas las puertas del edificio ("Puerta_*" con hijo "Hoja")
    /// y les agrega PuertaInteractiva. Así el edificio puede regenerarse sin perder la interacción.
    /// </summary>
    public class PuertasEdificio : MonoBehaviour
    {
        readonly Dictionary<string, PuertaInteractiva> _puertas = new Dictionary<string, PuertaInteractiva>();

        public IReadOnlyDictionary<string, PuertaInteractiva> Puertas => _puertas;

        void Start()
        {
            foreach (var t in EdificioFICCT.BuscarPorPrefijo("Puerta_"))
            {
                if (t.Find("Hoja") == null) continue;
                var p = t.GetComponent<PuertaInteractiva>();
                if (p == null) p = t.gameObject.AddComponent<PuertaInteractiva>();
                _puertas[t.name] = p;
            }
            Debug.Log($"[PuertasEdificio] {_puertas.Count} puertas interactivas.");
        }

        /// <summary>Ej.: Buscar("Puerta_P2_Aula_23").</summary>
        public PuertaInteractiva Buscar(string nombre) => _puertas.TryGetValue(nombre, out var p) ? p : null;
    }
}
