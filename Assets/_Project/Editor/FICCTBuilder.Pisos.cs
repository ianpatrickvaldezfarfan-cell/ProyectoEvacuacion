// FICCTBuilder.Pisos.cs — Pisos 1..4 del layout v2 (FICCT_LAYOUT.md §3-4), techo y fachada.
//   Hall del núcleo: al llegar por la escalera, de frente los 2 ascensores; a la derecha (hacia la fachada delantera)
//   la zona propia del piso tras puertas de vidrio dobles con banderola (P1: CPD + UAGD + balcón, P2: Dirección de
//   Carrera, P3: Decanato con la oficina del Decano, P4: Auditorio); a la izquierda las puertas de vidrio esmerilado del pasillo CENTRAL de aulas.
//   Aulas a ambos lados (numeración piso*10+n: pares a la derecha, impares a la izquierda; x7 y x8 más pequeñas;
//   en P1/P2 la Sala de Descanso ocupa el lugar de la x7). Al final: Hombres a la izquierda, Mujeres a la derecha.

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace FICCT.EditorTools
{
    public static partial class FICCTBuilder
    {
        /// <summary>Nombre (sin piso) y cartel de la zona propia de cada piso, a la derecha del hall. P1 tiene CPD + UAGD.</summary>
        public static string[] ZonaPropiaPorPiso = { "", "", "Direccion_Carrera", "Decanato", "Auditorio" };
        public static string[] CartelZonaPropia = { "", "CPD FACULTATIVO · UAGD", "DIRECCIÓN DE CARRERA", "DECANATO · VICEDECANATO", "SALÓN AUDITORIO" };

        static Sala HallEscalera(Transform piso, int p, float x0, float z0, float x1, float z1)
        {
            float y = Y(p);
            var s = NuevaSala(piso, NombrePiso(p) + "_Hall_Escalera", x0, z0, x1, z1, y);
            Destino(s, (TramoBX0 + TramoBX1) / 2f, EscZIni - 0.9f);                       // llegada de la escalera
            Destino(s, (AscensoresX0 + AscensoresX1) / 2f, T + FondoAscensor + 1.0f);      // frente a los ascensores
            Destino(s, Mathf.Min(x1 - 1.2f, MuroEscX + 1.2f), ZEntrada - 1.5f);
            if (p > 0)
            {
                Destino(s, x1 - 1.4f, EscZIni + 2.4f);                                     // junto a la escalera, lado del pasillo
                SenalSalida(s.T, "Senal_Salida_" + NombrePiso(p), "Escalera_Izquierda",
                    V(MuroEscX + T / 2f, y + 2.45f, EscZIni + 1.2f), Vector3.right);
                // Cartel azul "PISO n" a la vista al llegar por la escalera
                Letrero(s.T, "Cartel_Piso", "PISO " + p, V(XNucleo0 + T / 2f, y + 1.9f, EscZIni - 1.1f), Vector3.right,
                    mCartelAzul, Color.white, 0.7f, 0.3f);
            }
            return s;
        }

        static void ConstruirPisoSuperior(Transform raiz, int p)
        {
            float y = Y(p);
            string np = NombrePiso(p);
            var piso = Grupo(np, raiz);
            var est = Grupo(np + "_Estructura", piso);
            LosaPiso(est, p);
            MurosEscalera(est, p);
            PuertasAscensor(piso, p);
            var hall = HallEscalera(piso, p, XNucleo0, T, XNucleo1, W - T);

            // ------------------------------------------------------------ zona propia (delante del núcleo)
            var huecosNucleo0 = new List<Hueco>();
            var frente = new List<Hueco>();
            var limFrente = new List<float> { 0f, W };
            var salasConCortina = new List<Sala>();
            if (p == PisoBalcon)
            {
                var ho = NuevaSala(piso, np + "_Hall_Oficinas", T, PasilloZ0, XNucleo0, PasilloZ1, y);
                huecosNucleo0.Add(Puerta(ho, false, ZEntrada, XNucleo0, -1, AnchoPuertaVidrio, true, mVidrio, mAluminio, true));
                Destino(ho, XNucleo0 - 1.5f, ZEntrada);
                Destino(ho, 2.0f, ZEntrada - 0.8f);
                var cpd = NuevaSala(piso, np + "_CPD", T, T, XNucleo0, PasilloZ0, y);
                var hCpd = Puerta(cpd, true, 5.2f, PasilloZ0, -1, AnchoPuertaVidrio, true, mVidrio, mAluminio, true);
                CartelSobrePuerta(cpd.T, "Cartel_" + cpd.Nombre, "CPD \"FACULTATIVO\"", V(5.2f, y, PasilloZ0 + T / 2f), Vector3.forward, 1.8f);
                AmueblarCPD(cpd);
                var uagd = NuevaSala(piso, np + "_UAGD", T, PasilloZ1, XNucleo0, W - T, y);
                var hUagd = Puerta(uagd, true, 5.2f, PasilloZ1, +1, AnchoPuertaVidrio, true, mEsmerilado, mAluminio, true);
                CartelSobrePuerta(uagd.T, "Cartel_" + uagd.Nombre, "UAGD · Unidad de Apoyo a la Gestión Docente", V(5.2f, y, PasilloZ1 - T / 2f), Vector3.back, 2.8f);
                AmueblarOficina(uagd, true);
                MuroX(est, "Muro_CPD", T, XNucleo0, PasilloZ0, y, AltoMuro, mMuro, new List<Hueco> { hCpd });
                MuroX(est, "Muro_UAGD", T, XNucleo0, PasilloZ1, y, AltoMuro, mMuro, new List<Hueco> { hUagd });
                frente.Add(ConstruirBalcon(piso, p));
                limFrente = new List<float> { 0f, PasilloZ0, PasilloZ1, W };
            }
            else
            {
                string nombre = p < ZonaPropiaPorPiso.Length && ZonaPropiaPorPiso[p] != "" ? ZonaPropiaPorPiso[p] : "Oficinas";
                bool decanato = nombre == "Decanato"; // tres salas propias (FICCTBuilder.Decanato.cs)
                var z = decanato ? ConstruirDecanato(piso, est, p) : NuevaSala(piso, np + "_" + nombre, T, T, XNucleo0, W - T, y);
                if (decanato) limFrente = new List<float> { 0f, ZFinOficinaDecano, ZFinRecepcion, W };
                huecosNucleo0.Add(Puerta(z, false, ZEntrada, XNucleo0, -1, AnchoPuertaVidrio, true, mVidrio, mAluminio, true));
                if (p == PisoAuditorio) { AmueblarAuditorio(z); salasConCortina.Add(z); limFrente = new List<float>(); }
                else if (!decanato) AmueblarDireccion(z);
            }
            if (p < CartelZonaPropia.Length && CartelZonaPropia[p] != "")
                CartelSobrePuerta(hall.T, "Cartel_Zona_Propia", CartelZonaPropia[p], V(XNucleo0 + T / 2f, y, ZEntrada), Vector3.right, 2.6f,
                    mCartelAzul, Color.white);
            MuroZ(est, "Muro_Zona_Propia", T, W - T, XNucleo0, y, AltoMuro, mMuro, huecosNucleo0);

            // ------------------------------------------------------------ pasillo central
            var pas = NuevaSala(piso, np + "_Pasillo", XNucleo1, PasilloZ0, L - T, PasilloZ1, y);
            var hPas = Puerta(pas, false, ZEntrada, XNucleo1, +1, AnchoPuertaPasillo, true, mEsmerilado, mAluminio, true);
            MuroZ(est, "Muro_Nucleo_Pasillo", T, W - T, XNucleo1, y, AltoMuro, mMuro, new List<Hueco> { hPas });
            if (p == PisoLaboratorios)
                CartelSobrePuerta(hall.T, "Cartel_Laboratorios", "LABORATORIOS", V(XNucleo1 - T / 2f, y, ZEntrada), Vector3.left, 2.2f, mCartelAzul, Color.white);
            for (float x = XNucleo1 + 2.5f; x < L - T - 1f; x += 6f) Destino(pas, x, ZEntrada);

            // ------------------------------------------------------------ aulas / laboratorios a ambos lados
            bool labs = p == PisoLaboratorios;
            bool descanso = PisosConSalaDescanso.Contains(p);
            var huecosDer = new List<Hueco>();      // muro del pasillo del lado derecho (Z = PasilloZ0)
            var huecosIzq = new List<Hueco>();      // lado izquierdo (Z = PasilloZ1)
            var tramos = new List<float> { XNucleo1 };
            for (int i = 0; i < 4; i++)
            {
                bool peq = i == 3;
                float x0 = XNucleo1 + i * LargoAula, x1 = peq ? XBanos0 : x0 + LargoAula;
                tramos.Add(x1);
                float xp = x0 + SeparacionPuertaAula;

                // Derecha (pares)
                int nd = p * 10 + 2 * (i + 1);
                bool electronica = nd == AulaLaboratorioElectronica;
                var ad = NuevaSala(piso, labs ? $"{np}_Lab_{nd}" : $"{np}_Aula_{nd}", x0, T, x1, PasilloZ0, y);
                huecosDer.Add(PuertaAula(ad, xp, PasilloZ0, -1, !peq, nd.ToString(), electronica ? "LABORATORIO DE ELECTRÓNICA" : null));
                AmueblarAula(ad, labs || electronica, labs, false);
                salasConCortina.Add(ad);

                // Izquierda (impares) o Sala de Descanso
                if (peq && descanso)
                {
                    var sd = NuevaSala(piso, np + "_Sala_Descanso", x0, PasilloZ1, x1, W - T, y);
                    huecosIzq.Add(new Hueco((x0 + x1) / 2f, 3.0f, 0f, AltoPuerta, false));
                    AmueblarDescanso(sd);
                }
                else
                {
                    int ni = p * 10 + 2 * i + 1;
                    var ai = NuevaSala(piso, labs ? $"{np}_Lab_{ni}" : $"{np}_Aula_{ni}", x0, PasilloZ1, x1, W - T, y);
                    huecosIzq.Add(PuertaAula(ai, xp, PasilloZ1, +1, !peq, ni.ToString()));
                    AmueblarAula(ai, labs, labs, true);
                    salasConCortina.Add(ai);
                }
            }

            // ------------------------------------------------------------ baños al final
            var bh = NuevaSala(piso, np + "_Bano_Hombres", XBanos0, PasilloZ1, L - T, W - T, y);
            huecosIzq.Add(Puerta(bh, true, XBanos0 + 1.0f, PasilloZ1, +1, AnchoPuerta, false, mPuerta, mPuerta, false));
            CartelSobrePuerta(bh.T, "Cartel_" + bh.Nombre, "HOMBRES", V(XBanos0 + 1.0f, y - AltoBanderola, PasilloZ1 - T / 2f), Vector3.back, 1.0f);
            AmueblarBano(bh, true);
            var bm = NuevaSala(piso, np + "_Bano_Mujeres", XBanos0, T, L - T, PasilloZ0, y);
            huecosDer.Add(Puerta(bm, true, XBanos0 + 1.0f, PasilloZ0, -1, AnchoPuerta, false, mPuerta, mPuerta, false));
            CartelSobrePuerta(bm.T, "Cartel_" + bm.Nombre, "MUJERES", V(XBanos0 + 1.0f, y - AltoBanderola, PasilloZ0 + T / 2f), Vector3.forward, 1.0f);
            AmueblarBano(bm, false);
            tramos.Add(L);

            // ------------------------------------------------------------ muros del pasillo (con ventanas altas) y particiones
            List<Hueco> ConVentanasAltas(List<Hueco> puertas)
            {
                var bloqueo = puertas.Select(h => new Hueco(h.C, h.Ancho + 2.8f, h.Y0, h.Y1, false)).ToList();
                var r = new List<Hueco>(puertas);
                r.AddRange(Ventanas(tramos.Take(tramos.Count - 2).Concat(new[] { XBanos0 }).ToList(), AlfeizarVentanaPasillo, AltoVentanaPasillo, bloqueo));
                return r;
            }
            MuroX(est, "Muro_Pasillo_Derecho", XNucleo1, L - T, PasilloZ0, y, AltoMuro, mMuro, ConVentanasAltas(huecosDer));
            MuroX(est, "Muro_Pasillo_Izquierdo", XNucleo1, L - T, PasilloZ1, y, AltoMuro, mMuro, ConVentanasAltas(huecosIzq));
            foreach (var x in tramos.Skip(1).Take(tramos.Count - 2))
            {
                MuroZ(est, "Muro_Particion_Der_X" + x.ToString("0.#"), T, PasilloZ0, x, y, AltoMuro, x >= XBanos0 - 0.01f ? mAzulejo : mMuro);
                MuroZ(est, "Muro_Particion_Izq_X" + x.ToString("0.#"), PasilloZ1, W - T, x, y, AltoMuro, x >= XBanos0 - 0.01f ? mAzulejo : mMuro);
            }

            // ------------------------------------------------------------ fachadas
            if (limFrente.Count > 0)
                frente.AddRange(Ventanas(limFrente, AlfeizarVentana, AltoVentana, frente));
            MuroZ(est, "Fachada_Delantera", T, W - T, T / 2f, y, AltoMuro, mFachada, frente);
            var ventDer = Ventanas(new List<float> { 0f, XNucleo0 }, AlfeizarVentana, AltoVentana, new List<Hueco>());
            ventDer.AddRange(Ventanas(new List<float> { AscensoresX1, XNucleo1 }, AlfeizarVentana, AltoVentana, new List<Hueco>()));
            ventDer.AddRange(Ventanas(tramos.Take(tramos.Count - 1).ToList(), AlfeizarVentana, AltoVentana, new List<Hueco>()));
            var ventIzq = Ventanas(new List<float> { 0f, XNucleo0 }, AlfeizarVentana, AltoVentana, new List<Hueco>());
            ventIzq.AddRange(Ventanas(new List<float> { MuroEscX, XNucleo1 }, AlfeizarVentana, AltoVentana, new List<Hueco>()));
            ventIzq.AddRange(Ventanas(tramos.Take(tramos.Count - 1).ToList(), AlfeizarVentana, AltoVentana, new List<Hueco>()));
            var altasBanos = Ventanas(new List<float> { XBanos0, L }, AlfeizarVentanaPasillo - 0.2f, AltoVentanaPasillo + 0.2f, new List<Hueco>());
            MuroX(est, "Fachada_Derecha", 0, L, T / 2f, y, AltoMuro, mFachada, ventDer.Concat(altasBanos).ToList());
            MuroX(est, "Fachada_Izquierda", 0, L, W - T / 2f, y, AltoMuro, mFachada, ventIzq.Concat(altasBanos).ToList());
            var hFin = HVentana(ZEntrada, 0.9f, 1.2f, 1.1f); // ventana con celosía al final del pasillo
            MuroZ(est, "Fachada_Fondo", T, W - T, L - T / 2f, y, AltoMuro, mFachada, new List<Hueco> { hFin });
            var cel = Grupo(np + "_Celosia_Fin_Pasillo", piso);
            for (int i = 0; i < 6; i++)
                Caja("Lama", cel, V(L + 0.05f, y + 1.25f + i * 0.18f, ZEntrada), V(0.12f, 0.03f, 0.9f), mTablero, false);

            // Cortinas azul marino en aulas, laboratorios y auditorio
            bool EnSala(Hueco v, Sala s, bool ejeX) => ejeX ? v.C > s.X0 && v.C < s.X1 : v.C > s.Z0 && v.C < s.Z1;
            Cortinas(piso, np + "_Cortinas_Der", ventDer.Where(v => salasConCortina.Any(s => s.Z0 < 1f && EnSala(v, s, true))).ToList(), T, +1, y);
            Cortinas(piso, np + "_Cortinas_Izq", ventIzq.Where(v => salasConCortina.Any(s => s.Z1 > W - 1f && EnSala(v, s, true))).ToList(), W - T, -1, y);

            // ------------------------------------------------------------ final del pasillo: bebedero y gabinete
            Mueble(pas, "Bebedero", L - T - 0.25f, PasilloZ1 - 0.45f, 0, 0.4f, 0.95f, 0.45f, mMetal);

            // ------------------------------------------------------------ hall: mesas del P4, basureros
            if (p == PisoAuditorio)
                foreach (var (mx, mz) in new[] { (17.2f, 4.6f), (17.2f, 15.4f) })
                {
                    Mueble(hall, "Mesa", mx, mz, 0, 1.4f, 0.75f, 0.8f, mMesaBlanca);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Mueble(hall, "Silla_Blanca", mx + k * 0.45f, mz - 0.65f, 0, 0.42f, 0.45f, 0.42f, mSillaBlanca);
                        Mueble(hall, "Silla_Blanca", mx + k * 0.45f, mz + 0.65f, 0, 0.42f, 0.45f, 0.42f, mSillaBlanca);
                    }
                }
            Basureros(hall, XNucleo1 - 0.6f, T + 0.6f);

            // ------------------------------------------------------------ alarma, extintores y gabinetes
            var al = Grupo(np + "_Alarma", piso);
            NoCaminable(al.gameObject);
            float xEsc = MuroEscX + T / 2f;
            Sirena(al, "Sirena_" + np + "_Escalera", V(xEsc, y + AlturaSirena, EscZIni + 2.6f), Vector3.right, VolumenSirena);
            Pulsador(al, "Pulsador_" + np, V(xEsc, y + AlturaPulsador, EscZIni + 1.3f), Vector3.right);
            Extintor(al, "Extintor_" + np, V(xEsc, y, EscZIni + 3.8f), Vector3.right);
            GabineteIncendio(al, "Gabinete_Incendio_" + np + "_Escalera", V(xEsc, y, EscZIni + 4.65f), Vector3.right);
            float zDer = PasilloZ0 + T / 2f, zIzq = PasilloZ1 - T / 2f;
            Sirena(al, "Sirena_" + np + "_Pasillo", V(XLibre(huecosDer, XNucleo1 + 1.5f * LargoAula, 1.6f), y + 2.9f, zDer), Vector3.forward, VolumenSirena);
            Sirena(al, "Sirena_" + np + "_Banos", V(XBanos0 + 3.2f, y + 2.9f, zIzq), Vector3.back, VolumenSirena);
            Pulsador(al, "Pulsador_" + np + "_Pasillo", V(XBanos0 + 3.2f, y + AlturaPulsador, zIzq), Vector3.back);
            GabineteIncendio(al, "Gabinete_Incendio_" + np + "_Pasillo", V(L - T, y, PasilloZ0 + 0.48f), Vector3.left);
            Extintor(al, "Extintor_" + np + "_Pasillo", V(XBanos0 + 3.2f, y, zDer), Vector3.forward);
            if (p == PisoAuditorio)
                Sirena(al, "Sirena_" + np + "_Auditorio", V(XNucleo0 - T / 2f, y + AlturaSirena, 4.0f), Vector3.left, VolumenSirena);

            // Señales del pasillo hacia la escalera
            var sen = Grupo(np + "_Senales_Salida", piso);
            SenalSalida(sen, "Senal_Salida_" + np + "_Pasillo", "Salida_Arriba", V(XNucleo1 + 0.9f * LargoAula * 2f, y + 2.75f, ZEntrada), Vector3.right, colgada: true);
            SenalSalida(sen, "Senal_Salida_" + np + "_Pasillo_Escalera", "Salida_Abajo", V(XNucleo1 + T / 2f, y + AltoPuerta + AltoBanderola + 0.3f, ZEntrada), Vector3.right);
        }

        static Hueco ConstruirBalcon(Transform piso, int p)
        {
            float y = Y(p);
            float x0 = -BalconFondo;
            var s = NuevaSala(piso, NombrePiso(p) + "_Balcon", x0, BalconZ0, 0f, BalconZ1, y);
            var est = Grupo("Estructura", s.T);
            Losa(est, "Losa_Balcon", x0, BalconZ0, 0.02f, BalconZ1, y);
            var techo = Caja("Techo_Balcon", est, V(x0 / 2f, y + AltoPiso - EspesorLosa / 2f, (BalconZ0 + BalconZ1) / 2f),
                V(BalconFondo, EspesorLosa, BalconZ1 - BalconZ0), mFachada);
            IgnorarEnNavMesh(techo);
            // Columnas blancas cuadradas en las esquinas exteriores
            foreach (float zc in new[] { BalconZ0 + 0.15f, BalconZ1 - 0.15f })
                Caja("Columna", est, V(x0 + 0.15f, y + AltoMuro / 2f, zc), V(0.3f, AltoMuro, 0.3f), mFachada);
            // Baranda de madera con caños metálicos (colisor sólido invisible para no caer)
            var bar = Grupo("Baranda", est);
            NoCaminable(bar.gameObject);
            void Tramo(Vector3 a, Vector3 b)
            {
                Vector3 c = (a + b) / 2f, d = b - a;
                bool enZ = Mathf.Abs(d.z) > Mathf.Abs(d.x);
                Vector3 Tam(float largo, float alto, float ancho) => enZ ? V(ancho, alto, largo) : V(largo, alto, ancho);
                Caja("Pasamanos_Madera", bar, c + Vector3.up * 1.05f, Tam(d.magnitude, 0.08f, 0.12f), mMadera, false);
                for (int i = 1; i <= 3; i++)
                    Caja("Cano", bar, c + Vector3.up * (0.25f * i), Tam(d.magnitude, 0.04f, 0.04f), mMetal, false);
                Invisible(bar, "Colisor_Baranda", c + Vector3.up * 0.6f, Tam(d.magnitude, 1.2f, 0.1f));
            }
            Tramo(V(x0 + 0.06f, y, BalconZ0), V(x0 + 0.06f, y, BalconZ1));
            Tramo(V(x0, y, BalconZ0 + 0.06f), V(0f, y, BalconZ0 + 0.06f));
            Tramo(V(x0, y, BalconZ1 - 0.06f), V(0f, y, BalconZ1 - 0.06f));
            // Bancos largos y mesas a ambos lados de la puerta
            foreach (var (za, zb) in new[] { (BalconZ0 + 0.6f, ZEntrada - 1.5f), (ZEntrada + 1.5f, BalconZ1 - 0.6f) })
            {
                float zc = (za + zb) / 2f, largo = zb - za;
                Mueble(s, "Banco_Largo", x0 + 0.5f, zc, 0, 0.4f, 0.45f, largo, mMadera);
                Mueble(s, "Mesa", x0 + 1.25f, zc, 0, 0.7f, 0.75f, Mathf.Min(2.0f, largo - 0.4f), mMadera);
            }
            Basureros(s, -0.45f, BalconZ1 - 0.5f); // en el rincón: deja libre la franja entre las mesas y la pared
            // Mural de circuitos en la pared del balcón (a la derecha de la puerta, mirando al balcón)
            var mural = new GameObject("Mural_Circuitos_Balcon");
            mural.transform.SetParent(s.T, false);
            float zm0 = BalconZ0 + 0.5f, zm1 = ZEntrada - AnchoPuertaBalcon / 2f - 0.3f;
            mural.transform.SetPositionAndRotation(V(-0.015f, y + 1.5f, (zm0 + zm1) / 2f), Quaternion.LookRotation(Vector3.right, Vector3.up));
            Montar(mural.transform, Vector3.right);
            CajaLocal("Panel", mural.transform, Vector3.zero, V(zm1 - zm0, 2.2f, 0.02f), mMural);
            for (int i = 0; i < 6; i++)
            {
                float yy = -0.9f + i * 0.35f, w = (zm1 - zm0) * (0.35f + 0.1f * (i % 3));
                CajaLocal("Pista", mural.transform, V(-(zm1 - zm0) / 2f + w / 2f + 0.15f, yy, -0.012f), V(w, 0.025f, 0.004f), mCircuitoVerde);
                CajaLocal("Nodo", mural.transform, V(-(zm1 - zm0) / 2f + w + 0.15f, yy, -0.013f), V(0.07f, 0.07f, 0.004f), mCircuitoVerde);
            }
            Destino(s, -1.2f, ZEntrada);
            Destino(s, -0.45f, ZEntrada + 2.2f);
            // Puerta de vidrio (se abre hacia el balcón)
            HojaPuerta(s.T, "Puerta_Vidrio_Balcon", V(T / 2f, y, ZEntrada - AnchoPuertaBalcon / 2f), V(-1, 0, 0), AnchoPuertaBalcon, mVidrio, Vector3.forward);
            MarcoPuerta(s.T, V(T / 2f, y, ZEntrada), Vector3.forward, AnchoPuertaBalcon, mAluminio, false);
            return HPuerta(ZEntrada, AnchoPuertaBalcon);
        }

        // =====================================================================
        //  Techo y fachada (grilla de marcos blancos, borde coral, aires, celosías)
        // =====================================================================
        static void ConstruirTecho(Transform raiz)
        {
            var g = Grupo("Techo", raiz);
            IgnorarEnNavMesh(g.gameObject);
            float y = Y(PisosSuperiores + 1);
            Losa(g, "Losa_Techo", 0, 0, L, W, y, mConcreto);
            float h = AltoParapeto, yc = y + h / 2f;
            Caja("Parapeto_Derecho", g, V(L / 2f, yc, 0.1f), V(L + 0.4f, h, 0.4f), mCoral);
            Caja("Parapeto_Izquierdo", g, V(L / 2f, yc, W - 0.1f), V(L + 0.4f, h, 0.4f), mCoral);
            Caja("Parapeto_Delantero", g, V(-0.1f, yc, W / 2f), V(0.4f, h, W), mCoral);
            Caja("Parapeto_Fondo", g, V(L + 0.1f, yc, W / 2f), V(0.4f, h, W), mCoral);
            Caja("Sala_Maquinas_Ascensor", g, V((AscensoresX0 + AscensoresX1) / 2f, y + 1.2f, T + FondoAscensor / 2f),
                V(AscensoresX1 - AscensoresX0 + 0.4f, 2.4f, FondoAscensor + 0.4f), mMuroGris);
        }

        static void ConstruirFachada(Transform raiz)
        {
            var g = Grupo("Fachada", raiz);
            IgnorarEnNavMesh(g.gameObject);
            float yTop = Y(PisosSuperiores + 1) + AltoParapeto, y1 = Y(1) - EspesorLosa;
            // Esquinas coral (de arriba abajo)
            foreach (var (x, z) in new[] { (-0.1f, -0.1f), (L + 0.1f, -0.1f), (-0.1f, W + 0.1f), (L + 0.1f, W + 0.1f) })
                Caja("Esquina_Coral", g, V(x, yTop / 2f, z), V(0.55f, yTop, 0.55f), mCoral, false);
            // Grilla de marcos blancos: aletas verticales en cada partición + franjas en cada losa
            var xs = new List<float> { XNucleo0, XNucleo1 };
            for (int i = 1; i <= 3; i++) xs.Add(XNucleo1 + i * LargoAula);
            xs.Add(XBanos0);
            foreach (float x in xs)
                foreach (float z in new[] { -0.22f, W + 0.22f })
                    Caja("Aleta", g, V(x, (y1 + yTop) / 2f, z), V(0.3f, yTop - y1, 0.45f), mFachada, false);
            for (int p = 1; p <= PisosSuperiores + 1; p++)
            {
                float yl = Y(p) - EspesorLosa / 2f;
                Caja("Franja_Losa_Derecha", g, V(L / 2f, yl, -0.2f), V(L, EspesorLosa + 0.2f, 0.4f), mFachada, false);
                Caja("Franja_Losa_Izquierda", g, V(L / 2f, yl, W + 0.2f), V(L, EspesorLosa + 0.2f, 0.4f), mFachada, false);
                Caja("Franja_Losa_Delantera", g, V(-0.2f, yl, W / 2f), V(0.4f, EspesorLosa + 0.2f, W), mFachada, false);
            }
            // Unidades de aire acondicionado bajo algunas ventanas
            var aire = Grupo("Aires_Acondicionados", g);
            for (int p = 1; p <= PisosSuperiores; p++)
                for (int i = 0; i < 4; i++)
                {
                    float x = XNucleo1 + (i + 1) * LargoAula - 1.1f;
                    if (i == 3) x = XBanos0 - 1.1f;
                    Caja("Aire", aire, V(x, Y(p) + 0.45f, -0.18f), V(0.8f, 0.55f, 0.3f), mPizarra, false);
                    if (i % 2 == 0) Caja("Aire", aire, V(x - 2.0f, Y(p) + 0.45f, W + 0.18f), V(0.8f, 0.55f, 0.3f), mPizarra, false);
                }
            // Celosía horizontal blanca en la fachada delantera (sobre el balcón)
            var celD = Grupo("Celosia_Delantera", g);
            for (int p = PisoBalcon + 1; p <= PisosSuperiores; p++)
                for (int i = 0; i < 7; i++)
                    Caja("Lama", celD, V(-0.35f, Y(p) + 0.45f + i * 0.38f, (BalconZ0 + BalconZ1) / 2f), V(0.28f, 0.05f, BalconZ1 - BalconZ0), mFachada, false);
            // Celosías grises del núcleo: verticales junto a la escalera (izquierda), horizontales en los ascensores (derecha)
            var celN = Grupo("Celosia_Nucleo", g);
            for (float x = XNucleo0 + 0.2f; x <= MuroEscX; x += 0.4f)
                Caja("Lama", celN, V(x, (ElevacionPB + yTop) / 2f, W + 0.35f), V(0.08f, yTop - ElevacionPB, 0.3f), mMuroGris, false);
            for (float yy = y1 + 0.3f; yy < yTop - 0.3f; yy += 0.7f)
                Caja("Lama", celN, V((AscensoresX0 + AscensoresX1) / 2f, yy, -0.35f), V(AscensoresX1 - AscensoresX0 + 0.6f, 0.06f, 0.3f), mMuroGris, false);
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>())
                if (r.bounds.size.y < 0.6f) r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
