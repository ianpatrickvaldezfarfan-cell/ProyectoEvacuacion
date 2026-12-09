// FICCTBuilder.Mobiliario.cs — Mobiliario del layout v2 (mesas blancas, sillas azules, mesas de laboratorio con PCs,
// auditorio con mesas largas y sillas blancas, biblioteca con grilla de columnas, oficinas, sala de descanso, baños).
// Todo va en el hijo "Mobiliario" de cada sala (no caminable) y cada sala recibe sus "Destino_*" para los NPCs.

using UnityEngine;

namespace FICCT.EditorTools
{
    public static partial class FICCTBuilder
    {
        static void Silla(Sala s, float x, float z, Material m = null)
            => Mueble(s, "Silla", x, z, 0, 0.42f, 0.45f, 0.42f, m ?? mSillaAzul);

        /// <summary>Monitor + CPU sobre una mesa. miraX: el usuario mira hacia -X (monitor delgado en X).</summary>
        static void Computadora(Sala s, float x, float z, bool miraX, float yMesa = 0.75f)
        {
            if (miraX)
            {
                Mueble(s, "Monitor", x - 0.12f, z, yMesa, 0.05f, 0.35f, 0.5f, mOscuro, false);
                Mueble(s, "CPU", x - 0.05f, z + 0.38f, yMesa, 0.4f, 0.4f, 0.18f, mOscuro, false);
            }
            else
            {
                Mueble(s, "Monitor", x, z + 0.1f, yMesa, 0.5f, 0.35f, 0.05f, mOscuro, false);
                Mueble(s, "CPU", x + 0.38f, z + 0.05f, yMesa, 0.18f, 0.4f, 0.4f, mOscuro, false);
            }
        }

        /// <summary>Mesa blanca con canto azul (largo en X o en Z).</summary>
        static void MesaBlanca(Sala s, string n, float x, float z, float largo, float fondo, bool largoEnX, bool bordeAzul)
        {
            float sx = largoEnX ? largo : fondo, sz = largoEnX ? fondo : largo;
            Mueble(s, n, x, z, 0, sx, 0.75f, sz, mMesaBlanca);
            if (bordeAzul) Mueble(s, n + "_Borde", x, z, 0.7f, sx + 0.02f, 0.04f, sz + 0.02f, mBordeAzul, false);
        }

