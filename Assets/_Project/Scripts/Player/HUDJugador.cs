using System.Collections.Generic;
using FICCT.Core;
using FICCT.Emergencia;
using UnityEngine;

namespace FICCT.Jugador
{
    /// <summary>
    /// HUD con IMGUI (sin assets): mira, texto "E - ..." al apuntar a algo interactuable, aviso de la mira
    /// (p. ej. fuego demasiado grande), estado del simulacro, contadores, barra de vida, carga del extintor,
    /// oscurecimiento por humo, destello de daño y avisos grandes (derrumbe, incendio, puerta cerrada...).
    /// Escala con la resolución: el diseño está en una pantalla "virtual" (Screen / escala) y al dibujar se pasa a
    /// píxeles; las fuentes se escalan aparte para que el texto siga nítido (GUI.matrix lo emborronaría).
    /// </summary>
    public class HUDJugador : MonoBehaviour
    {
        public InteractorJugador interactor;

        [Tooltip("Segundos que se muestran los avisos grandes")] public float duracionAviso = 6f;

        GUIStyle _centro, _esquina, _alerta, _sombra, _sombraEsquina, _sombraAlerta, _avisoEstilo, _sombraAviso, _miraAviso, _chico, _chicoOscuro, _grande,
            _objTitulo, _objPrincipal, _objTarea, _puntos, _flotante, _sombraFlotante;
        GameManager _gm;
        SaludJugador _salud;
        ExtintorJugador _ext;
        string _aviso;
        float _avisoHasta;
        // Avisos flotantes de puntos ("+100 Decano rescatado"): suben y se desvanecen; si coinciden varios, se apilan.
        public const float DuracionFlotante = 3.5f;
        readonly List<(string texto, float inicio)> _flotantes = new List<(string, float)>();
        /// <summary>Textos flotantes visibles ahora (para las pruebas).</summary>
        public IEnumerable<string> FlotantesVisibles { get { foreach (var f in _flotantes) if (Time.unscaledTime - f.inicio < DuracionFlotante) yield return f.texto; } }

        static float _escala = 1f;
        float _escalaEstilos = -1f;
        readonly List<(GUIStyle estilo, int tamBase)> _estilosBase = new List<(GUIStyle, int)>();

        /// <summary>Escala del HUD: 1 con 940 px de alto (≈1.15 en 1920x1080, ≈0.77 en 1280x720), entre 0.6 y 3.</summary>
        public static float EscalaPara(int ancho, int alto) => Mathf.Clamp(Mathf.Min(alto / 940f, ancho / 1670f), 0.6f, 3f);

        void Awake()
        {
            if (interactor == null) interactor = GetComponent<InteractorJugador>();
            _salud = GetComponent<SaludJugador>();
            useGUILayout = false; // el HUD no usa GUILayout: se salta el evento Layout
        }

        void Start()
        {
            _gm = GameManager.Instance;
            if (_gm != null)
            {
                _gm.OnSalidaBloqueada += AlBloquearse;
                _gm.OnAviso += MostrarAviso;
                _gm.OnPuntos += MostrarPuntos;
            }
        }

        void OnDestroy()
        {
            if (_gm != null)
            {
                _gm.OnSalidaBloqueada -= AlBloquearse;
                _gm.OnAviso -= MostrarAviso;
                _gm.OnPuntos -= MostrarPuntos;
            }
        }

        void MostrarPuntos(int puntos, string motivo) => _flotantes.Add(($"+{puntos} {motivo}", Time.unscaledTime));

        void AlBloquearse(string salida)
        {
            string nombre = EdificioFICCT.NombreSalida(salida);
            MostrarAviso($"¡Derrumbe! {char.ToUpper(nombre[0])}{nombre.Substring(1)} está bloqueada");
        }

        public void MostrarAviso(string texto)
        {
            _aviso = texto;
            _avisoHasta = Time.unscaledTime + duracionAviso;
        }

