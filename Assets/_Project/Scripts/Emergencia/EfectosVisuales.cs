using UnityEngine;
using UnityEngine.Rendering;

namespace FICCT.Emergencia
{
    /// <summary>
    /// Materiales y texturas de partículas generados por código (sin assets), compartidos por fuego, humo y extintor.
    /// El shader de partículas lo fija GestorFuego desde una referencia serializada (así entra en la build).
    /// </summary>
    public static class EfectosVisuales
    {
        public static Shader ShaderParticulas;

        static Texture2D _suave;
        static Material _fuego, _humo, _chorro, _lit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() { _suave = null; _fuego = _humo = _chorro = _lit = null; ShaderParticulas = null; }

        /// <summary>Disco blanco con borde suave (alfa).</summary>
        public static Texture2D TexturaSuave
        {
            get
            {
                if (_suave != null) return _suave;
                const int N = 64;
                _suave = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Particula_Suave", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a * (3f - 2f * a);
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                _suave.SetPixels32(px);
                _suave.Apply(false, true);
                return _suave;
            }
        }

        public static Material Fuego => _fuego != null ? _fuego : (_fuego = Particulas("Fuego_Particulas", true));
        public static Material Humo => _humo != null ? _humo : (_humo = Particulas("Humo_Particulas", false));
        public static Material Chorro => _chorro != null ? _chorro : (_chorro = Particulas("Chorro_Particulas", false));

        /// <summary>Material Lit compartido (el color va por MaterialPropertyBlock).</summary>
        public static Material Lit
        {
            get
            {
                if (_lit != null) return _lit;
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _lit = new Material(sh) { name = "Efectos_Lit" };
                return _lit;
            }
        }

        static Material Particulas(string nombre, bool aditivo)
        {
            var sh = ShaderParticulas;
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find(aditivo ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended");
            var m = new Material(sh) { name = nombre };
            m.SetTexture("_BaseMap", TexturaSuave);
            m.SetTexture("_MainTex", TexturaSuave);
            m.SetColor("_BaseColor", Color.white);
            // Transparente (URP): alfa normal o aditivo.
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", aditivo ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", aditivo ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", aditivo ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        /// <summary>Crea un ParticleSystem detenido y vacío, listo para configurar y luego Play().</summary>
        public static ParticleSystem CrearSistema(string nombre, Transform padre, Material material, int maxParticulas)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticulas;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        public static Gradient Degradado(params (float t, Color c)[] claves)
        {
            var g = new Gradient();
            var cs = new GradientColorKey[claves.Length];
            var al = new GradientAlphaKey[claves.Length];
            for (int i = 0; i < claves.Length; i++)
            {
                cs[i] = new GradientColorKey(claves[i].c, claves[i].t);
                al[i] = new GradientAlphaKey(claves[i].c.a, claves[i].t);
            }
            g.SetKeys(cs, al);
            return g;
        }
    }
}
