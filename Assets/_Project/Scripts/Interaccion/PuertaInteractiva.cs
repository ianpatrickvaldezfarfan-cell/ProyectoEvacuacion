using System;
using System.Collections;
using UnityEngine;

namespace FICCT.Interaccion
{
    /// <summary>
    /// Abre/cierra una puerta del edificio. Se agrega en tiempo de ejecución (PuertasEdificio) a los pivotes "Puerta_*"
    /// generados por FICCTBuilder: el pivote está en la bisagra y su hijo "Cerrada" guarda la rotación de puerta cerrada.
    /// </summary>
    public class PuertaInteractiva : MonoBehaviour, IInteractable
    {
        public float duracion = 0.45f;

        public bool Abierta { get; private set; } = true;
        public bool EnMovimiento => _anim != null;

        /// <summary>(puerta, abierta)</summary>
        public static event Action<PuertaInteractiva, bool> OnPuertaCambiada;

        // Con "Enter Play Mode Options" sin recarga de dominio los estáticos sobreviven entre sesiones de Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => OnPuertaCambiada = null;

        Quaternion _rotAbierta, _rotCerrada;
        Coroutine _anim;

        /// <summary>Rotaciones de mundo capturadas al iniciar (el marcador "Cerrada" gira con el pivote, no usarlo después).</summary>
        public Quaternion RotacionAbierta => _rotAbierta;
        public Quaternion RotacionCerrada => _rotCerrada;

        public string TextoInteraccion => Abierta ? "Cerrar puerta" : "Abrir puerta";
        public bool PuedeInteractuar => _anim == null;

        void Awake()
        {
            _rotAbierta = transform.rotation;
            var c = transform.Find("Cerrada");
            _rotCerrada = c != null ? c.rotation : _rotAbierta * Quaternion.Euler(0f, 90f, 0f);
        }

        public void Interactuar(GameObject quien) => Fijar(!Abierta);

        public void Fijar(bool abierta, bool instantaneo = false)
        {
            if (abierta == Abierta && _anim == null) return;
            Abierta = abierta;
            if (_anim != null) StopCoroutine(_anim);
            _anim = null;
            var destino = abierta ? _rotAbierta : _rotCerrada;
            if (instantaneo || !isActiveAndEnabled) transform.rotation = destino;
            else _anim = StartCoroutine(Animar(destino));
            OnPuertaCambiada?.Invoke(this, abierta);
        }

        IEnumerator Animar(Quaternion destino)
        {
            var origen = transform.rotation;
            for (float t = 0; t < duracion; t += Time.deltaTime)
            {
                transform.rotation = Quaternion.Slerp(origen, destino, Mathf.SmoothStep(0f, 1f, t / duracion));
                yield return null;
            }
            transform.rotation = destino;
            _anim = null;
        }
    }
}