        public string AvisoVisible => _aviso != null && Time.unscaledTime < _avisoHasta ? _aviso : null;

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
            _miraAviso = new GUIStyle(_centro) { fontSize = 20 };
            _miraAviso.normal.textColor = new Color(1f, 0.7f, 0.3f);
            _chico = new GUIStyle(_esquina) { fontSize = 15 };
            _chicoOscuro = new GUIStyle(_chico);
            _chicoOscuro.normal.textColor = new Color(0.1f, 0.1f, 0.15f);
            _grande = new GUIStyle(_centro) { fontSize = 44 };
            _grande.normal.textColor = new Color(1f, 0.2f, 0.15f);
            _objTitulo = new GUIStyle(_chico) { fontSize = 13 };
            _objTitulo.normal.textColor = new Color(1f, 0.72f, 0.25f);
            _objPrincipal = new GUIStyle(_esquina) { fontSize = 18, wordWrap = true };
            _objPrincipal.normal.textColor = Color.white;
            _objTarea = new GUIStyle(_chico) { fontSize = 14, fontStyle = FontStyle.Normal, wordWrap = true,
                padding = new RectOffset(0, 0, 2, 0), clipping = TextClipping.Overflow }; // sin recortar las letras en ventanas chicas
            _puntos = new GUIStyle(_esquina) { fontSize = 22 };
            _puntos.normal.textColor = new Color(1f, 0.82f, 0.25f);
            _flotante = new GUIStyle(_centro) { fontSize = 34 };
            _sombraFlotante = new GUIStyle(_flotante);
            foreach (var e in new[] { _centro, _esquina, _alerta, _sombra, _sombraEsquina, _sombraAlerta, _avisoEstilo, _sombraAviso, _miraAviso,
                                       _chico, _chicoOscuro, _grande, _objTitulo, _objPrincipal, _objTarea, _puntos, _flotante, _sombraFlotante })
                _estilosBase.Add((e, e.fontSize));
        }

        void AplicarEscala()
        {
            _escala = EscalaPara(Screen.width, Screen.height);
            if (Mathf.Approximately(_escala, _escalaEstilos)) return;
            _escalaEstilos = _escala;
            foreach (var (e, tam) in _estilosBase) e.fontSize = Mathf.Max(8, Mathf.RoundToInt(tam * _escala));
            _objHasta = -1f; // recalcula el alto del objetivo con la fuente nueva
        }

        static Rect Px(Rect r) => new Rect(r.x * _escala, r.y * _escala, r.width * _escala, r.height * _escala);
        static void Etiqueta(Rect r, string texto, GUIStyle estilo) => GUI.Label(Px(r), texto, estilo);

        static float AnchoObjetivos(float w) => Mathf.Clamp(w * 0.3f, 280f, 400f);

        /// <summary>Panel arriba a la derecha: objetivo actual y tareas (■ hecha, □ pendiente).</summary>
        // Rendimiento: los objetivos se recalculan 4 veces por segundo, no en cada frame.
        const float PeriodoObjetivos = 0.25f;
        float _objHasta = -1f, _objAncho;
        string _objTexto;
        float _objAltoPrincipal;
        readonly List<(string texto, bool hecha)> _objLineas = new List<(string, bool)>();

