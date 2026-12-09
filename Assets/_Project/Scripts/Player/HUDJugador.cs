using FICCT.Core;
using FICCT.Emergencia;
using UnityEngine;

namespace FICCT.Jugador
{
    /// <summary>
    /// HUD con IMGUI (sin assets): mira, texto "E - ..." al apuntar a algo interactuable, aviso de la mira
    /// (p. ej. fuego demasiado grande), estado del simulacro, contadores, barra de vida, carga del extintor,
    /// oscurecimiento por humo, destello de daño y avisos grandes (derrumbe, incendio, puerta cerrada...).
    /// </summary>
    public class HUDJugador : MonoBehaviour
    {
        public InteractorJugador interactor;

        [Tooltip("Segundos que se muestran los avisos grandes")] public float duracionAviso = 6f;

        GUIStyle _centro, _esquina, _alerta, _sombra, _sombraEsquina, _sombraAlerta, _avisoEstilo, _sombraAviso, _miraAviso, _chico, _chicoOscuro, _grande;
        GameManager _gm;
        SaludJugador _salud;
        ExtintorJugador _ext;
        string _aviso;
        float _avisoHasta;

        void Awake()
        {
            if (interactor == null) interactor = GetComponent<InteractorJugador>();
            _salud = GetComponent<SaludJugador>();
        }

        void Start()
        {
            _gm = GameManager.Instance;
            if (_gm != null)
            {
                _gm.OnSalidaBloqueada += AlBloquearse;
                _gm.OnAviso += MostrarAviso;
            }
        }

        void OnDestroy()
        {
            if (_gm != null)
            {
                _gm.OnSalidaBloqueada -= AlBloquearse;
                _gm.OnAviso -= MostrarAviso;
            }
        }

        void AlBloquearse(string salida)
        {
            string nombre = salida == EdificioFICCT.SalidaPrincipal ? "la salida principal"
                : salida == EdificioFICCT.SalidaEmergencia ? "la salida de emergencia" : salida;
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
        }

        void OnGUI()
        {
            CrearEstilos();
            float w = Screen.width, h = Screen.height;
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
            var r = new Rect(16f, 12f, w - 32f, 32f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), texto, estilo == _alerta ? _sombraAlerta : _sombraEsquina);
            GUI.Label(r, texto, estilo);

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
                var rc = new Rect(16f, 42f, w - 32f, 28f);
                GUI.Label(new Rect(rc.x + 1, rc.y + 1, rc.width, rc.height), conteo, _sombraEsquina);
                GUI.Label(rc, conteo, _esquina);
            }
            if (gm.Estado == EstadoSimulacro.Emergencia && gm.EsperandoConteo)
                Sombreado(new Rect(0, h * 0.3f, w, 30f),
                    $"Esperando a los que vienen detrás… ({Mathf.CeilToInt(gm.esperaMaximaConteo - gm.SegundosEsperandoConteo)} s)", _centro);

            // Aviso grande
            var aviso = AvisoVisible;
            if (aviso != null)
            {
                var ra = new Rect(0, h * 0.2f, w, 40f);
                GUI.Label(new Rect(ra.x + 2, ra.y + 2, ra.width, ra.height), aviso, _sombraAviso);
                GUI.Label(ra, aviso, _avisoEstilo);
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
                GUI.Label(new Rect(bx + 6, by - 2, bw, bh + 4), $"Vida {Mathf.CeilToInt(_salud.Vida)}", _chico);
                if (humo != null && humo.DensidadJugador > 0.05f && !_salud.Muerto)
                    GUI.Label(new Rect(bx + bw + 12, by - 2, 420, bh + 4),
                        humo.ExposicionJugador > 0.15f ? "¡Humo! Agáchate (C) y sal de aquí" : "Hay humo en el ambiente", _chico);
            }
            if (_ext != null && _ext.Tiene)
            {
                float y2 = by + bh + 8f;
                Rellenar(new Rect(bx - 2, y2 - 2, bw + 4, bh + 4), new Color(0, 0, 0, 0.6f));
                Rellenar(new Rect(bx, y2, bw * _ext.Carga, bh), new Color(0.85f, 0.9f, 1f, 0.9f));
                GUI.Label(new Rect(bx + 6, y2 - 2, bw, bh + 4), _ext.Carga > 0f ? $"Extintor {Mathf.RoundToInt(_ext.Carga * 100f)}%" : "Extintor vacío", _ext.Carga > 0.25f ? _chicoOscuro : _chico);
            }

            if (Cursor.lockState != CursorLockMode.Locked)
                GUI.Label(new Rect(16f, h - 110f, w, 30f), "Cursor libre: haz clic en la vista para volver a controlar", _esquina);
        }

        static void Rellenar(Rect r, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        void Sombreado(Rect r, string t, GUIStyle s)
        {
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), t, _sombra);
            GUI.Label(r, t, s);
        }

        static string Formato(float s) => $"{(int)(s / 60f):00}:{s % 60f:00.0}";
    }
}
