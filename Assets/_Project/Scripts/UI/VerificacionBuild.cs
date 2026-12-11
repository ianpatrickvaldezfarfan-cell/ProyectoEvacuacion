using System;
using System.Collections;
using FICCT.Core;
using UnityEngine;

namespace FICCT.UI
{
    /// <summary>
    /// Verificación de una build sin jugarla (no se usa al jugar normalmente). Con el argumento
    /// "-verificar-pantallas &lt;prefijo&gt;" el juego guarda capturas de su propia pantalla —&lt;prefijo&gt;_inicio.png,
    /// _hud.png (emergencia en curso) y _resultados.png— y se cierra. Con "-probar-f11" además alterna la pantalla
    /// completa dos veces y anota el modo en el log.
    /// </summary>
    public class VerificacionBuild : MonoBehaviour
    {
        string _prefijo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Crear()
        {
            string prefijo = Argumento("-verificar-pantallas");
            if (prefijo == null || FindAnyObjectByType<VerificacionBuild>() != null) return;
            var go = new GameObject("VerificacionBuild");
            DontDestroyOnLoad(go);
            go.AddComponent<VerificacionBuild>()._prefijo = prefijo;
        }

        static string Argumento(string nombre)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == nombre) return i + 1 < args.Length ? args[i + 1] : "";
            return null;
        }

        static void Log(string s) => Debug.Log("[VerificacionBuild] " + s);
        static string Modo() => $"{Screen.fullScreenMode} {Screen.width}x{Screen.height}";

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(4f);
            var ui = FindAnyObjectByType<PantallasSimulacro>();
            Log($"inicio: pantalla {(ui != null ? ui.Actual.ToString() : "-")}, {Modo()}");
            yield return Capturar("inicio");
            if (ui == null || GameManager.Instance == null) { Application.Quit(); yield break; }

            ui.BotonComenzar.onClick.Invoke();
            GameManager.Instance.IniciarEmergencia("Verificación de la build");
            yield return new WaitForSecondsRealtime(6f);
            Log($"hud: pantalla {ui.Actual}, {Modo()}");
            yield return Capturar("hud");

            GameManager.Instance.FinalizarEvacuacion(false);
            yield return new WaitForSecondsRealtime(ui.esperaTrasFin + 2f);
            Log($"resultados: pantalla {ui.Actual}, {Modo()}");
            yield return Capturar("resultados");

            if (Argumento("-probar-f11") != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    string antes = Modo();
                    ModoPantalla.Alternar();
                    yield return new WaitForSecondsRealtime(2.5f);
                    Log($"F11: {antes} -> {Modo()}");
                }
            }
            Application.Quit();
        }

        IEnumerator Capturar(string nombre)
        {
            string ruta = _prefijo + "_" + nombre + ".png";
            ScreenCapture.CaptureScreenshot(ruta);
            yield return new WaitForSecondsRealtime(1.5f);
            Log("captura " + ruta);
        }
    }
}