        void DibujarObjetivos(float w, GameManager gm)
        {
            float ancho = AnchoObjetivos(w);
            const float x0 = 16f, interlinea = 22f;
            if (Time.unscaledTime >= _objHasta || !Mathf.Approximately(ancho, _objAncho))
            {
                _objHasta = Time.unscaledTime + PeriodoObjetivos;
                _objAncho = ancho;
                _objTexto = ObjetivosJugador.Principal(gm, _ext, GestorHumo.Instance);
                _objLineas.Clear();
                if (_objTexto != null)
                {
                    _objAltoPrincipal = _objPrincipal.CalcHeight(new GUIContent(_objTexto), (ancho - 2 * x0) * _escala) / _escala;
                    foreach (var t in ObjetivosJugador.Tareas(gm, _ext)) _objLineas.Add(((t.Hecha ? "■  " : "□  ") + t.Texto, t.Hecha));
                }
            }
            if (_objTexto == null) return;
            float x = w - ancho - 16f, y = 12f;
            float hp = _objAltoPrincipal;
            float alto = 28f + hp + 8f + _objLineas.Count * interlinea + 8f;
            Rellenar(new Rect(x, y, ancho, alto), new Color(0f, 0f, 0f, 0.5f));
            Etiqueta(new Rect(x + x0, y + 6f, ancho, 20f), "OBJETIVO", _objTitulo);
            Etiqueta(new Rect(x + x0, y + 24f, ancho - 2 * x0, hp), _objTexto, _objPrincipal);
            float ty = y + 24f + hp + 8f;
            foreach (var (texto, hecha) in _objLineas)
            {
                _objTarea.normal.textColor = hecha ? new Color(0.45f, 0.95f, 0.5f) : new Color(0.88f, 0.9f, 0.92f);
                Etiqueta(new Rect(x + x0, ty, ancho - 2 * x0, interlinea), texto, _objTarea);
                ty += interlinea;
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return; // solo dibuja: no hay controles que reciban eventos
            CrearEstilos();
            AplicarEscala();
            float w = Screen.width / _escala, h = Screen.height / _escala;
            var gm = GameManager.Instance;
            var humo = GestorHumo.Instance;
            if (_ext == null) _ext = GetComponent<ExtintorJugador>();

            // Humo: oscurece la pantalla
            if (humo != null && humo.Oscurecimiento > 0.01f)
                Rellenar(new Rect(0, 0, w, h), new Color(0.05f, 0.05f, 0.05f, 0.78f * humo.Oscurecimiento));

            // Destello rojo al recibir daño
            if (_salud != null)
            {
                float t = Time.time - _salud.UltimoDano;
                if (t < 0.4f && !_salud.Muerto) Rellenar(new Rect(0, 0, w, h), new Color(0.8f, 0f, 0f, 0.22f * (1f - t / 0.4f)));
                if (_salud.Muerto) Rellenar(new Rect(0, 0, w, h), new Color(0.35f, 0f, 0f, 0.55f));
            }

            // Mira
            Sombreado(new Rect(w / 2f - 10f, h / 2f - 12f, 20f, 24f), "+", _centro);

            // Texto de interacción y aviso de la mira
            if (interactor != null && interactor.TextoActual != null)
                Sombreado(new Rect(0, h / 2f + 30f, w, 30f), interactor.TextoActual, _centro);
            if (interactor != null && !string.IsNullOrEmpty(interactor.AvisoActual))
                Sombreado(new Rect(0, h / 2f + 60f, w, 30f), interactor.AvisoActual, _miraAviso);

            if (gm == null) return;
            DibujarObjetivos(w, gm);

            // Estado del simulacro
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
                        : $"FRACASO: {gm.MotivoFin} ({Formato(gm.TiempoEvacuacion)})") +
                        (gm.AlarmaActivadaPorJugador ? " · Misión extra: activaste la alarma manual" : "");
                    estilo = gm.EvacuacionExitosa ? _esquina : _alerta;
                    break;
            }
            float anchoIzq = w - AnchoObjetivos(w) - 48f;
            var r = new Rect(16f, 12f, anchoIzq, 60f);
            Etiqueta(new Rect(r.x + 1, r.y + 1, r.width, r.height), texto, estilo == _alerta ? _sombraAlerta : _sombraEsquina);
            Etiqueta(r, texto, estilo);

            // Conteo de personas y fuegos
            if (gm.Estado != EstadoSimulacro.Normal)
            {
                string conteo = $"Evacuados {gm.Evacuados}/{gm.TotalPersonas}   ·   Salvados {gm.Salvadas}/{gm.TotalAtrapadas}";
                int siguen = gm.Estado == EstadoSimulacro.Emergencia ? gm.EscoltasEnCamino : 0;
                if (siguen > 0) conteo += $"   ·   Te siguen: {siguen}";
                if (gm.FuegosApagados > 0) conteo += $"   ·   Fuegos apagados: {gm.FuegosApagados}";
                if (gm.PuertasCerradasHumo > 0) conteo += $"   ·   Puertas cerradas al humo: {gm.PuertasCerradasHumo}";
                if (gm.Estado == EstadoSimulacro.Finalizado)
                {
                    var res = gm.Resultado;
                    conteo += $"   ·   No llegaron {res.noLlegaron}   ·   Sin rescatar {res.atrapadasSinRescatar}";
                }
                var rc = new Rect(16f, 42f, anchoIzq, 28f);
                Etiqueta(new Rect(rc.x + 1, rc.y + 1, rc.width, rc.height), conteo, _sombraEsquina);
                Etiqueta(rc, conteo, _esquina);
                if (gm.HayDecano || gm.TotalPersonalOficina > 0)
                {
                    var rp = new Rect(16f, 70f, anchoIzq, 32f);
                    Etiqueta(new Rect(rp.x + 1, rp.y + 1, rp.width, rp.height), $"Puntos: {gm.Puntos}", _sombraAlerta);
                    Etiqueta(rp, $"Puntos: {gm.Puntos}", _puntos);
                }
            }
            DibujarFlotantes(w, h);
            if (gm.Estado == EstadoSimulacro.Emergencia && gm.EsperandoConteo)
                Sombreado(new Rect(0, h * 0.3f, w, 30f),
                    $"Esperando a los que vienen detrás… ({Mathf.Max(0, Mathf.CeilToInt(gm.EsperaConteoActual - gm.SegundosEsperandoConteo))} s)", _centro);