        // ------------------------------------------------------------------ aulas y laboratorios
        /// <summary>
        /// Aula del pasillo central: pizarra en el muro del lado del núcleo (X0), filas mirando hacia ella (-X),
        /// pasillo libre junto al muro del pasillo (donde abre la puerta). mesasLab = mesas largas en filas; pcs = con PCs.
        /// </summary>
        static void AmueblarAula(Sala s, bool mesasLab, bool pcs, bool izquierda)
        {
            float zc = izquierda ? s.Z0 : s.Z1, dz = izquierda ? 1f : -1f;   // del muro del pasillo hacia el exterior
            float fondo = s.Fondo;
            float Zv(float v) => zc + dz * v;
            float x0 = s.X0, x1 = s.X1;

            // Frente: pizarra acrílica, escritorio del docente, proyector colgado, parlantes
            Mueble(s, "Pizarra", x0 + T / 2f + 0.03f, Zv(fondo * 0.55f), 0.9f, 0.04f, 1.2f, Mathf.Min(3.0f, fondo * 0.5f), mPizarra);
            Mueble(s, "Parlante", x0 + T / 2f + 0.1f, Zv(fondo * 0.2f), AltoMuro - 0.6f, 0.2f, 0.3f, 0.2f, mOscuro, false);
            Mueble(s, "Parlante", x0 + T / 2f + 0.1f, Zv(fondo * 0.9f), AltoMuro - 0.6f, 0.2f, 0.3f, 0.2f, mOscuro, false);
            Mueble(s, "Escritorio_Docente", x0 + 1.25f, Zv(fondo - 1.5f), 0, 0.6f, 0.75f, 1.2f, mMesaBlanca);
            Silla(s, x0 + 0.75f, Zv(fondo - 1.5f));
            if (pcs) Computadora(s, x0 + 1.25f, Zv(fondo - 1.5f), false);
            Mueble(s, "Proyector", x0 + 3.6f, Zv(fondo * 0.55f), AltoMuro - 0.45f, 0.3f, 0.15f, 0.35f, mOscuro, false);

            float vIni = 1.5f, vFin = fondo - 1.1f;
            if (mesasLab)
            {
                for (float x = x0 + 2.7f; x <= x1 - 1.2f; x += 1.55f)
                {
                    float va = vIni - 0.1f, vb = vFin + 0.2f;
                    MesaBlanca(s, "Mesa_Lab", x, Zv((va + vb) / 2f), vb - va, 0.6f, false, true);
                    int n = Mathf.Max(1, Mathf.FloorToInt((vb - va) / 0.9f));
                    for (int i = 0; i < n; i++)
                    {
                        float z = Zv(va + (vb - va) * (i + 0.5f) / n);
                        if (pcs) Computadora(s, x, z, true);
                        else Mueble(s, "Equipo_Electronica", x - 0.05f, z, 0.75f, 0.3f, 0.18f, 0.35f, mTablero, false);
                        Silla(s, x + 0.55f, z);
                    }
                }
                Mueble(s, "Rack_Red", x1 - T / 2f - 0.35f, Zv(fondo - 0.5f), 0, 0.6f, 1.8f, 0.6f, mOscuro);
            }
            else
            {
                for (float x = x0 + 2.6f; x <= x1 - 1.3f; x += 1.1f)
                    for (float v = vIni; v <= vFin - 0.3f + 0.01f; v += 0.85f)
                    {
                        Mueble(s, "Mesa", x, Zv(v), 0, 0.45f, 0.75f, 0.6f, mMesaBlanca);
                        Silla(s, x + 0.42f, Zv(v));
                    }
            }

            Destino(s, x0 + SeparacionPuertaAula, Zv(1.0f));          // junto a la puerta
            Destino(s, (x0 + x1) / 2f, Zv(0.75f));                     // pasillo interior, lado del pasillo
            Destino(s, x1 - 0.9f, Zv(0.75f));
            Destino(s, x0 + 1.1f, Zv(fondo * 0.45f));                   // frente
            Destino(s, (x0 + x1) / 2f, Zv(fondo - 0.55f));             // junto a las ventanas
        }

        static void AmueblarDescanso(Sala s)
        {
            // Pared azul intenso (lado núcleo) y pared roja (lado baños)
            Mueble(s, "Pared_Azul", s.X0 + T / 2f + 0.01f, s.CZ, 0, 0.02f, AltoMuro, s.Fondo - T, mParedAzul, false);
            Mueble(s, "Pared_Roja", s.X1 - T / 2f - 0.01f, s.CZ, 0, 0.02f, AltoMuro, s.Fondo - T, mParedRoja, false);
            // Bancos largos de madera contra la pared azul y mesas largas grises contra la roja
            Mueble(s, "Banco_Largo", s.X0 + T / 2f + 0.3f, s.CZ + 1.0f, 0, 0.45f, 0.45f, s.Fondo - 3.2f, mMadera);
            Mueble(s, "Mesa_Larga_Gris", s.X1 - T / 2f - 0.4f, s.CZ + 1.0f, 0, 0.7f, 0.75f, s.Fondo - 3.2f, mMesaGris);
            for (float z = s.Z0 + 2.4f; z < s.Z1 - 1.2f; z += 1.0f) Silla(s, s.X1 - T / 2f - 1.0f, z);
            Mueble(s, "Banco_Central", s.CX, s.CZ + 1.5f, 0, 1.8f, 0.45f, 0.45f, mMadera);
            Destino(s, s.CX, s.Z0 + 1.2f);
            Destino(s, s.CX - 1.2f, s.CZ);
            Destino(s, s.CX + 0.8f, s.Z1 - 1.0f);
        }

