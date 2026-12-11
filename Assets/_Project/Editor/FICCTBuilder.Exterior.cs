// FICCTBuilder.Exterior.cs — Exterior del layout v2 (FICCT_LAYOUT.md §1 y §5): rampa/puente de la entrada con barandas
// de tubo, jardín, plaza de ladrillo, columnas grises y murales; pilotes de la galería; estacionamiento con líneas y topes
// amarillos, tinglados de techo azul, autos y postes de luz; plaza trasera con palmeras, mesas y faroles, y su patio de
// ladrillo junto a la cancha con el punto de encuentro; edificio viejo; paseo con bancos; cancha de césped sintético con malla y torres; límites.

using UnityEngine;

namespace FICCT.EditorTools
{
    public static partial class FICCTBuilder
    {
        static void ConstruirExterior(Transform raiz)
        {
            var ex = Grupo("Exterior", raiz);
            float hT = 0.2f;
            Caja("Terreno", ex, V(Terreno.center.x, -hT / 2f, Terreno.center.y), V(Terreno.width, hT, Terreno.height), mPasto);

            // ------------------------------------------------------------ superficies (sin colisor: el terreno ya es caminable)
            var sup = Grupo("Superficies", ex);
            Plano(sup, "Plaza_Delantera", PlazaDelantera, 0.012f, mLadrillo);
            Plano(sup, "Estacionamiento", Estacionamiento, 0.012f, mLadrillo);
            Plano(sup, "Plaza_Trasera", PlazaTrasera, 0.012f, mLadrillo);
            Plano(sup, "Patio_Trasero", PatioTrasero, 0.012f, mLadrillo);
            Plano(sup, "Paseo", Paseo, 0.012f, mLadrillo);
            Plano(sup, "Vereda_Galeria", Rect.MinMaxRect(-4f, Estacionamiento.yMax, L, 0f), 0.014f, mConcreto);
            Plano(sup, "Vereda_Fondo", Rect.MinMaxRect(L, Estacionamiento.yMax, PlazaTrasera.xMin + 0.01f, PlazaTrasera.yMax), 0.014f, mConcreto);

            // ------------------------------------------------------------ entrada principal (X = 0)
            var ent = Grupo("Entrada_Principal", ex);
            float anchoP = AnchoPuertaPrincipal + 0.4f, z0p = ZEntrada - anchoP / 2f, z1p = ZEntrada + anchoP / 2f;
            Rampa("Rampa_Puente", ent, V(-LargoPuente, 0f, ZEntrada), V(0.02f, ElevacionPB, ZEntrada), anchoP, 0.3f, mConcreto);
            Baranda(ent, "Baranda_Puente_Der", V(-LargoPuente, 0f, z0p), V(0f, ElevacionPB, z0p), mMetal);
            Baranda(ent, "Baranda_Puente_Izq", V(-LargoPuente, 0f, z1p), V(0f, ElevacionPB, z1p), mMetal);
            // Jardín/canal a lo largo de la fachada delantera (la rampa pasa por encima)
            var jar = Grupo("Jardin_Delantero", ent);
            NoCaminable(jar.gameObject);
            float xj0 = -FondoJardinFrontal, xj1 = -0.05f;
            Caja("Jardin_Der", jar, V((xj0 + xj1) / 2f, 0.2f, (-0.5f + z0p - 0.1f) / 2f), V(xj1 - xj0, 0.4f, z0p - 0.1f + 0.5f), mJardin);
            Caja("Jardin_Izq", jar, V((xj0 + xj1) / 2f, 0.2f, (z1p + 0.1f + W + 0.5f) / 2f), V(xj1 - xj0, 0.4f, W + 0.5f - z1p - 0.1f), mJardin);
            Caja("Canal", jar, V((xj0 + xj1) / 2f, 0.03f, ZEntrada), V(xj1 - xj0, 0.04f, anchoP + 0.2f), mAsfalto, false);
            // Dos columnas grises altas que enmarcan el acceso (sostienen el balcón del P1)
            float hCol = Y(PisoBalcon) - EspesorLosa;
            foreach (float zc in new[] { ZEntrada - 2.4f, ZEntrada + 2.4f })
                Caja("Columna_Gris", jar, V(-BalconFondo + 0.3f, hCol / 2f, zc), V(0.5f, hCol, 0.5f), mColumnaGris);
            // Murales a los lados del acceso
            MuralPensar(ent, V(-0.02f, ElevacionPB + 1.6f, (ZEntrada + 2.9f + W - 0.6f) / 2f), W - 0.6f - (ZEntrada + 2.9f));
            MuralHackea(ent, V(-0.02f, ElevacionPB + 1.6f, (0.6f + ZEntrada - 2.9f) / 2f), ZEntrada - 2.9f - 0.6f);

            // ------------------------------------------------------------ pilotes de la galería (lado derecho, PB abierta)
            var pil = Grupo("Pilotes", ex);
            NoCaminable(pil.gameObject);
            float hPil = Y(1) - EspesorLosa;
            var xsPil = new System.Collections.Generic.List<float> { PB_FinHallX + 0.25f };
            for (float x = XNucleo1; x < PB_FinTiendaX - 1f; x += LargoAula / 2f) xsPil.Add(x);
            xsPil.Add(PB_FinTiendaX - 0.25f);
            foreach (float x in xsPil)
                Caja("Pilote", pil, V(x, hPil / 2f, 0.25f), V(0.45f, hPil, 0.45f), mFachada);

            // ------------------------------------------------------------ estacionamiento
            ConstruirEstacionamiento(ex);
            ConstruirPuntoEncuentro(raiz);
            ConstruirSalidas(raiz);

            // ------------------------------------------------------------ plaza trasera y edificio viejo
            var pt = Grupo("Plaza_Trasera", ex);
            NoCaminable(pt.gameObject);
            foreach (var (x, z) in new[] { (64f, 8f), (64f, 16f), (71f, 4f), (71f, 12f), (71f, 20f) }) Palmera(pt, x, z);
            foreach (var (x, z) in new[] { (67.5f, 9.5f), (67.5f, 15.5f) })
            {
                Caja("Mesa_Hormigon", pt, V(x, 0.38f, z), V(1.6f, 0.76f, 0.9f), mConcreto);
                BancoExterior(pt, x, z - 1.0f, 1.6f, true);
                BancoExterior(pt, x, z + 1.0f, 1.6f, true);
            }
            foreach (var (x, z) in new[] { (62f, 5f), (62f, 13f), (62f, 21f), (74f, 8f), (74f, 16f) }) Farol(pt, x, z);
            // Patio trasero (junto a la cancha): bancos y faroles en el borde norte y este, el centro libre para la zona
            foreach (float x in new[] { 52f, 58f, 66f, 72f }) BancoExterior(pt, x, PatioTrasero.yMax - 0.8f, 2.0f, true);
            foreach (var (x, z) in new[] { (49f, 37f), (62f, 37f), (74f, 37f), (74f, 27f) }) Farol(pt, x, z);
            var viejo = Grupo("Edificio_Viejo", ex);
            Caja("Bloque", viejo, V(EdificioViejo.center.x, 3.5f, EdificioViejo.center.y), V(EdificioViejo.width, 7f, EdificioViejo.height), mBeige);
            for (int piso = 0; piso < 2; piso++)
                for (float z = EdificioViejo.yMin + 1.5f; z < EdificioViejo.yMax - 1f; z += 2.6f)
                    Caja("Ventana", viejo, V(EdificioViejo.xMin - 0.03f, 1.4f + piso * 3.4f, z), V(0.06f, 1.2f, 1.2f), mOscuro, false);

            // ------------------------------------------------------------ paseo y cancha (lado izquierdo)
            var pa = Grupo("Paseo", ex);
            NoCaminable(pa.gameObject);
            for (float x = 4f; x < L - 2f; x += 8f)
            {
                BancoExterior(pa, x, Paseo.yMax - 0.7f, 2.0f, true);
                Farol(pa, x + 4f, Paseo.yMax - 0.5f);
                if (x + 2f < PatioTrasero.xMin - 1f) Arbol(pa, x + 2f, Paseo.yMax + 1.6f, 0.9f); // el patio trasero queda libre
            }
            var can = Grupo("Cancha_Futbol", ex);
            Plano(can, "Cesped_Sintetico", Cancha, 0.016f, mCesped);
            float lw = 0.12f;
            Plano(can, "Linea_Sur", Rect.MinMaxRect(Cancha.xMin + 1f, Cancha.yMin + 1f, Cancha.xMax - 1f, Cancha.yMin + 1f + lw), 0.02f, mLinea);
            Plano(can, "Linea_Norte", Rect.MinMaxRect(Cancha.xMin + 1f, Cancha.yMax - 1f - lw, Cancha.xMax - 1f, Cancha.yMax - 1f), 0.02f, mLinea);
            Plano(can, "Linea_Oeste", Rect.MinMaxRect(Cancha.xMin + 1f, Cancha.yMin + 1f, Cancha.xMin + 1f + lw, Cancha.yMax - 1f), 0.02f, mLinea);
            Plano(can, "Linea_Este", Rect.MinMaxRect(Cancha.xMax - 1f - lw, Cancha.yMin + 1f, Cancha.xMax - 1f, Cancha.yMax - 1f), 0.02f, mLinea);
            Plano(can, "Linea_Media", Rect.MinMaxRect(Cancha.center.x - lw / 2f, Cancha.yMin + 1f, Cancha.center.x + lw / 2f, Cancha.yMax - 1f), 0.02f, mLinea);
            var arcos = Grupo("Arcos", can);
            NoCaminable(arcos.gameObject);
            foreach (float xa in new[] { Cancha.xMin + 1.3f, Cancha.xMax - 1.3f })
            {
                Cilindro("Poste", arcos, V(xa, 0, Cancha.center.y - 3.66f), 0.12f, 2.44f, mLinea);
                Cilindro("Poste", arcos, V(xa, 0, Cancha.center.y + 3.66f), 0.12f, 2.44f, mLinea);
                Caja("Travesano", arcos, V(xa, 2.44f, Cancha.center.y), V(0.12f, 0.12f, 7.32f), mLinea, false);
            }
            // Malla perimetral alta (con colisor) y torres de iluminación
            var malla = Grupo("Malla_Perimetral", can);
            NoCaminable(malla.gameObject);
            const float hM = 4.5f;
            var r = Cancha;
            Caja("Malla_Sur", malla, V(r.center.x, hM / 2f, r.yMin), V(r.width, hM, 0.05f), mMalla);
            Caja("Malla_Norte", malla, V(r.center.x, hM / 2f, r.yMax), V(r.width, hM, 0.05f), mMalla);
            Caja("Malla_Oeste", malla, V(r.xMin, hM / 2f, r.center.y), V(0.05f, hM, r.height), mMalla);
            Caja("Malla_Este", malla, V(r.xMax, hM / 2f, r.center.y), V(0.05f, hM, r.height), mMalla);
            for (float x = r.xMin; x <= r.xMax + 0.01f; x += 5f)
            {
                Cilindro("Poste_Malla", malla, V(x, 0, r.yMin), 0.08f, hM, mMetal, false);
                Cilindro("Poste_Malla", malla, V(x, 0, r.yMax), 0.08f, hM, mMetal, false);
            }
            foreach (var (x, z) in new[] { (r.xMin - 0.8f, r.yMin - 0.8f), (r.xMax + 0.8f, r.yMin - 0.8f), (r.xMin - 0.8f, r.yMax + 0.8f), (r.xMax + 0.8f, r.yMax + 0.8f) })
            {
                Cilindro("Torre_Iluminacion", malla, V(x, 0, z), 0.3f, 12f, mMetal);
                Caja("Reflectores", malla, V(x, 12.3f, z), V(1.4f, 0.6f, 1.4f), mFluorescente, false);
            }

            // ------------------------------------------------------------ árboles de la plaza delantera
            var arb = Grupo("Arboles", ex);
            NoCaminable(arb.gameObject);
            foreach (var (x, z) in new[] { (-9f, -1.5f), (-15f, 1f), (-9f, 19.5f), (-15f, 17f), (-15f, 9f), (-22f, 4f), (-22f, 14f) }) Arbol(arb, x, z);
            for (float z = PatioTrasero.yMax + 3f; z < Terreno.yMax - 3f; z += 7f) Arbol(arb, L + 6f, z);

            // ------------------------------------------------------------ muros límite invisibles
            var lim = Grupo("Limites_Invisibles", ex);
            IgnorarEnNavMesh(lim.gameObject);
            float h = AltoMuroLimite, e = 0.5f;
            var t = Terreno;
            Invisible(lim, "Limite_Estacionamiento", V(t.center.x, h / 2f, t.yMin - e / 2f), V(t.width + 2 * e, h, e));
            Invisible(lim, "Limite_Cancha", V(t.center.x, h / 2f, t.yMax + e / 2f), V(t.width + 2 * e, h, e));
            Invisible(lim, "Limite_Delantero", V(t.xMin - e / 2f, h / 2f, t.center.y), V(e, h, t.height));
            Invisible(lim, "Limite_Fondo", V(t.xMax + e / 2f, h / 2f, t.center.y), V(e, h, t.height));
        }

