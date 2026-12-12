using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FICCT.Core
{
    /// <summary>
    /// Pantalla completa / ventana en la build. Se crea solo al arrancar (no depende de la escena) y sobrevive a
    /// "Reiniciar".
    ///  · F11 alterna entre pantalla completa (ventana sin bordes a la resolución nativa) y ventana. Alt+Enter también
    ///    funciona: lo hace Unity porque "Allow Fullscreen Switch" está activado en Player Settings.
    ///  · Unity recuerda en el registro de Windows el modo de pantalla de la última ejecución. Para que la PRIMERA
    ///    ejecución abra siempre en pantalla completa (aunque el registro diga "ventana", por ejemplo tras una versión
    ///    anterior), se fuerza una vez y se anota en PlayerPrefs con una clave versionada. Después se respeta lo que
    ///    elija el jugador. Si el juego se lanza con argumentos "-screen-*" no se fuerza nada.
    /// </summary>
    public class ModoPantalla : MonoBehaviour
    {
        /// <summary>Cambiar el sufijo obliga a volver a abrir en pantalla completa una vez (p. ej. en otra versión).</summary>
        public const string ClavePrimeraEjecucion = "FICCT.PantallaCompletaInicial.v1.1";
        /// <summary>Tamaño de la ventana al salir de pantalla completa (se achica si la pantalla es menor).</summary>
        public static readonly Vector2Int TamVentana = new Vector2Int(1280, 720);

        static ModoPantalla _instancia;
        InputAction _alternar;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => _instancia = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Crear()
        {
            if (_instancia != null) return;
            var go = new GameObject("ModoPantalla");
            DontDestroyOnLoad(go);
            _instancia = go.AddComponent<ModoPantalla>();
            PrimeraEjecucion();
        }

        static void PrimeraEjecucion()
        {
#if !UNITY_EDITOR
            bool yaForzada = PlayerPrefs.GetInt(ClavePrimeraEjecucion, 0) == 1;
            bool porArgumentos = Environment.GetCommandLineArgs().Any(a => a.StartsWith("-screen-") || a == "-popupwindow" || a == "-window-mode");
            if (!yaForzada && !porArgumentos)
            {
                PonerPantallaCompleta();
                PlayerPrefs.SetInt(ClavePrimeraEjecucion, 1);
                PlayerPrefs.Save();
            }
            Debug.Log($"[ModoPantalla] Inicio: {Screen.fullScreenMode} {Screen.width}x{Screen.height} (nativa " +
                      $"{Display.main.systemWidth}x{Display.main.systemHeight}); primera ejecución forzada: {!yaForzada && !porArgumentos}" +
                      (porArgumentos ? " (hay argumentos -screen-*)" : ""));
#endif
        }

        public static bool EnPantallaCompleta => Screen.fullScreenMode != FullScreenMode.Windowed;

        /// <summary>Ventana sin bordes a la resolución nativa del monitor.</summary>
        public static void PonerPantallaCompleta()
        {
            var d = Display.main;
            Screen.SetResolution(d.systemWidth, d.systemHeight, FullScreenMode.FullScreenWindow);
        }

        /// <summary>Ventana de 1280x720 (o el 85 % del monitor si es más chico), en 16:9.</summary>
        public static void PonerVentana()
        {
            var d = Display.main;
            int ancho = Mathf.Min(TamVentana.x, Mathf.RoundToInt(d.systemWidth * 0.85f));
            int alto = Mathf.Min(Mathf.RoundToInt(ancho * 9f / 16f), Mathf.RoundToInt(d.systemHeight * 0.85f));
            Screen.SetResolution(ancho, alto, FullScreenMode.Windowed);
        }

        public static void Alternar()
        {
            if (EnPantallaCompleta) PonerVentana();
            else PonerPantallaCompleta();
        }

        void OnEnable()
        {
            _alternar = new InputAction("PantallaCompleta", InputActionType.Button, "<Keyboard>/f11");
            _alternar.performed += _ => Alternar();
            _alternar.Enable();
        }

        void OnDisable()
        {
            _alternar?.Disable();
            _alternar?.Dispose();
            _alternar = null;
        }
    }
}
