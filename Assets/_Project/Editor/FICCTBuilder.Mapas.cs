// FICCTBuilder.Mapas.cs — Carteles "USTED ESTÁ AQUÍ" de cada piso (layout v2).
//
// Cada cartel es una placa con un plano del piso (textura generada aquí: salas, pasillos, escalera, ascensores,
// salidas, ruta de evacuación y el punto rojo de "usted está aquí") y textos TMP (título, piso, leyenda, etiquetas).
// El plano está orientado como lo ve quien está parado delante (arriba = hacia dónde mira), como piden las normas
// de planos de evacuación: en la PB el cartel está en el muro del Centro de Sistemas mirando al hall de entrada (plano
// apaisado, el edificio de izquierda a derecha); en los pisos superiores está en el muro lateral de la escalera
// (arriba = hacia la fachada delantera, plano vertical).
// Las etiquetas (salidas, "BAJAR A PB") van FUERA del contorno del edificio y nunca encima de la escalera, los
// ascensores, la ruta ni el punto rojo: se colocan en el margen y, si chocan con algo, se desplazan hasta un lugar libre.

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
        /// <summary>Margen (m) alrededor del edificio en el plano, donde van las etiquetas.</summary>
        public static float MargenMapaPB = 9f, MargenMapaPiso = 7.5f;
        public static float AlturaEtiquetaMapa = 0.02f;   // alto de una línea de etiqueta en la placa (m)

        /// <summary>Resultado de la última construcción (lo usan las pruebas): etiquetas que chocan con el dibujo.</summary>
        public static readonly List<string> ConflictosMapas = new List<string>();
        public static readonly List<string> EtiquetasMapas = new List<string>();

        static readonly Color32 ColPapel = new Color32(250, 249, 244, 255);
        static readonly Color32 ColPiso = new Color32(236, 236, 230, 255);
        static readonly Color32 ColMuro = new Color32(55, 58, 64, 255);
        static readonly Color32 ColCirculacion = new Color32(252, 236, 180, 255);
        static readonly Color32 ColSala = new Color32(200, 216, 232, 255);
        static readonly Color32 ColCartelDecano = new Color32(40, 84, 168, 255);
        static readonly Color32 ColBordeSala = new Color32(95, 100, 110, 255);
        static readonly Color32 ColAscensor = new Color32(160, 160, 165, 255);
        static readonly Color32 ColVerde = new Color32(30, 150, 75, 255);
        static readonly Color32 ColRojo = new Color32(212, 32, 32, 255);
        static readonly Color32 ColBlanco = new Color32(255, 255, 255, 255);

        /// <summary>Etiqueta del plano: texto en (x, z) del mundo. 'enRect' (opcional) = rectángulo XZ donde se ajusta
        /// el texto blanco encima de un elemento (p. ej. la escalera); sin él va en el margen, evitando el dibujo.</summary>
        struct EtiquetaMapa
        {
            public string Texto; public float X, Z; public Rect? EnRect;
            public EtiquetaMapa(string t, float x, float z, Rect? enRect = null) { Texto = t; X = x; Z = z; EnRect = enRect; }
        }

        static void ConstruirMapas(Transform raiz)
        {
            AsegurarCarpeta(CarpetaMapas);
            ConflictosMapas.Clear();
            EtiquetasMapas.Clear();
            for (int p = 0; p <= PisosSuperiores; p++)
            {
                var hall = _salas.FirstOrDefault(s => s.Nombre == NombrePiso(p) + (p == 0 ? "_Hall_Entrada" : "_Hall_Escalera"));
                if (hall == null) continue;
                float y = Y(p);
                if (p == 0) // muro del Centro Interno de Sistemas, cara al hall de entrada, entre su puerta de vidrio y el núcleo
                    MapaUstedEstaAqui(hall.T, p, V(XNucleo0 - 0.35f - TamMapaPB.x / 2f, y + 1.5f, PB_SistemasZ0 - T / 2f), Vector3.back, TamMapaPB);
                else // muro lateral de la escalera, entre el pulsador y el extintor, bajo la sirena
                    MapaUstedEstaAqui(hall.T, p, V(MuroEscX + T / 2f, y + 1.42f, EscZIni + 2.6f), Vector3.right, TamMapaPiso);
            }
            if (ConflictosMapas.Count > 0)
                Debug.LogWarning("[FICCT] Etiquetas de mapas que tocan el dibujo:\n  " + string.Join("\n  ", ConflictosMapas));
        }

        static void MapaUstedEstaAqui(Transform padre, int p, Vector3 superficie, Vector3 normal, Vector2 tam)
        {
            var n = normal.normalized;
            float ancho = tam.x, alto = tam.y;
            string piso = NombrePiso(p);
            var g = new GameObject("Mapa_UstedEstaAqui_" + piso);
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
            if (vertical) lz.Encuadrar(-1.3f, -1.3f, L + 1.3f, W + MargenMapaPiso);
            else lz.Encuadrar(-MargenMapaPB, -5.5f, L + MargenMapaPB, ZonaPuntoEncuentro.yMax + 1.3f); // incluye el punto de encuentro
            var obstaculos = new List<Rect>();   // en píxeles
            var etiquetas = DibujarPlano(lz, p, aqui, obstaculos);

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
            string verde = vertical ? "<color=#1E964B>VERDE</color>: ruta de evacuación" : "<color=#1E964B>VERDE</color>: salidas y ruta de evacuación";
            if (vertical)
            {
                TextoEnPlaca(g.transform, "Texto_Leyenda_1", rojo, V(0, qy0 - hLeyenda * 0.3f, zTexto), false, new Vector2(ancho - 2 * m, hLeyenda * 0.36f), oscuro);
                TextoEnPlaca(g.transform, "Texto_Leyenda_2", verde, V(0, qy0 - hLeyenda * 0.72f, zTexto), false, new Vector2(ancho - 2 * m, hLeyenda * 0.36f), oscuro);
            }
            else
                TextoEnPlaca(g.transform, "Texto_Leyenda", rojo + "     " + verde, V(0, qy0 - hLeyenda * 0.5f, zTexto), false,
                    new Vector2(ancho - 2 * m, hLeyenda * 0.6f), oscuro);

            // Etiquetas: píxeles del lienzo → coordenadas locales de la placa
            Vector2 ALocal(Vector2 px) => new Vector2(qx0 + px.x / tw * qw, qy0 + px.y / th * qh);
            float pxPorM = tw / qw;
            var ocupados = new List<Rect>();
            foreach (var e in etiquetas)
            {
                string[] lineas = e.Texto.Split('\n');
                if (e.EnRect.HasValue) // texto blanco ajustado dentro de un elemento (escalera)
                {
                    var r = e.EnRect.Value;
                    Vector2 a = lz.APixel(r.xMin, r.yMin), b = lz.APixel(r.xMax, r.yMax);
                    Vector2 la = ALocal(Vector2.Min(a, b)), lb = ALocal(Vector2.Max(a, b));
                    var c = (la + lb) / 2f;
                    TextoEnPlaca(g.transform, "Texto_Etiqueta_" + lineas[0].Replace(' ', '_'), e.Texto, V(c.x, c.y, zTexto), false,
                        (lb - la) * 0.85f, Color.white);
                    continue;
                }
                float h = AlturaEtiquetaMapa * lineas.Length;
                float an = lineas.Max(l => l.Length) * AlturaEtiquetaMapa * 0.62f;
                var tamPx = new Vector2(an, h) * pxPorM;
                var centro = BuscarLugarLibre(lz.APixel(e.X, e.Z), tamPx, obstaculos, ocupados, tw, th);
                var rect = new Rect(centro - tamPx / 2f, tamPx);
                ocupados.Add(rect);
                string id = piso + ": '" + e.Texto.Replace('\n', ' ') + "'";
                EtiquetasMapas.Add(id);
                if (obstaculos.Any(o => o.Overlaps(rect)) || rect.xMin < 0 || rect.yMin < 0 || rect.xMax > tw || rect.yMax > th)
                    ConflictosMapas.Add(id);
                var lc = ALocal(centro);
                TextoEnPlaca(g.transform, "Texto_Etiqueta_" + lineas[0].Replace(' ', '_'), e.Texto, V(lc.x, lc.y, zTexto), false,
                    new Vector2(an, h), new Color(0.05f, 0.35f, 0.15f));
            }
        }

        /// <summary>Centro libre más cercano a 'pref' (en espiral) donde un rectángulo 'tam' no toca obstáculos ni
        /// etiquetas ya puestas y cabe en el lienzo.</summary>
        static Vector2 BuscarLugarLibre(Vector2 pref, Vector2 tam, List<Rect> obstaculos, List<Rect> ocupados, int tw, int th)
        {
            const float sep = 3f;
            bool Libre(Vector2 c)
            {
                var r = new Rect(c - tam / 2f - Vector2.one * sep, tam + Vector2.one * 2f * sep);
                if (r.xMin < 0 || r.yMin < 0 || r.xMax > tw || r.yMax > th) return false;
                return !obstaculos.Any(o => o.Overlaps(r)) && !ocupados.Any(o => o.Overlaps(r));
            }
            if (Libre(pref)) return pref;
            float paso = Mathf.Max(4f, Mathf.Min(tam.x, tam.y) * 0.25f);
            for (int anillo = 1; anillo < 120; anillo++)
            {
                float rad = anillo * paso;
                int n = 8 + anillo * 2;
                Vector2? mejor = null;
                for (int i = 0; i < n; i++)
                {
                    float ang = i * Mathf.PI * 2f / n;
                    var c = pref + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                    if (Libre(c) && (mejor == null || Vector2.Distance(c, pref) < Vector2.Distance(mejor.Value, pref))) mejor = c;
                }
                if (mejor.HasValue) return mejor.Value;
            }
            return pref;
        }

        /// <summary>Dibuja el piso 'p' y devuelve las etiquetas a poner encima. Agrega a 'obstaculos' (en píxeles) lo que
        /// ninguna etiqueta debe tapar: el contorno del edificio, la escalera, los ascensores, la ruta y el punto rojo.</summary>
        static List<EtiquetaMapa> DibujarPlano(Lienzo lz, int p, Vector3 aqui, List<Rect> obstaculos)
        {
            var et = new List<EtiquetaMapa>();
            string prefijo = NombrePiso(p) + "_";
            lz.Rellenar(ColPapel);
            lz.Rect(0, 0, L, W, ColPiso);
            Rect Px(float x0, float z0, float x1, float z1, float margenPx = 0f)
            {
                Vector2 a = lz.APixel(x0, z0), b = lz.APixel(x1, z1);
                var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                return Rect.MinMaxRect(r.xMin - margenPx, r.yMin - margenPx, r.xMax + margenPx, r.yMax + margenPx);
            }
            obstaculos.Add(Px(0, 0, L, W, 2f));

            var salas = _salas.Where(s => s.Nombre.StartsWith(prefijo) && !s.Nombre.Contains("Balcon")).ToList();
            bool Circula(Sala s) => s.Nombre.Contains("Pasillo") || s.Nombre.Contains("Hall") || s.Nombre.Contains("Galeria") ||
                                    s.Nombre.Contains("Asientos") || s.Nombre.Contains("Descanso");
            foreach (var s in salas.Where(Circula)) lz.Rect(s.X0, s.Z0, s.X1, s.Z1, ColCirculacion);
            foreach (var s in salas.Where(s => !Circula(s))) lz.Rect(s.X0, s.Z0, s.X1, s.Z1, ColSala);
            foreach (var s in salas.Where(s => !Circula(s))) lz.Borde(s.X0, s.Z0, s.X1, s.Z1, 2f, ColBordeSala);

            // Ascensores y escalera
            lz.Rect(AscensoresX0, T, AscensoresX1, T + FondoAscensor, ColAscensor);
            for (int i = 0; i <= CantidadAscensores; i++)
                lz.Linea(lz.APixel(AscensoresX0 + i * AnchoAscensor, T), lz.APixel(AscensoresX0 + i * AnchoAscensor, T + FondoAscensor), 2f, ColBordeSala);
            lz.Rect(TramoAX0, EscZIni, TramoBX1, W - T, ColVerde);
            for (float z = EscZIni + 0.3f; z < EscZDesc; z += 0.35f)
                lz.Linea(lz.APixel(TramoAX0 + 0.1f, z), lz.APixel(TramoBX1 - 0.1f, z), 1.5f, ColBlanco);
            float xDiv = (TramoAX1 + TramoBX0) / 2f;
            lz.Linea(lz.APixel(xDiv, EscZIni), lz.APixel(xDiv, EscZDesc), 3f, ColBlanco);
            et.Add(new EtiquetaMapa("ESCALERA", 0, 0, Rect.MinMaxRect(TramoAX0, EscZDesc, TramoBX1, W - T)));

            var oficinaDecano = salas.FirstOrDefault(s => s.Nombre.EndsWith("_Oficina_Decano"));
            if (oficinaDecano != null)
            {
                lz.Rect(oficinaDecano.X0, oficinaDecano.Z0, oficinaDecano.X1, oficinaDecano.Z1, ColCartelDecano);
                et.Add(new EtiquetaMapa("DECANO", 0, 0, Rect.MinMaxRect(oficinaDecano.X0 + 0.5f, oficinaDecano.Z0 + 1f, oficinaDecano.X1 - 0.5f, oficinaDecano.Z1 - 1f)));
            }

            lz.Borde(0, 0, L, W, 4f, ColMuro);

            // Salidas y ruta
            Vector2 A(float x, float z) => lz.APixel(x, z);
            float grosorRuta = Mathf.Max(4f, lz.Escala * 0.35f);
            var ruta = new List<Vector2[]>();
            if (p == 0)
            {
                lz.Rect(-0.3f, ZEntrada - AnchoPuertaPrincipal / 2f, 0.3f, ZEntrada + AnchoPuertaPrincipal / 2f, ColVerde);
                lz.Rect(PB_FinHallX, -0.3f, PB_FinTiendaX, 0.3f, ColVerde);
                lz.Rect(L - 0.3f, ZEmergencia - AnchoAberturaEmergencia / 2f, L + 0.3f, ZEmergencia + AnchoAberturaEmergencia / 2f, ColVerde);
                float zt = ZEntrada - 2.5f, xg = PB_FinHallX - 0.9f, zg = PB_AnchoGaleria / 2f, xl = (XNucleo1 + PB_FinTiendaX) / 2f;
                ruta.Add(new[] { A(aqui.x, aqui.z), A(aqui.x, ZEntrada), A(-1.2f, ZEntrada) });
                ruta.Add(new[] { A(aqui.x, ZEntrada), A(aqui.x, zt), A(xg, zt), A(xg, zg), A(xl, zg), A(xl, -1.2f) });
                ruta.Add(new[] { A(xl, zg), A(L + 1.2f, zg) });
                // Punto de encuentro (patio de la plaza trasera): zona verde y rutas desde la salida de emergencia
                // (por la plaza trasera) y desde la principal (por el paseo).
                var pe = ZonaPuntoEncuentro;
                // (sin pisar el contorno del edificio)
                lz.Rect(Paseo.xMin, W + 0.2f, Paseo.xMax, Paseo.yMax, ColCirculacion);
                lz.Rect(L + 0.2f, PlazaTrasera.yMin, PlazaTrasera.xMax, PlazaTrasera.yMax, ColCirculacion);
                lz.Rect(PatioTrasero.xMin, PatioTrasero.yMin, PatioTrasero.xMax, PatioTrasero.yMax, ColCirculacion);
                lz.Rect(pe.xMin, pe.yMin, pe.xMax, pe.yMax, ColVerde);
                lz.Borde(pe.xMin, pe.yMin, pe.xMax, pe.yMax, 2f, ColBlanco);
                float xr = L + 3f, zp = (W + PlazaTrasera.yMax) / 2f + 0.5f;
                ruta.Add(new[] { A(L + 1.2f, zg), A(xr, zg), A(xr, pe.center.y), A(pe.xMax, pe.center.y) });
                ruta.Add(new[] { A(-1.2f, ZEntrada), A(-3f, ZEntrada), A(-3f, zp), A(pe.center.x, zp), A(pe.center.x, pe.yMin) });
                et.Add(new EtiquetaMapa("PUNTO DE\nENCUENTRO", 0, 0, Rect.MinMaxRect(pe.xMin + 0.6f, pe.yMin + 0.6f, pe.xMax - 0.6f, pe.yMax - 0.6f)));
                obstaculos.Add(Px(pe.xMin, pe.yMin, pe.xMax, pe.yMax, 2f));
                et.Add(new EtiquetaMapa("SALIDA\nPRINCIPAL", -MargenMapaPB / 2f - 0.3f, ZEntrada));
                et.Add(new EtiquetaMapa("SALIDA LATERAL\n(GALERÍA)", xl, -3.3f));
                et.Add(new EtiquetaMapa("SALIDA DE\nEMERGENCIA", L + MargenMapaPB / 2f + 0.3f, ZEmergencia + 1.0f));
                obstaculos.Add(Px(-0.3f, ZEntrada - AnchoPuertaPrincipal / 2f, 0.3f, ZEntrada + AnchoPuertaPrincipal / 2f, 2f));
            }
            else
            {
                float xb = (TramoBX0 + TramoBX1) / 2f, zFuera = EscZIni - 0.8f;
                ruta.Add(new[] { A(aqui.x, aqui.z), A(aqui.x, zFuera), A(xb, zFuera), A(xb, EscZIni + 1.8f) });
                // "BAJAR A PB" en el margen, junto a la escalera (fuera del edificio), con una flecha hacia ella
                float zEt = W + MargenMapaPiso * 0.5f, xEt = (TramoAX0 + TramoBX1) / 2f;
                lz.Ruta(new[] { A(xEt, zEt - 1.6f), A(xEt, W + 0.4f) }, Mathf.Max(3f, grosorRuta * 0.6f), ColVerde);
                obstaculos.Add(Px(xEt - 0.4f, W + 0.2f, xEt + 0.4f, zEt - 1.4f));
                et.Add(new EtiquetaMapa("BAJAR\nA PB", xEt, zEt + 0.6f));
            }
            foreach (var r in ruta)
            {
                lz.Ruta(r, grosorRuta, ColVerde);
                for (int i = 0; i + 1 < r.Length; i++)
                {
                    var a = r[i]; var b = r[i + 1];
                    obstaculos.Add(Rect.MinMaxRect(Mathf.Min(a.x, b.x) - grosorRuta * 2f, Mathf.Min(a.y, b.y) - grosorRuta * 2f,
                        Mathf.Max(a.x, b.x) + grosorRuta * 2f, Mathf.Max(a.y, b.y) + grosorRuta * 2f));
                }
            }
            obstaculos.Add(Px(TramoAX0, EscZIni, TramoBX1, W - T, 2f));
            obstaculos.Add(Px(AscensoresX0, T, AscensoresX1, T + FondoAscensor, 2f));

            // Usted está aquí
            var c = A(aqui.x, aqui.z);
            float rr = Mathf.Max(7f, lz.Escala * 0.7f);
            lz.Disco(c, rr * 1.9f, new Color32(212, 32, 32, 70));
            lz.Disco(c, rr * 1.25f, ColBlanco);
            lz.Disco(c, rr, ColRojo);
            obstaculos.Add(new Rect(c - Vector2.one * rr * 1.9f, Vector2.one * rr * 3.8f));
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