        static void ConstruirEstacionamiento(Transform ex)
        {
            var est = Grupo("Estacionamiento", ex);
            var e = Estacionamiento;
            // Hileras de cajones con líneas amarillas y topes: bajo los tinglados (Z -12..-7) y al fondo (Z -33..-29)
            float[] filas = { -7.0f, -29.0f };
            int auto = 0;
            var autos = Grupo("Autos", est);
            NoCaminable(autos.gameObject);
            Color[] colores = { new Color(0.75f, 0.1f, 0.1f), new Color(0.9f, 0.9f, 0.92f), new Color(0.15f, 0.2f, 0.35f), new Color(0.5f, 0.5f, 0.52f) };
            foreach (float zf in filas)
            {
                float zFondo = zf - 5f;
                for (float x = e.xMin + 2f; x <= e.xMax - 2.5f; x += 2.6f)
                {
                    Plano(est, "Linea_Amarilla", Rect.MinMaxRect(x - 0.06f, zFondo, x + 0.06f, zf), 0.02f, mAmarillo);
                    if (x + 2.6f <= e.xMax - 2.5f)
                    {
                        Caja("Tope", est, V(x + 1.3f, 0.07f, zFondo + 0.5f), V(1.4f, 0.14f, 0.25f), mAmarillo, false);
                        if ((auto++ % 3) != 1)
                        {
                            var m = Mat("Auto_" + (auto % colores.Length), colores[auto % colores.Length], 0.6f, 0.7f);
                            Caja("Auto", autos, V(x + 1.3f, 0.65f, zFondo + 2.6f), V(1.8f, 0.9f, 4.2f), m);
                            Caja("Cabina", autos, V(x + 1.3f, 1.35f, zFondo + 2.8f), V(1.6f, 0.55f, 2.2f), mVidrio, false);
                        }
                    }
                }
            }
            // Tinglados metálicos con techo azul
            var tin = Grupo("Tinglados", est);
            NoCaminable(tin.gameObject);
            foreach (var r in Tinglados)
            {
                for (float x = r.xMin; x <= r.xMax + 0.01f; x += (r.width) / 3f)
                {
                    Cilindro("Poste", tin, V(x, 0, r.yMin), 0.14f, 3.0f, mMetal);
                    Cilindro("Poste", tin, V(x, 0, r.yMax), 0.14f, 3.2f, mMetal);
                }
                var techo = Caja("Techo_Azul", tin, V(r.center.x, 3.15f, r.center.y), V(r.width + 0.6f, 0.08f, r.height + 1.2f), mTechoAzul, false);
                techo.transform.rotation = Quaternion.Euler(-3f, 0f, 0f);
            }
            // Postes de luz
            var pl = Grupo("Postes_Luz", est);
            NoCaminable(pl.gameObject);
            for (float x = e.xMin + 6f; x < e.xMax; x += 16f)
            {
                Cilindro("Poste", pl, V(x, 0, -16.5f), 0.16f, 7f, mMetal);
                Caja("Luminaria", pl, V(x, 7.05f, -16.5f), V(0.6f, 0.15f, 0.35f), mFluorescente, false);
            }
        }

