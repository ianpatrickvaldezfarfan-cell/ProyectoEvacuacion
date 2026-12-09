using System;
using FICCT.Core;
using UnityEngine;

namespace FICCT.Jugador
{
    /// <summary>
    /// Vida del jugador (barra en el HUD). Humo y fuego llaman a Danar(). Si llega a 0 el jugador cae,
    /// pierde el control y el simulacro termina en FRACASO (GameManager.RegistrarMuerteJugador).
    /// </summary>
    [RequireComponent(typeof(JugadorFPS))]
    public class SaludJugador : MonoBehaviour
    {
        [Min(1)] public float vidaMaxima = 100f;
        [Tooltip("Vida por segundo que se recupera tras 'esperaRegeneracion' s sin recibir daño (0 = no se regenera)")]
        [Min(0)] public float regeneracion = 1f;
        [Min(0)] public float esperaRegeneracion = 6f;

        public float Vida { get; private set; }
        public float Fraccion => Vida / vidaMaxima;
        public bool Muerto { get; private set; }
        public string CausaMuerte { get; private set; }
        /// <summary>Time.time del último daño (para el destello rojo del HUD).</summary>
        public float UltimoDano { get; private set; } = -99f;
        public string UltimaCausa { get; private set; }

        /// <summary>(cantidad, causa)</summary>
        public event Action<float, string> OnDano;
        public event Action<string> OnMuerte;

        JugadorFPS _fps;
        float _animMuerte;
        (Vector3, Quaternion)? _inicioMuerte;

        void Awake()
        {
            _fps = GetComponent<JugadorFPS>();
            Vida = vidaMaxima;
        }

        public void Danar(float cantidad, string causa)
        {
            if (Muerto || cantidad <= 0f) return;
            Vida = Mathf.Max(0f, Vida - cantidad);
            UltimoDano = Time.time;
            UltimaCausa = causa;
            OnDano?.Invoke(cantidad, causa);
            if (Vida <= 0f) Morir(causa);
        }

        public void Curar(float cantidad)
        {
            if (Muerto) return;
            Vida = Mathf.Min(vidaMaxima, Vida + cantidad);
        }

        void Morir(string causa)
        {
            Muerto = true;
            CausaMuerte = causa;
            _animMuerte = 0f;
            _inicioMuerte = null;
            if (_fps != null)
            {
                _fps.ControlHabilitado = false;
                _fps.Inerte = true;
                _fps.LimpiarEntradaExterna();
            }
            Debug.Log("[SaludJugador] El jugador murió por: " + causa);
            OnMuerte?.Invoke(causa);
            GameManager.Instance?.RegistrarMuerteJugador(causa);
        }

        void Update()
        {
            if (Muerto) return;
            if (regeneracion > 0f && Vida < vidaMaxima && Time.time - UltimoDano > esperaRegeneracion)
                Vida = Mathf.Min(vidaMaxima, Vida + regeneracion * Time.deltaTime);
        }

        void LateUpdate()
        {
            // Cae al suelo: la cámara baja y se ladea (se impone cada frame mientras está muerto).
            if (!Muerto || _fps == null || _fps.camara == null) return;
            var c = _fps.camara;
            if (_inicioMuerte == null) _inicioMuerte = (c.localPosition, c.localRotation);
            _animMuerte = Mathf.Min(1f, _animMuerte + Time.deltaTime / 1.2f);
            float k = Mathf.SmoothStep(0f, 1f, _animMuerte);
            var (p0, r0) = _inicioMuerte.Value;
            c.localPosition = Vector3.Lerp(p0, new Vector3(0f, 0.3f, 0f), k);
            c.localRotation = Quaternion.Slerp(r0, Quaternion.Euler(-10f, 0f, 75f), k);
        }
    }
}