        static void AmueblarAuditorio(Sala s)
        {
            // Frente en el muro de la fachada delantera (X0): pantalla, pizarra y banderas; el público mira hacia -X.
            Mueble(s, "Pantalla", s.X0 + T / 2f + 0.03f, ZEntrada, 0.9f, 0.03f, 2.2f, 4.0f, mPantalla);
            Mueble(s, "Pizarra", s.X0 + T / 2f + 0.03f, ZEntrada - 4.2f, 0.9f, 0.04f, 1.2f, 2.4f, mPizarra);
            Mueble(s, "Proyector", s.X0 + 5.0f, ZEntrada, AltoMuro - 0.45f, 0.35f, 0.15f, 0.3f, mOscuro, false);
            float zb = ZEntrada + 4.2f;
            Cilindro("Mastil", s.Muebles, V(s.X0 + 0.7f, s.Y, zb), 0.05f, 2.4f, mMetal);
            Cilindro("Mastil", s.Muebles, V(s.X0 + 0.7f, s.Y, zb + 0.6f), 0.05f, 2.4f, mMetal);
            Mueble(s, "Bandera_UAGRM", s.X0 + 0.7f, zb + 0.15f, 1.6f, 0.02f, 0.7f, 0.3f, mBannerAzul, false);
            Mueble(s, "Bandera_FICCT", s.X0 + 0.7f, zb + 0.75f, 1.6f, 0.02f, 0.7f, 0.3f, mBannerVerde, false);
            Mueble(s, "Mesa_Expositor", s.X0 + 1.6f, ZEntrada + 2.4f, 0, 0.7f, 0.75f, 1.6f, mMesaBlanca);
            // Filas de mesas largas blancas (canto azul) con sillas plásticas blancas, pasillo central hacia la puerta
            float a0 = s.Z0 + 1.1f, a1 = ZEntrada - 0.8f, b0 = ZEntrada + 0.8f, b1 = s.Z1 - 1.1f;
            for (float x = s.X0 + 3.0f; x <= s.X1 - 1.3f; x += 1.25f)
                foreach (var (za, zb2) in new[] { (a0, a1), (b0, b1) })
                {
                    MesaBlanca(s, "Mesa_Larga", x, (za + zb2) / 2f, zb2 - za, 0.5f, false, true);
                    for (float z = za + 0.35f; z < zb2 - 0.2f; z += 0.65f) Silla(s, x + 0.45f, z, mSillaBlanca);
                }
            Destino(s, s.X1 - 1.0f, ZEntrada);
            Destino(s, (s.X0 + s.X1) / 2f, ZEntrada);
            Destino(s, s.X0 + 1.6f, ZEntrada - 1.0f);
            Destino(s, (s.X0 + s.X1) / 2f, s.Z0 + 0.6f);
            Destino(s, (s.X0 + s.X1) / 2f, s.Z1 - 0.6f);
            Destino(s, s.X0 + 2.0f, s.Z0 + 1.5f);
            Destino(s, s.X0 + 2.0f, s.Z1 - 1.5f);
        }

        // ------------------------------------------------------------------ planta baja
        static void AmueblarAsientos(Sala s)
        {
            foreach (float x in new[] { 2.6f, 6.0f })
                foreach (float z in new[] { 1.35f, 3.1f })
                {
                    Mueble(s, "Banco_Madera", x, z, 0.3f, 2.6f, 0.06f, 0.42f, mMadera);
                    Mueble(s, "Patas", x, z, 0, 2.4f, 0.3f, 0.3f, mMetal);
                }
            // Columna gris con dos diarios murales y el cartel "INFORMACIONES CUP"
            float cx = 8.7f, cz = 3.4f;
            Mueble(s, "Columna_Gris", cx, cz, 0, 0.5f, AltoMuro, 0.5f, mColumnaGris);
            DiarioMural(s.T, "Diario_Mural_Columna_1", V(cx - 0.25f, s.Y + 1.4f, cz), Vector3.left, 0.45f, 0.7f);
            DiarioMural(s.T, "Diario_Mural_Columna_2", V(cx, s.Y + 1.4f, cz + 0.25f), Vector3.forward, 0.45f, 0.7f);
            Letrero(s.T, "Cartel_Informaciones_CUP", "INFORMACIONES\nCUP", V(cx - 0.25f, s.Y + 2.1f, cz), Vector3.left, mCartelAzul, Color.white, 0.45f, 0.3f);
            Destino(s, 2.6f, 2.2f);
            Destino(s, 6.0f, 2.2f);
            Destino(s, 4.3f, 4.0f);
        }