        // ------------------------------------------------------------ murales de la entrada
        static Transform PanelMural(Transform p, string nombre, Vector3 centro, float ancho, float alto)
        {
            var g = new GameObject(nombre);
            g.transform.SetParent(p, false);
            // +Z local hacia el muro (X+), la cara del mural mira hacia afuera (-X)
            g.transform.SetPositionAndRotation(centro, Quaternion.LookRotation(Vector3.right, Vector3.up));
            Montar(g.transform, Vector3.right);
            CajaLocal("Panel", g.transform, V(0, 0, 0.01f), V(ancho, alto, 0.02f), mMural);
            return g.transform;
        }

        static void Circuitos(Transform g, float ancho, float alto, Material m, int semilla)
        {
            var rnd = new System.Random(semilla);
            for (int i = 0; i < 9; i++)
            {
                float yy = -alto / 2f + 0.25f + (alto - 0.5f) * i / 8f;
                float w = ancho * (0.15f + 0.3f * (float)rnd.NextDouble());
                float x0 = (i % 2 == 0 ? -1 : 1) * (ancho / 2f - 0.1f - w / 2f);
                CajaLocal("Pista", g, V(x0, yy, -0.004f), V(w, 0.03f, 0.004f), m);
                float xn = x0 + (i % 2 == 0 ? 1 : -1) * w / 2f;
                CajaLocal("Nodo", g, V(xn, yy, -0.005f), V(0.08f, 0.08f, 0.004f), m);
                CajaLocal("Pista_V", g, V(xn, yy + 0.12f, -0.004f), V(0.03f, 0.24f, 0.004f), m);
            }
        }

