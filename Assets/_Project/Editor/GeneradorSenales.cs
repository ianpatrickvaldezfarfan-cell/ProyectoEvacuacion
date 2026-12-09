// GeneradorSenales.cs — Texturas y materiales de las señales de SALIDA (los usa FICCTBuilder).
//
// La textura es una MÁSCARA: blanco = texto "SALIDA" + flecha, negro = fondo. El color (verde / rojo), el
// parpadeo y el brillo los pone el Shader Graph Assets/_Project/Shaders/SenalSalida.shadergraph.
// El texto se dibuja con una tipografía de trazos (segmentos y arcos con antialiasing), sin fuentes externas:
// así la textura se regenera igual en cualquier máquina.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FICCT.EditorTools
{
    public static class GeneradorSenales
    {
        public enum Flecha { Ninguna, Izquierda, Derecha, Arriba, Abajo }

        public const string RutaShader = "Assets/_Project/Shaders/SenalSalida.shadergraph";
        public const string CarpetaTexturas = "Assets/_Project/Textures/Senales";
        public const int AnchoTextura = 1024, AltoTextura = 256;

        /// <summary>Una variante de señal: líneas de texto (con su tamaño relativo) y la flecha.</summary>
        public struct Variante
        {
            public string Nombre;
            public string[] Lineas;
            public float[] Tamanos;
            public Flecha Flecha;
            public Variante(string nombre, Flecha flecha, params (string texto, float tam)[] lineas)
            {
                Nombre = nombre; Flecha = flecha;
                Lineas = lineas.Select(l => l.texto).ToArray();
                Tamanos = lineas.Select(l => l.tam).ToArray();
            }
        }

        /// <summary>Material de la señal (shader graph + textura de la variante). Si el shader no se importó, null.</summary>
        public static Material Material(Variante v, string carpetaMateriales)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(RutaShader);
            if (shader == null)
            {
                Debug.LogError("[FICCT] No se encontró el Shader Graph " + RutaShader + " (¿no se importó?).");
                return null;
            }
            var tex = Textura(v);
            string ruta = carpetaMateriales + "/Senal_" + v.Nombre + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, ruta);
            }
            else if (m.shader != shader) m.shader = shader;
            m.SetTexture("_TexturaSenal", tex);
            m.SetFloat("_Estado", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ textura
        public static Texture2D Textura(Variante v)
        {
            Asegurar(CarpetaTexturas);
            string ruta = CarpetaTexturas + "/Senal_" + v.Nombre + ".png";
            var png = Dibujar(v).EncodeToPNG();
            bool cambia = !File.Exists(ruta) || !File.ReadAllBytes(ruta).SequenceEqual(png);
            if (cambia)
            {
                File.WriteAllBytes(ruta, png);
                AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceUpdate);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
            if (imp != null && (imp.sRGBTexture || imp.wrapMode != TextureWrapMode.Clamp || imp.anisoLevel != 8 || !imp.mipmapEnabled))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;                 // máscara lineal
                imp.alphaSource = TextureImporterAlphaSource.None;
                imp.mipmapEnabled = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 8;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        }

        static Texture2D Dibujar(Variante v)
        {
            int W = AnchoTextura, H = AltoTextura;
            var cob = new float[W * H];
            const float margen = 18f;

            // Flecha (a la izquierda, salvo que apunte a la derecha)
            float x0 = margen, x1 = W - margen;
            if (v.Flecha != Flecha.Ninguna)
            {
                float lado = H - 2f * margen - 16f;
                bool derecha = v.Flecha == Flecha.Derecha;
                var c = new Vector2(derecha ? W - margen - lado / 2f : margen + lado / 2f, H / 2f);
                float ang = v.Flecha switch { Flecha.Derecha => 0f, Flecha.Arriba => 90f, Flecha.Izquierda => 180f, _ => -90f };
                DibujarFlecha(cob, W, H, c, lado, ang);
                if (derecha) x1 -= lado + 24f; else x0 += lado + 24f;
            }

            // Texto: escala que hace caber todas las líneas en el área libre
            const float espacio = 0.12f, interlinea = 0.38f, grosor = 0.17f;
            float altoDisp = H - 2f * margen - 10f;
            float anchoDisp = x1 - x0;
            float altoEm = v.Tamanos.Sum() + interlinea * (v.Lineas.Length - 1) * v.Tamanos.Min();
            float anchoEm = v.Lineas.Select((l, i) => AnchoLinea(l, espacio) * v.Tamanos[i]).Max();
            float k = Mathf.Min(anchoDisp / anchoEm, altoDisp / altoEm);
            float y = H / 2f + altoEm * k / 2f;
            for (int i = 0; i < v.Lineas.Length; i++)
            {
                float s = k * v.Tamanos[i];
                y -= s;
                float x = x0 + (anchoDisp - AnchoLinea(v.Lineas[i], espacio) * s) / 2f;
                foreach (char ch in v.Lineas[i].ToUpperInvariant())
                {
                    if (!Glifos.TryGetValue(ch, out var g)) g = Glifos[' '];
                    foreach (var trazo in g.trazos)
                        for (int j = 1; j < trazo.Length; j++)
                            Segmento(cob, W, H, new Vector2(x, y) + trazo[j - 1] * s, new Vector2(x, y) + trazo[j] * s, grosor * s / 2f);
                    x += (g.ancho + espacio) * s;
                }
                y -= interlinea * k * v.Tamanos.Min();
            }

            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, true);
            var px = new Color32[W * H];
            for (int i = 0; i < px.Length; i++)
            {
                byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(cob[i]) * 255f);
                px[i] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static float AnchoLinea(string linea, float espacio)
        {
            float a = 0f;
            foreach (char ch in linea.ToUpperInvariant())
                a += (Glifos.TryGetValue(ch, out var g) ? g.ancho : Glifos[' '].ancho) + espacio;
            return a - espacio;
        }

        static void DibujarFlecha(float[] cob, int W, int H, Vector2 c, float lado, float grados)
        {
            var rot = Quaternion.Euler(0f, 0f, grados);
            Vector2 P(float x, float y) { var p = rot * new Vector3(x, y, 0f); return c + new Vector2(p.x, p.y) * lado; }
            // Astil + punta (polígonos convexos en sentido antihorario)
            Poligono(cob, W, H, new[] { P(-0.46f, -0.12f), P(0.04f, -0.12f), P(0.04f, 0.12f), P(-0.46f, 0.12f) });
            Poligono(cob, W, H, new[] { P(0.0f, -0.42f), P(0.48f, 0f), P(0.0f, 0.42f) });
        }

        // ------------------------------------------------------------------ rasterizado con antialiasing
        static void Segmento(float[] cob, int W, int H, Vector2 a, Vector2 b, float r)
        {
            int xa = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r - 1)), xb = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r + 1));
            int ya = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r - 1)), yb = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r + 1));
            var ab = b - a;
            float l2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
            for (int y = ya; y <= yb; y++)
                for (int x = xa; x <= xb; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
                    float d = Vector2.Distance(p, a + ab * t);
                    float v = Mathf.Clamp01(r - d + 0.5f);
                    int i = y * W + x;
                    if (v > cob[i]) cob[i] = v;
                }
        }

        static void Poligono(float[] cob, int W, int H, Vector2[] pts)
        {
            float minx = pts.Min(p => p.x), maxx = pts.Max(p => p.x), miny = pts.Min(p => p.y), maxy = pts.Max(p => p.y);
            for (int y = Mathf.Max(0, (int)miny - 1); y <= Mathf.Min(H - 1, (int)maxy + 1); y++)
                for (int x = Mathf.Max(0, (int)minx - 1); x <= Mathf.Min(W - 1, (int)maxx + 1); x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = float.MaxValue;
                    for (int j = 0; j < pts.Length; j++)
                    {
                        var a = pts[j]; var e = pts[(j + 1) % pts.Length] - a;
                        d = Mathf.Min(d, (e.x * (p.y - a.y) - e.y * (p.x - a.x)) / e.magnitude); // >0 dentro
                    }
                    float v = Mathf.Clamp01(d + 0.5f);
                    int i = y * W + x;
                    if (v > cob[i]) cob[i] = v;
                }
        }

        // ------------------------------------------------------------------ tipografía de trazos (altura de mayúscula = 1)
        static readonly Dictionary<char, (float ancho, Vector2[][] trazos)> Glifos = CrearGlifos();

        static Dictionary<char, (float, Vector2[][])> CrearGlifos()
        {
            const float b = 0.085f, t = 0.915f; // líneas base y superior del trazo (medio grosor hacia adentro)
            Vector2 P(float x, float y) => new Vector2(x, y);
            Vector2[] L(params Vector2[] p) => p;
            Vector2[] Arco(float cx, float cy, float rx, float ry, float desde, float hasta, int n = 24)
            {
                var r = new Vector2[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    float a = Mathf.Deg2Rad * Mathf.Lerp(desde, hasta, i / (float)n);
                    r[i] = P(cx + rx * Mathf.Cos(a), cy + ry * Mathf.Sin(a));
                }
                return r;
            }
            Vector2[] Unir(params Vector2[][] partes) => partes.SelectMany(p => p).ToArray();

            return new Dictionary<char, (float, Vector2[][])>
            {
                [' '] = (0.32f, new Vector2[0][]),
                ['-'] = (0.42f, new[] { L(P(0.085f, 0.45f), P(0.335f, 0.45f)) }),
                ['A'] = (0.74f, new[] { L(P(0.085f, b), P(0.37f, t), P(0.655f, b)), L(P(0.2f, 0.36f), P(0.54f, 0.36f)) }),
                ['C'] = (0.68f, new[] { Arco(0.37f, 0.5f, 0.285f, 0.415f, 42f, 318f) }),
                ['D'] = (0.68f, new[] { Unir(L(P(0.3f, b), P(0.085f, b), P(0.085f, t), P(0.3f, t)), Arco(0.3f, 0.5f, 0.295f, 0.415f, 90f, -90f)) }),
                ['E'] = (0.58f, new[] { L(P(0.5f, t), P(0.085f, t), P(0.085f, b), P(0.5f, b)), L(P(0.085f, 0.5f), P(0.43f, 0.5f)) }),
                ['G'] = (0.72f, new[] { Unir(Arco(0.38f, 0.5f, 0.295f, 0.415f, 42f, 360f), L(P(0.675f, 0.5f), P(0.675f, 0.44f), P(0.43f, 0.44f))) }),
                ['I'] = (0.17f, new[] { L(P(0.085f, b), P(0.085f, t)) }),
                ['L'] = (0.54f, new[] { L(P(0.085f, t), P(0.085f, b), P(0.47f, b)) }),
                ['M'] = (0.86f, new[] { L(P(0.085f, b), P(0.085f, t), P(0.43f, 0.3f), P(0.775f, t), P(0.775f, b)) }),
                ['N'] = (0.72f, new[] { L(P(0.085f, b), P(0.085f, t), P(0.635f, b), P(0.635f, t)) }),
                ['R'] = (0.66f, new[] { Unir(L(P(0.085f, b), P(0.085f, t), P(0.33f, t)), Arco(0.33f, 0.7f, 0.235f, 0.215f, 90f, -90f), L(P(0.33f, 0.485f), P(0.085f, 0.485f))),
                                       L(P(0.31f, 0.485f), P(0.58f, b)) }),
                ['S'] = (0.64f, new[] { Unir(Arco(0.32f, 0.705f, 0.235f, 0.21f, 25f, 270f), Arco(0.32f, 0.285f, 0.235f, 0.2f, 90f, -155f)) }),
            };
        }

        static void Asegurar(string ruta)
        {
            if (AssetDatabase.IsValidFolder(ruta)) return;
            int i = ruta.LastIndexOf('/');
            Asegurar(ruta.Substring(0, i));
            AssetDatabase.CreateFolder(ruta.Substring(0, i), ruta.Substring(i + 1));
        }
    }
}