            // Aviso grande
            var aviso = AvisoVisible;
            if (aviso != null)
            {
                var ra = new Rect(0, h * 0.2f, w, 40f);
                Etiqueta(new Rect(ra.x + 2, ra.y + 2, ra.width, ra.height), aviso, _sombraAviso);
                Etiqueta(ra, aviso, _avisoEstilo);
            }

            // Muerte
            if (_salud != null && _salud.Muerto)
            {
                Sombreado(new Rect(0, h * 0.4f, w, 60f), "HAS MUERTO", _grande);
                Sombreado(new Rect(0, h * 0.4f + 60f, w, 30f), gm.MotivoFin ?? "", _centro);
            }

            // Vida y extintor (abajo a la izquierda)
            float bx = 16f, by = h - 70f, bw = 260f, bh = 18f;
            if (_salud != null)
            {
                float f = _salud.Fraccion;
                Rellenar(new Rect(bx - 2, by - 2, bw + 4, bh + 4), new Color(0, 0, 0, 0.6f));
                var c = f > 0.5f ? Color.Lerp(new Color(1f, 0.8f, 0.1f), new Color(0.2f, 0.85f, 0.3f), (f - 0.5f) * 2f)
                                 : Color.Lerp(new Color(0.9f, 0.1f, 0.1f), new Color(1f, 0.8f, 0.1f), f * 2f);
                Rellenar(new Rect(bx, by, bw * f, bh), c);
                Etiqueta(new Rect(bx + 6, by - 2, bw, bh + 4), $"Vida {Mathf.CeilToInt(_salud.Vida)}", _chico);
                if (humo != null && humo.DensidadJugador > 0.05f && !_salud.Muerto)
                    Etiqueta(new Rect(bx + bw + 12, by - 2, 420, bh + 4),
                        humo.ExposicionJugador > 0.15f ? "¡Humo! Agáchate (C) y sal de aquí" : "Hay humo en el ambiente", _chico);
            }
            if (_ext != null && _ext.Tiene)
            {
                float y2 = by + bh + 8f;
                Rellenar(new Rect(bx - 2, y2 - 2, bw + 4, bh + 4), new Color(0, 0, 0, 0.6f));
                Rellenar(new Rect(bx, y2, bw * _ext.Carga, bh), new Color(0.85f, 0.9f, 1f, 0.9f));
                Etiqueta(new Rect(bx + 6, y2 - 2, bw, bh + 4), _ext.Carga > 0f ? $"Extintor {Mathf.RoundToInt(_ext.Carga * 100f)}%" : "Extintor vacío", _ext.Carga > 0.25f ? _chicoOscuro : _chico);
            }

            if (Cursor.lockState != CursorLockMode.Locked)
                Etiqueta(new Rect(16f, h - 110f, w, 30f), "Cursor libre: haz clic en la vista para volver a controlar", _esquina);
        }

        void DibujarFlotantes(float w, float h)
        {
            _flotantes.RemoveAll(f => Time.unscaledTime - f.inicio >= DuracionFlotante);
            for (int i = 0; i < _flotantes.Count; i++)
            {
                float t = (Time.unscaledTime - _flotantes[i].inicio) / DuracionFlotante;
                float alfa = Mathf.Clamp01(t / 0.06f) * Mathf.Clamp01((1f - t) / 0.3f);
                // Sube desde el centro; los que llegan juntos quedan uno debajo de otro.
                var r = new Rect(0, h * 0.44f - 70f * t + (i - (_flotantes.Count - 1)) * 44f, w, 44f);
                _flotante.normal.textColor = new Color(1f, 0.85f, 0.2f, alfa);
                _sombraFlotante.normal.textColor = new Color(0f, 0f, 0f, 0.8f * alfa);
                Etiqueta(new Rect(r.x + 2, r.y + 2, r.width, r.height), _flotantes[i].texto, _sombraFlotante);
                Etiqueta(r, _flotantes[i].texto, _flotante);
            }
        }

        static void Rellenar(Rect r, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(Px(r), Texture2D.whiteTexture);
            GUI.color = prev;
        }

        void Sombreado(Rect r, string t, GUIStyle s)
        {
            Etiqueta(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), t, _sombra);
            Etiqueta(r, t, s);
        }

        static string Formato(float s) => $"{(int)(s / 60f):00}:{s % 60f:00.0}";
    }
}
