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

        void Awake() => _jugador = GetComponent<JugadorFPS>();

        void Update()
        {
            Actual = Detectar();
            if (Actual != null && _jugador.ControlHabilitado && _jugador.AccionInteractuar.WasPressedThisFrame())
                Actual.Interactuar(gameObject);
        }

        IInteractable Detectar()
        {
            var cam = _jugador.camara;
            if (cam == null) return null;
            if (!Physics.Raycast(cam.position, cam.forward, out var hit, distancia, capas, QueryTriggerInteraction.Collide)) return null;
            if (hit.collider.transform.IsChildOf(transform)) return null;
            var i = hit.collider.GetComponentInParent<IInteractable>();
            return i != null && i.PuedeInteractuar ? i : null;
        }
    }
}
