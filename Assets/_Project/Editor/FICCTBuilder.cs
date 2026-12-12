// FICCTBuilder.cs — Construye el edificio de la FICCT (UAGRM) siguiendo FICCT_LAYOUT.md.
//
// Uso:
//   Menú  FICCT > Construir edificio y hornear NavMesh
//         (abre o crea Assets/_Project/Scenes/FICCT.unity, reconstruye "FICCT_Edificio", hornea y guarda)
//   Menú  FICCT > Solo hornear NavMesh   (vuelve a hornear la escena abierta sin reconstruir)
//   Línea de comandos (con el editor cerrado):
//         Unity.exe -batchmode -projectPath <proyecto> -executeMethod FICCT.EditorTools.FICCTBuilder.ConstruirDesdeLineaDeComandos -quit
//
// Convención de coordenadas (metros), layout v2 (FICCT_LAYOUT.md):
//   X = largo del bloque. X=0 es el EXTREMO DELANTERO angosto (entrada principal con rampa, murales y el balcón del P1
//       encima); +X va hacia el fondo (plaza trasera, salida de emergencia). X=LargoEdificio es el extremo de los baños.
//   Z = ancho del bloque. Mirando desde la entrada hacia el fondo (+X): Z=0 es el lado DERECHO (estacionamiento,
//       galería abierta de la PB) y Z=AnchoEdificio el IZQUIERDO (paseo de ladrillo y cancha).
//   Y = altura. Y=0 es el terreno; la PB está elevada ElevacionPB (un escalón).
//   Núcleo vertical (escalera en U + 2 ascensores) entre XNucleo0 y XNucleo1; delante (X<XNucleo0) la zona propia de
//   cada piso y detrás el pasillo CENTRAL de aulas (pares a la derecha, impares a la izquierda) hasta los baños.
//
// Jerarquía generada (resumen):
//   FICCT_Edificio (NavMeshSurface)
//     Exterior / Nucleo_Vertical / Fachada / Techo / Salidas / PuntoEncuentro
//     PB, P1..P4  → cada sala es un GameObject "<Piso>_<Sala>" (p.ej. "P2_Aula_23", "P4_Lab_43", "PB_Biblioteca")
//                   con hijos "Mobiliario" (no caminable), "Destinos" (Transforms vacíos para NPCs) y "Limites"
//                   (vacío cuya escala es el volumen de la sala; lo usa el humo).
//   Seguridad por piso (grupo "<Piso>_Alarma"): "Sirena_*", "Pulsador_*", "Extintor_*" y "Gabinete_Incendio_*" (solo
//   geometría; el gameplay les agrega el comportamiento buscándolos por nombre).
//   Salidas (grupo "Salidas"): "Salida_Principal" (puente de la entrada), "Salida_Lateral" (galería abierta de la PB) y
//   "Salida_Emergencia" (pasillo pequeño → plaza trasera), cada una con "Umbral_Puerta". "PuntoEncuentro" está en el
//   patio de la plaza trasera, junto a la cancha (PatioTrasero).
//   Archivos: FICCTBuilder.cs (medidas, materiales, primitivas, dispositivos, luces, muros, núcleo), .Elementos.cs
//   (puertas, carteles, gabinetes...), .PlantaBaja.cs, .Pisos.cs (pisos 1-4, techo, fachada), .Exterior.cs,
//   .Decanato.cs (oficinas del Decano y Vicedecano, P3), .Mobiliario.cs, .Mapas.cs, .Apoyos.cs (objetos montados) y .Estaticos.cs (batching / oclusión).
//   Las puertas son pivotes "Puerta_*" (bisagra) abiertos 90°, con un hijo vacío "Cerrada" cuya rotación es la de
//   la puerta cerrada (PuertaInteractiva la usa en tiempo de ejecución).
//   Señales "Senal_Salida_*": carcasa + "Panel" (quad) con el material del Shader Graph SenalSalida (textura generada
//   por GeneradorSenales). Iluminación: cada sala interior tiene un hijo "Iluminacion" con luminarias "Lampara_*"
//   (renderer "Tubo" emisivo) y focos "Luz_Techo_*" (Spot hacia abajo); las luces de emergencia "LuzEmergencia_*"
//   (hijos "Luz" apagada y "Lente") van en pasillos, halls, escalera y salidas. Las enciende/apaga el gameplay.
//   Letreros con texto ("Cartel_*", "Letrero_PuntoEncuentro"): "Placa" (caja) + "Texto" (TextMeshPro 3D) a 1 cm de
//   la cara frontal; los de doble cara llevan además "Texto_Atras" girado 180°. El texto usa el material
//   Texto_Letreros (Shader Graph "TMP_SDF-URP Unlit": ZTest LEqual, solo cara frontal) para que no atraviese nada.
//   Requiere los TMP Essential Resources (Assets/TextMesh Pro).
//
// REGLA IMPORTANTE: el builder SOLO borra y regenera el objeto raíz "FICCT_Edificio" (y su NavMesh). Nada más de la
// escena se toca. Todo lo de gameplay (jugador, GameManager, alarma, NPCs, fuegos...) va bajo la raíz "Gameplay" y
// localiza las salas por nombre en tiempo de ejecución (FICCT.Core.EdificioFICCT), nunca con referencias del Inspector
// a objetos de dentro de FICCT_Edificio. No agregues nada a mano dentro de FICCT_Edificio: se pierde al regenerar.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FICCT.EditorTools
{
    public static partial class FICCTBuilder
    {
        // =====================================================================
        //  MEDIDAS (estimadas, ver FICCT_LAYOUT.md). Todas en metros.
        // =====================================================================

        // --- Bloque ---
        public static float LargoEdificio = 60f;      // X (de la entrada al fondo)
        public static float AnchoEdificio = 18f;      // Z (del estacionamiento al paseo)
        public static float AltoPiso = 3.5f;          // piso a piso
        public static int PisosSuperiores = 4;        // P1..P4 (además de la PB)
        public static float ElevacionPB = 0.15f;      // un escalón sobre el terreno (borde de la galería abierta)
        public static float EspesorLosa = 0.2f;
        public static float EspesorMuro = 0.2f;
        public static float AltoParapeto = 1.0f;

        // --- Puertas y ventanas ---
        public static float AnchoPuerta = 1.0f;            // puerta simple (aulas pequeñas, baños, oficinas)
        public static float AltoPuerta = 2.1f;
        public static float AltoBanderola = 0.45f;         // paño de vidrio sobre las puertas de aula y de vidrio
        public static float AnchoPuertaAula = 1.6f;        // puerta doble de madera de las aulas normales
        public static float AnchoPuertaVidrio = 1.8f;      // puertas dobles de vidrio con marco de aluminio
        public static float AnchoPuertaPasillo = 2.4f;     // puertas de vidrio esmerilado hall → pasillo de aulas
        public static float AnchoPuertaPrincipal = 3.0f;
        public static float AnchoPuertaBalcon = 1.6f;
        public static float AnchoAberturaEmergencia = 2.4f; // abertura con persiana al fondo del pasillo pequeño
        public static float AnchoVentana = 1.8f;
        public static float SeparacionVentanas = 2.4f;
        public static float AlfeizarVentana = 0.9f;        // ventanales de las fachadas largas
        public static float AltoVentana = 1.7f;
        public static float AlfeizarVentanaPasillo = 2.05f; // ventanas altas corredizas en los muros del pasillo
        public static float AltoVentanaPasillo = 0.55f;
        public static string CodigoModulo = "236";          // cartel azul de cada aula: "236 / aula NN"

        // --- Núcleo vertical (cerca del extremo delantero) ---
        public static float XNucleo0 = 10f;                // muro entre la zona propia del piso y el núcleo
        public static float XNucleo1 = 20f;                // muro entre el núcleo y el pasillo de aulas
        public static float AnchoTramo = 1.6f;             // ancho de cada tramo de escalera
        public static float SeparacionTramos = 0.2f;       // muro entre tramos (escalera en U)
        public static float LargoTramo = 3.5f;             // proyección horizontal de cada tramo (pendiente ≈ 26.6°)
        public static float FondoDescanso = 1.6f;
        public static float AlturaEscalon = 0.175f;        // solo visual: la rampa es lo transitable
        public static bool MostrarEscalones = true;        // true: escalones visibles + rampa invisible con colisor
        public static float AscensoresX0 = 10.7f;          // bloque gris de ascensores contra la fachada derecha
        public static float AnchoAscensor = 2.0f;
        public static float FondoAscensor = 2.4f;
        public static int CantidadAscensores = 2;

        // --- Pisos 1-4: pasillo central con aulas a ambos lados ---
        public static float AnchoPasillo = 3.0f;           // centrado en el ancho del bloque
        public static float LargoAulaPequena = 6.6f;       // x7 / x8 (al final del pasillo)
        public static float LargoBanos = 5.0f;             // baños al final: Hombres a la izquierda, Mujeres a la derecha
        public static float SeparacionPuertaAula = 1.5f;   // del muro de la aula (lado núcleo) al centro de su puerta
        public static int PisoBalcon = 1;
        public static int PisoAuditorio = 4;
        public static int PisoLaboratorios = 4;
        public static int[] PisosConSalaDescanso = { 1, 2 }; // en P3/P4 hay aulas pequeñas en su lugar
        public static int AulaLaboratorioElectronica = 36;
        public static float BalconFondo = 2.5f, BalconZ0 = 4f, BalconZ1 = 14f;

        // --- Planta baja ---
        public static float PB_FinAsientosZ = 4.5f;        // zona de asientos a la derecha de la entrada (Z T..)
        public static float PB_SistemasZ0 = 12f;           // Centro Interno de Sistemas: adelante a la izquierda
        public static float PB_FinHallX = 16.5f;           // pared de la ventanilla (Oficina de Atención) al fondo del hall
        public static float PB_AnchoGaleria = 3.5f;        // galería abierta hacia el estacionamiento (Z 0..)
        public static float PB_FinBibliotecaX = 38f;
        public static float PB_FinRedesX = 44f;
        public static float PB_FinTiendaX = 49f;           // fin de la galería; sigue el pasillo pequeño de Informática
        public static float PuertaBibliotecaX = 26f;
        public static float AnchoPuertaBiblioteca = 2.2f;
        public static float LargoPuente = 6f;              // rampa/puente de la entrada sobre el jardín
        public static float FondoJardinFrontal = 4f;

        // --- Exterior (Rect en el plano X-Z: x = X, y = Z) ---
        public static Rect Terreno = Rect.MinMaxRect(-30f, -40f, 92f, 56f);
        public static Rect PlazaDelantera = Rect.MinMaxRect(-17f, -3f, -4f, 21f);
        public static Rect Estacionamiento = Rect.MinMaxRect(-4f, -34f, 62f, -1.2f);
        public static Rect PlazaTrasera = Rect.MinMaxRect(60f, -1.2f, 75f, 23f);
        /// <summary>Patio de ladrillo de la plaza trasera que sigue hacia el norte, junto a la cancha (punto de encuentro).</summary>
        public static Rect PatioTrasero = Rect.MinMaxRect(48f, 23f, 75f, 38f);
        /// <summary>Punto de encuentro: en el patio de la plaza trasera, junto a la cancha y a ≥9 m del edificio.</summary>
        public static Rect ZonaPuntoEncuentro = Rect.MinMaxRect(50f, 27f, 62f, 35f);
        public static Rect EdificioViejo = Rect.MinMaxRect(77f, 4f, 89f, 18f);
        public static Rect Paseo = Rect.MinMaxRect(-4f, 18f, 60f, 23f);
        public static Rect Cancha = Rect.MinMaxRect(6f, 27f, 46f, 49f);
        public static Rect[] Tinglados = { Rect.MinMaxRect(2f, -12f, 18f, -7f), Rect.MinMaxRect(40f, -12f, 58f, -7f) };
        public static float AltoMuroLimite = 4f;

        // --- Sistema de alarma (sirenas físicas con audio 3D y pulsadores manuales) ---
        public static float AlturaSirena = 2.3f;           // centro de la sirena sobre el piso
        public static float AlturaPulsador = 1.2f;
        public static float SirenaDistanciaMin = 3f;       // AudioSource 3D, rolloff logarítmico
        public static float SirenaDistanciaMax = 25f;
        public static float VolumenSirena = 1f;
        public static float VolumenSirenaExterior = 0.45f; // la del punto de encuentro, más suave
        public static float RangoLuzEstrobo = 7f;
        public static float IntensidadLuzEstrobo = 4f;

        // --- Extintores (uno junto a la escalera de cada piso; el gameplay los recoge con E) ---
        public static float AlturaExtintor = 0.45f;        // base del cilindro sobre el piso
        public static float AltoExtintor = 0.55f;
        public static float DiametroExtintor = 0.17f;

        // --- Agente NavMesh (se escribe en la configuración "Humanoid" del proyecto) ---
        public static float RadioAgente = 0.3f;
        public static float AlturaAgente = 1.8f;
        public static float PendienteMaxima = 40f;
        public static float AlturaEscalonAgente = 0.4f;
        // Losas del NavMesh en vóxeles (vóxel = radio/3 = 10 cm → 6.4 m). Con las de Unity (256 → 25.6 m) cada losa abarca
        // los 5 pisos amoblados y cada recorte de un fuego la rehace entera: las personas de esa columna pierden su ruta.
        public static int TamanoLosaNavMesh = 64;

        // --- Rutas ---
        public const string RutaEscena = "Assets/_Project/Scenes/FICCT.unity";
        public const string CarpetaMateriales = "Assets/_Project/Materials/FICCT";
        public const string NombreRaiz = "FICCT_Edificio";

        // =====================================================================
        //  Derivadas
        // =====================================================================
        static float L => LargoEdificio;
        static float W => AnchoEdificio;
        static float T => EspesorMuro;
        static float AltoMuro => AltoPiso - EspesorLosa;
        static float Y(int piso) => ElevacionPB + piso * AltoPiso;
        static string NombrePiso(int p) => p == 0 ? "PB" : "P" + p;

        static float TramoAX0 => XNucleo0 + T / 2f;                // tramo de subida (desde el piso)
        static float TramoAX1 => TramoAX0 + AnchoTramo;
        static float TramoBX0 => TramoAX1 + SeparacionTramos;      // tramo de llegada (al piso superior)
        static float TramoBX1 => TramoBX0 + AnchoTramo;
        static float MuroEscX => TramoBX1 + T / 2f;                // eje del muro lateral de la escalera
        static float EscZIni => W - T - FondoDescanso - LargoTramo; // borde de los tramos en cada piso
        static float EscZDesc => W - T - FondoDescanso;            // comienzo del descanso intermedio
        static float AscensoresX1 => AscensoresX0 + CantidadAscensores * AnchoAscensor;
        static float PasilloZ0 => (W - AnchoPasillo) / 2f;         // muro del pasillo del lado derecho (aulas pares)
        static float PasilloZ1 => (W + AnchoPasillo) / 2f;         // muro del pasillo del lado izquierdo (aulas impares)
        static float ZEntrada => W / 2f;                           // eje de la entrada principal y del balcón
        static float XBanos0 => L - T - LargoBanos;
        static float LargoAula => (XBanos0 - XNucleo1 - LargoAulaPequena) / 3f; // 3 aulas normales + 1 pequeña por lado
        static float ZEmergencia => (T + PB_AnchoGaleria) / 2f;   // abertura al fondo del pasillo pequeño

        // =====================================================================
        //  Materiales
        // =====================================================================
        static Dictionary<string, Material> _mats;
        static Material mMuro, mMuroGris, mPiso, mPuerta, mAscensor, mFachada, mCoral, mLadrillo, mPasto, mJardin,
            mConcreto, mAsfalto, mMadera, mSillaAzul, mOscuro, mPizarra, mPantalla, mCortina, mVidrio, mRojo,
            mSalida, mEscalera, mMetal, mAzulejo, mTronco, mFollaje, mLinea, mZonaEncuentro,
            mSirena, mLenteSirena, mPalanca, mFluorescente, mLuminaria, mLuzEmergenciaCaja, mLuzEmergenciaLente,
            mAluminio, mEsmerilado, mMesaBlanca, mBordeAzul, mSillaBlanca, mCorcho, mCartelAzul, mParedAzul, mParedRoja,
            mMesaGris, mBannerAzul, mBannerVerde, mBannerRojo, mBannerTurquesa, mMural, mCircuitoVerde, mCircuitoAzul,
            mTechoAzul, mAmarillo, mCesped, mBeige, mColumnaGris, mFarol, mMalla, mTablero;

        static Material Mat(string nombre, Color c, float metal = 0f, float suavidad = 0.3f, bool transparente = false, Color? emision = null)
        {
            if (_mats.TryGetValue(nombre, out var cache)) return cache;
            string ruta = CarpetaMateriales + "/" + nombre + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, ruta);
            }
            else if (m.shader != shader) m.shader = shader;

            // Solo _BaseColor en URP: escribir también _Color produce diffs de redondeo en cada regeneración.
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", suavidad);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", suavidad);

            if (transparente)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            if (emision.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emision.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            _mats[nombre] = m;
            return m;
        }

        static void CrearMateriales()
        {
            _mats = new Dictionary<string, Material>();
            AsegurarCarpeta(CarpetaMateriales);
            mMuro = Mat("Muro_BlancoHueso", new Color(0.95f, 0.95f, 0.92f));
            mMuroGris = Mat("Muro_GrisOscuro", new Color(0.30f, 0.31f, 0.33f));
            mPiso = Mat("Piso_Ceramica", new Color(0.80f, 0.80f, 0.79f), 0f, 0.55f);
            mPuerta = Mat("Puerta_Madera", new Color(0.30f, 0.19f, 0.11f), 0f, 0.45f);
            mAscensor = Mat("Ascensor_Crema", new Color(0.86f, 0.82f, 0.70f), 0.6f, 0.55f);
            mFachada = Mat("Fachada_Blanca", new Color(0.97f, 0.97f, 0.96f));
            mCoral = Mat("Fachada_Coral", new Color(0.91f, 0.40f, 0.33f));
            mLadrillo = Mat("Patio_Ladrillo", new Color(0.63f, 0.26f, 0.18f));
            mPasto = Mat("Terreno_Pasto", new Color(0.32f, 0.55f, 0.24f));
            mJardin = Mat("Jardin", new Color(0.22f, 0.47f, 0.18f));
            mConcreto = Mat("Concreto", new Color(0.62f, 0.62f, 0.60f));
            mAsfalto = Mat("Asfalto", new Color(0.18f, 0.18f, 0.19f));
            mMadera = Mat("Mueble_Madera", new Color(0.62f, 0.45f, 0.28f));
            mSillaAzul = Mat("Silla_Azul", new Color(0.12f, 0.27f, 0.62f), 0f, 0.4f);
            mOscuro = Mat("Equipo_Negro", new Color(0.08f, 0.08f, 0.09f), 0.2f, 0.6f);
            mPizarra = Mat("Pizarra_Acrilica", new Color(0.98f, 0.98f, 0.98f), 0f, 0.85f);
            mPantalla = Mat("Pantalla_Proyector", new Color(0.92f, 0.93f, 0.95f));
            mCortina = Mat("Cortina_Azul", new Color(0.08f, 0.12f, 0.30f));
            mVidrio = Mat("Vidrio", new Color(0.60f, 0.80f, 0.90f, 0.30f), 0f, 0.95f, true);
            mRojo = Mat("Senal_Roja", new Color(0.85f, 0.08f, 0.08f), 0f, 0.3f, false, new Color(0.6f, 0.02f, 0.02f));
            mSalida = Mat("Senal_Salida_Verde", new Color(0.05f, 0.65f, 0.25f), 0f, 0.3f, false, new Color(0.02f, 0.8f, 0.25f));
            mEscalera = Mat("Escalera_Granito", new Color(0.68f, 0.68f, 0.66f), 0f, 0.4f);
            mMetal = Mat("Metal", new Color(0.62f, 0.63f, 0.65f), 0.9f, 0.5f);
            mAzulejo = Mat("Bano_Azulejo", new Color(0.84f, 0.90f, 0.92f), 0f, 0.7f);
            mTronco = Mat("Arbol_Tronco", new Color(0.36f, 0.25f, 0.16f));
            mFollaje = Mat("Arbol_Follaje", new Color(0.18f, 0.42f, 0.16f));
            mLinea = Mat("Linea_Blanca", Color.white);
            mZonaEncuentro = Mat("Zona_PuntoEncuentro", new Color(0.15f, 0.70f, 0.30f), 0f, 0.2f, false, new Color(0.02f, 0.15f, 0.04f));
            mSirena = Mat("Sirena_Caja", new Color(0.78f, 0.06f, 0.05f), 0.1f, 0.5f);
            mLenteSirena = Mat("Sirena_Lente", new Color(0.95f, 0.85f, 0.85f), 0f, 0.9f, false, Color.black); // emisión la anima el runtime
            mPalanca = Mat("Pulsador_Palanca", new Color(0.95f, 0.95f, 0.92f));
            mFluorescente = Mat("Luz_Fluorescente", new Color(0.95f, 0.96f, 0.95f), 0f, 0.6f, false, new Color(1.6f, 1.6f, 1.5f));
            mLuminaria = Mat("Luminaria_Carcasa", new Color(0.86f, 0.87f, 0.88f), 0.3f, 0.5f);
            mLuzEmergenciaCaja = Mat("LuzEmergencia_Caja", new Color(0.93f, 0.93f, 0.90f));
            mLuzEmergenciaLente = Mat("LuzEmergencia_Lente", new Color(0.95f, 0.92f, 0.80f), 0f, 0.9f, false, Color.black); // la emisión la pone el runtime
            mAluminio = Mat("Aluminio", new Color(0.78f, 0.79f, 0.80f), 0.8f, 0.55f);
            mEsmerilado = Mat("Vidrio_Esmerilado", new Color(0.86f, 0.91f, 0.90f, 0.78f), 0f, 0.35f, true);
            mMesaBlanca = Mat("Mesa_Blanca", new Color(0.93f, 0.93f, 0.91f), 0f, 0.45f);
            mBordeAzul = Mat("Borde_Azul", new Color(0.13f, 0.30f, 0.70f));
            mSillaBlanca = Mat("Silla_Blanca", new Color(0.92f, 0.92f, 0.90f), 0f, 0.5f);
            mCorcho = Mat("Corcho", new Color(0.72f, 0.55f, 0.35f));
            mCartelAzul = Mat("Cartel_Azul", new Color(0.08f, 0.28f, 0.66f));
            mParedAzul = Mat("Pared_Azul", new Color(0.05f, 0.25f, 0.78f));
            mParedRoja = Mat("Pared_Roja", new Color(0.76f, 0.12f, 0.12f));
            mMesaGris = Mat("Mesa_Gris", new Color(0.50f, 0.51f, 0.53f));
            mBannerAzul = Mat("Banner_Azul", new Color(0.10f, 0.28f, 0.75f));
            mBannerVerde = Mat("Banner_Verde", new Color(0.10f, 0.55f, 0.25f));
            mBannerRojo = Mat("Banner_Rojo", new Color(0.75f, 0.10f, 0.12f));
            mBannerTurquesa = Mat("Banner_Turquesa", new Color(0.08f, 0.66f, 0.66f));
            mMural = Mat("Mural_Oscuro", new Color(0.08f, 0.09f, 0.12f));
            mCircuitoVerde = Mat("Circuito_Verde", new Color(0.10f, 0.80f, 0.35f), 0f, 0.3f, false, new Color(0.05f, 0.55f, 0.20f));
            mCircuitoAzul = Mat("Circuito_Azul", new Color(0.10f, 0.45f, 0.95f), 0f, 0.3f, false, new Color(0.05f, 0.25f, 0.70f));
            mTechoAzul = Mat("Techo_Azul", new Color(0.15f, 0.33f, 0.68f), 0.4f, 0.4f);
            mAmarillo = Mat("Linea_Amarilla", new Color(0.95f, 0.78f, 0.10f));
            mCesped = Mat("Cesped_Sintetico", new Color(0.18f, 0.52f, 0.24f));
            mBeige = Mat("Edificio_Viejo", new Color(0.80f, 0.72f, 0.57f));
            mColumnaGris = Mat("Columna_Gris", new Color(0.52f, 0.53f, 0.55f));
            mFarol = Mat("Farol_Negro", new Color(0.06f, 0.06f, 0.07f), 0.5f, 0.5f);
            mMalla = Mat("Malla_Cancha", new Color(0.20f, 0.26f, 0.22f, 0.35f), 0.3f, 0.3f, true);
            mTablero = Mat("Tablero_Gris", new Color(0.60f, 0.62f, 0.63f), 0.5f, 0.45f);
            CrearMaterialesSenales();
            CrearMaterialTexto();
        }

        // =====================================================================
        //  Menús / punto de entrada
        // =====================================================================
        [MenuItem("FICCT/Construir edificio y hornear NavMesh")]
        public static void ConstruirDesdeMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Construir();
        }

        [MenuItem("FICCT/Solo hornear NavMesh")]
        public static void HornearDesdeMenu()
        {
            var raiz = GameObject.Find(NombreRaiz);
            if (raiz == null) { Debug.LogError("[FICCT] No hay '" + NombreRaiz + "' en la escena abierta."); return; }
            ConfigurarAgente();
            Hornear(raiz);
            EditorSceneManager.MarkSceneDirty(raiz.scene);
            EditorSceneManager.SaveScene(raiz.scene);
        }

        /// <summary>Para -executeMethod en modo batch.</summary>
        public static void ConstruirDesdeLineaDeComandos() => Construir();

        public static void Construir()
        {
            var escena = AbrirOCrearEscena(out bool nueva);

            // Solo se reemplaza la raíz del edificio; se conserva su posición en la jerarquía.
            int indice = -1;
            foreach (var viejo in escena.GetRootGameObjects().Where(g => g.name == NombreRaiz).ToList())
            {
                var ajenos = viejo.GetComponentsInChildren<MonoBehaviour>(true)
                    .Where(c => c != null && !(c is NavMeshSurface) && !(c is NavMeshModifier) && !(c is TMP_Text) &&
                                !(c.GetType().Namespace ?? "").StartsWith("UnityEngine.Rendering")) // los pone el propio builder
                    .Select(c => c.GetType().Name + " en '" + c.name + "'").Distinct().ToList();
                if (ajenos.Count > 0)
                    Debug.LogWarning("[FICCT] Se descartan componentes añadidos a mano dentro de " + NombreRaiz +
                                     " (deben ir bajo 'Gameplay'): " + string.Join(", ", ajenos));
                if (indice < 0) indice = viejo.transform.GetSiblingIndex();
                Object.DestroyImmediate(viejo);
            }

            CrearMateriales();
            ConfigurarAgente();
            _salas.Clear();
            _montajes.Clear();

            var raiz = new GameObject(NombreRaiz);
            SceneManager.MoveGameObjectToScene(raiz, escena);
            if (indice >= 0) raiz.transform.SetSiblingIndex(indice);

            var nucleo = Grupo("Nucleo_Vertical", raiz.transform);
            ConstruirEscalera(nucleo);
            ConstruirHuecosAscensor(nucleo);

            ConstruirPlantaBaja(raiz.transform);
            for (int p = 1; p <= PisosSuperiores; p++) ConstruirPisoSuperior(raiz.transform, p);
            ConstruirTecho(raiz.transform);
            ConstruirFachada(raiz.transform);
            ConstruirExterior(raiz.transform);
            ConstruirIluminacion(raiz.transform);
            ConstruirMapas(raiz.transform);
            ApoyarMontajes(raiz.transform);
            MarcarEstaticos(raiz.transform);

            if (nueva) EncuadrarCamara(escena);

            AssetDatabase.SaveAssets();
            Hornear(raiz);
            HornearOclusion();
            EditorSceneManager.MarkSceneDirty(escena);
            EditorSceneManager.SaveScene(escena);

            int salas = raiz.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Destinos");
            int destinos = raiz.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Destino_"));
            Debug.Log($"[FICCT] Edificio construido: {salas} salas/zonas, {destinos} destinos de NPC. Escena: {RutaEscena}");
        }

        static Scene AbrirOCrearEscena(out bool nueva)
        {
            nueva = false;
            var activa = SceneManager.GetActiveScene();
            if (activa.path == RutaEscena) return activa;
            AsegurarCarpeta(Path.GetDirectoryName(RutaEscena).Replace('\\', '/'));
            if (File.Exists(RutaEscena)) return EditorSceneManager.OpenScene(RutaEscena, OpenSceneMode.Single);
            nueva = true;
            var esc = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(esc, RutaEscena);
            return esc;
        }

        static void AsegurarCarpeta(string ruta)
        {
            ruta = ruta.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(ruta)) return;
            int i = ruta.LastIndexOf('/');
            string padre = ruta.Substring(0, i);
            AsegurarCarpeta(padre);
            AssetDatabase.CreateFolder(padre, ruta.Substring(i + 1));
        }

        static void EncuadrarCamara(Scene escena)
        {
            var cam = escena.GetRootGameObjects().Select(g => g.GetComponent<Camera>()).FirstOrDefault(c => c != null);
            if (cam == null) return;
            cam.transform.position = new Vector3(-24f, 22f, -26f);
            cam.transform.LookAt(new Vector3(26f, 6f, 9f));
            cam.farClipPlane = 400f;
        }

        // =====================================================================
        //  NavMesh
        // =====================================================================
        static void ConfigurarAgente()
        {
            var objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
            if (objs == null || objs.Length == 0) return;
            var so = new SerializedObject(objs[0]);
            var lista = so.FindProperty("m_Settings");
            if (lista == null || lista.arraySize == 0) return;
            var a = lista.GetArrayElementAtIndex(0); // Humanoid (agentTypeID 0)
            a.FindPropertyRelative("agentRadius").floatValue = RadioAgente;
            a.FindPropertyRelative("agentHeight").floatValue = AlturaAgente;
            a.FindPropertyRelative("agentSlope").floatValue = PendienteMaxima;
            a.FindPropertyRelative("agentClimb").floatValue = AlturaEscalonAgente;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Hornear(GameObject raiz)
        {
            var surf = raiz.GetComponent<NavMeshSurface>();
            if (surf == null) surf = raiz.AddComponent<NavMeshSurface>();
            surf.agentTypeID = 0;
            surf.collectObjects = CollectObjects.Children;
            surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders; // rampas invisibles cuentan, escalones visuales no
            surf.layerMask = ~0;
            surf.overrideTileSize = true;
            surf.tileSize = TamanoLosaNavMesh;

            if (surf.navMeshData != null)
            {
                string viejo = AssetDatabase.GetAssetPath(surf.navMeshData);
                surf.RemoveData();
                surf.navMeshData = null;
                if (!string.IsNullOrEmpty(viejo)) AssetDatabase.DeleteAsset(viejo);
            }

            surf.BuildNavMesh();
            if (surf.navMeshData == null) { Debug.LogError("[FICCT] El horneado del NavMesh falló."); return; }

            string esc = raiz.scene.path;
            string carpeta = Path.Combine(Path.GetDirectoryName(esc), Path.GetFileNameWithoutExtension(esc)).Replace('\\', '/');
            AsegurarCarpeta(carpeta);
            string ruta = carpeta + "/NavMesh-" + raiz.name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(ruta) != null) AssetDatabase.DeleteAsset(ruta);
            AssetDatabase.CreateAsset(surf.navMeshData, ruta);
            EditorUtility.SetDirty(surf);
            AssetDatabase.SaveAssets();

            var tri = NavMesh.CalculateTriangulation();
            Debug.Log($"[FICCT] NavMesh horneado: {tri.vertices.Length} vértices, {tri.indices.Length / 3} triángulos → {ruta}");
        }

        static void NoCaminable(GameObject go)
        {
            var mod = go.GetComponent<NavMeshModifier>() ?? go.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = NavMesh.GetAreaFromName("Not Walkable");
            mod.applyToChildren = true;
        }

        static void IgnorarEnNavMesh(GameObject go)
        {
            var mod = go.GetComponent<NavMeshModifier>() ?? go.AddComponent<NavMeshModifier>();
            mod.ignoreFromBuild = true;
            mod.applyToChildren = true;
        }

        // =====================================================================
        //  Primitivas
        // =====================================================================
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static Transform Grupo(string nombre, Transform padre)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            return go.transform;
        }

        static GameObject Caja(string nombre, Transform padre, Vector3 centro, Vector3 tam, Material m, bool colisor = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = nombre;
            go.transform.SetParent(padre, false);
            go.transform.position = centro;
            go.transform.localScale = tam;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (!colisor) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static GameObject Cilindro(string nombre, Transform padre, Vector3 baseCentro, float diametro, float alto, Material m, bool colisor = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = nombre;
            go.transform.SetParent(padre, false);
            go.transform.position = baseCentro + Vector3.up * alto / 2f;
            go.transform.localScale = V(diametro, alto / 2f, diametro);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (!colisor) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>Rampa cuya cara superior va de a hasta b (puntos centrales de la superficie).</summary>
        static GameObject Rampa(string nombre, Transform padre, Vector3 a, Vector3 b, float ancho, float espesor, Material m)
        {
            Vector3 d = b - a;
            var rot = Quaternion.LookRotation(d.normalized, Vector3.up);
            Vector3 c = (a + b) / 2f - rot * Vector3.up * (espesor / 2f);
            var go = Caja(nombre, padre, c, V(ancho, espesor, d.magnitude + 0.06f), m);
            go.transform.rotation = rot;
            return go;
        }

        static void Losa(Transform p, string n, float x0, float z0, float x1, float z1, float yTop, Material m = null)
        {
            if (x1 - x0 < 0.01f || z1 - z0 < 0.01f) return;
            Caja(n, p, V((x0 + x1) / 2f, yTop - EspesorLosa / 2f, (z0 + z1) / 2f), V(x1 - x0, EspesorLosa, z1 - z0), m ?? mPiso);
        }

        // ---------------------------------------------------------------------
        //  Letreros con texto: placa (caja) + TextMeshPro 3D pegado a cada cara.
        //  El texto usa el shader "TMP_SDF-URP Unlit" (Shader Graph de TMP para URP): ZTest LEqual y solo
        //  cara frontal, así no se ve a través de la placa ni de los muros (el TextMesh legacy usaba un
        //  shader de GUI con ZTest Always y se dibujaba encima de todo).
        // ---------------------------------------------------------------------
        public const string RutaFuenteTMP = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        public const string ShaderTextoTMP = "TextMeshPro/SRP/TMP_SDF-URP Unlit";
        public const string RutaMaterialTexto = CarpetaMateriales + "/Texto_Letreros.mat";
        /// <summary>Separación entre la cara de la placa y su texto (m).</summary>
        public const float SeparacionTexto = 0.01f;
        static TMP_FontAsset _fuenteLetreros;
        static Material _matTextoLetreros;

        static void CrearMaterialTexto()
        {
            _matTextoLetreros = null;
            _fuenteLetreros = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RutaFuenteTMP);
            if (_fuenteLetreros == null)
            {
                Debug.LogError("[FICCT] Faltan los TMP Essential Resources (Window > TextMeshPro > Import TMP Essential Resources). " +
                               "Los letreros quedarán sin texto.");
                return;
            }
            var shader = Shader.Find(ShaderTextoTMP);
            if (shader == null) Debug.LogError("[FICCT] No se encontró el shader '" + ShaderTextoTMP + "'.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(RutaMaterialTexto);
            if (m == null)
            {
                m = new Material(_fuenteLetreros.material);
                if (shader != null) m.shader = shader;
                m.name = "Texto_Letreros";
                AssetDatabase.CreateAsset(m, RutaMaterialTexto);
            }
            else
            {
                if (shader != null && m.shader != shader) m.shader = shader;
                m.SetTexture("_MainTex", _fuenteLetreros.material.GetTexture("_MainTex"));
            }
            // El Shader Graph de TMP trae contornos de colores (cian/azul) y sombra: aunque su ancho sea 0 tiñen el
            // borde de las letras. Los letreros van con texto liso.
            foreach (var p in new[] { "_OutlineColor1", "_OutlineColor2", "_OutlineColor3", "_UnderlayColor" })
                if (m.HasProperty(p)) m.SetColor(p, Color.clear);
            EditorUtility.SetDirty(m);
            _matTextoLetreros = m;
        }

        /// <summary>
        /// Placa de ancho × alto × grosor mirando hacia 'haciaLector' con el texto en esa cara.
        /// dobleCara = también un texto en la cara trasera (girado 180°, se lee bien desde atrás).
        /// </summary>
        static void Letrero(Transform padre, string nombre, string texto, Vector3 pos, Vector3 haciaLector, Material placa, Color colorTexto,
            float ancho = 0.7f, float alto = 0.22f, bool dobleCara = false, float grosor = 0.02f, bool apoyar = true)
        {
            var g = new GameObject(nombre);
            g.transform.SetParent(padre, false);
            g.transform.position = pos;
            // +Z local apunta hacia la placa (lejos del lector): la cara frontal es la de -Z.
            g.transform.rotation = Quaternion.LookRotation(-haciaLector.normalized, Vector3.up);
            if (apoyar) Montar(g.transform, -haciaLector.normalized);
            var pl = Caja("Placa", g.transform, pos, V(ancho, alto, grosor), placa, false);
            pl.transform.localRotation = Quaternion.identity;
            pl.transform.localPosition = Vector3.zero;

            float z = grosor / 2f + SeparacionTexto;
            TextoLetrero(g.transform, "Texto", texto, -z, false, ancho, alto, colorTexto);
            if (dobleCara) TextoLetrero(g.transform, "Texto_Atras", texto, z, true, ancho, alto, colorTexto);
        }

        static TextMeshPro TextoLetrero(Transform placa, string nombre, string texto, float z, bool atras, float ancho, float alto, Color color) =>
            TextoEnPlaca(placa, nombre, texto, V(0, 0, z), atras, new Vector2(ancho * 0.9f, alto * 0.78f), color);

        /// <summary>Texto TMP 3D en una placa: 'centro' en coordenadas locales de la placa, 'tam' = rectángulo (m)
        /// donde se ajusta (autosize).</summary>
        static TextMeshPro TextoEnPlaca(Transform placa, string nombre, string texto, Vector3 centro, bool atras, Vector2 tam, Color color)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            go.transform.SetParent(placa, false);
            var rt = (RectTransform)go.transform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = tam;
            rt.localPosition = centro;
            // El texto de TMP se lee mirando hacia su +Z: el de atrás se gira 180° en Y.
            rt.localRotation = atras ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

            var tmp = go.AddComponent<TextMeshPro>();
            if (_fuenteLetreros != null) tmp.font = _fuenteLetreros;
            if (_matTextoLetreros != null) tmp.fontSharedMaterial = _matTextoLetreros;
            tmp.text = texto;
            tmp.color = color;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.05f;
            tmp.fontSizeMax = 24f;
            tmp.margin = Vector4.zero;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            tmp.ForceMeshUpdate();
            return tmp;
        }

        // ---------------------------------------------------------------------
        //  Alarma: sirenas y pulsadores (solo geometría + componentes de Unity; el comportamiento lo agrega
        //  FICCT.Alarma.SistemaAlarma en tiempo de ejecución buscándolos por nombre "Sirena_*" / "Pulsador_*").
        // ---------------------------------------------------------------------
        /// <summary>Sirena montada en una pared. 'superficie' = punto de la cara del muro a la altura deseada,
        /// 'normal' = hacia dónde mira (hacia el ambiente).</summary>
        static void Sirena(Transform padre, string nombre, Vector3 superficie, Vector3 normal, float volumen)
        {
            var g = new GameObject(nombre);
            g.transform.SetParent(padre, false);
            g.transform.SetPositionAndRotation(superficie + normal * 0.07f, Quaternion.LookRotation(normal, Vector3.up));
            Montar(g.transform, -normal);
            var caja = Caja("Caja", g.transform, g.transform.position, V(0.26f, 0.26f, 0.12f), mSirena, false);
            caja.transform.localRotation = Quaternion.identity;
            var lente = Caja("Lente", g.transform, g.transform.position, V(0.16f, 0.1f, 0.06f), mLenteSirena, false);
            lente.transform.localPosition = V(0f, 0.03f, 0.08f);
            lente.transform.localRotation = Quaternion.identity;
            var luzGo = new GameObject("Luz_Estrobo");
            luzGo.transform.SetParent(g.transform, false);
            luzGo.transform.localPosition = V(0f, 0f, 0.35f);
            var luz = luzGo.AddComponent<Light>();
            luz.type = LightType.Point;
            luz.color = Color.red;
            luz.range = RangoLuzEstrobo;
            luz.intensity = IntensidadLuzEstrobo;
            luz.shadows = LightShadows.None;
            luz.enabled = false; // solo parpadea durante la emergencia

            var src = g.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = SirenaDistanciaMin;
            src.maxDistance = SirenaDistanciaMax;
            src.dopplerLevel = 0f;
            src.spread = 0f;
            src.volume = volumen;
            var lpf = g.AddComponent<AudioLowPassFilter>();
            lpf.cutoffFrequency = 22000f;
        }

        /// <summary>Pulsador manual de alarma (caja roja con palanca) montado en una pared.</summary>
        static void Pulsador(Transform padre, string nombre, Vector3 superficie, Vector3 normal)
        {
            var g = new GameObject(nombre);
            g.transform.SetParent(padre, false);
            g.transform.SetPositionAndRotation(superficie + normal * 0.045f, Quaternion.LookRotation(normal, Vector3.up));
            Montar(g.transform, -normal);
            var caja = Caja("Caja", g.transform, g.transform.position, V(0.2f, 0.26f, 0.09f), mSirena); // con colisor: se apunta con E
            caja.transform.localRotation = Quaternion.identity;
            var piv = new GameObject("Palanca");
            piv.transform.SetParent(g.transform, false);
            piv.transform.localPosition = V(0f, -0.02f, 0.05f);
            var palanca = Caja("Hoja_Palanca", piv.transform, piv.transform.position, V(0.06f, 0.11f, 0.03f), mPalanca, false);
            palanca.transform.localRotation = Quaternion.identity;
            palanca.transform.localPosition = V(0f, 0.055f, 0.015f);
            Letrero(g.transform, "Cartel", "ALARMA", superficie + normal * 0.03f + Vector3.up * 0.23f, normal, mSirena, Color.white, 0.26f, 0.09f);
        }

        /// <summary>Extintor (cilindro rojo con cabezal y manguera) colgado de un soporte en la pared.</summary>
        static void Extintor(Transform padre, string nombre, Vector3 superficiePiso, Vector3 normal)
        {
            var g = new GameObject(nombre);
            g.transform.SetParent(padre, false);
            float r = DiametroExtintor / 2f;
            g.transform.SetPositionAndRotation(superficiePiso + normal * (r + 0.03f), Quaternion.LookRotation(normal, Vector3.up));
            Montar(g.transform, -normal);
            var p0 = g.transform.position;
            var up = Vector3.up;
            Cilindro("Cuerpo", g.transform, p0 + up * AlturaExtintor, DiametroExtintor, AltoExtintor, mSirena); // con colisor: se apunta con E
            Cilindro("Cabezal", g.transform, p0 + up * (AlturaExtintor + AltoExtintor), DiametroExtintor * 0.45f, 0.07f, mOscuro, false);
            var asa = Caja("Asa", g.transform, p0 + up * (AlturaExtintor + AltoExtintor + 0.09f), V(0.16f, 0.025f, 0.04f), mOscuro, false);
            asa.transform.localRotation = Quaternion.identity;
            var mang = Caja("Manguera", g.transform, p0 + up * (AlturaExtintor + AltoExtintor * 0.55f), V(0.025f, AltoExtintor * 0.85f, 0.025f), mOscuro, false);
            mang.transform.localRotation = Quaternion.identity;
            mang.transform.localPosition = V(r + 0.02f, mang.transform.localPosition.y, 0f);
            var sop = Caja("Soporte", g.transform, p0 - normal * (r + 0.015f) + up * (AlturaExtintor + AltoExtintor * 0.6f), V(0.12f, 0.2f, 0.03f), mMetal, false);
            sop.transform.localRotation = Quaternion.identity;
            Letrero(g.transform, "Cartel", "EXTINTOR", superficiePiso + normal * 0.02f + up * (AlturaExtintor + AltoExtintor + 0.45f), normal, mSirena, Color.white, 0.4f, 0.12f);
        }

        /// <summary>Corre 'x' hasta que no choque con ningún vano (para no montar cosas sobre una puerta).</summary>
        static float XLibre(List<Hueco> huecos, float x, float margen = 0.6f)
        {
            for (int i = 0; i < 60 && huecos.Any(h => Mathf.Abs(h.C - x) < h.Ancho / 2f + margen); i++) x += 0.5f;
            return x;
        }

        // ---------------------------------------------------------------------
        //  Señales de SALIDA (Shader Graph). El estado (normal / emergencia / bloqueada) lo cambia el gameplay
        //  (FICCT.Emergencia.SenalSalida) con un MaterialPropertyBlock sobre el renderer "Panel".
        // ---------------------------------------------------------------------
        public static float AnchoSenal = 1.2f, AltoSenal = 0.3f;

        static readonly GeneradorSenales.Variante[] VariantesSenal =
        {
            new GeneradorSenales.Variante("Salida_Abajo", GeneradorSenales.Flecha.Abajo, ("SALIDA", 1f)),
            new GeneradorSenales.Variante("Salida_Arriba", GeneradorSenales.Flecha.Arriba, ("SALIDA", 1f)),
            new GeneradorSenales.Variante("Emergencia_Abajo", GeneradorSenales.Flecha.Abajo, ("SALIDA DE", 1f), ("EMERGENCIA", 1f)),
            new GeneradorSenales.Variante("Emergencia_Arriba", GeneradorSenales.Flecha.Arriba, ("SALIDA DE", 1f), ("EMERGENCIA", 1f)),
            new GeneradorSenales.Variante("Escalera_Izquierda", GeneradorSenales.Flecha.Izquierda, ("SALIDA", 1f), ("ESCALERA", 0.62f)),
            new GeneradorSenales.Variante("Salida_Izquierda", GeneradorSenales.Flecha.Izquierda, ("SALIDA", 1f)),
            new GeneradorSenales.Variante("Salida_Derecha", GeneradorSenales.Flecha.Derecha, ("SALIDA", 1f)),
            new GeneradorSenales.Variante("Emergencia_Izquierda", GeneradorSenales.Flecha.Izquierda, ("SALIDA DE", 1f), ("EMERGENCIA", 1f)),
            new GeneradorSenales.Variante("Emergencia_Derecha", GeneradorSenales.Flecha.Derecha, ("SALIDA DE", 1f), ("EMERGENCIA", 1f)),
        };
        static Dictionary<string, Material> _matSenal;

        static void CrearMaterialesSenales()
        {
            _matSenal = new Dictionary<string, Material>();
            foreach (var v in VariantesSenal)
                _matSenal[v.Nombre] = GeneradorSenales.Material(v, CarpetaMateriales) ?? mSalida;
        }

        /// <summary>Señal luminosa de SALIDA: carcasa blanca + panel (quad) con la textura de la variante.
        /// 'pos' = punto del muro (o del aire, si cuelga) donde va la señal; 'haciaLector' = hacia dónde mira.</summary>
        static void SenalSalida(Transform padre, string nombre, string variante, Vector3 pos, Vector3 haciaLector, bool colgada = false)
        {
            var n = haciaLector.normalized;
            var g = new GameObject(nombre);
            g.transform.SetParent(padre, false);
            g.transform.SetPositionAndRotation(colgada ? pos : pos + n * 0.045f, Quaternion.LookRotation(-n, Vector3.up));
            // De pared: se apoya en el muro que tiene detrás. Colgada: el apoyo le agrega varillas hasta el techo.
            Montar(g.transform, colgada ? Vector3.up : -n, colgada);
            var carcasa = Caja("Carcasa", g.transform, g.transform.position, V(AnchoSenal + 0.05f, AltoSenal + 0.05f, 0.05f), mPalanca, false);
            carcasa.transform.localRotation = Quaternion.identity;
            carcasa.transform.localPosition = V(0f, 0f, 0.026f);
            var panel = GameObject.CreatePrimitive(PrimitiveType.Quad); // mira hacia -Z local (hacia el lector)
            panel.name = "Panel";
            Object.DestroyImmediate(panel.GetComponent<Collider>());
            panel.transform.SetParent(g.transform, false);
            panel.transform.localPosition = V(0f, 0f, -0.001f);
            panel.transform.localScale = V(AnchoSenal, AltoSenal, 1f);
            var r = panel.GetComponent<MeshRenderer>();
            r.sharedMaterial = _matSenal.TryGetValue(variante, out var m) ? m : mSalida;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------------
        //  Iluminación: luminarias fluorescentes (emisivas) + pocos focos reales; luces de emergencia apagadas.
        //  Las luces en tiempo real se limitan: un foco por cada ~2 radios de cobertura del pasillo o sala.
        // ---------------------------------------------------------------------
        public static float SeparacionLuminarias = 3.2f;
        public static float IntensidadLuzTecho = 2.2f;
        public static Color ColorLuzTecho = new Color(1f, 0.97f, 0.92f);
        public static float IntensidadLuzEmergencia = 1.3f;
        public static Color ColorEmergenciaBlanca = new Color(1f, 0.97f, 0.88f);
        public static Color ColorEmergenciaNaranja = new Color(1f, 0.58f, 0.22f);
        public static float SeparacionLucesEmergencia = 12f;

        static readonly List<Sala> _salas = new List<Sala>();

        static bool EsInterior(Sala s) =>
            System.Text.RegularExpressions.Regex.IsMatch(s.Nombre, @"^(PB|P\d+)_") && !s.Nombre.Contains("Balcon");

        /// <summary>Sobre el hueco de la escalera o los ascensores no se cuelgan luminarias.</summary>
        static bool EnNucleo(float x, float z) =>
            (x > XNucleo0 - 0.1f && x < MuroEscX + 0.6f && z > EscZIni - 0.6f) ||
            (x > AscensoresX0 - 0.4f && x < AscensoresX1 + 0.4f && z < T + FondoAscensor + 0.4f);

        static void ConstruirIluminacion(Transform raiz)
        {
            int focos = 0, luminarias = 0, emergencia = 0;
            foreach (var s in _salas.Where(EsInterior))
            {
                var g = Grupo("Iluminacion", s.T);
                float yTecho = s.Y + AltoMuro;
                bool largoX = s.Ancho >= s.Fondo;
                bool nucleo = s.Nombre.EndsWith("_Hall_Escalera");

                // Luminarias (solo emisión: baratas)
                int nx = Mathf.Max(1, Mathf.RoundToInt((s.Ancho - 0.8f) / SeparacionLuminarias));
                int nz = Mathf.Max(1, Mathf.RoundToInt((s.Fondo - 0.8f) / SeparacionLuminarias));
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < nz; j++)
                    {
                        float x = s.X0 + s.Ancho * (i + 0.5f) / nx, z = s.Z0 + s.Fondo * (j + 0.5f) / nz;
                        if (nucleo && EnNucleo(x, z)) continue;
                        Luminaria(g, "Lampara_" + (++luminarias).ToString("000"), V(x, yTecho, z), largoX);
                    }

                // Focos reales (Spot hacia abajo, sin sombras): cobertura ≈ radio en el piso
                float corto = Mathf.Min(s.Ancho, s.Fondo), largo = Mathf.Max(s.Ancho, s.Fondo);
                float rango = Mathf.Clamp(corto * 0.5f + 3.5f, 5f, 7.5f);
                float altura = AltoMuro - 0.15f;
                float radioPiso = Mathf.Sqrt(Mathf.Max(1f, rango * rango - altura * altura));
                int nf = Mathf.Clamp(Mathf.CeilToInt(largo / (1.8f * radioPiso)), 1, 8);
                for (int i = 0; i < nf; i++)
                {
                    float t = (i + 0.5f) / nf;
                    float x = largoX ? s.X0 + s.Ancho * t : s.CX, z = largoX ? s.CZ : s.Z0 + s.Fondo * t;
                    if (nucleo && EnNucleo(x, z)) x = MuroEscX + 1.5f;
                    var luz = Foco(g, "Luz_Techo_" + (i + 1).ToString("00"), V(x, yTecho - 0.15f, z), ColorLuzTecho, IntensidadLuzTecho, rango, 150f);
                    luz.enabled = true;
                    focos++;
                }

                // Luces de emergencia: pasillos, halls y vestíbulos (cada ~12 m)
                bool circulacion = s.Nombre.Contains("Pasillo") || s.Nombre.Contains("Hall") || s.Nombre.Contains("Galeria")
                                   || s.Nombre.EndsWith("_Decanato"); // la recepción es el paso de las oficinas del Decanato
                if (circulacion)
                {
                    int ne = Mathf.Max(1, Mathf.CeilToInt(largo / SeparacionLucesEmergencia));
                    for (int i = 0; i < ne; i++)
                    {
                        float t = (i + 0.5f) / ne;
                        float x = largoX ? s.X0 + s.Ancho * t : s.CX, z = largoX ? s.CZ : s.Z0 + s.Fondo * t;
                        if (nucleo && EnNucleo(x, z)) x = MuroEscX + 1.5f;
                        var col = nucleo ? ColorEmergenciaNaranja : ColorEmergenciaBlanca;
                        LuzEmergencia(g, $"LuzEmergencia_{s.Nombre}_{i + 1}", V(x, yTecho, z), col, 8f);
                        emergencia++;
                    }
                }
            }

            // Escalera: una en cada descanso; salidas: sobre la puerta principal y la de emergencia
            var esc = Grupo("Luces_Emergencia_Nucleo", raiz.Find("Nucleo_Vertical") ?? raiz);
            for (int k = 0; k < PisosSuperiores; k++)
            {
                // Sobre cada descanso no hay losa cercana (el hueco de la escalera es de doble altura): el equipo va en
                // la cara interior del muro extremo del núcleo (X = T), a 2.2 m sobre el descanso, alumbrando hacia él.
                float yDesc = Y(k) + AltoPiso / 2f;
                LuzEmergenciaPared(esc, $"LuzEmergencia_Escalera_{NombrePiso(k)}-{NombrePiso(k + 1)}",
                    V(TramoAX0, yDesc + 2.2f, EscZDesc + FondoDescanso / 2f), Vector3.right, ColorEmergenciaNaranja, 6f);
                emergencia++;
            }
            var pb = raiz.Find("PB") ?? raiz;
            var sal = Grupo("Luces_Emergencia_Salidas", pb);
            float yPB = Y(0) + AltoMuro;
            LuzEmergencia(sal, "LuzEmergencia_Salida_Principal", V(T + 1.0f, yPB, ZEntrada), ColorEmergenciaNaranja, 7f);
            LuzEmergencia(sal, "LuzEmergencia_Salida_Emergencia", V(L - T - 1.0f, yPB, ZEmergencia), ColorEmergenciaNaranja, 7f);
            LuzEmergencia(sal, "LuzEmergencia_Salida_Lateral", V((XNucleo1 + PB_FinTiendaX) / 2f, yPB, 1.2f), ColorEmergenciaNaranja, 7f);
            emergencia += 3;
            Debug.Log($"[FICCT] Iluminación: {luminarias} luminarias (emisivas), {focos} focos de techo y {emergencia} luces de emergencia en tiempo real.");
        }

        static void Luminaria(Transform padre, string nombre, Vector3 techo, bool largoX)
        {
            var g = new GameObject(nombre);
            g.transform.SetParent(padre, false);
            g.transform.position = techo;
            Montar(g.transform, Vector3.up);
            Vector3 tam(float corto, float alto, float largo) => largoX ? V(largo, alto, corto) : V(corto, alto, largo);
            var c = Caja("Carcasa", g.transform, techo + Vector3.down * 0.03f, tam(0.3f, 0.06f, 1.24f), mLuminaria, false);
            c.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var t = Caja("Tubo", g.transform, techo + Vector3.down * 0.07f, tam(0.2f, 0.025f, 1.16f), mFluorescente, false);
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static Light Foco(Transform padre, string nombre, Vector3 pos, Color color, float intensidad, float rango, float angulo)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(90f, 0f, 0f)); // hacia abajo
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = angulo;
            l.innerSpotAngle = angulo * 0.6f;
            l.range = rango;
            l.intensity = intensidad;
            l.color = color;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            return l;
        }

        /// <summary>Equipo autónomo de emergencia en el techo: caja + dos lentes + foco (apagado hasta la emergencia).</summary>
        static void LuzEmergencia(Transform padre, string nombre, Vector3 techo, Color color, float rango)
        {
            var g = new GameObject(nombre);
            g.transform.SetParent(padre, false);
            g.transform.position = techo;
            var caja = Caja("Caja", g.transform, techo + Vector3.down * 0.05f, V(0.36f, 0.1f, 0.14f), mLuzEmergenciaCaja, false);
            caja.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = -1; i <= 1; i += 2)
            {
                var lente = Caja("Lente", g.transform, techo + V(0.1f * i, -0.115f, 0f), V(0.09f, 0.04f, 0.09f), mLuzEmergenciaLente, false);
                lente.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            var l = Foco(g.transform, "Luz", techo + Vector3.down * 0.16f, color, IntensidadLuzEmergencia, rango, 130f);
            l.enabled = false;
            Montar(g.transform, Vector3.up);
        }

        /// <summary>Equipo de emergencia de pared (escalera): caja contra el muro, lentes abajo y foco hacia abajo y
        /// hacia afuera. 'superficie' = punto de la cara del muro; 'normal' = hacia el ambiente.</summary>
        static void LuzEmergenciaPared(Transform padre, string nombre, Vector3 superficie, Vector3 normal, Color color, float rango)
        {
            var n = normal.normalized;
            var g = new GameObject(nombre);
            g.transform.SetParent(padre, false);
            g.transform.SetPositionAndRotation(superficie + n * 0.06f, Quaternion.LookRotation(n, Vector3.up));
            var caja = Caja("Caja", g.transform, g.transform.position, V(0.36f, 0.13f, 0.12f), mLuzEmergenciaCaja, false);
            caja.transform.localRotation = Quaternion.identity;
            caja.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = -1; i <= 1; i += 2)
            {
                var lente = Caja("Lente", g.transform, g.transform.position, V(0.09f, 0.04f, 0.08f), mLuzEmergenciaLente, false);
                lente.transform.localRotation = Quaternion.identity;
                lente.transform.localPosition = V(0.1f * i, -0.085f, 0.01f);
                lente.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            var l = Foco(g.transform, "Luz", g.transform.position + Vector3.down * 0.12f + n * 0.08f, color, IntensidadLuzEmergencia, rango, 130f);
            l.transform.rotation = Quaternion.LookRotation((Vector3.down * 0.8f + n * 0.6f).normalized, n);
            l.enabled = false;
            Montar(g.transform, -n);
        }

        // ---------------------------------------------------------------------
        //  Muros con huecos (puertas / ventanas)
        // ---------------------------------------------------------------------
        struct Hueco
        {
            public float C, Ancho, Y0, Y1; public bool Vidrio;
            public Hueco(float c, float ancho, float y0, float y1, bool vidrio) { C = c; Ancho = ancho; Y0 = y0; Y1 = y1; Vidrio = vidrio; }
        }

        static Hueco HPuerta(float c, float ancho) => new Hueco(c, ancho, 0f, AltoPuerta, false);
        static Hueco HVentana(float c, float ancho, float alf, float alto) => new Hueco(c, ancho, alf, alf + alto, true);

        static void MuroX(Transform p, string n, float x0, float x1, float z, float y, float h, Material m, List<Hueco> huecos = null)
            => Muro(p, n, true, x0, x1, z, y, h, m, huecos);

        static void MuroZ(Transform p, string n, float z0, float z1, float x, float y, float h, Material m, List<Hueco> huecos = null)
            => Muro(p, n, false, z0, z1, x, y, h, m, huecos);

        static void Muro(Transform p, string nombre, bool ejeX, float a0, float a1, float fijo, float y, float h, Material m, List<Hueco> huecos)
        {
            var g = Grupo(nombre, p);
            var hs = (huecos ?? new List<Hueco>())
                .Where(k => k.C - k.Ancho / 2f >= a0 - 0.001f && k.C + k.Ancho / 2f <= a1 + 0.001f)
                .OrderBy(k => k.C).ToList();
            float cur = a0;
            foreach (var k in hs)
            {
                float ha = k.C - k.Ancho / 2f, hb = k.C + k.Ancho / 2f;
                if (ha < cur - 0.001f) continue; // se solapa con el anterior
                Segmento(g, ejeX, cur, ha, fijo, y, y + h, m);
                if (k.Y0 > 0.001f) Segmento(g, ejeX, ha, hb, fijo, y, y + k.Y0, m);
                if (k.Y1 < h - 0.001f) Segmento(g, ejeX, ha, hb, fijo, y + k.Y1, y + h, m);
                if (k.Vidrio)
                {
                    float ym = y + (k.Y0 + Mathf.Min(k.Y1, h)) / 2f, hy = Mathf.Min(k.Y1, h) - k.Y0;
                    Vector3 c = ejeX ? V((ha + hb) / 2f, ym, fijo) : V(fijo, ym, (ha + hb) / 2f);
                    Vector3 s = ejeX ? V(hb - ha, hy, 0.04f) : V(0.04f, hy, hb - ha);
                    Caja("Vidrio", g, c, s, mVidrio);
                }
                cur = hb;
            }
            Segmento(g, ejeX, cur, a1, fijo, y, y + h, m);
        }

        static void Segmento(Transform p, bool ejeX, float a0, float a1, float fijo, float y0, float y1, Material m)
        {
            if (a1 - a0 < 0.01f || y1 - y0 < 0.01f) return;
            Vector3 c = ejeX ? V((a0 + a1) / 2f, (y0 + y1) / 2f, fijo) : V(fijo, (y0 + y1) / 2f, (a0 + a1) / 2f);
            Vector3 s = ejeX ? V(a1 - a0, y1 - y0, T) : V(T, y1 - y0, a1 - a0);
            Caja("Muro", p, c, s, m);
        }

        /// <summary>Ventanas centradas dentro de cada tramo [limites[i], limites[i+1]], evitando las puertas.</summary>
        static List<Hueco> Ventanas(List<float> limites, float alf, float alto, List<Hueco> puertas)
        {
            var r = new List<Hueco>();
            for (int i = 0; i + 1 < limites.Count; i++)
            {
                float a = limites[i] + T / 2f, b = limites[i + 1] - T / 2f, largo = b - a;
                if (largo < AnchoVentana + 0.6f) continue;
                int n = Mathf.Max(1, Mathf.FloorToInt((largo - 0.4f) / SeparacionVentanas));
                float ancho = Mathf.Min(AnchoVentana, largo / n - 0.6f);
                for (int k = 0; k < n; k++)
                {
                    float c = a + largo * (k + 0.5f) / n;
                    bool choca = puertas.Any(pu => Mathf.Abs(pu.C - c) < (pu.Ancho + ancho) / 2f + 0.3f);
                    if (!choca) r.Add(HVentana(c, ancho, alf, alto));
                }
            }
            return r;
        }

        static float Yaw(Vector3 dir) => -Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg; // yaw que lleva +X local a 'dir'

        /// <summary>Hoja de puerta con pivote en la bisagra, abierta 90° hacia 'haciaDentro'. 'dirCerrada' es hacia dónde
        /// se extiende la hoja cerrada desde la bisagra (a lo largo del vano); por defecto +X o +Z según el muro.</summary>
        static void HojaPuerta(Transform padre, string nombre, Vector3 bisagra, Vector3 haciaDentro, float ancho, Material m,
            Vector3? dirCerrada = null, bool ventanita = false)
        {
            var piv = new GameObject(nombre);
            piv.transform.SetParent(padre, false);
            piv.transform.position = bisagra;
            piv.transform.rotation = Quaternion.Euler(0f, Yaw(haciaDentro), 0f);
            Vector3 dc = dirCerrada ?? (Mathf.Abs(haciaDentro.z) > 0.5f ? Vector3.right : Vector3.forward);
            var cerrada = new GameObject("Cerrada");
            cerrada.transform.SetParent(piv.transform, false);
            cerrada.transform.rotation = Quaternion.Euler(0f, Yaw(dc), 0f);
            var hoja = Caja("Hoja", piv.transform, bisagra, V(ancho - 0.04f, AltoPuerta - 0.02f, 0.05f), m);
            hoja.transform.localPosition = V(ancho / 2f, AltoPuerta / 2f, 0f);
            hoja.transform.localRotation = Quaternion.identity;
            if (ventanita) // ventanita vertical de vidrio (puertas de aula)
            {
                var v = Caja("Ventanita", piv.transform, bisagra, V(0.12f, 0.6f, 0.056f), mVidrio, false);
                v.transform.localRotation = Quaternion.identity;
                v.transform.localPosition = V(ancho * 0.55f, AltoPuerta * 0.66f, 0f);
                v.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            IgnorarEnNavMesh(piv); // abierta no debe recortar el NavMesh
        }

        // =====================================================================
        //  Salas
        // =====================================================================
        class Sala
        {
            public string Nombre;
            public Transform T, Muebles, Destinos;
            public float X0, Z0, X1, Z1, Y;
            public int N;
            public float CX => (X0 + X1) / 2f;
            public float CZ => (Z0 + Z1) / 2f;
            public float Ancho => X1 - X0;
            public float Fondo => Z1 - Z0;
        }

        static Sala NuevaSala(Transform piso, string nombre, float x0, float z0, float x1, float z1, float y)
        {
            var s = new Sala { Nombre = nombre, X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Y = y };
            _salas.Add(s);
            var go = new GameObject(nombre);
            go.transform.SetParent(piso, false);
            go.transform.position = V(s.CX, y, s.CZ);
            s.T = go.transform;
            s.Muebles = Grupo("Mobiliario", s.T);
            NoCaminable(s.Muebles.gameObject);
            s.Destinos = Grupo("Destinos", s.T);
            // "Limites": volumen de la sala (vacío, sin componentes; su escala = tamaño). Lo usa el humo.
            var lim = new GameObject("Limites");
            lim.transform.SetParent(s.T, false);
            lim.transform.localPosition = V(0f, AltoMuro / 2f, 0f);
            lim.transform.localScale = V(x1 - x0, AltoMuro, z1 - z0);
            return s;
        }

        static Transform Destino(Sala s, float x, float z)
        {
            s.N++;
            var d = new GameObject("Destino_" + s.N.ToString("00"));
            d.transform.SetParent(s.Destinos, false);
            d.transform.position = V(x, s.Y, z);
            var icono = EditorGUIUtility.IconContent("sv_icon_dot3_pix16_gizmo").image as Texture2D;
            if (icono != null) EditorGUIUtility.SetIconForObject(d, icono);
            return d.transform;
        }

        static GameObject Mueble(Sala s, string n, float x, float z, float y0, float sx, float sy, float sz, Material m, bool colisor = true)
            => Caja(n, s.Muebles, V(x, s.Y + y0 + sy / 2f, z), V(sx, sy, sz), m, colisor);

        // =====================================================================
        //  Núcleo: escalera en U con rampas + huecos de ascensor
        // =====================================================================
        static void ConstruirEscalera(Transform nucleo)
        {
            var esc = Grupo("Escalera", nucleo);
            float xa = (TramoAX0 + TramoAX1) / 2f, xb = (TramoBX0 + TramoBX1) / 2f, medio = AltoPiso / 2f;
            for (int k = 0; k < PisosSuperiores; k++)
            {
                float y = Y(k);
                var g = Grupo("Escalera_" + NombrePiso(k) + "-" + NombrePiso(k + 1), esc);
                var ra = Rampa("Rampa_Subida", g, V(xa, y, EscZIni), V(xa, y + medio, EscZDesc), AnchoTramo, 0.25f, mEscalera);
                Caja("Descanso", g, V((TramoAX0 + TramoBX1) / 2f, y + medio - 0.1f, EscZDesc + FondoDescanso / 2f),
                    V(TramoBX1 - TramoAX0, 0.2f, FondoDescanso), mEscalera);
                var rb = Rampa("Rampa_Llegada", g, V(xb, y + medio, EscZDesc), V(xb, y + AltoPiso, EscZIni), AnchoTramo, 0.25f, mEscalera);
                if (MostrarEscalones)
                {
                    Escalones(g, xa, y, EscZIni, +1);
                    Escalones(g, xb, y + medio, EscZDesc, -1);
                    ra.GetComponent<MeshRenderer>().enabled = false;
                    rb.GetComponent<MeshRenderer>().enabled = false;
                }
                var dd = new GameObject("Destino_Descanso");
                dd.transform.SetParent(g, false);
                dd.transform.position = V((TramoAX0 + TramoBX1) / 2f, y + medio, EscZDesc + FondoDescanso / 2f);
            }
        }

        static void Escalones(Transform p, float x, float y0, float z0, int dir)
        {
            var g = Grupo(dir > 0 ? "Escalones_Subida" : "Escalones_Llegada", p);
            int n = Mathf.Max(1, Mathf.RoundToInt(AltoPiso / 2f / AlturaEscalon));
            float contra = AltoPiso / 2f / n, huella = LargoTramo / n;
            for (int j = 0; j < n; j++)
            {
                float za = z0 + dir * j * huella, zb = z0 + dir * (j + 1) * huella;
                float top = y0 + (j + 0.5f) * contra, bottom = top - contra - 0.15f;
                Caja("Escalon_" + (j + 1).ToString("00"), g, V(x, (top + bottom) / 2f, (za + zb) / 2f), V(AnchoTramo, top - bottom, huella), mEscalera, false);
            }
        }

        static void ConstruirHuecosAscensor(Transform nucleo)
        {
            var g = Grupo("Huecos_Ascensor", nucleo);
            NoCaminable(g.gameObject);
            float y0 = ElevacionPB, y1 = Y(PisosSuperiores + 1) - EspesorLosa;
            for (int i = 0; i < CantidadAscensores; i++)
            {
                float x0 = AscensoresX0 + i * AnchoAscensor;
                Caja("Hueco_Ascensor_" + (char)('A' + i), g, V(x0 + AnchoAscensor / 2f, (y0 + y1) / 2f, T + FondoAscensor / 2f),
                    V(AnchoAscensor - 0.02f, y1 - y0, FondoAscensor), mMuroGris);
            }
        }

        static void PuertasAscensor(Transform piso, int p)
        {
            float y = Y(p);
            var g = Grupo(NombrePiso(p) + "_Ascensores", piso);
            float zf = T + FondoAscensor + 0.03f;
            for (int i = 0; i < CantidadAscensores; i++)
            {
                char letra = (char)('A' + i);
                var a = Grupo("Ascensor_" + letra, g);
                float cx = AscensoresX0 + i * AnchoAscensor + AnchoAscensor / 2f;
                a.position = V(cx, y, zf);
                // Las hojas se llaman "Hoja_*": no son puertas interactivas (PuertasEdificio busca "Puerta_*" con hijo "Hoja").
                Caja("Hoja_Ascensor_Izq", a, V(cx - 0.26f, y + 1.05f, zf), V(0.5f, 2.1f, 0.04f), mAscensor, false);
                Caja("Hoja_Ascensor_Der", a, V(cx + 0.26f, y + 1.05f, zf), V(0.5f, 2.1f, 0.04f), mAscensor, false);
                Caja("Marco", a, V(cx, y + 2.17f, zf - 0.005f), V(1.2f, 0.1f, 0.05f), mMetal, false);
                Letrero(a, "Cartel_FueraDeServicio", "FUERA DE SERVICIO", V(cx, y + 2.45f, zf + 0.02f), Vector3.forward, mRojo, Color.white, 1.2f, 0.25f);
                // Botonera junto a la puerta
                Caja("Botonera", a, V(cx + 0.75f, y + 1.2f, zf), V(0.1f, 0.25f, 0.03f), mMetal, false);
            }
            if (p == 0)
                Letrero(g, "Cartel_CuidemosElAscensor", "CUIDEMOS EL ASCENSOR", V(AscensoresX0 + 0.25f, y + 1.55f, zf + 0.02f),
                    Vector3.forward, mCartelAzul, Color.white, 0.32f, 0.16f);
        }

        static void MurosEscalera(Transform est, int p)
        {
            float y = Y(p);
            MuroZ(est, "Muro_Escalera_Lateral", EscZIni, W - T, MuroEscX, y, AltoMuro, mMuro);
            MuroZ(est, "Muro_Escalera_Divisor", EscZIni, EscZDesc, (TramoAX1 + TramoBX0) / 2f, y, AltoMuro, mMuroGris);
            // Pasamanos de madera en los muros de la escalera
            var pas = Caja("Pasamanos", est, V(TramoAX0 + 0.05f, y + AltoPiso / 4f + 0.9f, (EscZIni + EscZDesc) / 2f), V(0.06f, 0.06f, LargoTramo), mMadera, false);
            pas.transform.rotation = Quaternion.Euler(-Mathf.Atan2(AltoPiso / 2f, LargoTramo) * Mathf.Rad2Deg, 0f, 0f);
            if (p == PisosSuperiores) // último piso: no hay tramo de subida → baranda sobre el vacío
                Caja("Baranda_Escalera", est, V((TramoAX0 + TramoAX1) / 2f, y + 0.55f, EscZIni), V(AnchoTramo, 1.1f, 0.08f), mMetal);
        }

        static void LosaPiso(Transform est, int p)
        {
            float y = Y(p);
            if (p == 0)
            {
                float h = Mathf.Max(ElevacionPB, 0.05f);
                Caja("Plataforma_PB", est, V(L / 2f, ElevacionPB - h / 2f, W / 2f), V(L, h, W), mPiso);
                return;
            }
            // Losa con el hueco de la escalera
            float hx0 = TramoAX0, hx1 = TramoBX1, hz0 = EscZIni, hz1 = W - T;
            Losa(est, "Losa", 0, 0, L, hz0, y);
            Losa(est, "Losa", 0, hz1, L, W, y);
            Losa(est, "Losa", 0, hz0, hx0, hz1, y);
            Losa(est, "Losa", hx1, hz0, L, hz1, y);
        }
    }
}
