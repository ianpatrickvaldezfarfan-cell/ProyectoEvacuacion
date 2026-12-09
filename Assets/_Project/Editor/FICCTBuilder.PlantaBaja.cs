// FICCTBuilder.PlantaBaja.cs — Planta baja del layout v2 (FICCT_LAYOUT.md §2):
//   hall de entrada (zona de asientos a la derecha, Centro Interno de Sistemas adelante a la izquierda), núcleo con la
//   Sala de Docentes junto a la escalera y la Oficina de Atención (ventanilla) al fondo del hall; galería abierta hacia el
//   estacionamiento con los banners de las carreras, la Biblioteca, el Centro Interno de Redes y la Tienda; al final el
//   pasillo pequeño del Centro Interno de Informática con la abertura (salida de emergencia) a la plaza trasera.

using System.Collections.Generic;
using UnityEngine;

namespace FICCT.EditorTools
{
    public static partial class FICCTBuilder
    {
        static void ConstruirPlantaBaja(Transform raiz)
        {
            const int p = 0;
            float y = Y(p);
            var piso = Grupo("PB", raiz);
            var est = Grupo("PB_Estructura", piso);
            LosaPiso(est, p);
            MurosEscalera(est, p);
            PuertasAscensor(piso, p);

            float zA = PB_FinAsientosZ, zS = PB_SistemasZ0, xH = PB_FinHallX, zG = PB_AnchoGaleria;
            float xDoc0 = MuroEscX + T / 2f;

            // ------------------------------------------------------------ salas
            var asientos = NuevaSala(piso, "PB_Zona_Asientos", T, T, XNucleo0, zA, y);
            var hall = NuevaSala(piso, "PB_Hall_Entrada", T, zA, XNucleo0, zS, y);
            var hallEsc = HallEscalera(piso, p, XNucleo0, T, xH, EscZIni);
            var sis = NuevaSala(piso, "PB_Centro_Sistemas", T, zS, XNucleo0, W - T, y);
            var doc = NuevaSala(piso, "PB_Sala_Docentes", xDoc0, EscZIni, XNucleo1, W - T, y);
            var ofi = NuevaSala(piso, "PB_Oficina_Atencion", xH, zG, XNucleo1, EscZIni, y);
            var gal = NuevaSala(piso, "PB_Galeria", xH, 0f, PB_FinTiendaX, zG, y);
            var bib = NuevaSala(piso, "PB_Biblioteca", XNucleo1, zG, PB_FinBibliotecaX, W - T, y);
            var red = NuevaSala(piso, "PB_Centro_Redes", PB_FinBibliotecaX, zG, PB_FinRedesX, W - T, y);
            var tie = NuevaSala(piso, "PB_Tienda", PB_FinRedesX, zG, PB_FinTiendaX, W - T, y);
            var ppi = NuevaSala(piso, "PB_Pasillo_Informatica", PB_FinTiendaX, T, L - T, zG, y);
            var inf = NuevaSala(piso, "PB_Centro_Informatica", PB_FinTiendaX, zG, L - T, W - T, y);

            // ------------------------------------------------------------ puertas
            // Centro Interno de Sistemas: puerta de madera + puerta de vidrio esmerilado (adelante a la izquierda)
            var hSis1 = Puerta(sis, true, 2.4f, zS, +1, AnchoPuerta, false, mPuerta, mPuerta, true, false, "_Madera");
            var hSis2 = Puerta(sis, true, 5.6f, zS, +1, AnchoPuerta, false, mEsmerilado, mAluminio, true, false, "_Vidrio");
            CartelSobrePuerta(sis.T, "Cartel_PB_Centro_Sistemas", "CENTRO INTERNO DE SISTEMAS", V(4.0f, y, zS - T / 2f), Vector3.back, 2.6f);
            // Sala de Docentes: puertas dobles de madera junto a la escalera
            float xDocP = (xDoc0 + xH) / 2f;
            var hDoc = Puerta(doc, true, xDocP, EscZIni, +1, AnchoPuertaAula, true, mPuerta, mPuerta, true);
            CartelSobrePuerta(doc.T, "Cartel_PB_Sala_Docentes", "SALA DE DOCENTES", V(xDocP, y, EscZIni - T / 2f), Vector3.back, 1.6f);
            // Oficina de Atención: ventanilla (vidrio con barrotes) + puerta de madera a su derecha
            float zVent = 8.6f, zPuertaOfi = zG + 1.1f;
            var hOfi = Puerta(ofi, false, zPuertaOfi, xH, +1, AnchoPuerta, false, mPuerta, mPuerta, false);
            var hVent = HVentana(zVent, 2.0f, 0.95f, 1.05f);
            CartelSobrePuerta(ofi.T, "Cartel_PB_Oficina_Atencion", "ATENCIÓN", V(xH - T / 2f, y, zVent), Vector3.left, 1.2f, mCartelAzul, Color.white);
            // Biblioteca: rejas metálicas + puertas de vidrio dobles; letras "BIBLIOTECA FICCT"
            var hBib = Puerta(bib, true, PuertaBibliotecaX, zG, +1, AnchoPuertaBiblioteca, true, mVidrio, mAluminio, true);
            Letrero(gal.T, "Letras_Biblioteca", "BIBLIOTECA FICCT\n\"Mario Gumber Zeballos Cruz\"",
                V(PuertaBibliotecaX, y + 2.95f, zG - T / 2f), Vector3.back, mMuro, new Color(0.35f, 0.37f, 0.4f), 3.4f, 0.55f);
            var rejas = Grupo("Rejas_Biblioteca", gal.T);
            for (int lado = -1; lado <= 1; lado += 2)
                for (int i = 0; i < 6; i++)
                    Caja("Barra", rejas, V(PuertaBibliotecaX + lado * (AnchoPuertaBiblioteca / 2f + 0.75f), y + 0.4f + i * 0.36f, zG - T / 2f - 0.05f),
                        V(1.2f, 0.04f, 0.04f), mMetal, false);
            // Centro Interno de Redes: puerta de madera con reja gris al lado
            float xRed = PB_FinRedesX - 1.6f;
            var hRed = Puerta(red, true, xRed, zG, +1, AnchoPuerta, false, mPuerta, mPuerta, true);
            CartelSobrePuerta(red.T, "Cartel_PB_Centro_Redes", "C. I. REDES Y TELECOMUNICACIONES", V(xRed - 0.3f, y, zG - T / 2f), Vector3.back, 2.6f);
            for (int i = 0; i < 6; i++)
                Caja("Reja_Redes", red.Muebles, V(xRed - 1.1f, y + 0.3f + i * 0.35f, zG - T / 2f - 0.05f), V(0.8f, 0.04f, 0.04f), mMetal, false);
            // Tienda: puerta de vidrio esmerilado
            float xTie = (PB_FinRedesX + PB_FinTiendaX) / 2f;
            var hTie = Puerta(tie, true, xTie, zG, +1, AnchoPuerta, false, mEsmerilado, mAluminio, true);
            CartelSobrePuerta(tie.T, "Cartel_PB_Tienda", "TIENDA FICCT", V(xTie, y, zG - T / 2f), Vector3.back, 1.6f);
            // Centro Interno de Informática: pared y puertas de vidrio esmerilado
            float xInf = PB_FinTiendaX + 3.2f;
            var hInf = Puerta(inf, true, xInf, zG, +1, AnchoPuertaVidrio, true, mEsmerilado, mAluminio, true);
            CartelSobrePuerta(inf.T, "Cartel_PB_Centro_Informatica", "C. I. INFORMÁTICA", V(xInf, y, zG - T / 2f), Vector3.back, 2.0f);

            // ------------------------------------------------------------ muros interiores
            MuroX(est, "Muro_Sistemas", T, XNucleo0, zS, y, AltoMuro, mMuro, new List<Hueco> { hSis1, hSis2 });
            MuroZ(est, "Muro_Sistemas_Escalera", zS - T / 2f, W - T, XNucleo0, y, AltoMuro, mMuro);
            MuroX(est, "Muro_Docentes", MuroEscX, XNucleo1, EscZIni, y, AltoMuro, mMuro, new List<Hueco> { hDoc });
            MuroZ(est, "Muro_Ventanilla", zG, EscZIni, xH, y, AltoMuro, mMuro, new List<Hueco> { hOfi, hVent });
            MuroX(est, "Muro_Oficina_Galeria", xH, XNucleo1, zG, y, AltoMuro, mMuro);
            MuroZ(est, "Muro_Biblioteca_Nucleo", zG, W - T, XNucleo1, y, AltoMuro, mMuro);
            MuroX(est, "Muro_Galeria", XNucleo1, PB_FinTiendaX, zG, y, AltoMuro, mMuro, new List<Hueco> { hBib, hRed, hTie });
            MuroZ(est, "Muro_Biblioteca_Redes", zG, W - T, PB_FinBibliotecaX, y, AltoMuro, mMuro);
            MuroZ(est, "Muro_Redes_Tienda", zG, W - T, PB_FinRedesX, y, AltoMuro, mMuro);
            MuroZ(est, "Muro_Tienda_Informatica", zG, W - T, PB_FinTiendaX, y, AltoMuro, mMuro);
            MuroZ(est, "Muro_Fin_Galeria", T, 1.0f, PB_FinTiendaX, y, AltoMuro, mMuro);
            MuroX(est, "Muro_Informatica_Esmerilado", PB_FinTiendaX, L - T, zG, y, AltoMuro, mEsmerilado, new List<Hueco> { hInf });

            // ------------------------------------------------------------ fachadas
            var hPrincipal = HPuerta(ZEntrada, AnchoPuertaPrincipal);
            var delantera = new List<Hueco> { hPrincipal }; // sin ventanas: por fuera van los murales
            MuroZ(est, "Fachada_Delantera", T, W - T, T / 2f, y, AltoMuro, mFachada, delantera);
            MuroX(est, "Fachada_Derecha_Hall", 0, xH, T / 2f, y, AltoMuro, mFachada,
                Ventanas(new List<float> { 0, XNucleo0 }, AlfeizarVentana, AltoVentana, new List<Hueco>()));
            MuroX(est, "Fachada_Derecha_Informatica", PB_FinTiendaX, L, T / 2f, y, AltoMuro, mFachada,
                Ventanas(new List<float> { PB_FinTiendaX, L }, AlfeizarVentana, AltoVentana, new List<Hueco>()));
            var limIzq = new List<float> { 0, XNucleo0, MuroEscX, XNucleo1, PB_FinBibliotecaX, PB_FinRedesX, PB_FinTiendaX, L };
            var ventIzq = Ventanas(limIzq, AlfeizarVentana, AltoVentana, new List<Hueco>());
            MuroX(est, "Fachada_Izquierda", 0, L, W - T / 2f, y, AltoMuro, mFachada, ventIzq);
            var hEmerg = new Hueco(ZEmergencia, AnchoAberturaEmergencia, 0f, AltoPuerta + 0.3f, false);
            var fondo = new List<Hueco> { hEmerg };
            fondo.AddRange(Ventanas(new List<float> { zG, W }, AlfeizarVentana, AltoVentana, fondo));
            MuroZ(est, "Fachada_Fondo", T, W - T, L - T / 2f, y, AltoMuro, mFachada, fondo);
            Cortinas(piso, "PB_Cortinas", ventIzq.FindAll(v => v.C > XNucleo1 && v.C < PB_FinBibliotecaX), W - T, -1, y);

            // Puertas de vidrio de la entrada principal (abren hacia afuera) y persiana de la salida de emergencia
            var salidas = Grupo("PB_Puertas_Salida", piso);
            float mitad = AnchoPuertaPrincipal / 2f;
            HojaPuerta(salidas, "Puerta_Principal_Izq", V(T / 2f, y, ZEntrada - mitad), V(-1, 0, 0), mitad, mVidrio, Vector3.forward);
            HojaPuerta(salidas, "Puerta_Principal_Der", V(T / 2f, y, ZEntrada + mitad), V(-1, 0, 0), mitad, mVidrio, Vector3.back);
            MarcoPuerta(salidas, V(T / 2f, y, ZEntrada), Vector3.forward, AnchoPuertaPrincipal, mAluminio, false);
            Caja("Persiana_Emergencia", salidas, V(L + 0.12f, y + AltoPuerta + 0.3f + 0.2f, ZEmergencia), V(0.25f, 0.4f, AnchoAberturaEmergencia + 0.3f), mTablero, false);
            Plano(salidas, "Alfombra_Verde", Rect.MinMaxRect(T, ZEntrada - 1.4f, T + 2.2f, ZEntrada + 1.4f), y + 0.012f, mJardin);

            // ------------------------------------------------------------ banners de la galería (en la pared, mirando al estacionamiento)
            var ban = Grupo("Banners_Galeria", gal.T);
            float zBan = zG - T / 2f, yBan = y + 1.95f;
            Banner(ban, "Banner_Informatica", "Ingeniería\nInformática", V(XNucleo1 + 1.3f, yBan, zBan), Vector3.back, mBannerAzul);
            Banner(ban, "Banner_Sistemas", "Ingeniería en\nSistemas", V(PuertaBibliotecaX + 4.1f, yBan, zBan), Vector3.back, mBannerVerde);
            Banner(ban, "Banner_Redes", "Ingeniería en Redes\ny Telecomunicaciones", V(PuertaBibliotecaX + 6.9f, yBan, zBan), Vector3.back, mBannerRojo);
            Banner(ban, "Banner_Robotica", "Ingeniería\nRobótica", V(xRed - 3.1f, yBan, zBan), Vector3.back, mBannerTurquesa, 2.0f);
            // Puerta oscura junto al banner azul y rejillas de ventilación junto al verde (decorativas)
            Caja("Puerta_Oscura_Deco", gal.Muebles, V(XNucleo1 + 3.05f, y + AltoPuerta / 2f, zG - T / 2f - 0.03f), V(0.9f, AltoPuerta, 0.04f), mOscuro, false);
            for (int i = 0; i < 2; i++)
                Caja("Rejilla", gal.Muebles, V(PuertaBibliotecaX - 2.8f + i * 0.7f, y + 2.7f, zG - T / 2f - 0.02f), V(0.5f, 0.35f, 0.03f), mTablero, false);
            // Tableros eléctricos grises al final de la galería
            Caja("Tablero_Electrico", gal.Muebles, V(PB_FinTiendaX - T / 2f - 0.1f, y + 1.3f, 0.6f), V(0.18f, 0.9f, 0.6f), mTablero, false);

            // ------------------------------------------------------------ mobiliario
            AmueblarAsientos(asientos);
            AmueblarHallEntrada(hall);
            AmueblarCentroComputo(sis, false);
            AmueblarDocentes(doc);
            AmueblarAtencion(ofi, zVent);
            AmueblarBiblioteca(bib);
            AmueblarCentroComputo(red, true);
            AmueblarTienda(tie);
            AmueblarCentroComputo(inf, false);
            AmueblarPasilloInformatica(ppi);
            // Destinos de circulación
            for (float x = xH + 2.5f; x < PB_FinTiendaX - 1f; x += 6f) Destino(gal, x, 1.9f);
            Destino(ppi, PB_FinTiendaX + 1.6f, 2.2f);
            Destino(ppi, (PB_FinTiendaX + L) / 2f, 2.0f);
            Destino(ppi, L - T - 1.2f, ZEmergencia);
            Destino(hall, 3.5f, 8.0f);
            Destino(hall, 6.5f, 6.0f);
            Destino(hall, 8.5f, 10.5f);
            // En el rincón entre la fachada y los ascensores: junto al extintor cerraban el paso del hall a la galería
            Basureros(hallEsc, AscensoresX0 - 0.42f, T + 0.36f);
            Basureros(gal, PuertaBibliotecaX + 1.9f, zG - T / 2f - 0.35f);

            // TV y diario mural en la pared de la ventanilla (cara al hall)
            Caja("TV", ofi.Muebles, V(xH - T / 2f - 0.04f, y + 2.38f, zVent), V(0.06f, 0.5f, 0.9f), mOscuro, false);
            DiarioMural(hallEsc.T, "Diario_Mural_Ventanilla", V(xH - T / 2f, y + 1.45f, zVent + 2.0f), Vector3.left, 1.1f, 0.85f);

            // ------------------------------------------------------------ señales de salida
            var sen = Grupo("PB_Senales_Salida", piso);
            SenalSalida(sen, "Senal_Salida_Principal", "Salida_Abajo", V(T, y + AltoPuerta + 0.4f, ZEntrada), Vector3.right);
            SenalSalida(sen, "Senal_Salida_Hall", "Salida_Arriba", V(XNucleo0 + 0.8f, y + 2.75f, 7.6f), Vector3.right, colgada: true);
            SenalSalida(sen, "Senal_Salida_Hall_Galeria", "Salida_Izquierda", V(xH - 1.6f, y + 2.75f, 5.2f), Vector3.forward, colgada: true);
            SenalSalida(sen, "Senal_Salida_Galeria", "Salida_Derecha", V(XNucleo1 + 1.2f, y + 2.75f, zG / 2f), Vector3.left, colgada: true);
            SenalSalida(sen, "Senal_Salida_Pasillo_Emergencia", "Emergencia_Arriba", V(PB_FinTiendaX - 3.5f, y + 2.75f, zG / 2f), Vector3.left, colgada: true);
            SenalSalida(sen, "Senal_Salida_Emergencia", "Emergencia_Abajo", V(L - T, y + AltoPuerta + 0.65f, ZEmergencia), Vector3.left);

            // ------------------------------------------------------------ alarma, extintor y gabinete
            var al = Grupo("PB_Alarma", piso);
            NoCaminable(al.gameObject);
            float xVent = xH - T / 2f;
            Sirena(al, "Sirena_PB_Hall", V(xVent, y + AlturaSirena, 6.2f), Vector3.left, VolumenSirena);
            Pulsador(al, "Pulsador_PB", V(xVent, y + AlturaPulsador, 6.2f), Vector3.left);
            Sirena(al, "Sirena_PB_Entrada", V(T, y + AlturaSirena, 2.4f), Vector3.right, VolumenSirena);
            Sirena(al, "Sirena_PB_Galeria", V(PuertaBibliotecaX + 1.9f, y + AlturaSirena + 0.4f, zG - T / 2f), Vector3.back, VolumenSirena);
            Sirena(al, "Sirena_PB_Biblioteca", V(XNucleo1 + T / 2f, y + AlturaSirena, 10f), Vector3.right, VolumenSirena);
            Sirena(al, "Sirena_PB_Informatica", V(L - T - 2.0f, y + AlturaSirena, zG - T / 2f), Vector3.back, VolumenSirena);
            Pulsador(al, "Pulsador_PB_Galeria", V(PB_FinTiendaX - 1.0f, y + AlturaPulsador, zG - T / 2f), Vector3.back);
            Extintor(al, "Extintor_PB", V(AscensoresX1, y, 2.05f), Vector3.right);
            GabineteIncendio(al, "Gabinete_Incendio_PB", V(AscensoresX1, y, 0.75f), Vector3.right);
            Extintor(al, "Extintor_PB_Galeria", V(PB_FinRedesX + 0.8f, y, zG - T / 2f), Vector3.back);
        }

        static void Cortinas(Transform piso, string nombre, List<Hueco> ventanas, float zCara, int haciaDentro, float y)
        {
            var g = Grupo(nombre, piso);
            foreach (var v in ventanas)
                for (int lado = -1; lado <= 1; lado += 2)
                {
                    var c = Caja("Cortina", g, V(v.C + lado * (v.Ancho / 2f + 0.05f), y + AltoMuro / 2f, zCara + haciaDentro * 0.08f),
                        V(0.45f, AltoMuro - 0.1f, 0.04f), mCortina, false);
                    c.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
        }
    }
}
