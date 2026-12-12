// FICCTBuilder.Decanato.cs — Zona Decanato / Vicedecanato del P3 (tras la puerta de vidrio a la derecha del hall).
// Modificación pedida por el docente: la oficina del Decano con el Decano dentro y su personal.
//
//   Z = 0  ┌────────────────────────────┐
//          │ P3_Oficina_Decano          │  la más grande: escritorio ejecutivo, sillón, sofá, mesa de reuniones,
//          │                            │  banderas, biblioteca y placa "DECANO" en la puerta
//   ZFinOficinaDecano ──[puerta]────────┤
//          │ P3_Decanato (recepción)    [puerta de vidrio] → hall → escalera
//   ZFinRecepcion ──────[puerta]────────┤
//          │ P3_Oficina_Vicedecano      │
//   Z = W  └────────────────────────────┘
//        X = 0 (fachada delantera)   X = XNucleo0 (hall)
//
// Destinos con orden fijo (GestorNPCs los usa por número): en las tres salas Destino_01 es el puesto de trabajo. En la
// oficina del Decano, el último es el rincón de la fotocopiadora, donde GestorFuego enciende el fuego del P3.

using System.Collections.Generic;
using UnityEngine;

namespace FICCT.EditorTools
{
    public static partial class FICCTBuilder
    {
        public static float ZFinOficinaDecano = 7.4f;      // tabique entre la oficina del Decano y la recepción
        public static float ZFinRecepcion = 12.6f;         // tabique entre la recepción y la oficina del Vicedecano
        public static float XPuertaOficinasP3 = 4.8f;      // centro de las puertas de las dos oficinas

        /// <summary>Crea las tres salas con sus tabiques, puertas y muebles. Devuelve la recepción ("P3_Decanato").</summary>
        static Sala ConstruirDecanato(Transform piso, Transform est, int p)
        {
            float y = Y(p), xp = XPuertaOficinasP3;
            string np = NombrePiso(p);

            var rec = NuevaSala(piso, np + "_Decanato", T, ZFinOficinaDecano, XNucleo0, ZFinRecepcion, y);
            var dec = NuevaSala(piso, np + "_Oficina_Decano", T, T, XNucleo0, ZFinOficinaDecano, y);
            var vic = NuevaSala(piso, np + "_Oficina_Vicedecano", T, ZFinRecepcion, XNucleo0, W - T, y);

            var hDec = Puerta(dec, true, xp, ZFinOficinaDecano, -1, AnchoPuerta, false, mPuerta, mPuerta, true);
            var hVic = Puerta(vic, true, xp, ZFinRecepcion, +1, AnchoPuerta, false, mPuerta, mPuerta, true);
            MuroX(est, "Muro_Oficina_Decano", T, XNucleo0, ZFinOficinaDecano, y, AltoMuro, mMuro, new List<Hueco> { hDec });
            MuroX(est, "Muro_Oficina_Vicedecano", T, XNucleo0, ZFinRecepcion, y, AltoMuro, mMuro, new List<Hueco> { hVic });

            // Placa en la hoja de la puerta + cartel fijo encima (se lee con la puerta abierta o cerrada)
            PlacaEnPuerta(dec, "DECANO", +1);
            PlacaEnPuerta(vic, "VICEDECANO", -1);
            CartelSobrePuerta(dec.T, "Cartel_" + dec.Nombre, "DECANO", V(xp, y, ZFinOficinaDecano + T / 2f), Vector3.forward, 1.4f, mCartelAzul, Color.white);
            CartelSobrePuerta(vic.T, "Cartel_" + vic.Nombre, "VICEDECANO", V(xp, y, ZFinRecepcion - T / 2f), Vector3.back, 1.4f, mCartelAzul, Color.white);

            AmueblarOficinaDecano(dec);
            AmueblarRecepcionDecanato(rec);
            AmueblarOficinaVicedecano(vic);
            return rec;
        }