        static void AmueblarHallEntrada(Sala s)
        {
            Basureros(s, 0.8f, s.Z1 - 0.6f);
        }

        static void AmueblarCentroComputo(Sala s, bool racks)
        {
            bool puertaAbajo = true; // todas las puertas de estos centros están en su muro Z0
            float zf = s.Z1 - T / 2f - 0.4f;
            float xIni = s.X0 + (racks ? 1.7f : 0.9f);
            for (float x = xIni; x <= s.X1 - 0.8f; x += 1.3f)
            {
                Mueble(s, "Escritorio", x, zf, 0, 1.2f, 0.75f, 0.7f, mMesaBlanca);
                Computadora(s, x, zf, false);
                Silla(s, x, zf - 0.7f);
            }
            if (s.Fondo > 9f)
                for (float x = s.X0 + 1.7f; x <= s.X1 - 1.4f; x += 1.3f)
                {
                    Mueble(s, "Escritorio", x, s.CZ + 0.6f, 0, 1.2f, 0.75f, 0.7f, mMesaBlanca);
                    Computadora(s, x, s.CZ + 0.6f, false);
                    Silla(s, x, s.CZ - 0.1f);
                }
            if (racks)
            {
                for (float z = s.Z1 - 4.0f; z <= s.Z1 - 1.4f; z += 0.75f)
                    Mueble(s, "Rack_Red", s.X0 + T / 2f + 0.35f, z, 0, 0.6f, 2.0f, 0.6f, mOscuro);
                Mueble(s, "Mostrador", s.X0 + 2.0f, s.Z0 + 2.0f, 0, 2.0f, 1.0f, 0.6f, mMadera);
            }
            if (puertaAbajo) Destino(s, s.CX, s.Z0 + 1.3f);
            Destino(s, s.X0 + 0.9f, s.CZ - 0.8f);
            Destino(s, s.X1 - 0.9f, s.CZ - 0.8f);
            Destino(s, s.CX, zf - 1.4f);
        }

        static void AmueblarDocentes(Sala s)
        {
            float largo = Mathf.Max(1.2f, s.Ancho - 2.4f);
            Mueble(s, "Mesa_Docentes", s.CX + 0.3f, s.CZ + 0.4f, 0, largo, 0.75f, 1.2f, mMadera);
            for (float x = s.CX + 0.3f - largo / 2f + 0.4f; x <= s.CX + 0.3f + largo / 2f - 0.3f; x += 0.8f)
            {
                Silla(s, x, s.CZ + 0.4f - 0.85f);
                Silla(s, x, s.CZ + 0.4f + 0.85f);
            }
            Mueble(s, "Casilleros", s.X1 - T / 2f - 0.25f, s.CZ, 0, 0.45f, 1.9f, 2.4f, mTablero);
            Destino(s, (MuroEscX + PB_FinHallX) / 2f + T / 2f, s.Z0 + 0.9f);
            Destino(s, s.X0 + 0.6f, s.CZ + 0.4f);
            Destino(s, s.CX, s.Z1 - 0.5f);
        }

