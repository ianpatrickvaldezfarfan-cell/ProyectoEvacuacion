using System.Collections.Generic;
using FICCT.Core;
using UnityEngine;

namespace FICCT.Emergencia
{
    /// <summary>
    /// Busca los extintores que genera FICCTBuilder ("Extintor_*" con hijo "Cuerpo") y los hace recogibles con E.
    /// Va bajo "Gameplay/Extintores".
    /// </summary>
    public class SistemaExtintores : MonoBehaviour
    {
        public List<ExtintorRecogible> Extintores { get; } = new List<ExtintorRecogible>();

        void Start()
        {
            foreach (var t in EdificioFICCT.BuscarPorPrefijo("Extintor_"))
            {
                if (t.Find("Cuerpo") == null) continue;
                var e = t.GetComponent<ExtintorRecogible>();
                if (e == null) e = t.gameObject.AddComponent<ExtintorRecogible>();
                Extintores.Add(e);
            }
            if (Extintores.Count == 0)
                Debug.LogWarning("[SistemaExtintores] No hay extintores en el edificio (regenera FICCT_Edificio).", this);
        }
    }
}
