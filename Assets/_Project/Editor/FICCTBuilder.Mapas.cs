// FICCTBuilder.Mapas.cs — Carteles "USTED ESTÁ AQUÍ" junto a la escalera de cada piso.
//
// Cada cartel es una placa con un plano del piso (textura generada aquí: salas, pasillos, escalera, ascensores,
// salidas, ruta de evacuación y el punto rojo de "usted está aquí") y textos TMP (título, piso, leyenda, etiquetas).
// El plano está orientado como lo ve quien está parado delante (arriba = hacia dónde mira), como piden las normas
// de planos de evacuación: en la PB el cartel mira al hall (plano apaisado); en los pisos superiores está en el muro
// lateral de la escalera (arriba = hacia la escalera, plano vertical).

using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FICCT.EditorTools
{
    public static partial class FICCTBuilder
    {
        public const string CarpetaMapas = "Assets/_Project/Textures/Mapas";
        public static Vector2 TamMapaPB = new Vector2(1.3f, 0.78f);
        public static Vector2 TamMapaPiso = new Vector2(0.5f, 1.3f);

        static readonly Color32 ColPapel = new Color32(250, 249, 244, 255);
        static readonly Color32 ColPiso = new Color32(236, 236, 230, 255);
        static readonly Color32 ColMuro = new Color32(55, 58, 64, 255);
        static readonly Color32 ColCirculacion = new Color32(252, 236, 180, 255);
        static readonly Color32 ColSala = new Color32(200, 216, 232, 255);
        static readonly Color32 ColBordeSala = new Color32(95, 100, 110, 255);
        static readonly Color32 ColAscensor = new Color32(160, 160, 165, 255);
        static readonly Color32 ColVerde = new Color32(30, 150, 75, 255);
        static readonly Color32 ColRojo = new Color32(212, 32, 32, 255);
        static readonly Color32 ColBlanco = new Color32(255, 255, 255, 255);

        static void ConstruirMapas(Transform raiz)
        {
            AsegurarCarpeta(CarpetaMapas);
            for (int p = 0; p <= PisosSuperiores; p++)
            {
                var hall = _salas.FirstOrDefault(s => s.Nombre == NombrePiso(p) + "_Hall_Escalera");
                if (hall == null) continue;
                float y = Y(p);
                if (p == 0)
                {
                    // Muro de la Sala de Docentes (cara al hall), entre su cartel y la esquina.
                    float xPuerta = (MuroEscX + T / 2f + LargoNucleo) / 2f;
                    float x = Mathf.Min(xPuerta + AnchoPuerta / 2f + 0.45f + 0.35f + 0.1f + TamMapaPB.x / 2f, LargoNucleo - 0.1f - TamMapaPB.x / 2f);
                    MapaUstedEstaAqui(hall.T, p, V(x, y + 1.5f, PB_FondoHallZ - T / 2f), Vector3.back, TamMapaPB);
                }
                else // muro lateral de la escalera, entre el pulsador y el extintor, bajo la sirena
                    MapaUstedEstaAqui(hall.T, p, V(MuroEscX + T / 2f, y + 1.42f, EscZIni + 2.6f), Vector3.right, TamMapaPiso);
            }
        }

        static void MapaUstedEstaAqui(Transform padre, int p, Vector3 superficie, Vector3 normal, Vector2 tam)
        {
            var n = normal.normalized;
            float ancho = tam.x, alto = tam.y;
            var g = new GameObject("Mapa_UstedEstaAqui_" + NombrePiso(p));
            g.transform.SetParent(padre, false);
            g.transform.SetPositionAndRotation(superficie + n * 0.012f, Quaternion.LookRotation(-n, Vector3.up));
            Montar(g.transform, -n);
            var placa = Caja("Placa", g.transform, g.transform.position, V(ancho, alto, 0.02f), mPalanca, false);
            placa.transform.localRotation = Quaternion.identity;
            placa.transform.localPosition = Vector3.zero;

            bool vertical = alto > ancho;
            const float m = 0.03f, zTexto = -(0.01f + SeparacionTexto);
            float hTitulo = vertical ? 0.15f : 0.12f, hLeyenda = vertical ? 0.11f : 0.07f;
            float qx0 = -ancho / 2f + m, qx1 = ancho / 2f - m, qy0 = -alto / 2f + m + hLeyenda, qy1 = alto / 2f - m - hTitulo;
            float qw = qx1 - qx0, qh = qy1 - qy0;

            // Plano: arriba = hacia dónde mira el lector (hacia el muro), derecha = su derecha.
            Vector3 derecha = g.transform.right, arriba = -n;
            Vector3 aqui = superficie + n * 0.6f;
            float ppm = Mathf.Min(1024f / qw, 1024f / qh, 900f);
            int tw = Mathf.RoundToInt(qw * ppm), th = Mathf.RoundToInt(qh * ppm);
            var lz = new Lienzo(tw, th, derecha, arriba);
            lz.Encuadrar(-1.3f, -1.3f, L + 1.3f, W + 1.3f);
            var etiquetas = DibujarPlano(lz, p, aqui);

            string piso = NombrePiso(p);
            var mat = MaterialMapa(piso, GuardarTextura(lz, piso));
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); // mira hacia -Z local (hacia el lector)
            quad.name = "Plano";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(g.transform, false);
            quad.transform.localPosition = V((qx0 + qx1) / 2f, (qy0 + qy1) / 2f, -0.0105f);
            quad.transform.localScale = V(qw, qh, 1f);
            var qr = quad.GetComponent<MeshRenderer>();
            qr.sharedMaterial = mat;
            qr.shadowCastingMode = ShadowCastingMode.Off;

            var oscuro = new Color(0.1f, 0.1f, 0.13f);
            TextoEnPlaca(g.transform, "Texto_Titulo", "USTED ESTÁ AQUÍ", V(0, qy1 + hTitulo * 0.62f, zTexto), false,
                new Vector2(ancho - 2 * m, hTitulo * 0.5f), new Color(0.8f, 0.1f, 0.1f));
            TextoEnPlaca(g.transform, "Texto_Piso", p == 0 ? "PLANTA BAJA" : "PISO " + p, V(0, qy1 + hTitulo * 0.2f, zTexto), false,
                new Vector2(ancho - 2 * m, hTitulo * 0.3f), oscuro);
            string rojo = "<color=#D42020>ROJO</color>: usted está aquí";
            string verde = vertical ? "<color=#1E964B>VERDE</color>: ruta de evacuación" : "<color=#1E964B>VERDE</color>: salida y ruta de evacuación";
            if (vertical)
            {
                TextoEnPlaca(g.transform, "Texto_Leyenda_1", rojo, V(0, qy0 - hLeyenda * 0.3f, zTexto), false, new Vector2(ancho - 2 * m, hLeyenda * 0.36f), oscuro);
                TextoEnPlaca(g.transform, "Texto_Leyenda_2", verde, V(0, qy0 - hLeyenda * 0.72f, zTexto), false, new Vector2(ancho - 2 * m, hLeyenda * 0.36f), oscuro);
            }
            else
                TextoEnPlaca(g.transform, "Texto_Leyenda", rojo + "     " + verde, V(0, qy0 - hLeyenda * 0.5f, zTexto), false,
                    new Vector2(ancho - 2 * m, hLeyenda * 0.6f), oscuro);

            // Etiquetas sobre el plano
            float alturaEtiqueta = Mathf.Clamp(qh * 0.045f, 0.018f, 0.03f);
            foreach (var (texto, x, z, blanco) in etiquetas)
            {
                var px = lz.APixel(x, z);
                float lx = qx0 + px.x / tw * qw, ly = qy0 + px.y / th * qh;
                float an = Mathf.Min(qw * 0.45f, texto.Length * alturaEtiqueta * 0.75f);
                lx = Mathf.Clamp(lx, qx0 + an / 2f, qx1 - an / 2f);
                ly = Mathf.Clamp(ly, qy0 + alturaEtiqueta / 2f, qy1 - alturaEtiqueta / 2f);
                TextoEnPlaca(g.transform, "Texto_Etiqueta_" + texto.Replace(' ', '_'), texto, V(lx, ly, zTexto), false,
                    new Vector2(an, alturaEtiqueta), blanco ? Color.white : new Color(0.05f, 0.35f, 0.15f));
            }
        }

        /// <summary>Dibuja el piso 'p' y devuelve las etiquetas a poner encima (texto, x, z, en blanco).</summary>
        static List<(string, float, float, bool)> DibujarPlano(Lienzo lz, int p, Vector3 aqui)
        {
            var et = new List<(string, float, float, bool)>();
            string prefijo = NombrePiso(p) + "_";
            lz.Rellenar(ColPapel);
            lz.Rect(0, 0, L, W, ColPiso);

            var salas = _salas.Where(s => s.Nombre.StartsWith(prefijo) && !s.Nombre.Contains("Balcon")).ToList();
            bool Circula(Sala s) => s.Nombre.Contains("Pasillo") || s.Nombre.Contains("Hall") || s.Nombre.Contains("Vestibulo") || s.Nombre.Contains("Asientos");
            foreach (var s in salas.Where(Circula)) lz.Rect(s.X0, s.Z0, s.X1, s.Z1, ColCirculacion);
            foreach (var s in salas.Where(s => !Circula(s))) lz.Rect(s.X0, s.Z0, s.X1, s.Z1, ColSala);
            foreach (var s in salas.Where(s => !Circula(s))) lz.Borde(s.X0, s.Z0, s.X1, s.Z1, 2f, ColBordeSala);

            // Ascensores y escalera
            float xa1 = T + CantidadAscensores * AnchoAscensor;
            lz.Rect(T, T, xa1, T + FondoAscensor, ColAscensor);
            for (int i = 0; i <= CantidadAscensores; i++) lz.Linea(lz.APixel(T + i * AnchoAscensor, T), lz.APixel(T + i * AnchoAscensor, T + FondoAscensor), 2f, ColBordeSala);
            lz.Rect(TramoAX0, EscZIni, TramoBX1, W - T, ColVerde);
            for (float z = EscZIni + 0.3f; z < EscZDesc; z += 0.35f)
                lz.Linea(lz.APixel(TramoAX0 + 0.1f, z), lz.APixel(TramoBX1 - 0.1f, z), 1.5f, ColBlanco);
            float xDiv = (TramoAX1 + TramoBX0) / 2f;
            lz.Linea(lz.APixel(xDiv, EscZIni), lz.APixel(xDiv, EscZDesc), 3f, ColBlanco);

            lz.Borde(0, 0, L, W, 4f, ColMuro);

            // Salidas y ruta
            Vector2 A(float x, float z) => lz.APixel(x, z);
            float grosorRuta = Mathf.Max(4f, lz.Escala * 0.35f);
            if (p == 0)
            {
                et.Add(("ESCALERA", (TramoAX0 + TramoBX1) / 2f, (EscZDesc + W - T) / 2f, true));
                float xEmerg = PB_FinTiendaX + PB_AnchoPasilloPequeno / 2f;
                lz.Rect(PuertaPrincipalX - AnchoPuertaPrincipal / 2f, -0.3f, PuertaPrincipalX + AnchoPuertaPrincipal / 2f, 0.3f, ColVerde);
                lz.Rect(xEmerg - AnchoPuertaEmergencia / 2f, W - 0.3f, xEmerg + AnchoPuertaEmergencia / 2f, W + 0.3f, ColVerde);
                lz.Ruta(new[] { A(aqui.x, aqui.z), A(aqui.x, 4f), A(PuertaPrincipalX, 4f), A(PuertaPrincipalX, -1.1f) }, grosorRuta, ColVerde);
                lz.Ruta(new[] { A(aqui.x, 4f), A(PB_FinHallX - 0.5f, AnchoPasillo / 2f), A(xEmerg, AnchoPasillo / 2f), A(xEmerg, W + 1.1f) }, grosorRuta, ColVerde);
                et.Add(("SALIDA", PuertaPrincipalX + AnchoPuertaPrincipal / 2f + 2.2f, -0.65f, false));
                et.Add(("SALIDA DE EMERGENCIA", xEmerg - 6f, W + 0.65f, false));
            }
            else
            {
                float xb = (TramoBX0 + TramoBX1) / 2f, zFuera = EscZIni - 0.8f;
                lz.Ruta(new[] { A(aqui.x, aqui.z), A(aqui.x, zFuera), A(xb, zFuera), A(xb, EscZIni + 1.8f) }, grosorRuta, ColVerde);
                et.Add(("BAJAR A PB", xb, EscZIni - 4.2f, false));
            }

            // Usted está aquí
            var c = A(aqui.x, aqui.z);
            float r = Mathf.Max(7f, lz.Escala * 0.7f);
            lz.Disco(c, r * 1.9f, new Color32(212, 32, 32, 70));
            lz.Disco(c, r * 1.25f, ColBlanco);
            lz.Disco(c, r, ColRojo);
            return et;
        }

        static Texture2D GuardarTextura(Lienzo lz, string piso)
        {
            string ruta = CarpetaMapas + "/Mapa_" + piso + ".png";
            var tex = new Texture2D(lz.W, lz.H, TextureFormat.RGBA32, false);
            tex.SetPixels32(lz.Px);
            tex.Apply();
            var png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            if (!File.Exists(ruta) || !File.ReadAllBytes(ruta).SequenceEqual(png))
            {
                File.WriteAllBytes(ruta, png);
                AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceUpdate);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
            if (imp != null && (!imp.mipmapEnabled || imp.wrapMode != TextureWrapMode.Clamp || imp.anisoLevel != 8))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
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

        /// <summary>Lit con la textura también como emisión tenue (fotoluminiscente: se lee en el apagón).</summary>
        static Material MaterialMapa(string piso, Texture2D tex)
        {
            string ruta = CarpetaMateriales + "/Mapa_" + piso + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, ruta);
            }
            else if (mat.shader != shader) mat.shader = shader;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.15f);
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", new Color(0.35f, 0.35f, 0.35f));
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Rasterizador mínimo con antialiasing para el plano. Coordenadas del mundo (x, z) → píxeles.</summary>
        class Lienzo
        {
            public readonly int W, H;
            public readonly Color32[] Px;
            readonly Vector3 _r, _u;
            float _u0, _v0, _ox, _oy;
            /// <summary>Píxeles por metro.</summary>
            public float Escala { get; private set; }

            public Lienzo(int w, int h, Vector3 derecha, Vector3 arriba)
            {
                W = w; H = h; Px = new Color32[w * h];
                _r = new Vector3(derecha.x, 0f, derecha.z).normalized;
                _u = new Vector3(arriba.x, 0f, arriba.z).normalized;
            }

            public void Encuadrar(float x0, float z0, float x1, float z1)
            {
                var us = new[] { U(x0, z0), U(x1, z0), U(x0, z1), U(x1, z1) };
                var vs = new[] { Vv(x0, z0), Vv(x1, z0), Vv(x0, z1), Vv(x1, z1) };
                _u0 = us.Min(); _v0 = vs.Min();
                float du = us.Max() - _u0, dv = vs.Max() - _v0;
                Escala = Mathf.Min(W / du, H / dv);
                _ox = (W - du * Escala) / 2f;
                _oy = (H - dv * Escala) / 2f;
            }

            float U(float x, float z) => _r.x * x + _r.z * z;
            float Vv(float x, float z) => _u.x * x + _u.z * z;
            public Vector2 APixel(float x, float z) => new Vector2((U(x, z) - _u0) * Escala + _ox, (Vv(x, z) - _v0) * Escala + _oy);

            public void Rellenar(Color32 c) { for (int i = 0; i < Px.Length; i++) Px[i] = c; }

            void Mezclar(int x, int y, Color32 c, float a)
            {
                if (x < 0 || y < 0 || x >= W || y >= H || a <= 0f) return;
                a *= c.a / 255f;
                int i = y * W + x;
                var o = Px[i];
                Px[i] = new Color32((byte)(o.r + (c.r - o.r) * a), (byte)(o.g + (c.g - o.g) * a), (byte)(o.b + (c.b - o.b) * a), 255);
            }

            public void Rect(float x0, float z0, float x1, float z1, Color32 c)
            {
                Vector2 a = APixel(x0, z0), b = APixel(x1, z1);
                float px0 = Mathf.Min(a.x, b.x), px1 = Mathf.Max(a.x, b.x), py0 = Mathf.Min(a.y, b.y), py1 = Mathf.Max(a.y, b.y);
                for (int y = Mathf.Max(0, Mathf.FloorToInt(py0)); y <= Mathf.Min(H - 1, Mathf.CeilToInt(py1)); y++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(px0)); x <= Mathf.Min(W - 1, Mathf.CeilToInt(px1)); x++)
                    {
                        float cx = Mathf.Clamp01(Mathf.Min(x + 1f, px1) - Mathf.Max(x, px0));
                        float cy = Mathf.Clamp01(Mathf.Min(y + 1f, py1) - Mathf.Max(y, py0));
                        Mezclar(x, y, c, cx * cy);
                    }
            }

            public void Borde(float x0, float z0, float x1, float z1, float grosor, Color32 c)
            {
                Vector2 a = APixel(x0, z0), b = APixel(x1, z0), d = APixel(x1, z1), e = APixel(x0, z1);
                Linea(a, b, grosor, c); Linea(b, d, grosor, c); Linea(d, e, grosor, c); Linea(e, a, grosor, c);
            }

            public void Linea(Vector2 a, Vector2 b, float grosor, Color32 c, float guion = 0f)
            {
                float r = grosor / 2f;
                Vector2 ab = b - a;
                float largo = ab.magnitude;
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r - 1), x1 = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r + 1);
                int y0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r - 1), y1 = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r + 1);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(H - 1, y1); y++)
                    for (int x = Mathf.Max(0, x0); x <= Mathf.Min(W - 1, x1); x++)
                    {
                        var pt = new Vector2(x + 0.5f, y + 0.5f);
                        float t = largo > 0f ? Mathf.Clamp01(Vector2.Dot(pt - a, ab) / (largo * largo)) : 0f;
                        if (guion > 0f && (t * largo) % (guion * 2f) > guion) continue;
                        float dist = Vector2.Distance(pt, a + ab * t);
                        Mezclar(x, y, c, Mathf.Clamp01(r + 0.5f - dist));
                    }
            }

            public void Disco(Vector2 c, float r, Color32 col)
            {
                for (int y = Mathf.Max(0, Mathf.FloorToInt(c.y - r - 1)); y <= Mathf.Min(H - 1, Mathf.CeilToInt(c.y + r + 1)); y++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(c.x - r - 1)); x <= Mathf.Min(W - 1, Mathf.CeilToInt(c.x + r + 1)); x++)
                        Mezclar(x, y, col, Mathf.Clamp01(r + 0.5f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c)));
            }

            public void Triangulo(Vector2 a, Vector2 b, Vector2 c, Color32 col)
            {
                float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-3f) return;
                if (area < 0f) { var t = b; b = c; c = t; }
                float Borde(Vector2 p, Vector2 q, Vector2 pt) => ((q.x - p.x) * (pt.y - p.y) - (q.y - p.y) * (pt.x - p.x)) / (q - p).magnitude;
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
                int y0 = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(H - 1, y1); y++)
                    for (int x = Mathf.Max(0, x0); x <= Mathf.Min(W - 1, x1); x++)
                    {
                        var pt = new Vector2(x + 0.5f, y + 0.5f);
                        float d = Mathf.Min(Borde(a, b, pt), Mathf.Min(Borde(b, c, pt), Borde(c, a, pt)));
                        Mezclar(x, y, col, Mathf.Clamp01(d + 0.5f));
                    }
            }

            /// <summary>Polilínea discontinua terminada en flecha.</summary>
            public void Ruta(Vector2[] pts, float grosor, Color32 col)
            {
                for (int i = 0; i < pts.Length - 1; i++)
                {
                    bool ultimo = i == pts.Length - 2;
                    Vector2 a = pts[i], b = pts[i + 1], dir = (b - a).normalized;
                    float cabeza = grosor * 3.2f;
                    if (ultimo) b -= dir * cabeza * 0.8f;
                    Linea(a, b, grosor, col, grosor * 2.2f);
                    Disco(a, grosor / 2f, col);
                    if (ultimo)
                    {
                        Vector2 punta = pts[i + 1], n = new Vector2(-dir.y, dir.x);
                        Triangulo(punta, punta - dir * cabeza + n * cabeza * 0.6f, punta - dir * cabeza - n * cabeza * 0.6f, col);
                    }
                }
            }
        }
    }
}