        static void AmueblarAtencion(Sala s, float zVent)
        {
            Mueble(s, "Mostrador_Ventanilla", s.X0, zVent, 0.9f, 0.5f, 0.06f, 2.2f, mEscalera, false);
            Mueble(s, "Escritorio", s.X0 + 0.75f, zVent, 0, 0.6f, 0.75f, 1.6f, mMesaBlanca);
            Computadora(s, s.X0 + 0.75f, zVent, true);
            Silla(s, s.X0 + 1.4f, zVent);
            for (int i = 0; i < 4; i++)
                Mueble(s, "Barrote", s.X0 - T / 2f - 0.06f, zVent, 1.1f + i * 0.25f, 0.03f, 0.03f, 2.0f, mMetal, false);
            for (float z = s.Z0 + 3.0f; z <= s.Z1 - 1.0f; z += 1.6f)
                Mueble(s, "Estante", s.X1 - T / 2f - 0.25f, z, 0, 0.45f, 1.9f, 1.4f, mMadera);
            Destino(s, s.X0 + 1.0f, s.Z0 + 1.1f);
            Destino(s, s.X0 + 1.8f, s.Z1 - 1.0f);
            Destino(s, s.X0 + 2.0f, zVent - 2.0f);
        }

        static void AmueblarBiblioteca(Sala s)
        {
            // Recepción a la izquierda al entrar
            Mueble(s, "Recepcion", PuertaBibliotecaX - 3.4f, s.Z0 + 1.7f, 0, 2.4f, 1.05f, 0.6f, mMadera);
            Computadora(s, PuertaBibliotecaX - 3.4f, s.Z0 + 1.7f, false, 1.05f);
            // Grilla de columnas blancas
            foreach (float x in new[] { 24.9f, 29.1f, 33.3f })
                foreach (float z in new[] { 8.45f, 12.9f })
                    Mueble(s, "Columna", x, z, 0, 0.4f, AltoMuro, 0.4f, mFachada);
            // Mesas blancas con canto azul y sillas azules (algunas con PC)
            foreach (float x in new[] { 22.8f, 27.0f, 31.2f, 35.4f })
                foreach (float z in new[] { 6.3f, 10.6f, 15.2f })
                {
                    if (z < 7f && x > 26f && x < 32f) continue; // recepción y entrada
                    MesaBlanca(s, "Mesa", x, z, 1.8f, 0.9f, true, true);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Silla(s, x - 0.45f, z + i * 0.7f);
                        Silla(s, x + 0.45f, z + i * 0.7f);
                    }
                    if (x < 24f && z > 8f) { Computadora(s, x - 0.45f, z, false); Computadora(s, x + 0.35f, z, false); }
                }
            // Estantes en el muro del núcleo y en el fondo
            for (float z = s.Z0 + 2.2f; z <= s.Z1 - 1.5f; z += 2.0f)
                Mueble(s, "Estante", s.X0 + T / 2f + 0.25f, z, 0, 0.45f, 2.0f, 1.8f, mMadera);
            for (float x = s.X0 + 1.6f; x <= s.X1 - 1.0f; x += 2.2f)
                Mueble(s, "Estante", x, s.Z1 - T / 2f - 0.25f, 0, 1.8f, 2.0f, 0.45f, mMadera);
            Basureros(s, s.X1 - 0.6f, s.Z0 + 0.6f);
            Destino(s, PuertaBibliotecaX, s.Z0 + 1.2f);
            foreach (float x in new[] { 24.9f, 29.1f, 33.3f })
                foreach (float z in new[] { 7.6f, 13.7f, 16.6f })
                    Destino(s, x, z);
        }

        static void AmueblarTienda(Sala s)
        {
            Mueble(s, "Mostrador", s.X1 - 1.6f, s.Z0 + 3.0f, 0, 2.6f, 1.0f, 0.6f, mMadera);
            for (float z = s.Z0 + 4.5f; z <= s.Z1 - 1.0f; z += 1.6f)
                Mueble(s, "Estante", s.X1 - T / 2f - 0.25f, z, 0, 0.45f, 1.9f, 1.4f, mMadera);
            for (float x = s.X0 + 1.0f; x <= s.X1 - 1.0f; x += 1.5f)
                Mueble(s, "Estante", x, s.Z1 - T / 2f - 0.25f, 0, 1.3f, 1.9f, 0.45f, mMadera);
            Destino(s, s.X0 + 0.8f, s.Z0 + 1.5f);
            Destino(s, s.CX, s.Z0 + 5.5f);
            Destino(s, s.CX - 0.6f, s.Z1 - 2.0f);
        }