        /// <summary>Placa atornillada a la hoja de una puerta simple (gira con ella). ladoZ: hacia dónde mira con la puerta cerrada.</summary>
        static void PlacaEnPuerta(Sala s, string texto, int ladoZ)
        {
            var piv = s.T.Find("Puerta_" + s.Nombre);
            if (piv == null) { Debug.LogWarning("[FICCT] Sin puerta para la placa " + texto); return; }
            Letrero(piv, "Placa_" + texto, texto, piv.position, Vector3.forward * ladoZ, mCartelAzul, Color.white, 0.6f, 0.17f, apoyar: false);
            var g = piv.Find("Placa_" + texto);
            // Cerrada, el eje +X local de la hoja es +X del mundo y su +Z es +Z: la placa va en la cara 'ladoZ'.
            g.localRotation = Quaternion.LookRotation(Vector3.back * ladoZ, Vector3.up);
            g.localPosition = V(AnchoPuerta / 2f, 1.6f, ladoZ * 0.037f);
        }

        static void SillaEjecutiva(Sala s, float x, float z, float ancho = 0.65f)
        {
            Mueble(s, "Sillon_Ejecutivo", x, z, 0.12f, ancho, 0.38f, ancho, mOscuro);
            Mueble(s, "Sillon_Ejecutivo_Respaldo", x - ancho / 2f + 0.06f, z, 0.45f, 0.12f, 0.85f, ancho, mOscuro, false);
        }

        static void Bandera(Sala s, string nombre, float x, float z, params Material[] franjas)
        {
            Cilindro("Base_" + nombre, s.Muebles, V(x, s.Y, z), 0.3f, 0.06f, mOscuro);
            Cilindro("Mastil_" + nombre, s.Muebles, V(x, s.Y, z), 0.05f, 2.4f, mMetal);
            float alto = 0.9f / franjas.Length;
            for (int i = 0; i < franjas.Length; i++) // franjas horizontales, de arriba abajo
                Mueble(s, nombre, x + 0.03f, z + 0.2f, 2.3f - (i + 1) * alto, 0.02f, alto, 0.34f, franjas[i], false);
        }

        static void AmueblarOficinaDecano(Sala s)
        {
            Mueble(s, "Alfombra", 2.5f, 3.4f, 0f, 3.6f, 0.012f, 4.4f, mBannerAzul, false);
            // Escritorio ejecutivo en L de espaldas a la fachada; el Decano mira hacia +X (la puerta y la mesa de reuniones)
            Mueble(s, "Escritorio_Ejecutivo", 2.4f, 3.2f, 0.7f, 1.0f, 0.06f, 2.4f, mPuerta);
            Mueble(s, "Escritorio_Frente", 2.8f, 3.2f, 0f, 0.06f, 0.7f, 2.3f, mPuerta);
            Mueble(s, "Escritorio_Cajonera", 2.3f, 2.2f, 0f, 0.8f, 0.7f, 0.4f, mPuerta);
            Mueble(s, "Escritorio_Cajonera", 2.3f, 4.2f, 0f, 0.8f, 0.7f, 0.4f, mPuerta);
            Computadora(s, 2.45f, 2.6f, true, 0.76f);
            Mueble(s, "Placa_Escritorio", 2.75f, 3.5f, 0.76f, 0.05f, 0.09f, 0.45f, mMetal, false);
            SillaEjecutiva(s, 1.35f, 3.2f);
            Silla(s, 3.45f, 2.7f, mOscuro);
            Silla(s, 3.45f, 3.7f, mOscuro);
            // Banderas junto al escritorio: Bolivia y FICCT
            Bandera(s, "Bandera_Bolivia", 0.6f, 5.3f, mBannerRojo, mAmarillo, mBannerVerde);
            Bandera(s, "Bandera_FICCT", 0.6f, 6.1f, mBannerAzul, mPizarra);
            // Sofá de visitas con mesa baja, contra la fachada derecha
            Mueble(s, "Sofa", 5.4f, 0.75f, 0.1f, 2.1f, 0.35f, 0.8f, mOscuro);
            Mueble(s, "Sofa_Respaldo", 5.4f, 0.4f, 0.4f, 2.1f, 0.45f, 0.18f, mOscuro, false);
            Mueble(s, "Mesa_Baja", 5.4f, 1.75f, 0f, 1.0f, 0.4f, 0.5f, mMadera);
            // Mesa de reuniones para seis
            Mueble(s, "Mesa_Reuniones", 7.7f, 4.6f, 0f, 2.4f, 0.75f, 1.0f, mPuerta);
            foreach (float dx in new[] { -0.8f, 0f, 0.8f })
                for (int k = -1; k <= 1; k += 2) Silla(s, 7.7f + dx, 4.6f + k * 0.75f, mOscuro);
            // Biblioteca contra el tabique, fotocopiadora en el rincón (el cortocircuito)
            Mueble(s, "Biblioteca", 7.9f, s.Z1 - T / 2f - 0.22f, 0f, 2.6f, 2.0f, 0.4f, mMadera);
            Mueble(s, "Fotocopiadora", s.X1 - T / 2f - 0.35f, s.Z0 + 0.45f, 0f, 0.6f, 1.0f, 0.6f, mTablero);
            Mueble(s, "Cuadro", s.X1 - T / 2f - 0.015f, 4.6f, 1.2f, 0.03f, 0.8f, 1.4f, mMural, false);

            Destino(s, 4.3f, 4.6f);                       // 01: de pie junto al escritorio (donde queda atrapado el Decano)
            Destino(s, XPuertaOficinasP3, s.Z1 - 1.1f);   // 02: junto a la puerta
            Destino(s, 7.4f, 2.5f);                       // 03: entre la mesa de reuniones y el sofá
            Destino(s, 8.7f, 1.4f);                       // 04: rincón de la fotocopiadora (lejos de la ruta de salida)
        }