        /// <summary>Mural izquierdo: "¿PUEDEN PENSAR LAS MÁQUINAS? CUANDO LA LÓGICA SE VUELVE VIDA" (hombre en escritorio, circuitos verdes).</summary>
        static void MuralPensar(Transform p, Vector3 centro, float ancho)
        {
            float alto = 2.8f;
            var g = PanelMural(p, "Mural_PuedenPensarLasMaquinas", centro, ancho, alto);
            Circuitos(g, ancho, alto, mCircuitoVerde, 7);
            TextoEnPlaca(g, "Texto_Titulo", "¿PUEDEN PENSAR\nLAS MÁQUINAS?", V(0, alto * 0.3f, -0.006f), false, new Vector2(ancho * 0.8f, alto * 0.28f), Color.white);
            TextoEnPlaca(g, "Texto_Lema", "CUANDO LA LÓGICA SE VUELVE VIDA", V(0, -alto * 0.4f, -0.006f), false, new Vector2(ancho * 0.85f, alto * 0.1f), new Color(0.5f, 1f, 0.6f));
            // Hombre en el escritorio (silueta)
            CajaLocal("Escritorio", g, V(0.4f, -0.55f, -0.006f), V(1.3f, 0.08f, 0.004f), mCircuitoVerde);
            CajaLocal("Pata", g, V(0.4f, -0.85f, -0.006f), V(0.06f, 0.55f, 0.004f), mCircuitoVerde);
            CajaLocal("Torso", g, V(-0.25f, -0.3f, -0.007f), V(0.32f, 0.55f, 0.004f), mPizarra);
            CajaLocal("Cabeza", g, V(-0.2f, 0.08f, -0.007f), V(0.22f, 0.24f, 0.004f), mPizarra);
            CajaLocal("Monitor", g, V(0.6f, -0.32f, -0.007f), V(0.45f, 0.35f, 0.004f), mCircuitoAzul);
        }