        static void AmueblarPasilloInformatica(Sala s)
        {
            Mueble(s, "Armario_Gris", s.X0 + 1.0f, s.Z0 + 0.35f, 0, 0.9f, 1.8f, 0.5f, mTablero);
            Mueble(s, "Mesa_Madera", s.X0 + 4.3f, s.Z0 + 0.4f, 0, 1.4f, 0.75f, 0.6f, mMadera);
            Mueble(s, "Banco_Rustico", s.X0 + 7.0f, s.Z1 - 0.3f, 0, 1.8f, 0.45f, 0.4f, mMadera);
        }

        // ------------------------------------------------------------------ zona propia
        static void AmueblarCPD(Sala s)
        {
            for (float x = s.X0 + 1.0f; x <= s.X0 + 4.2f; x += 0.7f)
                Mueble(s, "Rack_Servidor", x, s.CZ - 0.4f, 0, 0.6f, 2.0f, 1.0f, mOscuro);
            foreach (float z in new[] { s.Z0 + 1.5f, s.Z0 + 3.3f })
            {
                Mueble(s, "Escritorio", s.X1 - 1.6f, z, 0, 1.4f, 0.75f, 0.7f, mMesaBlanca);
                Computadora(s, s.X1 - 1.6f, z, false);
                Silla(s, s.X1 - 1.6f, z + 0.65f);
            }
            Destino(s, 5.2f, s.Z1 - 1.0f);
            Destino(s, s.X0 + 2.6f, s.Z1 - 1.0f);
            Destino(s, s.X1 - 3.0f, s.Z0 + 2.4f);
        }

        /// <summary>Oficina con escritorios contra el muro opuesto a la puerta (UAGD).</summary>
        static void AmueblarOficina(Sala s, bool puertaEnZ0)
        {
            float zf = puertaEnZ0 ? s.Z1 - T / 2f - 0.5f : s.Z0 + T / 2f + 0.5f, dz = puertaEnZ0 ? -1f : 1f;
            foreach (float x in new[] { s.X0 + 1.6f, s.X0 + 4.6f, s.X0 + 7.6f })
            {
                Mueble(s, "Escritorio", x, zf, 0, 1.4f, 0.75f, 0.7f, mMesaBlanca);
                Computadora(s, x, zf, false);
                Silla(s, x, zf + dz * 0.7f);
            }
            Mueble(s, "Estante", s.X0 + T / 2f + 0.25f, s.CZ, 0, 0.45f, 1.9f, 2.0f, mMadera);
            Mueble(s, "Mesa_Reuniones", s.X0 + 4.6f, s.CZ + dz * 0.6f, 0, 1.6f, 0.75f, 0.9f, mMadera);
            Destino(s, 5.2f, puertaEnZ0 ? s.Z0 + 1.0f : s.Z1 - 1.0f);
            Destino(s, s.X0 + 3.0f, zf + dz * 1.5f);
            Destino(s, s.X0 + 7.0f, zf + dz * 1.5f);
        }

        /// <summary>Dirección de Carrera: recepción junto a la puerta, sillas de espera y oficinas.</summary>
        static void AmueblarDireccion(Sala s)
        {
            Mueble(s, "Recepcion", s.X1 - 2.2f, ZEntrada - 2.6f, 0, 0.6f, 1.05f, 1.8f, mMesaBlanca);
            for (float x = s.X1 - 4.4f; x >= s.X0 + 4.0f; x -= 0.6f)
                Silla(s, x, s.Z1 - T / 2f - 0.35f);
            foreach (float z in new[] { s.Z0 + 2.0f, ZEntrada, s.Z1 - 3.0f })
            {
                Mueble(s, "Escritorio", s.X0 + 1.6f, z, 0, 0.7f, 0.75f, 1.4f, mMesaBlanca);
                Computadora(s, s.X0 + 1.6f, z, true);
                Silla(s, s.X0 + 1.0f, z);
                Silla(s, s.X0 + 2.4f, z - 0.4f, mSillaBlanca);
            }
            Mueble(s, "Estante", s.CX, s.Z0 + T / 2f + 0.25f, 0, 2.0f, 1.9f, 0.45f, mMadera);
            Destino(s, s.X1 - 1.2f, ZEntrada);
            Destino(s, s.X0 + 3.4f, ZEntrada - 1.4f);
            Destino(s, s.X0 + 3.4f, s.Z1 - 1.6f);
            Destino(s, s.X0 + 3.4f, s.Z0 + 3.2f);
        }

