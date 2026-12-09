using FICCT.Interaccion;
using UnityEngine;

namespace FICCT.Jugador
{
    /// <summary>
    /// Lanza un rayo desde el centro de la cámara; si apunta a un IInteractable (en el colisor o en un padre)
    /// lo expone en 'Actual' (el HUD muestra "E - ...") y lo activa al pulsar E.
    /// </summary>
    [RequireComponent(typeof(JugadorFPS))]
    public class InteractorJugador : MonoBehaviour
    {
        public float distancia = 2.5f;
        public LayerMask capas = ~0;

        public IInteractable Actual { get; private set; }
        public string TextoActual => Actual != null ? "E - " + Actual.TextoInteraccion : null;

        JugadorFPS _jugador;
        readonly RaycastHit[] _hits = new RaycastHit[16];

        void Awake() => _jugador = GetComponent<JugadorFPS>();

        void Update()
        {
            Actual = Detectar();
            if (Actual != null && _jugador.ControlHabilitado && _jugador.AccionInteractuar.WasPressedThisFrame())
                Actual.Interactuar(gameObject);
        }

        static readonly System.Collections.Generic.IComparer<RaycastHit> ComparadorDistancia =
            System.Collections.Generic.Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        IInteractable Detectar()
        {
            var cam = _jugador.camara;
            if (cam == null) return null;
            // Todos los impactos ordenados: se ignora el propio jugador (al mirar muy abajo el rayo toca su
            // CharacterController) y los triggers que no son interactuables; un sólido no interactuable tapa.
            int n = Physics.RaycastNonAlloc(cam.position, cam.forward, _hits, distancia, capas, QueryTriggerInteraction.Collide);
            System.Array.Sort(_hits, 0, n, ComparadorDistancia);
            for (int k = 0; k < n; k++)
            {
                var col = _hits[k].collider;
                if (col.transform.IsChildOf(transform)) continue;
                var i = col.GetComponentInParent<IInteractable>();
                if (i != null && i.PuedeInteractuar) return i;
                if (!col.isTrigger) return null;
            }
            return null;
        }
    }
}
