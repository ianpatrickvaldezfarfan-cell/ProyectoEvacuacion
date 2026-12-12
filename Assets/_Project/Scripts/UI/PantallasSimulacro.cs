using System.Collections;
using FICCT.Core;
using FICCT.Jugador;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FICCT.UI
{
    /// <summary>
    /// Pantalla de inicio (título, controles, "Comenzar") y pantalla de resultados (requisito 3), hechas con uGUI +
    /// TextMeshPro y construidas por código en Awake (no dependen de prefabs).
    /// Mientras una pantalla está visible el juego queda en pausa: Time.timeScale = 0, audio en pausa,
    /// GameManager.Pausado, sin control del jugador, cursor libre y HUD (IMGUI) oculto.
    /// "Reiniciar" recarga la escena sin volver a mostrar la portada; "Salir" cierra el juego (o sale de Play en el editor).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PantallasSimulacro : MonoBehaviour
    {
        public enum Pantalla { Ninguna, Inicio, Resultados }

        [Tooltip("Mostrar la portada al empezar (al reiniciar desde los resultados no se vuelve a mostrar).")]
        public bool mostrarInicio = true;
        [Tooltip("Segundos (reales) entre la muerte del jugador y la pantalla de resultados: se ve la caída.")]
        [Min(0)] public float esperaTrasMuerte = 2.5f;
        [Tooltip("Segundos (reales) entre el fin de la evacuación y la pantalla de resultados.")]
        [Min(0)] public float esperaTrasFin = 1f;
        [Tooltip("Si se acaban de ganar puntos, segundos (reales) que se deja ver el aviso (\"+100 Decano rescatado\") antes de los resultados.")]
        [Min(0)] public float esperaTrasPuntos = 3f;

        public Pantalla Actual { get; private set; } = Pantalla.Ninguna;
        public bool Pausado { get; private set; }

        // Para las pruebas automáticas.
        public Button BotonComenzar { get; private set; }
        public Button BotonReiniciar { get; private set; }
        public Button BotonSalir { get; private set; }
        public TextMeshProUGUI TextoVeredicto { get; private set; }
        public TextMeshProUGUI TextoMotivo { get; private set; }
        public string TextoResumen { get; private set; }

        static readonly Color Fondo = new Color(0.03f, 0.04f, 0.06f, 0.86f);
        static readonly Color Tarjeta = new Color(0.10f, 0.11f, 0.14f, 0.97f);
        static readonly Color Verde = new Color(0.25f, 0.85f, 0.40f);
        static readonly Color Rojo = new Color(0.95f, 0.25f, 0.20f);
        static readonly Color Ambar = new Color(1f, 0.72f, 0.25f);
        static readonly Color Gris = new Color(0.75f, 0.77f, 0.80f);

        static bool _saltarInicio;   // lo pone "Reiniciar" para la escena recargada

        // Sin recarga de dominio los estáticos sobreviven entre sesiones de Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() => _saltarInicio = false;

        GameManager _gm;
        JugadorFPS _jugador;
        HUDJugador _hud;
        GameObject _inicio, _resultados;
        RectTransform _filas, _filasPuntos;
        TextMeshProUGUI _textoPuntos;
        bool _controlPrevio = true;
        Coroutine _esperando;

        // ------------------------------------------------------------------ ciclo de vida

        void Awake()
        {
            AsegurarEventSystem();
            Construir();
        }

        void Start()
        {
            _gm = GameManager.Instance;
            _jugador = FindAnyObjectByType<JugadorFPS>();
            _hud = FindAnyObjectByType<HUDJugador>();
            if (_gm != null) _gm.OnEvacuacionFinalizada += AlFinalizar;

            bool portada = mostrarInicio && !_saltarInicio;
            _saltarInicio = false;
            if (portada) Mostrar(Pantalla.Inicio);
            else Mostrar(Pantalla.Ninguna);
        }

        void OnDestroy()
        {
            if (_gm != null) _gm.OnEvacuacionFinalizada -= AlFinalizar;
            // Nunca dejar el tiempo o el audio congelados (salir de Play, recargar escena...).
            if (Pausado) { Time.timeScale = 1f; AudioListener.pause = false; }
        }

        void AlFinalizar(bool exito, float tiempo)
        {
            if (_esperando != null) StopCoroutine(_esperando);
            float espera = _gm != null && _gm.JugadorMurio ? esperaTrasMuerte : esperaTrasFin;
            if (_gm != null) espera = Mathf.Max(espera, esperaTrasPuntos - (Time.unscaledTime - _gm.MomentoUltimosPuntos));
            _esperando = StartCoroutine(MostrarResultadosTras(espera));
        }

        IEnumerator MostrarResultadosTras(float segundos)
        {
            if (segundos > 0f) yield return new WaitForSecondsRealtime(segundos);
            _esperando = null;
            Mostrar(Pantalla.Resultados);
        }

        // ------------------------------------------------------------------ acciones

        public void Comenzar() => Mostrar(Pantalla.Ninguna);

        public void Reiniciar()
        {
            _saltarInicio = true;
            Pausar(false);
            var esc = SceneManager.GetActiveScene();
            if (esc.buildIndex >= 0) SceneManager.LoadScene(esc.buildIndex, LoadSceneMode.Single);
#if UNITY_EDITOR
            else UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(esc.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            else SceneManager.LoadScene(esc.name, LoadSceneMode.Single);
#endif
        }

        public void Salir()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void Mostrar(Pantalla p)
        {
            Actual = p;
            if (p == Pantalla.Resultados) LlenarResultados();
            _inicio.SetActive(p == Pantalla.Inicio);
            _resultados.SetActive(p == Pantalla.Resultados);
            Pausar(p != Pantalla.Ninguna);
            var sel = p == Pantalla.Inicio ? BotonComenzar : p == Pantalla.Resultados ? BotonReiniciar : null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(sel != null ? sel.gameObject : null);
        }

        void Pausar(bool pausa)
        {
            if (pausa == Pausado) return;
            Pausado = pausa;
            Time.timeScale = pausa ? 0f : 1f;
            AudioListener.pause = pausa;
            if (_gm != null) _gm.Pausado = pausa;
            if (_hud != null) _hud.enabled = !pausa;
            if (_jugador != null)
            {
                if (pausa) { _controlPrevio = _jugador.ControlHabilitado; _jugador.ControlHabilitado = false; }
                else _jugador.ControlHabilitado = _controlPrevio;
                _jugador.CursorLibre = pausa;
            }
            else JugadorFPS.BloquearCursor(!pausa);
        }

        // ------------------------------------------------------------------ resultados

        void LlenarResultados()
        {
            for (int i = _filas.childCount - 1; i >= 0; i--) Destroy(_filas.GetChild(i).gameObject);
            for (int i = _filasPuntos.childCount - 1; i >= 0; i--) Destroy(_filasPuntos.GetChild(i).gameObject);
            if (_gm == null) { TextoVeredicto.text = "SIN DATOS"; return; }

            var r = _gm.Estado == EstadoSimulacro.Finalizado ? _gm.Resultado : default;
            bool fin = _gm.Estado == EstadoSimulacro.Finalizado;
            bool exito = fin && r.exito;
            TextoVeredicto.text = exito ? "ÉXITO" : "FRACASO";
            TextoVeredicto.color = exito ? Verde : Rojo;
            TextoMotivo.text = fin ? r.motivoFin : "El simulacro no terminó";

            int req = r.minimoSalvadas;
            Seccion("Criterio de éxito");
            Fila("Sobreviviste", r.jugadorMurio ? "NO" : "SÍ", !r.jugadorMurio);
            Fila("Llegaste al punto de encuentro", r.jugadorLlego ? "SÍ" : "NO", r.jugadorLlego);
            Fila($"Personas salvadas (mínimo {req})", $"{r.salvadas}/{r.atrapadas}", r.salvadas >= req);

            // Evacuadas = TODAS las personas que llegaron al punto de encuentro, cada una una sola vez: las que
            // evacuaron por su cuenta + las atrapadas que rescató el jugador. Es el mismo total que suman las salidas.
            int evacuadas = r.evacuados + r.salvadas, total = r.personas + r.atrapadas, faltan = Mathf.Max(0, total - evacuadas);
            Seccion("Evacuación");
            Fila("Tiempo de evacuación", FormatoTiempo(r.tiempoEvacuacion), null);
            Fila("Personas evacuadas (incluye rescatadas)", $"{evacuadas} de {total}", total > 0 ? evacuadas == total : (bool?)null);
            Fila("Personas que no llegaron", faltan.ToString(), faltan == 0);
            Fila("Desorientado guiado", r.desorientados > 0 ? $"{(r.desorientadosGuiados > 0 ? "SÍ" : "NO")} ({r.desorientadosGuiados}/{r.desorientados})" : "—",
                r.desorientados > 0 ? r.desorientadosGuiados > 0 : (bool?)null);

            // Cada persona cuenta una sola vez, al llegar al punto de encuentro, por la salida que usó (las rescatadas
            // incluidas y señaladas en su fila): las filas suman exactamente las personas evacuadas.
            Seccion($"Salidas usadas · {Personas(evacuadas)} evacuadas");
            string porSalida = "";
            foreach (var s in EdificioFICCT.Salidas)
            {
                int m = r.rescatadasPorSalida != null && r.rescatadasPorSalida.TryGetValue(s, out int d) ? d : 0;
                int n = (r.personasPorSalida != null && r.personasPorSalida.TryGetValue(s, out int c) ? c : 0) + m;
                bool bloqueada = r.salidasBloqueadas != null && r.salidasBloqueadas.Contains(s);
                Fila(EdificioFICCT.TituloSalida(s) + (bloqueada ? " · bloqueada" : ""),
                    Personas(n) + (m > 0 ? $" ({m} rescatada{(m == 1 ? "" : "s")})" : ""), null);
                porSalida += $"{(porSalida.Length > 0 ? ", " : "")}{s.Replace("Salida_", "").ToLowerInvariant()} {n}" + (m > 0 ? $" ({m} rescatadas)" : "");
            }

            Seccion("Misiones");
            Fila("Alarma activada por ti", r.alarmaManual ? "SÍ" : "NO", r.alarmaManual);
            Fila("Puertas cerradas contra el humo", r.puertasCerradasHumo.ToString(), r.puertasCerradasHumo > 0);
            Fila("Fuegos apagados", $"{r.fuegosApagados} de {r.fuegosIniciados}", r.fuegosApagados > 0);

            // Puntos: total grande y su desglose (Decano + personal de oficinas N × valor = total)
            int ptsDecano = r.decanoRescatado ? r.puntosPorDecano : 0, ptsPersonal = r.personalRescatado * r.puntosPorPersonal;
            _textoPuntos.text = r.puntos.ToString();
            _textoPuntos.color = r.puntos > 0 ? Ambar : Gris;
            _destino = _filasPuntos;
            Seccion("Desglose");
            Fila(r.decanoRescatado ? "Decano rescatado" : "Decano sin rescatar", ptsDecano.ToString(), r.decanoRescatado);
            Fila($"Personal de oficinas ({r.personalRescatado} × {r.puntosPorPersonal})", ptsPersonal.ToString(),
                r.personalRescatado > 0);
            Separador(_filasPuntos);
            Fila("Total", $"{r.puntos} puntos", r.puntos > 0);
            _destino = _filas;

            TextoResumen = $"{TextoVeredicto.text} | {TextoMotivo.text} | tiempo {FormatoTiempo(r.tiempoEvacuacion)} | " +
                           $"evacuados {evacuadas}/{total} (no llegaron {faltan}) | salvadas {r.salvadas}/{r.atrapadas} | " +
                           $"desorientado {r.desorientadosGuiados}/{r.desorientados} | alarma {(r.alarmaManual ? "sí" : "no")} | " +
                           $"puertas {r.puertasCerradasHumo} | fuegos {r.fuegosApagados}/{r.fuegosIniciados} | salidas: {porSalida} | " +
                           $"puntos {r.puntos} = Decano {ptsDecano} + personal {r.personalRescatado} x {r.puntosPorPersonal}";
        }

        static string Personas(int n) => n == 1 ? "1 persona" : $"{n} personas";

        public static string FormatoTiempo(float s)
        {
            int t = Mathf.Max(0, Mathf.FloorToInt(s));
            return $"{t / 60:00}:{t % 60:00}";
        }

        RectTransform _destino; // columna donde Seccion/Fila agregan sus filas

        void Seccion(string titulo)
        {
            var t = Texto(_destino, "Seccion_" + titulo, titulo.ToUpperInvariant(), 22, Ambar, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
            t.characterSpacing = 4f;
            Alto(t.gameObject, 34f);
        }

        void Fila(string etiqueta, string valor, bool? bien)
        {
            var fila = Nodo("Fila_" + etiqueta, _destino);
            var h = fila.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            Alto(fila.gameObject, 30f);
            var e = Texto(fila, "Etiqueta", etiqueta, 24, Color.white, TextAlignmentOptions.Left, FontStyles.Normal);
            e.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var v = Texto(fila, "Valor", valor, 24, bien == null ? Gris : bien.Value ? Verde : Rojo, TextAlignmentOptions.Right, FontStyles.Bold);
            if (_destino != _filasPuntos) v.gameObject.AddComponent<LayoutElement>().preferredWidth = 260f; // en Puntos, el ancho del texto
        }

        // ------------------------------------------------------------------ construcción de la UI

        void AsegurarEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
        }

        void Construir()
        {
            var goC = new GameObject("Canvas_Pantallas", typeof(RectTransform));
            goC.transform.SetParent(transform, false);
            var canvas = goC.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var escalador = goC.AddComponent<CanvasScaler>();
            escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escalador.referenceResolution = new Vector2(1920f, 1080f);
            // Expand: el lienzo siempre contiene entera el área de referencia (1920x1080), así las tarjetas de inicio y
            // de resultados entran en 16:9, 16:10, 4:3 o ultrapanorámica y en cualquier resolución.
            escalador.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            goC.AddComponent<GraphicRaycaster>();

            _inicio = ConstruirInicio(goC.transform);
            _resultados = ConstruirResultados(goC.transform);
            _inicio.SetActive(false);
            _resultados.SetActive(false);
        }

        GameObject ConstruirInicio(Transform canvas)
        {
            var tarjeta = Tarjeta_(canvas, "Pantalla_Inicio", 1240f, out var raiz);

            var titulo = Texto(tarjeta, "Titulo", "Simulacro de incendio - FICCT", 64, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Alto(titulo.gameObject, 84f);
            var sub = Texto(tarjeta, "Subtitulo", "Facultad de Ingeniería en Ciencias de la Computación y Telecomunicaciones · UAGRM",
                22, Gris, TextAlignmentOptions.Center, FontStyles.Normal);
            Alto(sub.gameObject, 34f);
            Separador(tarjeta);

            var objetivo = Texto(tarjeta, "Objetivo",
                "Es una clase nocturna. Cuando suene la alarma, evacúa el edificio hasta el <b>punto de encuentro</b>.\n" +
                "<color=#FFB840>ÉXITO</color> = sigues vivo + llegas al punto de encuentro + salvas al menos a 2 de las 4 personas atrapadas.\n" +
                "<color=#FFB840>PUNTOS</color>: rescatar al <b>Decano</b> (oficina del P3) = 100 · cada persona de las oficinas del Decanato = 10.",
                24, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
            objetivo.textWrappingMode = TextWrappingModes.Normal;
            Alto(objetivo.gameObject, 134f);

            var tit = Texto(tarjeta, "Controles_Titulo", "CONTROLES", 22, Ambar, TextAlignmentOptions.Center, FontStyles.Bold);
            tit.characterSpacing = 4f;
            Alto(tit.gameObject, 40f);

            string[,] controles =
            {
                { "W A S D / flechas", "Moverse" },
                { "Ratón", "Mirar" },
                { "Shift", "Correr" },
                { "Ctrl (mantener) / C", "Agacharse: bajo el humo se respira mejor" },
                { "E", "Interactuar: puertas, pulsador de alarma, extintores, personas" },
                { "Clic izquierdo (mantener)", "Usar el extintor" },
                { "F1", "Iniciar la emergencia ya" },
                { "Esc", "Liberar el cursor" },
                { "F11 / Alt+Enter", "Pantalla completa o ventana" },
            };
            var lista = Nodo("Controles", tarjeta);
            var v = lista.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            v.spacing = 2f;
            for (int i = 0; i < controles.GetLength(0); i++)
            {
                var fila = Nodo("Control_" + i, lista);
                var h = fila.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = false; h.childForceExpandHeight = true;
                h.spacing = 24f;
                Alto(fila.gameObject, 32f);
                var k = Texto(fila, "Tecla", controles[i, 0], 23, Ambar, TextAlignmentOptions.Right, FontStyles.Bold);
                k.gameObject.AddComponent<LayoutElement>().preferredWidth = 360f;
                var d = Texto(fila, "Accion", controles[i, 1], 23, Color.white, TextAlignmentOptions.Left, FontStyles.Normal);
                d.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            }

            Espacio(tarjeta, 18f);
            BotonComenzar = Boton(tarjeta, "Boton_Comenzar", "Comenzar", new Color(0.16f, 0.55f, 0.28f), Comenzar, 340f);
            return raiz;
        }

        GameObject ConstruirResultados(Transform canvas)
        {
            var tarjeta = Tarjeta_(canvas, "Pantalla_Resultados", 1440f, out var raiz);

            var t = Texto(tarjeta, "Titulo", "RESULTADO DEL SIMULACRO", 24, Gris, TextAlignmentOptions.Center, FontStyles.Bold);
            t.characterSpacing = 6f;
            Alto(t.gameObject, 36f);
            TextoVeredicto = Texto(tarjeta, "Veredicto", "ÉXITO", 96, Verde, TextAlignmentOptions.Center, FontStyles.Bold);
            Alto(TextoVeredicto.gameObject, 106f);
            TextoMotivo = Texto(tarjeta, "Motivo", "", 26, Color.white, TextAlignmentOptions.Center, FontStyles.Italic);
            TextoMotivo.textWrappingMode = TextWrappingModes.Normal;
            Alto(TextoMotivo.gameObject, 70f);
            Separador(tarjeta);

            // Dos columnas: a la izquierda el detalle; a la derecha los puntos.
            var columnas = Nodo("Columnas", tarjeta);
            var hc = columnas.gameObject.AddComponent<HorizontalLayoutGroup>();
            hc.childControlWidth = hc.childControlHeight = true;
            hc.childForceExpandWidth = false; hc.childForceExpandHeight = false;
            hc.childAlignment = TextAnchor.UpperCenter;
            hc.spacing = 36f;

            _filas = Nodo("Filas", columnas);
            var leFilas = _filas.gameObject.AddComponent<LayoutElement>();
            leFilas.preferredWidth = 832f;
            leFilas.flexibleWidth = 1f;
            var v = _filas.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            v.spacing = 0f;
            v.padding = new RectOffset(30, 30, 0, 0);
            _destino = _filas;

            var panel = Nodo("Panel_Puntos", columnas);
            panel.gameObject.AddComponent<Image>().color = new Color(1f, 0.72f, 0.25f, 0.08f);
            panel.gameObject.AddComponent<LayoutElement>().preferredWidth = 460f;
            var vp = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            vp.childControlWidth = vp.childControlHeight = true;
            vp.childForceExpandWidth = true; vp.childForceExpandHeight = false;
            vp.padding = new RectOffset(24, 24, 18, 22);
            var tp = Texto(panel, "Titulo_Puntos", "PUNTOS", 26, Ambar, TextAlignmentOptions.Center, FontStyles.Bold);
            tp.characterSpacing = 6f;
            Alto(tp.gameObject, 36f);
            _textoPuntos = Texto(panel, "Total_Puntos", "0", 110, Ambar, TextAlignmentOptions.Center, FontStyles.Bold);
            Alto(_textoPuntos.gameObject, 122f);
            _filasPuntos = Nodo("Filas_Puntos", panel);
            var vf = _filasPuntos.gameObject.AddComponent<VerticalLayoutGroup>();
            vf.childControlWidth = vf.childControlHeight = true;
            vf.childForceExpandWidth = true; vf.childForceExpandHeight = false;

            Espacio(tarjeta, 22f);
            var botones = Nodo("Botones", tarjeta);
            var h = botones.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.spacing = 40f;
            BotonReiniciar = Boton(botones, "Boton_Reiniciar", "Reiniciar", new Color(0.16f, 0.42f, 0.70f), Reiniciar, 280f);
            BotonSalir = Boton(botones, "Boton_Salir", "Salir", new Color(0.45f, 0.16f, 0.16f), Salir, 280f);
            return raiz;
        }

        // ------------------------------------------------------------------ utilidades de uGUI

        static RectTransform Nodo(string nombre, Transform padre)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            go.transform.SetParent(padre, false);
            return (RectTransform)go.transform;
        }

        static void Estirar(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Alto(GameObject go, float alto)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.preferredHeight = alto;
            le.minHeight = alto;
        }

        /// <summary>Fondo oscuro a pantalla completa + tarjeta centrada con layout vertical que se ajusta al contenido.</summary>
        static RectTransform Tarjeta_(Transform canvas, string nombre, float ancho, out GameObject raiz)
        {
            var fondo = Nodo(nombre, canvas);
            Estirar(fondo);
            fondo.gameObject.AddComponent<Image>().color = Fondo;
            raiz = fondo.gameObject;

            var t = Nodo("Tarjeta", fondo);
            t.anchorMin = t.anchorMax = t.pivot = new Vector2(0.5f, 0.5f);
            t.sizeDelta = new Vector2(ancho, 0f);
            t.gameObject.AddComponent<Image>().color = Tarjeta;
            var v = t.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(56, 56, 40, 44);
            v.spacing = 6f;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.UpperCenter;
            var f = t.gameObject.AddComponent<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return t;
        }

        static TextMeshProUGUI Texto(Transform padre, string nombre, string texto, float tam, Color color,
            TextAlignmentOptions alineacion, FontStyles estilo)
        {
            var rt = Nodo(nombre, padre);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = texto;
            t.fontSize = tam;
            t.color = color;
            t.alignment = alineacion;
            t.fontStyle = estilo;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

        static void Separador(Transform padre)
        {
            var s = Nodo("Separador", padre);
            s.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);
            Alto(s.gameObject, 2f);
            Espacio(padre, 8f);
        }

        static void Espacio(Transform padre, float alto) => Alto(Nodo("Espacio", padre).gameObject, alto);

        static Button Boton(Transform padre, string nombre, string etiqueta, Color color, UnityAction accion, float ancho)
        {
            // Contenedor para centrar el botón dentro de un layout que estira a lo ancho.
            var cont = Nodo(nombre + "_Fila", padre);
            var h = cont.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            var rt = Nodo(nombre, cont);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Color.white;
            var b = rt.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = color;
            cb.highlightedColor = Color.Lerp(color, Color.white, 0.25f);
            cb.selectedColor = Color.Lerp(color, Color.white, 0.15f);
            cb.pressedColor = Color.Lerp(color, Color.black, 0.25f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            b.targetGraphic = img;
            b.onClick.AddListener(accion);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = ancho; le.preferredHeight = 64f;

            var t = Texto(rt, "Texto", etiqueta, 30, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Estirar(t.rectTransform);
            return b;
        }
    }
}