        /// <summary>Mural derecho: "HACKEA TUS SUEÑOS" (máscara, circuitos azules).</summary>
        static void MuralHackea(Transform p, Vector3 centro, float ancho)
        {
            float alto = 2.8f;
            var g = PanelMural(p, "Mural_HackeaTusSuenos", centro, ancho, alto);
            Circuitos(g, ancho, alto, mCircuitoAzul, 3);
            TextoEnPlaca(g, "Texto", "HACKEA\nTUS SUEÑOS", V(-ancho * 0.18f, alto * 0.05f, -0.006f), false, new Vector2(ancho * 0.5f, alto * 0.45f), Color.white);
            // Máscara (rostro blanco con ojos y bigote negros)
            float xm = ancho * 0.27f;
            CajaLocal("Mascara", g, V(xm, 0.1f, -0.007f), V(0.75f, 1.0f, 0.004f), mPizarra);
            CajaLocal("Ojo", g, V(xm - 0.16f, 0.25f, -0.009f), V(0.16f, 0.05f, 0.004f), mOscuro, 8f);
            CajaLocal("Ojo", g, V(xm + 0.16f, 0.25f, -0.009f), V(0.16f, 0.05f, 0.004f), mOscuro, -8f);
            CajaLocal("Bigote", g, V(xm, -0.1f, -0.009f), V(0.4f, 0.05f, 0.004f), mOscuro);
            CajaLocal("Barba", g, V(xm, -0.3f, -0.009f), V(0.05f, 0.18f, 0.004f), mOscuro);
        }

