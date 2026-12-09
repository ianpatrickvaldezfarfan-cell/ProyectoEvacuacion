using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FICCT.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace FICCT.Emergencia
{
    /// <summary>
    /// Iluminación del edificio (va bajo "Gameplay/Iluminacion"). Al iniciar la emergencia:
    ///  1. "Corte": las luces normales del techo (focos "Luz_Techo_*" y tubos "Tubo" de las "Lampara_*") parpadean
    ///     unas veces y se apagan.
    ///  2. Se encienden las luces de emergencia "LuzEmergencia_*" (foco "Luz" + "Lente" emisiva), blancas/naranjas y suaves.
    ///  3. Baja la luz ambiente (sonda SH y reflejos del cielo) para que se note el cambio.
    /// Las luces direccionales (el sol) no se tocan. Todo se busca por nombre dentro de FICCT_Edificio.
    /// Rendimiento: solo los focos más cercanos a la cámara están encendidos (maxFocosTecho / maxLucesEmergencia);
    /// el resto del edificio se ve iluminado por la emisión de los tubos y la luz ambiente, que no cuestan luces.
    /// </summary>
    public class SistemaIluminacion : MonoBehaviour
    {
        [Header("Corte de luz")]
        [Tooltip("Retraso desde la alarma hasta el corte")] [Min(0)] public float retrasoCorte = 0.6f;
        [Tooltip("Secuencia del parpadeo: duraciones alternando apagado/encendido (s)")]
        public float[] parpadeo = { 0.08f, 0.12f, 0.05f, 0.22f, 0.1f, 0.06f, 0.04f };
        [Tooltip("Segundos a oscuras antes de que entren las luces de emergencia (batería)")] [Min(0)] public float esperaEmergencia = 0.5f;

        [Header("Luz ambiente durante la emergencia")]
        [Range(0f, 1f)] public float factorAmbiente = 0.22f;
        [Range(0f, 1f)] public float factorReflejos = 0.3f;

        [Header("Rendimiento (luces en tiempo real)")]
        [Tooltip("Máximo de focos del techo encendidos a la vez: los más cercanos a la cámara")] [Min(0)] public int maxFocosTecho = 24;
        [Tooltip("Máximo de luces de emergencia encendidas a la vez: las más cercanas a la cámara")] [Min(0)] public int maxLucesEmergencia = 20;
        [Tooltip("Cada cuántos segundos se recalcula qué luces quedan encendidas")] [Min(0.05f)] public float intervaloSeleccion = 0.4f;
        [Tooltip("Peso de la distancia vertical (otro piso casi no se ve)")] public float pesoVertical = 4f;

        [Header("Luces de emergencia")]
        [Tooltip("Multiplica la intensidad de los focos de emergencia (son de baja intensidad)")] [Range(0f, 2f)] public float brilloEmergencia = 0.65f;
        [Tooltip("Brillo de la lente (emisión HDR) cuando está encendida")] public float emisionLente = 3f;
        [Tooltip("Segundos de encendido gradual")] [Min(0.01f)] public float rampaEmergencia = 0.35f;

        public enum EstadoLuz { Normal, Corte, Emergencia }
        public EstadoLuz Estado { get; private set; } = EstadoLuz.Normal;
        public List<Light> LucesTecho { get; } = new List<Light>();
        public List<Renderer> Tubos { get; } = new List<Renderer>();
        public List<Light> LucesEmergencia { get; } = new List<Light>();
        public bool TechoEncendido { get; private set; } = true;
        public bool EmergenciaEncendida { get; private set; }

        class Equipo { public Light luz; public float intensidad; public List<Renderer> lentes = new List<Renderer>(); }
        readonly List<Equipo> _equipos = new List<Equipo>();
        readonly List<Material> _materialesEncendidos = new List<Material>();
        readonly Dictionary<Material, Material> _apagado = new Dictionary<Material, Material>();
        readonly HashSet<Light> _cercanas = new HashSet<Light>();
        float _proximaSeleccion;
        MaterialPropertyBlock _mpb;
        static readonly int IdEmision = Shader.PropertyToID("_EmissionColor");

        GameManager _gm;
        bool _ambienteGuardado;
        SphericalHarmonicsL2 _probeOriginal;
        float _reflejosOriginal;
        AmbientMode _modoOriginal;
        Color _cieloOriginal, _ecuadorOriginal, _sueloOriginal;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            var raiz = EdificioFICCT.Raiz;
            if (raiz == null) { Debug.LogWarning("[SistemaIluminacion] No hay FICCT_Edificio.", this); return; }
            foreach (var l in raiz.GetComponentsInChildren<Light>(true))
            {
                if (l.type == LightType.Directional) continue; // el sol no cambia
                if (l.name.StartsWith("Luz_Techo")) LucesTecho.Add(l);
                else if (l.name == "Luz" && l.transform.parent != null && l.transform.parent.name.StartsWith("LuzEmergencia_"))
                {
                    var eq = new Equipo { luz = l, intensidad = l.intensity };
                    foreach (Transform h in l.transform.parent)
                        if (h.name == "Lente" && h.TryGetComponent<Renderer>(out var r)) eq.lentes.Add(r);
                    l.enabled = false;
                    _equipos.Add(eq);
                    LucesEmergencia.Add(l);
                }
            }
            foreach (var r in raiz.GetComponentsInChildren<Renderer>(true))
                if (r.name == "Tubo" && r.transform.parent != null && r.transform.parent.name.StartsWith("Lampara_"))
                {
                    Tubos.Add(r);
                    var m = r.sharedMaterial;
                    if (m != null && !_apagado.ContainsKey(m))
                    {
                        // Versión "apagada" del tubo (sin emisión, algo gris): todos los tubos comparten la misma.
                        var off = new Material(m) { name = m.name + " (apagado)" };
                        off.DisableKeyword("_EMISSION");
                        if (off.HasProperty(IdEmision)) off.SetColor(IdEmision, Color.black);
                        if (off.HasProperty("_BaseColor")) off.SetColor("_BaseColor", new Color(0.62f, 0.63f, 0.64f));
                        _apagado[m] = off;
                        _materialesEncendidos.Add(m);
                    }
                }
            ApagarLentes();
            Seleccionar();
            AplicarLuces();
        }

        void Update()
        {
            if (Time.time < _proximaSeleccion) return;
            _proximaSeleccion = Time.time + intervaloSeleccion;
            Seleccionar();
            AplicarLuces();
        }

        /// <summary>Elige los focos de techo y de emergencia más cercanos a la cámara.</summary>
        void Seleccionar()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var p = cam.transform.position;
            float Costo(Light l)
            {
                var d = l.transform.position - p;
                return new Vector2(d.x, d.z).magnitude + Mathf.Abs(d.y) * pesoVertical;
            }
            _cercanas.Clear();
            foreach (var l in LucesTecho.Where(l => l != null).OrderBy(Costo).Take(maxFocosTecho)) _cercanas.Add(l);
            foreach (var l in LucesEmergencia.Where(l => l != null).OrderBy(Costo).Take(maxLucesEmergencia)) _cercanas.Add(l);
        }

        void AplicarLuces()
        {
            foreach (var l in LucesTecho) if (l != null) l.enabled = TechoEncendido && _cercanas.Contains(l);
            foreach (var l in LucesEmergencia) if (l != null) l.enabled = EmergenciaEncendida && _cercanas.Contains(l);
        }

        void Start()
        {
            _gm = GameManager.Instance;
            if (_gm == null) return;
            _gm.OnEmergenciaIniciada += AlIniciarEmergencia;
            if (_gm.Estado == EstadoSimulacro.Emergencia) AlIniciarEmergencia();
        }

        void OnDestroy()
        {
            if (_gm != null) _gm.OnEmergenciaIniciada -= AlIniciarEmergencia;
            RestaurarAmbiente();
            foreach (var off in _apagado.Values) if (off != null) Destroy(off);
        }

        void AlIniciarEmergencia()
        {
            if (Estado != EstadoLuz.Normal) return;
            StartCoroutine(Corte());
        }

        IEnumerator Corte()
        {
            Estado = EstadoLuz.Corte;
            if (retrasoCorte > 0f) yield return new WaitForSeconds(retrasoCorte);
            // Parpadeo del corte: apagado, encendido, apagado...
            for (int i = 0; i < parpadeo.Length; i++)
            {
                FijarTecho(i % 2 == 1);
                yield return new WaitForSeconds(parpadeo[i]);
            }
            FijarTecho(false);
            BajarAmbiente();
            if (esperaEmergencia > 0f) yield return new WaitForSeconds(esperaEmergencia);

            // Entran las luces de emergencia (rampa corta)
            foreach (var e in _equipos) e.luz.intensity = 0f;
            EmergenciaEncendida = true;
            AplicarLuces();
            for (float t = 0f; t < rampaEmergencia; t += Time.deltaTime)
            {
                FijarEmergencia(t / rampaEmergencia);
                yield return null;
            }
            FijarEmergencia(1f);
            Estado = EstadoLuz.Emergencia;
        }

        /// <summary>Enciende/apaga las luces normales del techo (focos y tubos).</summary>
        public void FijarTecho(bool encendido)
        {
            TechoEncendido = encendido;
            foreach (var l in LucesTecho) if (l != null) l.enabled = encendido && _cercanas.Contains(l);
            foreach (var r in Tubos)
            {
                if (r == null) continue;
                var actual = r.sharedMaterial;
                if (encendido)
                {
                    foreach (var kv in _apagado) if (actual == kv.Value) { r.sharedMaterial = kv.Key; break; }
                }
                else if (actual != null && _apagado.TryGetValue(actual, out var off)) r.sharedMaterial = off;
            }
        }

        void FijarEmergencia(float k)
        {
            foreach (var e in _equipos)
            {
                e.luz.intensity = e.intensidad * brilloEmergencia * k;
                var c = e.luz.color * (emisionLente * k);
                foreach (var r in e.lentes)
                {
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(IdEmision, c);
                    r.SetPropertyBlock(_mpb);
                }
            }
        }

        void ApagarLentes()
        {
            foreach (var e in _equipos)
                foreach (var r in e.lentes)
                {
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(IdEmision, Color.black);
                    r.SetPropertyBlock(_mpb);
                }
        }

        void BajarAmbiente()
        {
            if (_ambienteGuardado) return;
            _ambienteGuardado = true;
            _probeOriginal = RenderSettings.ambientProbe;
            _reflejosOriginal = RenderSettings.reflectionIntensity;
            _modoOriginal = RenderSettings.ambientMode;
            _cieloOriginal = RenderSettings.ambientSkyColor;
            _ecuadorOriginal = RenderSettings.ambientEquatorColor;
            _sueloOriginal = RenderSettings.ambientGroundColor;
            if (_modoOriginal != AmbientMode.Skybox)
            {
                // Degradado / color plano: Unity recalcula la sonda a partir de los colores.
                RenderSettings.ambientSkyColor = Escalar(_cieloOriginal, factorAmbiente);
                RenderSettings.ambientEquatorColor = Escalar(_ecuadorOriginal, factorAmbiente);
                RenderSettings.ambientGroundColor = Escalar(_sueloOriginal, factorAmbiente);
            }
            else RenderSettings.ambientProbe = _probeOriginal * factorAmbiente;
            RenderSettings.reflectionIntensity = _reflejosOriginal * factorReflejos;
        }

        /// <summary>Escala la luz en espacio lineal (los colores de RenderSettings están en gamma).</summary>
        static Color Escalar(Color c, float k)
        {
            var l = c.linear;
            var g = new Color(l.r * k, l.g * k, l.b * k).gamma;
            return new Color(g.r, g.g, g.b, c.a);
        }

        void RestaurarAmbiente()
        {
            if (!_ambienteGuardado) return;
            _ambienteGuardado = false;
            if (_modoOriginal != AmbientMode.Skybox)
            {
                RenderSettings.ambientSkyColor = _cieloOriginal;
                RenderSettings.ambientEquatorColor = _ecuadorOriginal;
                RenderSettings.ambientGroundColor = _sueloOriginal;
            }
            else RenderSettings.ambientProbe = _probeOriginal;
            RenderSettings.reflectionIntensity = _reflejosOriginal;
        }

        /// <summary>Número de luces en tiempo real (no direccionales) encendidas ahora mismo en el edificio.</summary>
        public int LucesActivas()
        {
            int n = 0;
            var raiz = EdificioFICCT.Raiz;
            if (raiz == null) return 0;
            foreach (var l in raiz.GetComponentsInChildren<Light>())
                if (l.enabled && l.type != LightType.Directional) n++;
            return n;
        }
    }
}
