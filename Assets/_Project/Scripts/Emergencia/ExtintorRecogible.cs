using FICCT.Core;
using FICCT.Interaccion;
using FICCT.Jugador;
using UnityEngine;

namespace FICCT.Emergencia
{
    /// <summary>Extintor de pared: con E pasa a la mano del jugador (ExtintorJugador) con la carga completa.</summary>
    public class ExtintorRecogible : MonoBehaviour, IInteractable
    {
        public bool Recogido { get; private set; }
        ExtintorJugador _ext;

        ExtintorJugador Ext
        {
            get
            {
                if (_ext == null)
                {
                    var j = GameObject.FindGameObjectWithTag("Player");
                    _ext = j != null ? j.GetComponent<ExtintorJugador>() : null;
                }
                return _ext;
            }
        }

        public string TextoInteraccion => Ext != null && Ext.Tiene ? "Cambiar por este extintor (carga completa)" : "Recoger extintor";
        public bool PuedeInteractuar => !Recogido && (Ext == null || !Ext.Tiene || Ext.Carga < 0.98f);

        public void Interactuar(GameObject quien)
        {
            if (!PuedeInteractuar || quien == null) return;
            var e = quien.GetComponent<ExtintorJugador>();
            if (e == null) e = quien.AddComponent<ExtintorJugador>();
            _ext = e;
            e.Equipar(1f);
            Recogido = true;
            // Queda el soporte y el cartel; desaparece el cilindro.
            foreach (Transform h in transform)
                if (h.name != "Soporte" && h.name != "Cartel") h.gameObject.SetActive(false);
            GameManager.Instance?.Avisar("Extintor listo: mantén clic izquierdo para usarlo");
        }
    }
}