        // ------------------------------------------------------------ punto de encuentro (patio de la plaza trasera) y salidas
        static void ConstruirPuntoEncuentro(Transform raiz)
        {
            var pe = new Sala { Nombre = "PuntoEncuentro", Y = 0f };
            var go = new GameObject("PuntoEncuentro");
            go.transform.SetParent(raiz, false);
            var z = ZonaPuntoEncuentro;
            pe.X0 = z.xMin; pe.X1 = z.xMax; pe.Z0 = z.yMin; pe.Z1 = z.yMax;
            go.transform.position = V(pe.CX, 0, pe.CZ);
            pe.T = go.transform;
            pe.Muebles = Grupo("Mobiliario", pe.T);
            NoCaminable(pe.Muebles.gameObject);
            pe.Destinos = Grupo("Destinos", pe.T);

            // Pintura verde en el piso (con borde blanco)
            Plano(pe.T, "Borde_Zona", Rect.MinMaxRect(z.xMin - 0.25f, z.yMin - 0.25f, z.xMax + 0.25f, z.yMax + 0.25f), 0.022f, mLinea);
            Plano(pe.T, "Zona_Marcada", z, 0.026f, mZonaEncuentro);

            // Letrero "PUNTO DE ENCUENTRO" de doble cara, del lado del edificio (al sur de la zona, mirando hacia él)
            float lx = z.center.x, lz = z.yMin - 1.0f;
            const float anchoPE = 2.4f, altoPE = 0.9f;
            foreach (float lado in new[] { -1f, 1f })
                Caja("Poste_Letrero", pe.Muebles, V(lx + lado * (anchoPE / 2f + 0.05f), 1.3f, lz), V(0.1f, 2.6f, 0.1f), mMetal);
            Letrero(pe.T, "Letrero_PuntoEncuentro", "PUNTO DE\nENCUENTRO", V(lx, 2.05f, lz), Vector3.back, mZonaEncuentro, Color.white,
                anchoPE, altoPE, dobleCara: true, grosor: 0.04f, apoyar: false);

            // Sirena exterior (más suave) en un poste junto a la zona, mirando al edificio
            float sx = z.xMax + 0.8f, sz = z.yMin - 0.6f;
            Caja("Poste_Sirena", pe.Muebles, V(sx, (AlturaSirena + 0.3f) / 2f, sz), V(0.12f, AlturaSirena + 0.3f, 0.12f), mMetal);
            Sirena(pe.T, "Sirena_Exterior_PuntoEncuentro", V(sx, AlturaSirena, sz - 0.06f), Vector3.back, VolumenSirenaExterior);

            int nx = 4, nz = 5;
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                    Destino(pe, z.xMin + z.width * (i + 0.5f) / nx, z.yMin + z.height * (k + 0.5f) / nz);
        }

        static void ConstruirSalidas(Transform raiz)
        {
            var g = Grupo("Salidas", raiz);
            // Principal: fin del puente de la entrada (la que bloquea el derrumbe)
            float xp = -LargoPuente - 2.2f;
            var sp = NuevaSala(g, "Salida_Principal", xp - 1.2f, ZEntrada - 1.5f, xp + 1.2f, ZEntrada + 1.5f, 0f);
            Destino(sp, xp, ZEntrada);
            Destino(sp, xp - 0.6f, ZEntrada - 1.0f);
            Destino(sp, xp - 0.6f, ZEntrada + 1.0f);
            Umbral(sp, V(0f, ElevacionPB, ZEntrada));
            // Lateral: la galería abierta hacia el estacionamiento
            var sl = NuevaSala(g, "Salida_Lateral", XNucleo1 + 2f, -4.2f, PB_FinTiendaX - 3f, -2.2f, 0f);
            foreach (float x in new[] { XNucleo1 + 4f, (XNucleo1 + PB_FinTiendaX) / 2f, PB_FinTiendaX - 5f }) Destino(sl, x, -3.2f);
            Umbral(sl, V((XNucleo1 + PB_FinTiendaX) / 2f, ElevacionPB, 0f));
            // Emergencia: el pasillo pequeño del fondo → plaza trasera
            float xe = L + 3.2f;
            var se = NuevaSala(g, "Salida_Emergencia", xe - 1.2f, ZEmergencia - 1.5f, xe + 1.2f, ZEmergencia + 1.5f, 0f);
            Destino(se, xe, ZEmergencia);
            Destino(se, xe + 0.6f, ZEmergencia - 1.0f);
            Destino(se, xe + 0.6f, ZEmergencia + 1.0f);
            Umbral(se, V(L, ElevacionPB, ZEmergencia));
        }

        static void Umbral(Sala s, Vector3 pos)
        {
            var u = new GameObject("Umbral_Puerta");
            u.transform.SetParent(s.T, false);
            u.transform.position = pos;
        }
    }
}
