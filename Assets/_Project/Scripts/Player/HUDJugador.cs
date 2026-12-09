using FICCT.Core;
using UnityEngine;

namespace FICCT.Jugador
{
    /// <summary>
    /// HUD mínimo con IMGUI (sin assets): mira, texto "E - ..." al apuntar a algo interactuable,
    /// estado del simulacro y temporizador de evacuación.
    /// </summary>
    public class HUDJugador : MonoBehaviour
    {
        public InteractorJugador interactor;

        [Tooltip("Segundos que se muestra el aviso de salida bloqueada")] public float duracionAviso = 6f;

        GUIStyle _centro, _esquina, _alerta, _sombra, _sombraEsquina, _sombraAlerta, _avisoEstilo, _sombraAviso;
        GameManager _gm;
        string _aviso;
        float _avisoHasta;

        void Awake()
        {
            if (interactor == null) interactor = GetComponent<InteractorJugador>();
        }

        void Start()
        {
            _gm = GameManager.Instance;
            if (_gm != null) _gm.OnSalidaBloqueada += AlBloquearse;
        }

        void OnDestroy()
        {
            if (_gm != null) _gm.OnSalidaBloqueada -= AlBloquearse;
        }

        void AlBloquearse(string salida)
        {
            string nombre = salida == EdificioFICCT.SalidaPrincipal ? "la salida principal"
                : salida == EdificioFICCT.SalidaEmergencia ? "la salida de emergencia" : salida;
            _aviso = $"¡Derrumbe! {char.ToUpper(nombre[0])}{nombre.Substring(1)} está bloqueada";
            _avisoHasta = Time.unscaledTime + duracionAviso;
        }

        void CrearEstilos()
        {
            if (_centro != null) return;
            _centro = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, fontStyle = FontStyle.Bold };
            _centro.normal.textColor = Color.white;
            _sombra = new GUIStyle(_centro);
            _sombra.normal.textColor = new Color(0, 0, 0, 0.75f);
            _esquina = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            _esquina.normal.textColor = Color.white;
            _alerta = new GUIStyle(_esquina) { fontSize = 22 };
            _alerta.normal.textColor = new Color(1f, 0.25f, 0.2f);
            _sombraEsquina = new GUIStyle(_esquina);
            _sombraEsquina.normal.textColor = new Color(0, 0, 0, 0.7f);
            _sombraAlerta = new GUIStyle(_alerta);
            _sombraAlerta.normal.textColor = new Color(0, 0, 0, 0.7f);
            _avisoEstilo = new GUIStyle(_centro) { fontSize = 30 };
            _avisoEstilo.normal.textColor = new Color(1f, 0.55f, 0.1f);
            _sombraAviso = new GUIStyle(_avisoEstilo);
            _sombraAviso.normal.textColor = new Color(0, 0, 0, 0.8f);
        }

        void OnGUI()
        {
            CrearEstilos();
            float w = Screen.width, h = Screen.height;

            // Mira
            Sombreado(new Rect(w / 2f - 10f, h / 2f - 12f, 20f, 24f), "+", _centro);

            // Texto de interacción
            if (interactor != null && interactor.TextoActual != null)
                Sombreado(new Rect(0, h / 2f + 30f, w, 30f), interactor.TextoActual, _centro);

            // Estado del simulacro
            var gm = GameManager.Instance;
            if (gm == null) return;
            string texto;
            GUIStyle estilo = _esquina;
            switch (gm.Estado)
            {
                case EstadoSimulacro.Normal:
                    texto = gm.iniciarAutomaticamente
                        ? $"Simulacro: normal · alarma en {Mathf.CeilToInt(gm.SegundosParaEmergencia)} s (F1 para iniciar)"
                        : "Simulacro: normal (F1 para iniciar)";
                    break;
                case EstadoSimulacro.Emergencia:
                    texto = $"¡EMERGENCIA! Evacúa al punto de encuentro   {Formato(gm.TiempoEvacuacion)}" +
                            (gm.AlarmaActivadaPorJugador ? "   (activaste la alarma)" : "");
                    estilo = _alerta;
                    break;
                default:
                    texto = (gm.EvacuacionExitosa
                        ? $"Evacuación completada en {Formato(gm.TiempoEvacuacion)}"
                        : $"Evacuación fallida ({Formato(gm.TiempoEvacuacion)})") +
                        (gm.AlarmaActivadaPorJugador ? " · Misión extra: activaste la alarma manual" : "");
                    break;
            }
            var r = new Rect(16f, 12f, w - 32f, 32f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), texto, estilo == _alerta ? _sombraAlerta : _sombraEsquina);
            GUI.Label(r, texto, estilo);

            // Conteo de personas
            if (gm.Estado != EstadoSimulacro.Normal && (gm.TotalPersonas > 0 || gm.TotalAtrapadas > 0))
            {
                string conteo = $"Evacuados {gm.Evacuados}/{gm.TotalPersonas}   ·   Salvados {gm.Salvadas}/{gm.TotalAtrapadas}";
                int siguen = gm.Estado == EstadoSimulacro.Emergencia ? gm.EscoltasEnCamino : 0;
                if (siguen > 0) conteo += $"   ·   Te siguen: {siguen}";
                if (gm.Estado == EstadoSimulacro.Finalizado)
                {
                    var res = gm.Resultado;
                    conteo += $"   ·   No llegaron {res.noLlegaron}   ·   Sin rescatar {res.atrapadasSinRescatar}";
                }
                var rc = new Rect(16f, 42f, w - 32f, 28f);
                GUI.Label(new Rect(rc.x + 1, rc.y + 1, rc.width, rc.height), conteo, _sombraEsquina);
                GUI.Label(rc, conteo, _esquina);
            }
            if (gm.Estado == EstadoSimulacro.Emergencia && gm.EsperandoConteo)
                Sombreado(new Rect(0, h * 0.3f, w, 30f),
                    $"Esperando a los que vienen detrás… ({Mathf.CeilToInt(gm.esperaMaximaConteo - gm.SegundosEsperandoConteo)} s)", _centro);

            // Aviso grande (derrumbe)
            if (_aviso != null && Time.unscaledTime < _avisoHasta)
            {
                var ra = new Rect(0, h * 0.2f, w, 40f);
                GUI.Label(new Rect(ra.x + 2, ra.y + 2, ra.width, ra.height), _aviso, _sombraAviso);
                GUI.Label(ra, _aviso, _avisoEstilo);
            }

            if (Cursor.lockState != CursorLockMode.Locked)
                GUI.Label(new Rect(16f, h - 36f, w, 30f), "Cursor libre: haz clic en la vista para volver a controlar", _esquina);
        }

        void Sombreado(Rect r, string t, GUIStyle s)
        {
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), t, _sombra);
            GUI.Label(r, t, s);
        }

        static string Formato(float s) => $"{(int)(s / 60f):00}:{s % 60f:00.0}";
    }
}