        /// <summary>Decanato / Vicedecanato: recepción con mostrador blanco y dos oficinas con mesa de reuniones.</summary>
        static void AmueblarDecanato(Sala s)
        {
            Mueble(s, "Mostrador_Blanco", s.X1 - 2.0f, ZEntrada + 2.2f, 0, 0.6f, 1.05f, 2.4f, mMesaBlanca);
            Mueble(s, "Mostrador_Blanco_L", s.X1 - 2.9f, ZEntrada + 3.2f, 0, 1.4f, 1.05f, 0.5f, mMesaBlanca);
            foreach (float z in new[] { s.Z0 + 2.4f, s.Z1 - 2.4f })
            {
                Mueble(s, "Escritorio", s.X0 + 1.8f, z, 0, 0.8f, 0.75f, 1.6f, mMadera);
                Computadora(s, s.X0 + 1.8f, z, true);
                Silla(s, s.X0 + 1.1f, z);
                Silla(s, s.X0 + 2.7f, z - 0.45f, mSillaBlanca);
                Silla(s, s.X0 + 2.7f, z + 0.45f, mSillaBlanca);
            }
            Mueble(s, "Mesa_Reuniones", s.X0 + 4.5f, ZEntrada, 0, 2.2f, 0.75f, 1.0f, mMadera);
            Destino(s, s.X1 - 1.2f, ZEntrada);
            Destino(s, s.X0 + 3.6f, s.Z0 + 3.6f);
            Destino(s, s.X0 + 3.6f, s.Z1 - 3.6f);
            Destino(s, s.X0 + 6.5f, ZEntrada - 1.2f);
        }

        // ------------------------------------------------------------------ baños
        static void AmueblarBano(Sala s, bool hombres)
        {
            float zc = hombres ? s.Z0 : s.Z1, dz = hombres ? 1f : -1f;
            float Zv(float v) => zc + dz * v;
            float fondo = s.Fondo;
            float xc0 = s.X1 - T / 2f - 1.5f, xc1 = s.X1 - T / 2f;
            // Cubículos contra el muro del fondo
            float v0 = 1.0f, v1 = fondo - 0.2f;
            int n = Mathf.Max(1, Mathf.FloorToInt((v1 - v0) / 1.1f));
            float paso = (v1 - v0) / n;
            for (int i = 0; i <= n; i++)
                Mueble(s, "Mampara", (xc0 + xc1) / 2f, Zv(v0 + i * paso), 0.1f, 1.5f, 1.9f, 0.05f, mAzulejo);
            for (int i = 0; i < n; i++)
                Mueble(s, "Inodoro", xc1 - 0.35f, Zv(v0 + (i + 0.5f) * paso), 0, 0.6f, 0.45f, 0.4f, mPizarra);
            if (hombres)
                for (float x = s.X0 + 2.2f; x < xc0 - 0.5f; x += 0.8f)
                    Mueble(s, "Urinario", x, Zv(fondo - 0.25f), 0.5f, 0.4f, 0.6f, 0.35f, mPizarra);
            // Lavamanos contra el muro del lado del núcleo
            Mueble(s, "Lavamanos", s.X0 + T / 2f + 0.25f, Zv(2.4f), 0, 0.5f, 0.85f, 1.8f, mPizarra);
            Destino(s, s.X0 + 1.8f, Zv(1.3f));
            Destino(s, s.X0 + 2.0f, Zv(fondo * 0.6f));
        }
    }
}