        static void AmueblarRecepcionDecanato(Sala s)
        {
            // Mostrador de la secretaría, mirando a la puerta de vidrio
            Mueble(s, "Mostrador_Blanco", 2.9f, 10.0f, 0f, 0.6f, 1.05f, 2.2f, mMesaBlanca);
            Mueble(s, "Escritorio_Secretaria", 2.35f, 10.2f, 0f, 0.5f, 0.75f, 1.6f, mMesaBlanca);
            Computadora(s, 2.35f, 10.0f, true);
            Silla(s, 1.7f, 10.2f, mOscuro);
            for (float z = 9.4f; z <= 11.1f; z += 0.8f)
                Mueble(s, "Archivador", s.X0 + T / 2f + 0.15f, z, 0f, 0.45f, 1.3f, 0.75f, mTablero);
            // Sillas de espera contra los dos tabiques, lejos de las puertas
            for (float x = 6.4f; x <= 8.4f; x += 0.6f)
            {
                Silla(s, x, s.Z1 - T / 2f - 0.3f);
                if (x < 8f) Silla(s, x, s.Z0 + T / 2f + 0.3f);
            }
            Letrero(s.T, "Cartel_Secretaria", "SECRETARÍA", V(s.X0, s.Y + 2.85f, 10.2f), Vector3.right, mCartelAzul, Color.white, 1.2f, 0.22f);

            Destino(s, 3.9f, 11.3f);                      // 01: junto al mostrador (secretaria)
            Destino(s, 6.4f, 10.6f);                      // 02: sala de espera (asistente)
            Destino(s, 8.2f, ZEntrada);                   // 03: frente a la puerta de vidrio
            Destino(s, 1.5f, 8.5f);                       // 04: detrás del mostrador
            SenalSalida(s.T, "Senal_Salida_P3_Decanato", "Salida_Arriba",
                V(XNucleo0 - T / 2f, s.Y + AltoPuerta + AltoBanderola + 0.3f, ZEntrada), Vector3.left);
        }

        static void AmueblarOficinaVicedecano(Sala s)
        {
            Mueble(s, "Escritorio", 2.0f, 15.4f, 0f, 0.8f, 0.75f, 1.8f, mMadera);
            Computadora(s, 2.0f, 15.2f, true);
            SillaEjecutiva(s, 1.15f, 15.4f, 0.55f);
            Silla(s, 2.85f, 15.0f, mOscuro);
            Silla(s, 2.85f, 15.8f, mOscuro);
            Mueble(s, "Mesa_Reuniones", 7.4f, 15.6f, 0f, 1.6f, 0.75f, 1.0f, mMadera);
            foreach (float dx in new[] { -0.4f, 0.4f })
                for (int k = -1; k <= 1; k += 2) Silla(s, 7.4f + dx, 15.6f + k * 0.75f);
            Mueble(s, "Biblioteca", s.X1 - T / 2f - 0.22f, 15.6f, 0f, 0.4f, 2.0f, 2.2f, mMadera);

            Destino(s, 4.1f, 15.4f);                      // 01: frente al escritorio (Vicedecano)
            Destino(s, XPuertaOficinasP3, s.Z0 + 1.1f);   // 02: junto a la puerta
            Destino(s, 8.4f, 13.7f);                      // 03: rincón junto al hall
        }
    }
}
