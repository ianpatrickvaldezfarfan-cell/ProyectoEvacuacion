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
        [Tooltip("Hasta dónde se muestran avisos de la mira (p. ej. fuego demasiado grande)")] public float distanciaAviso = 8f;
        public LayerMask capas = ~0;

        public IInteractable Actual { get; private set; }
        public string TextoActual => Actual != null ? "E - " + Actual.TextoInteraccion : null;
        /// <summary>Aviso de lo que hay en la mira (IAvisoMira), sin acción con E. Null si nada.</summary>
        public string AvisoActual { get; private set; }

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
            AvisoActual = null;
            IInteractable encontrado = null;
            int n = Physics.RaycastNonAlloc(cam.position, cam.forward, _hits, Mathf.Max(distancia, distanciaAviso), capas, QueryTriggerInteraction.Collide);
            System.Array.Sort(_hits, 0, n, ComparadorDistancia);
            for (int k = 0; k < n; k++)
            {
                var col = _hits[k].collider;
                if (col.transform.IsChildOf(transform)) continue;
                if (AvisoActual == null)
                {
                    var a = col.GetComponentInParent<IAvisoMira>();
                    var texto = a?.TextoAviso;
                    if (!string.IsNullOrEmpty(texto)) AvisoActual = texto;
                }
                if (encontrado == null && _hits[k].distance <= distancia)
                {
                    var i = col.GetComponentInParent<IInteractable>();
                    if (i != null && i.PuedeInteractuar) encontrado = i;
                }
                if (!col.isTrigger) break; // un sólido tapa lo que hay detrás
            }
            return encontrado;
        }
    }
}
