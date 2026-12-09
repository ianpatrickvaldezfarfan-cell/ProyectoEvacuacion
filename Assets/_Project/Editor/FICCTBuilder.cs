// FICCTBuilder.cs — Construye el edificio de la FICCT (UAGRM) siguiendo FICCT_LAYOUT.md.
//
// Uso:
//   Menú  FICCT > Construir edificio y hornear NavMesh
//         (abre o crea Assets/_Project/Scenes/FICCT.unity, reconstruye "FICCT_Edificio", hornea y guarda)
//   Menú  FICCT > Solo hornear NavMesh   (vuelve a hornear la escena abierta sin reconstruir)
//   Línea de comandos (con el editor cerrado):
//         Unity.exe -batchmode -projectPath <proyecto> -executeMethod FICCT.EditorTools.FICCTBuilder.ConstruirDesdeLineaDeComandos -quit
//
// Convención de coordenadas (metros):
//   X = largo del bloque. X=0 es el extremo del núcleo (escalera + ascensores); X=LargoEdificio es el extremo de los baños.
//   Z = ancho del bloque. Z=0 es la fachada frontal (entrada con puente, pasillo de los pisos);
//       Z=AnchoEdificio es la fachada posterior (salida de emergencia).
//   Y = altura. Y=0 es el terreno; la PB está elevada ElevacionPB.
//   Caminando por el pasillo hacia +X: a la IZQUIERDA (+Z) están las aulas y a la DERECHA (-Z) la fachada frontal.
//
// Jerarquía generada (resumen):
//   FICCT_Edificio (NavMeshSurface)
//     Exterior / Nucleo_Vertical / Fachada / Techo / Salidas / PuntoEncuentro
//     PB, P1..P4  → cada sala es un GameObject "<Piso>_<Sala>" (p.ej. "P2_Aula_23", "PB_Biblioteca")
//                   con hijos "Mobiliario" (no caminable), "Destinos" (Transforms vacíos para NPCs) y "Limites"
//                   (vacío cuya escala es el volumen de la sala; lo usa el humo).
//   Seguridad por piso (grupo "<Piso>_Alarma"): "Sirena_*", "Pulsador_*" y "Extintor_*" (solo geometría; el gameplay
//   les agrega el comportamiento buscándolos por nombre).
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
        public static float LargoEdificio = 60f;      // X
        public static float AnchoEdificio = 14f;      // Z
        public static float AltoPiso = 3.5f;          // piso a piso
        public static int PisosSuperiores = 4;        // P1..P4 (además de la PB)
        public static float ElevacionPB = 0.5f;       // la PB está sobre una plataforma (de ahí el puente)
        public static float EspesorLosa = 0.2f;
        public static float EspesorMuro = 0.2f;
        public static float AltoParapeto = 1.0f;

        // --- Puertas y ventanas ---
        public static float AnchoPuerta = 1.2f;
        public static float AltoPuerta = 2.2f;
        public static float AnchoPuertaDoble = 2.0f;       // biblioteca, tienda
        public static float AnchoPuertaPrincipal = 3.0f;
        public static float AnchoPuertaEmergencia = 1.8f;
        public static float AnchoPuertaBalcon = 1.6f;
        public static float AnchoVentana = 1.6f;
        public static float SeparacionVentanas = 2.5f;
        public static float AlfeizarVentanaFrente = 0.9f;  // fachada frontal (pasillo)
        public static float AltoVentanaFrente = 1.5f;
        public static float AlfeizarVentanaFondo = 2.1f;   // fachada posterior (ventanas altas sobre las pizarras)
        public static float AltoVentanaFondo = 0.7f;
        public static float ProfundidadParasol = 0.6f;

        // --- Núcleo vertical (extremo X=0) ---
        public static float LargoNucleo = 10f;             // hall de escalera/ascensores en cada piso
        public static float AnchoTramo = 1.6f;             // ancho de cada tramo de escalera
        public static float SeparacionTramos = 0.2f;       // muro entre tramos (escalera en U)
        public static float LargoTramo = 3.5f;             // proyección horizontal de cada tramo (pendiente ≈ 26.6°)
        public static float FondoDescanso = 1.6f;
        public static float AlturaEscalon = 0.175f;        // solo visual: la rampa es lo transitable
        public static bool MostrarEscalones = true;        // true: escalones visibles + rampa invisible con colisor
        public static float AnchoAscensor = 2.0f;
        public static float FondoAscensor = 2.4f;
        public static int CantidadAscensores = 2;

        // --- Pisos 1-4 ---
        public static float AnchoPasillo = 3.0f;           // pasillo largo junto a la fachada frontal (Z 0..AnchoPasillo)
        public static int AulasPorPiso = 6;
        public static float[] LargoZonaInicial = { 0f, 8f, 8f, 8f, 12f }; // por piso: CPD / oficinas / auditorio
        public static float FinAulasX = 48f;               // donde termina la última aula
        public static float InicioBanosX = 55f;            // bloque de baños hasta LargoEdificio
        public static float FondoVestibulo = 9f;           // vestíbulo abierto frente a los baños (Z 0..FondoVestibulo)
        public static float DivisionBanosZ = 5f;           // Mujeres Z<DivisionBanosZ (derecha), Hombres Z>DivisionBanosZ (izquierda)
        public static int PisoBalcon = 1;
        public static int PisoAuditorio = 4;
        public static int PisoLaboratorios = 4;
        public static int[] PisosConEspacioEstudio = { 1, 2 }; // los demás tienen aulas pequeñas
        public static float BalconX0 = 4.4f, BalconX1 = 12f, BalconFondo = 2.5f, PuertaBalconX = 7f;

        // --- Planta baja ---
        public static float PB_FinHallX = 22f;             // hall de entrada X LargoNucleo..PB_FinHallX
        public static float PB_FondoHallZ = 9f;            // detrás del hall: Sala de Docentes y Centro de Sistemas
        public static float PB_AsientosX0 = 18f;           // espacio con asientos a la derecha de la entrada
        public static float PB_FinBibliotecaX = 40f;
        public static float PB_FinRedesX = 47f;
        public static float PB_FinTiendaX = 54f;           // aquí termina el pasillo principal
        public static float PB_AnchoPasilloPequeno = 2.4f; // pasillo hacia la salida de emergencia
        public static float PuertaPrincipalX = 16f;
        public static float PuertaBibliotecaX = 26f;
        public static float LargoPuente = 5f;
        public static float LargoRampaEmergencia = 3.5f;

        // --- Exterior (Rect en el plano X-Z: x = X, y = Z) ---
        public static Rect Terreno = Rect.MinMaxRect(-35f, -25f, 80f, 60f);
        public static Rect PatioLadrillo = Rect.MinMaxRect(-22f, -7f, -3f, 16f);
        public static Rect ZonaPuntoEncuentro = Rect.MinMaxRect(-18f, -2f, -8f, 8f);
        public static Rect Cancha = Rect.MinMaxRect(10f, 30f, 50f, 52f);
        public static float FondoJardin = 4f;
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

        static float TramoAX0 => T;                                // tramo de subida (desde el piso)
        static float TramoAX1 => T + AnchoTramo;
        static float TramoBX0 => TramoAX1 + SeparacionTramos;      // tramo de llegada (al piso superior)
        static float TramoBX1 => TramoBX0 + AnchoTramo;
        static float MuroEscX => TramoBX1 + T / 2f;                // eje del muro lateral de la escalera
        static float EscZIni => W - T - FondoDescanso - LargoTramo; // borde de los tramos en cada piso
        static float EscZDesc => W - T - FondoDescanso;            // comienzo del descanso intermedio

        // =====================================================================
        //  Materiales
        // =====================================================================
        static Dictionary<string, Material> _mats;
        static Material mMuro, mMuroGris, mPiso, mPuerta, mAscensor, mFachada, mCoral, mLadrillo, mPasto, mJardin,
            mConcreto, mAsfalto, mMadera, mPlastico, mOscuro, mPizarra, mPantalla, mCortina, mVidrio, mRojo,
            mSalida, mEscalera, mMetal, mAzulejo, mTronco, mFollaje, mLinea, mZonaEncuentro, mTela,
            mSirena, mLenteSirena, mPalanca, mFluorescente, mLuminaria, mLuzEmergenciaCaja, mLuzEmergenciaLente;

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
            mMuro = Mat("Muro_BlancoHueso", new Color(0.94f, 0.92f, 0.86f));
            mMuroGris = Mat("Muro_GrisOscuro", new Color(0.30f, 0.31f, 0.33f));
            mPiso = Mat("Piso_Ceramica", new Color(0.78f, 0.78f, 0.76f), 0f, 0.55f);
            mPuerta = Mat("Puerta_Beige", new Color(0.88f, 0.80f, 0.64f));
            mAscensor = Mat("Ascensor_Dorado", new Color(0.82f, 0.71f, 0.46f), 0.8f, 0.6f);
            mFachada = Mat("Fachada_Blanca", new Color(0.97f, 0.97f, 0.96f));
            mCoral = Mat("Fachada_Coral", new Color(0.91f, 0.40f, 0.33f));
            mLadrillo = Mat("Patio_Ladrillo", new Color(0.63f, 0.26f, 0.18f));
            mPasto = Mat("Terreno_Pasto", new Color(0.32f, 0.55f, 0.24f));
            mJardin = Mat("Jardin", new Color(0.22f, 0.47f, 0.18f));
            mConcreto = Mat("Concreto", new Color(0.62f, 0.62f, 0.60f));
            mAsfalto = Mat("Asfalto", new Color(0.18f, 0.18f, 0.19f));
            mMadera = Mat("Mueble_Madera", new Color(0.62f, 0.45f, 0.28f));
            mPlastico = Mat("Mueble_Plastico", new Color(0.20f, 0.25f, 0.35f));
            mOscuro = Mat("Equipo_Negro", new Color(0.08f, 0.08f, 0.09f), 0.2f, 0.6f);
            mPizarra = Mat("Pizarra_Acrilica", new Color(0.98f, 0.98f, 0.98f), 0f, 0.85f);
            mPantalla = Mat("Pantalla_Proyector", new Color(0.92f, 0.93f, 0.95f));
            mCortina = Mat("Cortina_Azul", new Color(0.20f, 0.35f, 0.75f));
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
            mTela = Mat("Butaca_Tela", new Color(0.55f, 0.12f, 0.14f));
            mSirena = Mat("Sirena_Caja", new Color(0.78f, 0.06f, 0.05f), 0.1f, 0.5f);
            mLenteSirena = Mat("Sirena_Lente", new Color(0.95f, 0.85f, 0.85f), 0f, 0.9f, false, Color.black); // emisión la anima el runtime
            mPalanca = Mat("Pulsador_Palanca", new Color(0.95f, 0.95f, 0.92f));
            mFluorescente = Mat("Luz_Fluorescente", new Color(0.95f, 0.96f, 0.95f), 0f, 0.6f, false, new Color(1.6f, 1.6f, 1.5f));
            mLuminaria = Mat("Luminaria_Carcasa", new Color(0.86f, 0.87f, 0.88f), 0.3f, 0.5f);
            mLuzEmergenciaCaja = Mat("LuzEmergencia_Caja", new Color(0.93f, 0.93f, 0.90f));
            mLuzEmergenciaLente = Mat("LuzEmergencia_Lente", new Color(0.95f, 0.92f, 0.80f), 0f, 0.9f, false, Color.black); // la emisión la pone el runtime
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
            cam.transform.position = new Vector3(-22f, 24f, -32f);
            cam.transform.LookAt(new Vector3(28f, 6f, 7f));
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
            System.Text.RegularExpressions.Regex.IsMatch(s.Nombre, @"^(PB|P\d+)_") && !s.Nombre.Contains("Balcon") && !s.Nombre.Contains("Zona_Asientos");

        /// <summary>Sobre el hueco de la escalera o los ascensores no se cuelgan luminarias.</summary>
        static bool EnNucleo(float x, float z) =>
            (x < MuroEscX + 0.6f && z > EscZIni - 0.6f) || (x < T + CantidadAscensores * AnchoAscensor + 0.4f && z < T + FondoAscensor + 0.4f);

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
                bool circulacion = s.Nombre.Contains("Pasillo") || s.Nombre.Contains("Hall") || s.Nombre.Contains("Vestibulo");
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
            float xEmerg = PB_FinTiendaX + PB_AnchoPasilloPequeno / 2f;
            LuzEmergencia(sal, "LuzEmergencia_Salida_Principal", V(PuertaPrincipalX, yPB, 1.0f), ColorEmergenciaNaranja, 7f);
            LuzEmergencia(sal, "LuzEmergencia_Salida_Emergencia", V(xEmerg, yPB, W - T - 1.0f), ColorEmergenciaNaranja, 7f);
            emergencia += 2;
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
            Vector3? dirCerrada = null)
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

        /// <summary>Puerta en un muro paralelo a X (en Z = zMuro). sentidoZ = +1 si la sala está en +Z.</summary>
        static Hueco PuertaEnMuroX(Sala s, float xc, float zMuro, float ancho, int sentidoZ, string etiqueta, Material hoja = null)
        {
            HojaPuerta(s.T, "Puerta_" + s.Nombre, V(xc - ancho / 2f, s.Y, zMuro), V(0, 0, sentidoZ), ancho, hoja ?? mPuerta);
            if (etiqueta != null)
                Letrero(s.T, "Cartel_" + s.Nombre, etiqueta, V(xc + ancho / 2f + 0.45f, s.Y + 1.7f, zMuro - sentidoZ * (T / 2f + 0.015f)),
                    V(0, 0, -sentidoZ), mFachada, Color.black);
            return HPuerta(xc, ancho);
        }

        /// <summary>Puerta en un muro paralelo a Z (en X = xMuro). sentidoX = +1 si la sala está en +X.</summary>
        static Hueco PuertaEnMuroZ(Sala s, float zc, float xMuro, float ancho, int sentidoX, string etiqueta, Material hoja = null)
        {
            HojaPuerta(s.T, "Puerta_" + s.Nombre, V(xMuro, s.Y, zc - ancho / 2f), V(sentidoX, 0, 0), ancho, hoja ?? mPuerta);
            if (etiqueta != null)
                Letrero(s.T, "Cartel_" + s.Nombre, etiqueta, V(xMuro - sentidoX * (T / 2f + 0.015f), s.Y + 1.7f, zc + ancho / 2f + 0.45f),
                    V(-sentidoX, 0, 0), mFachada, Color.black);
            return HPuerta(zc, ancho);
        }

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
                float x0 = T + i * AnchoAscensor;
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
                float cx = T + i * AnchoAscensor + AnchoAscensor / 2f;
                a.position = V(cx, y, zf);
                Caja("Puerta_Izq", a, V(cx - 0.26f, y + 1.05f, zf), V(0.5f, 2.1f, 0.04f), mAscensor, false);
                Caja("Puerta_Der", a, V(cx + 0.26f, y + 1.05f, zf), V(0.5f, 2.1f, 0.04f), mAscensor, false);
                Letrero(a, "Cartel_FueraDeServicio", "FUERA DE SERVICIO", V(cx, y + 2.4f, zf + 0.02f), Vector3.forward, mRojo, Color.white, 1.2f, 0.25f);
            }
        }

        static void MurosEscalera(Transform est, int p)
        {
            float y = Y(p);
            MuroZ(est, "Muro_Escalera_Lateral", EscZIni, W, MuroEscX, y, AltoMuro, mMuroGris);
            MuroZ(est, "Muro_Escalera_Divisor", EscZIni, EscZDesc, (TramoAX1 + TramoBX0) / 2f, y, AltoMuro, mMuroGris);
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

        static Sala HallEscalera(Transform piso, int p, float xFin, float zFin)
        {
            var s = NuevaSala(piso, NombrePiso(p) + "_Hall_Escalera", T, T, xFin, zFin, Y(p));
            Destino(s, (TramoBX0 + TramoBX1) / 2f, EscZIni - 0.9f);        // llegada de la escalera
            Destino(s, T + AnchoAscensor, T + FondoAscensor + 1.0f);       // frente a los ascensores
            Destino(s, (MuroEscX + LargoNucleo) / 2f, 5.5f);
            Destino(s, (MuroEscX + LargoNucleo) / 2f, Mathf.Min(zFin - 1.2f, 11.5f));
            if (p > 0) // en PB ese muro da a la Sala de Docentes; el PB tiene sus propias señales
                SenalSalida(s.T, "Senal_Salida_" + NombrePiso(p), "Escalera_Izquierda",
                    V(MuroEscX + T / 2f, Y(p) + 2.45f, EscZIni + 1.2f), Vector3.right);
            return s;
        }

        // =====================================================================
        //  Planta baja
        // =====================================================================
        static void ConstruirPlantaBaja(Transform raiz)
        {
            const int p = 0;
            float y = Y(p);
            var piso = Grupo("PB", raiz);
            var est = Grupo("PB_Estructura", piso);
            LosaPiso(est, p);
            MurosEscalera(est, p);
            PuertasAscensor(piso, p);

            float xDoc0 = MuroEscX + T / 2f;
            float xPP0 = PB_FinTiendaX, xPP1 = PB_FinTiendaX + PB_AnchoPasilloPequeno;
            float xEmerg = (xPP0 + xPP1) / 2f;

            // --- Hall de entrada y núcleo ---
            var hall = NuevaSala(piso, "PB_Hall_Entrada", LargoNucleo, T, PB_FinHallX, PB_FondoHallZ, y);
            Destino(hall, PuertaPrincipalX, 1.6f);
            Destino(hall, PuertaPrincipalX, 5.0f);
            Destino(hall, LargoNucleo + 2.0f, 4.0f);
            Destino(hall, PB_FinHallX - 1.5f, 1.5f);
            HallEscalera(piso, p, LargoNucleo, PB_FondoHallZ);

            var asientos = NuevaSala(piso, "PB_Zona_Asientos", PB_AsientosX0, T, PB_FinHallX, PB_FondoHallZ, y);
            for (int i = 0; i < 3; i++)
            {
                float z = 2.2f + i * 2.4f;
                Mueble(asientos, "Banco", asientos.CX, z, 0, asientos.Ancho - 1.4f, 0.45f, 0.5f, mMadera);
                Destino(asientos, asientos.CX, z + 1.2f);
            }

            // --- Sala de Docentes (a la izquierda de la escalera) ---
            var doc = NuevaSala(piso, "PB_Sala_Docentes", xDoc0, PB_FondoHallZ, LargoNucleo, W, y);
            var hDoc = PuertaEnMuroX(doc, (xDoc0 + LargoNucleo) / 2f, PB_FondoHallZ, AnchoPuerta, +1, "DOCENTES");
            AmueblarDocentes(doc);

            // --- Centro Interno de Sistemas (al fondo del hall) ---
            var sis = NuevaSala(piso, "PB_Centro_Sistemas", LargoNucleo, PB_FondoHallZ, PB_FinHallX, W, y);
            var hSis = PuertaEnMuroX(sis, PuertaPrincipalX, PB_FondoHallZ, AnchoPuerta, +1, "C. SISTEMAS");
            AmueblarCentroComputo(sis, false);

            // --- Pasillo largo ---
            var pas = NuevaSala(piso, "PB_Pasillo", PB_FinHallX, T, PB_FinTiendaX, AnchoPasillo, y);
            for (float x = PB_FinHallX + 2f; x < PB_FinTiendaX; x += 6f) Destino(pas, x, AnchoPasillo / 2f);

            // --- Biblioteca (la sala más grande) ---
            var bib = NuevaSala(piso, "PB_Biblioteca", PB_FinHallX, AnchoPasillo, PB_FinBibliotecaX, W, y);
            var hBib = PuertaEnMuroX(bib, PuertaBibliotecaX, AnchoPasillo, AnchoPuertaDoble, +1, "BIBLIOTECA");
            AmueblarBiblioteca(bib);

            // --- Centro Interno de Redes ---
            var red = NuevaSala(piso, "PB_Centro_Redes", PB_FinBibliotecaX, AnchoPasillo, PB_FinRedesX, W, y);
            var hRed = PuertaEnMuroX(red, PB_FinBibliotecaX + 1.2f, AnchoPasillo, AnchoPuerta, +1, "C. REDES");
            AmueblarCentroComputo(red, true);

            // --- Tienda ---
            var tie = NuevaSala(piso, "PB_Tienda", PB_FinRedesX, AnchoPasillo, PB_FinTiendaX, W, y);
            var hTie = PuertaEnMuroX(tie, PB_FinRedesX + 1.6f, AnchoPasillo, AnchoPuertaDoble, +1, "TIENDA");
            AmueblarTienda(tie);

            // --- Pasillo pequeño → salida de emergencia ---
            var pp = NuevaSala(piso, "PB_Pasillo_Informatica", xPP0, T, xPP1, W - T, y);
            Destino(pp, xEmerg, 1.5f);
            Destino(pp, xEmerg, W / 2f);
            Destino(pp, xEmerg, W - 1.3f);

            var inf = NuevaSala(piso, "PB_Centro_Informatica", xPP1, T, L - T, W - T, y);
            var hInf = PuertaEnMuroZ(inf, W / 2f, xPP1, AnchoPuerta, +1, "C. INFORMATICA");
            AmueblarCentroComputo(inf, false);

            // --- Muros interiores ---
            MuroX(est, "Muro_Docentes", xDoc0, LargoNucleo, PB_FondoHallZ, y, AltoMuro, mMuro, new List<Hueco> { hDoc });
            MuroZ(est, "Muro_Docentes_Sistemas", PB_FondoHallZ, W, LargoNucleo, y, AltoMuro, mMuro);
            MuroX(est, "Muro_Sistemas", LargoNucleo, PB_FinHallX, PB_FondoHallZ, y, AltoMuro, mMuro, new List<Hueco> { hSis });
            MuroZ(est, "Muro_Hall_Biblioteca", AnchoPasillo, W, PB_FinHallX, y, AltoMuro, mMuro);
            MuroX(est, "Muro_Pasillo", PB_FinHallX, PB_FinTiendaX, AnchoPasillo, y, AltoMuro, mMuro, new List<Hueco> { hBib, hRed, hTie });
            MuroZ(est, "Muro_Biblioteca_Redes", AnchoPasillo, W, PB_FinBibliotecaX, y, AltoMuro, mMuro);
            MuroZ(est, "Muro_Redes_Tienda", AnchoPasillo, W, PB_FinRedesX, y, AltoMuro, mMuro);
            MuroZ(est, "Muro_Tienda_PasilloPequeno", AnchoPasillo, W, PB_FinTiendaX, y, AltoMuro, mMuro);
            MuroZ(est, "Muro_Informatica", 0, W, xPP1, y, AltoMuro, mMuro, new List<Hueco> { hInf });

            // --- Fachadas ---
            var hPrincipal = HPuerta(PuertaPrincipalX, AnchoPuertaPrincipal);
            var hEmergencia = HPuerta(xEmerg, AnchoPuertaEmergencia);
            var frente = new List<Hueco> { hPrincipal };
            frente.AddRange(Ventanas(new List<float> { T + CantidadAscensores * AnchoAscensor, PB_FinHallX, PB_FinTiendaX, xPP1, L },
                AlfeizarVentanaFrente, AltoVentanaFrente, frente));
            var fondo = new List<Hueco> { hEmergencia };
            fondo.AddRange(Ventanas(new List<float> { MuroEscX, LargoNucleo, PB_FinHallX, PB_FinBibliotecaX, PB_FinRedesX, PB_FinTiendaX, xPP1, L },
                AlfeizarVentanaFondo, AltoVentanaFondo, fondo));
            MurosExteriores(est, p, frente, fondo);

            // Puertas de las salidas (abiertas hacia afuera)
            var salidas = Grupo("PB_Puertas_Salida", piso);
            float mitad = AnchoPuertaPrincipal / 2f;
            HojaPuerta(salidas, "Puerta_Principal_Izq", V(PuertaPrincipalX - mitad, y, T / 2f), V(0, 0, -1), mitad, mVidrio);
            HojaPuerta(salidas, "Puerta_Principal_Der", V(PuertaPrincipalX + mitad, y, T / 2f), V(0, 0, -1), mitad, mVidrio, Vector3.left);
            HojaPuerta(salidas, "Puerta_Emergencia", V(xEmerg - AnchoPuertaEmergencia / 2f, y, W - T / 2f), V(0, 0, 1), AnchoPuertaEmergencia, mRojo);

            // Señales de salida: puerta principal, salida de emergencia, hall y pasillo
            var sen = Grupo("PB_Senales_Salida", piso);
            SenalSalida(sen, "Senal_Salida_Principal", "Salida_Abajo", V(PuertaPrincipalX, y + AltoPuerta + 0.35f, T), Vector3.forward);
            SenalSalida(sen, "Senal_Salida_Emergencia", "Emergencia_Abajo", V(xEmerg, y + AltoPuerta + 0.35f, W - T), Vector3.back);
            SenalSalida(sen, "Senal_Salida_Hall", "Salida_Arriba", V(PuertaPrincipalX, y + 2.75f, 4.5f), Vector3.forward, colgada: true);
            SenalSalida(sen, "Senal_Salida_Hall_Pasillo", "Salida_Arriba", V(PB_FinHallX - 1.0f, y + 2.75f, AnchoPasillo / 2f), Vector3.right, colgada: true);
            SenalSalida(sen, "Senal_Salida_Pasillo_Emergencia", "Emergencia_Arriba", V(PB_FinTiendaX - 4f, y + 2.75f, AnchoPasillo / 2f), Vector3.left, colgada: true);

            // Alarma PB: escalera (muro de Docentes, cara al hall), pasillo largo, hall de entrada, biblioteca
            var al = Grupo("PB_Alarma", piso);
            NoCaminable(al.gameObject);
            float zHall = PB_FondoHallZ - T / 2f;
            Sirena(al, "Sirena_PB_Escalera", V(MuroEscX + 0.9f, y + AlturaSirena, zHall), Vector3.back, VolumenSirena);
            Sirena(al, "Sirena_PB_Pasillo", V(XLibre(new List<Hueco> { hBib, hRed, hTie }, (PB_FinHallX + PB_FinTiendaX) / 2f), y + AlturaSirena, AnchoPasillo - T / 2f), Vector3.back, VolumenSirena);
            Sirena(al, "Sirena_PB_Hall", V(XLibre(new List<Hueco> { hSis }, PuertaPrincipalX + 3f), y + AlturaSirena, zHall), Vector3.back, VolumenSirena);
            Sirena(al, "Sirena_PB_Biblioteca", V(PB_FinHallX + T / 2f, y + AlturaSirena, (AnchoPasillo + W) / 2f), Vector3.right, VolumenSirena);
            Pulsador(al, "Pulsador_PB", V(MuroEscX + 1.7f, y + AlturaPulsador, zHall), Vector3.back);
            Extintor(al, "Extintor_PB", V(MuroEscX + 0.75f, y, zHall), Vector3.back);
        }

        // =====================================================================
        //  Pisos 1..4
        // =====================================================================
        static void ConstruirPisoSuperior(Transform raiz, int p)
        {
            float y = Y(p);
            string np = NombrePiso(p);
            var piso = Grupo(np, raiz);
            var est = Grupo(np + "_Estructura", piso);
            LosaPiso(est, p);
            MurosEscalera(est, p);
            PuertasAscensor(piso, p);
            HallEscalera(piso, p, LargoNucleo, W - T);

            var puertasPasillo = new List<Hueco>();
            var particiones = new List<float> { LargoNucleo };
            float largoIni = p < LargoZonaInicial.Length ? LargoZonaInicial[p] : 8f;
            float xIni = LargoNucleo + largoIni;

            // --- Zona inicial (al subir la escalera) ---
            if (p == PisoAuditorio)
            {
                var au = NuevaSala(piso, np + "_Auditorio", LargoNucleo, AnchoPasillo, xIni, W, y);
                puertasPasillo.Add(PuertaEnMuroX(au, LargoNucleo + 1.0f, AnchoPasillo, AnchoPuertaDoble * 0.8f, +1, "AUDITORIO"));
                puertasPasillo.Add(PuertaEnMuroX(au, xIni - 1.6f, AnchoPasillo, AnchoPuertaDoble * 0.8f, +1, null));
                AmueblarAuditorio(au);
            }
            else if (p == PisoBalcon)
            {
                var cpd = NuevaSala(piso, np + "_Oficina_CPD", LargoNucleo, AnchoPasillo, xIni, W, y);
                puertasPasillo.Add(PuertaEnMuroX(cpd, LargoNucleo + 1.0f, AnchoPasillo, AnchoPuerta, +1, "CPD"));
                AmueblarCPD(cpd);
            }
            else
            {
                float xm = (LargoNucleo + xIni) / 2f;
                var dec = NuevaSala(piso, np + "_Decanato", LargoNucleo, AnchoPasillo, xm, W, y);
                puertasPasillo.Add(PuertaEnMuroX(dec, LargoNucleo + 1.0f, AnchoPasillo, AnchoPuerta, +1, "DECANATO"));
                AmueblarOficina(dec);
                var dir = NuevaSala(piso, np + "_Direccion_Carrera", xm, AnchoPasillo, xIni, W, y);
                puertasPasillo.Add(PuertaEnMuroX(dir, xm + 1.0f, AnchoPasillo, AnchoPuerta, +1, "DIRECCION"));
                AmueblarOficina(dir);
                particiones.Add(xm);
            }
            particiones.Add(xIni);

            // --- Aulas / laboratorios: número = piso*10 + n ---
            bool labs = p == PisoLaboratorios;
            float largoAula = (FinAulasX - xIni) / AulasPorPiso;
            for (int n = 1; n <= AulasPorPiso; n++)
            {
                int num = p * 10 + n;
                float x0 = xIni + (n - 1) * largoAula, x1 = x0 + largoAula;
                var a = NuevaSala(piso, labs ? $"{np}_Lab_{num}" : $"{np}_Aula_{num}", x0, AnchoPasillo, x1, W, y);
                puertasPasillo.Add(PuertaEnMuroX(a, x0 + 1.0f, AnchoPasillo, AnchoPuerta, +1, (labs ? "LAB " : "AULA ") + num));
                AmueblarAula(a, labs);
                particiones.Add(x1);
            }

            // --- Pasillo y vestíbulo de baños ---
            var pas = NuevaSala(piso, np + "_Pasillo", LargoNucleo, T, FinAulasX, AnchoPasillo, y);
            for (float x = LargoNucleo + 2f; x < FinAulasX; x += 6f) Destino(pas, x, AnchoPasillo / 2f);
            var ves = NuevaSala(piso, np + "_Vestibulo_Banos", FinAulasX, T, InicioBanosX, FondoVestibulo, y);
            Destino(ves, ves.CX, 1.6f);
            Destino(ves, ves.CX, FondoVestibulo - 2f);

            // --- Fondo izquierda: espacio de estudio o aulas pequeñas ---
            var huecosFondoIzq = new List<Hueco>();
            bool estudio = PisosConEspacioEstudio.Contains(p);
            float xMedFin = (FinAulasX + InicioBanosX) / 2f;
            if (estudio)
            {
                var es = NuevaSala(piso, np + "_Espacio_Estudio", FinAulasX, FondoVestibulo, InicioBanosX, W, y);
                AmueblarEstudio(es);
            }
            else
            {
                var pa = NuevaSala(piso, np + "_Aula_Pequena_A", FinAulasX, FondoVestibulo, xMedFin, W, y);
                huecosFondoIzq.Add(PuertaEnMuroX(pa, FinAulasX + 0.9f, FondoVestibulo, AnchoPuerta, +1, "AULA " + np + "-A"));
                AmueblarAulaPequena(pa);
                var pb = NuevaSala(piso, np + "_Aula_Pequena_B", xMedFin, FondoVestibulo, InicioBanosX, W, y);
                huecosFondoIzq.Add(PuertaEnMuroX(pb, xMedFin + 0.9f, FondoVestibulo, AnchoPuerta, +1, "AULA " + np + "-B"));
                AmueblarAulaPequena(pb);
            }

            // --- Baños al final: Hombres a la izquierda (+Z), Mujeres a la derecha (-Z) ---
            var bm = NuevaSala(piso, np + "_Bano_Mujeres", InicioBanosX, T, L - T, DivisionBanosZ, y);
            var hBm = PuertaEnMuroZ(bm, DivisionBanosZ / 2f, InicioBanosX, AnchoPuerta, +1, "MUJERES");
            AmueblarBano(bm, false);
            var bh = NuevaSala(piso, np + "_Bano_Hombres", InicioBanosX, DivisionBanosZ, L - T, W - T, y);
            var hBh = PuertaEnMuroZ(bh, (DivisionBanosZ + FondoVestibulo) / 2f, InicioBanosX, AnchoPuerta, +1, "HOMBRES");
            AmueblarBano(bh, true);

            // --- Muros interiores ---
            MuroX(est, "Muro_Pasillo", LargoNucleo, FinAulasX, AnchoPasillo, y, AltoMuro, mMuro, puertasPasillo);
            foreach (var x in particiones) MuroZ(est, "Muro_Particion_X" + x.ToString("0.#"), AnchoPasillo, W, x, y, AltoMuro, mMuro);
            if (!estudio)
            {
                MuroX(est, "Muro_Aulas_Pequenas", FinAulasX, InicioBanosX, FondoVestibulo, y, AltoMuro, mMuro, huecosFondoIzq);
                MuroZ(est, "Muro_Particion_Aulas_Pequenas", FondoVestibulo, W, xMedFin, y, AltoMuro, mMuro);
            }
            MuroZ(est, "Muro_Banos", 0, W, InicioBanosX, y, AltoMuro, mAzulejo, new List<Hueco> { hBm, hBh });
            MuroX(est, "Muro_Division_Banos", InicioBanosX, L, DivisionBanosZ, y, AltoMuro, mAzulejo);

            // --- Fachadas ---
            var frente = new List<Hueco>();
            if (p == PisoBalcon) frente.Add(ConstruirBalcon(piso, p));
            var ventFrente = Ventanas(new List<float> { T + CantidadAscensores * AnchoAscensor, LargoNucleo, InicioBanosX, L },
                AlfeizarVentanaFrente, AltoVentanaFrente, frente);
            frente.AddRange(ventFrente);
            var limFondo = new List<float> { MuroEscX };
            limFondo.AddRange(particiones);
            if (!estudio) limFondo.Add(xMedFin);
            limFondo.Add(InicioBanosX);
            limFondo.Add(L);
            var fondo = Ventanas(limFondo.Distinct().OrderBy(v => v).ToList(), AlfeizarVentanaFondo, AltoVentanaFondo, new List<Hueco>());
            MurosExteriores(est, p, frente, fondo);

            // Cortinas azules en los laboratorios
            if (labs)
            {
                var cort = Grupo(np + "_Cortinas", piso);
                foreach (var v in fondo.Where(v => v.C > xIni && v.C < FinAulasX))
                    Caja("Cortina", cort, V(v.C, y + v.Y0 + (v.Y1 - v.Y0) / 2f, W - T - 0.06f), V(v.Ancho + 0.2f, v.Y1 - v.Y0 + 0.2f, 0.03f), mCortina, false);
            }

            // Parasoles sobre las ventanas frontales
            var par = Grupo(np + "_Parasoles", piso);
            foreach (var v in ventFrente)
                Caja("Parasol", par, V(v.C, y + v.Y1 + 0.12f, -ProfundidadParasol / 2f), V(v.Ancho + 0.3f, 0.06f, ProfundidadParasol), mFachada, false);

            // Alarma: junto a la escalera, a mitad del pasillo y cerca de los baños (+ auditorio en P4)
            var al = Grupo(np + "_Alarma", piso);
            NoCaminable(al.gameObject);
            float xEsc = MuroEscX + T / 2f;
            Sirena(al, "Sirena_" + np + "_Escalera", V(xEsc, y + AlturaSirena, EscZIni + 2.6f), Vector3.right, VolumenSirena);
            Sirena(al, "Sirena_" + np + "_Pasillo", V(XLibre(puertasPasillo, (LargoNucleo + FinAulasX) / 2f), y + AlturaSirena, AnchoPasillo - T / 2f), Vector3.back, VolumenSirena);
            Sirena(al, "Sirena_" + np + "_Banos", V(InicioBanosX - T / 2f, y + AlturaSirena, (DivisionBanosZ / 2f + (DivisionBanosZ + FondoVestibulo) / 2f) / 2f), Vector3.left, VolumenSirena);
            if (p == PisoAuditorio)
                Sirena(al, "Sirena_" + np + "_Auditorio", V(LargoNucleo + T / 2f, y + AlturaSirena, (AnchoPasillo + W) / 2f), Vector3.right, VolumenSirena);
            Pulsador(al, "Pulsador_" + np, V(xEsc, y + AlturaPulsador, EscZIni + 1.3f), Vector3.right);
            Extintor(al, "Extintor_" + np, V(xEsc, y, EscZIni + 3.8f), Vector3.right);
        }

        static Hueco ConstruirBalcon(Transform piso, int p)
        {
            float y = Y(p);
            var s = NuevaSala(piso, NombrePiso(p) + "_Balcon", BalconX0, -BalconFondo, BalconX1, 0, y);
            var est = Grupo("Estructura", s.T);
            Losa(est, "Losa_Balcon", BalconX0, -BalconFondo, BalconX1, 0.02f, y);
            Caja("Baranda_Frente", est, V(s.CX, y + 0.55f, -BalconFondo + 0.04f), V(s.Ancho, 1.1f, 0.08f), mCoral);
            Caja("Baranda_Izq", est, V(BalconX0 + 0.04f, y + 0.55f, -BalconFondo / 2f), V(0.08f, 1.1f, BalconFondo), mCoral);
            Caja("Baranda_Der", est, V(BalconX1 - 0.04f, y + 0.55f, -BalconFondo / 2f), V(0.08f, 1.1f, BalconFondo), mCoral);
            float zm = -BalconFondo * 0.55f;
            for (float x = BalconX0 + 1.6f; x < BalconX1 - 1.2f; x += 3.2f)
            {
                if (Mathf.Abs(x - PuertaBalconX) < 1.4f) continue;
                Mueble(s, "Mesa", x, zm, 0, 1.0f, 0.75f, 0.8f, mMadera);
                Mueble(s, "Asiento", x - 0.85f, zm, 0, 0.45f, 0.45f, 0.8f, mPlastico);
                Mueble(s, "Asiento", x + 0.85f, zm, 0, 0.45f, 0.45f, 0.8f, mPlastico);
            }
            Destino(s, PuertaBalconX, -0.7f);
            Destino(s, s.CX + 2.0f, -0.6f);
            // Puerta de vidrio (se abre hacia el balcón)
            HojaPuerta(s.T, "Puerta_Vidrio_Balcon", V(PuertaBalconX - AnchoPuertaBalcon / 2f, y, T / 2f), V(0, 0, -1), AnchoPuertaBalcon, mVidrio);
            return HPuerta(PuertaBalconX, AnchoPuertaBalcon);
        }

        static void MurosExteriores(Transform est, int p, List<Hueco> frente, List<Hueco> fondo)
        {
            float y = Y(p);
            MuroX(est, "Fachada_Frontal", 0, L, T / 2f, y, AltoMuro, mFachada, frente);
            MuroX(est, "Fachada_Posterior", 0, L, W - T / 2f, y, AltoMuro, mFachada, fondo);
            MuroZ(est, "Fachada_Extremo_Nucleo", T, W - T, T / 2f, y, AltoMuro, mMuroGris);
            MuroZ(est, "Fachada_Extremo_Banos", T, W - T, L - T / 2f, y, AltoMuro, mFachada);
        }

        // =====================================================================
        //  Techo, fachada decorativa, exterior
        // =====================================================================
        static void ConstruirTecho(Transform raiz)
        {
            var g = Grupo("Techo", raiz);
            IgnorarEnNavMesh(g.gameObject);
            float y = Y(PisosSuperiores + 1);
            Losa(g, "Losa_Techo", 0, 0, L, W, y, mConcreto);
            float h = AltoParapeto, yc = y + h / 2f;
            Caja("Parapeto_Frente", g, V(L / 2f, yc, 0.1f), V(L + 0.4f, h, 0.4f), mCoral);
            Caja("Parapeto_Fondo", g, V(L / 2f, yc, W - 0.1f), V(L + 0.4f, h, 0.4f), mCoral);
            Caja("Parapeto_Nucleo", g, V(-0.1f, yc, W / 2f), V(0.4f, h, W), mCoral);
            Caja("Parapeto_Banos", g, V(L + 0.1f, yc, W / 2f), V(0.4f, h, W), mCoral);
        }

        static void ConstruirFachada(Transform raiz)
        {
            var g = Grupo("Fachada", raiz);
            float yTop = Y(PisosSuperiores + 1) + AltoParapeto;
            // Marco coral en el frente
            Caja("Marco_Coral_Nucleo", g, V(-0.1f, yTop / 2f, -0.1f), V(0.5f, yTop, 0.5f), mCoral, false);
            Caja("Marco_Coral_Banos", g, V(L + 0.1f, yTop / 2f, -0.1f), V(0.5f, yTop, 0.5f), mCoral, false);
            for (int p = 1; p <= PisosSuperiores; p++)
                Caja("Franja_Losa_" + NombrePiso(p), g, V(L / 2f, Y(p) - EspesorLosa / 2f, -0.05f), V(L, EspesorLosa + 0.1f, 0.12f), mFachada, false);
            // Celosía gris vertical en el núcleo de escaleras
            var cel = Grupo("Celosia_Nucleo", g);
            for (float z = EscZIni - 1f; z <= W; z += 0.35f)
                Caja("Lama", cel, V(-0.3f, (ElevacionPB + yTop) / 2f, z), V(0.3f, yTop - ElevacionPB, 0.08f), mMuroGris, false);
        }

        static void ConstruirExterior(Transform raiz)
        {
            var ex = Grupo("Exterior", raiz);
            float hT = 0.2f;
            Caja("Terreno", ex, V(Terreno.center.x, -hT / 2f, Terreno.center.y), V(Terreno.width, hT, Terreno.height), mPasto);

            // Superficies decorativas (sin colisor: el terreno ya es caminable)
            var sup = Grupo("Superficies", ex);
            Plano(sup, "Jardin_Frontal", Rect.MinMaxRect(0, -FondoJardin, L, 0), 0.01f, mJardin);
            Plano(sup, "Vereda_Frontal", Rect.MinMaxRect(-4, -FondoJardin - 3f, L + 4f, -FondoJardin), 0.01f, mConcreto);
            Plano(sup, "Calle", Rect.MinMaxRect(Terreno.xMin, -FondoJardin - 10f, Terreno.xMax, -FondoJardin - 4f), 0.01f, mAsfalto);
            Plano(sup, "Plaza_Posterior", Rect.MinMaxRect(-3f, W, L + 4f, W + 6f), 0.01f, mConcreto);
            Plano(sup, "Pasillo_Exterior_Banos", Rect.MinMaxRect(L, -FondoJardin - 3f, L + 4f, W + 6f), 0.012f, mConcreto);
            Plano(sup, "Pasillo_Exterior_Nucleo", Rect.MinMaxRect(-3f, -FondoJardin - 3f, 0f, W + 6f), 0.012f, mConcreto);

            // Puente de la entrada principal (rampa sobre el jardín)
            var pu = Grupo("Puente_Entrada", ex);
            float anchoP = AnchoPuertaPrincipal + 0.4f;
            Rampa("Rampa_Puente", pu, V(PuertaPrincipalX, 0f, -LargoPuente), V(PuertaPrincipalX, ElevacionPB, 0f), anchoP, 0.3f, mConcreto);
            BarandaRampa(pu, PuertaPrincipalX - anchoP / 2f, -LargoPuente, 0f, 0f, ElevacionPB);
            BarandaRampa(pu, PuertaPrincipalX + anchoP / 2f, -LargoPuente, 0f, 0f, ElevacionPB);

            // Rampa de la salida de emergencia hacia la plaza posterior
            float xEmerg = PB_FinTiendaX + PB_AnchoPasilloPequeno / 2f;
            var re = Grupo("Rampa_Emergencia", ex);
            Rampa("Rampa", re, V(xEmerg, ElevacionPB, W), V(xEmerg, 0f, W + LargoRampaEmergencia), AnchoPuertaEmergencia + 0.4f, 0.3f, mConcreto);
            BarandaRampa(re, xEmerg - AnchoPuertaEmergencia / 2f - 0.2f, W + LargoRampaEmergencia, W, 0f, ElevacionPB);
            BarandaRampa(re, xEmerg + AnchoPuertaEmergencia / 2f + 0.2f, W + LargoRampaEmergencia, W, 0f, ElevacionPB);

            // Pilotes blancos en el lado largo (PB)
            var pil = Grupo("Pilotes", ex);
            NoCaminable(pil.gameObject);
            float hPil = Y(1) - EspesorLosa;
            for (float x = 3f; x < L; x += 6f)
            {
                if (Mathf.Abs(x - PuertaPrincipalX) < AnchoPuertaPrincipal) continue;
                Caja("Pilote", pil, V(x, hPil / 2f, -0.45f), V(0.45f, hPil, 0.45f), mFachada);
            }

            ConstruirPuntoEncuentro(raiz);
            ConstruirSalidas(raiz, xEmerg);

            // Cancha de fútbol (ambientación)
            var can = Grupo("Cancha_Futbol", ex);
            Plano(can, "Campo", Cancha, 0.01f, mJardin);
            float lw = 0.12f;
            Plano(can, "Linea_Sur", Rect.MinMaxRect(Cancha.xMin, Cancha.yMin, Cancha.xMax, Cancha.yMin + lw), 0.02f, mLinea);
            Plano(can, "Linea_Norte", Rect.MinMaxRect(Cancha.xMin, Cancha.yMax - lw, Cancha.xMax, Cancha.yMax), 0.02f, mLinea);
            Plano(can, "Linea_Oeste", Rect.MinMaxRect(Cancha.xMin, Cancha.yMin, Cancha.xMin + lw, Cancha.yMax), 0.02f, mLinea);
            Plano(can, "Linea_Este", Rect.MinMaxRect(Cancha.xMax - lw, Cancha.yMin, Cancha.xMax, Cancha.yMax), 0.02f, mLinea);
            Plano(can, "Linea_Media", Rect.MinMaxRect(Cancha.center.x - lw / 2f, Cancha.yMin, Cancha.center.x + lw / 2f, Cancha.yMax), 0.02f, mLinea);
            var arcos = Grupo("Arcos", can);
            NoCaminable(arcos.gameObject);
            foreach (float xa in new[] { Cancha.xMin + 0.3f, Cancha.xMax - 0.3f })
            {
                Cilindro("Poste", arcos, V(xa, 0, Cancha.center.y - 3.66f), 0.12f, 2.44f, mLinea);
                Cilindro("Poste", arcos, V(xa, 0, Cancha.center.y + 3.66f), 0.12f, 2.44f, mLinea);
                Caja("Travesano", arcos, V(xa, 2.44f, Cancha.center.y), V(0.12f, 0.12f, 7.32f), mLinea, false);
            }

            // Árboles
            var arb = Grupo("Arboles", ex);
            NoCaminable(arb.gameObject);
            float zCalle = -FondoJardin - 3.6f;
            for (float x = Terreno.xMin + 5f; x < Terreno.xMax - 3f; x += 8f)
            {
                if (Mathf.Abs(x - PuertaPrincipalX) < 4f) continue;
                if (x > PatioLadrillo.xMin - 1f && x < PatioLadrillo.xMax + 1f) continue;
                Arbol(arb, x, zCalle);
            }
            for (float z = W + 10f; z < Terreno.yMax - 3f; z += 7f) { Arbol(arb, -8f, z); Arbol(arb, L + 10f, z); }

            // Muros límite invisibles (el jugador no sale del escenario)
            var lim = Grupo("Limites_Invisibles", ex);
            IgnorarEnNavMesh(lim.gameObject);
            float h = AltoMuroLimite, e = 0.5f;
            var r = Terreno;
            Invisible(lim, "Limite_Sur", V(r.center.x, h / 2f, r.yMin - e / 2f), V(r.width + 2 * e, h, e));
            Invisible(lim, "Limite_Norte", V(r.center.x, h / 2f, r.yMax + e / 2f), V(r.width + 2 * e, h, e));
            Invisible(lim, "Limite_Oeste", V(r.xMin - e / 2f, h / 2f, r.center.y), V(e, h, r.height));
            Invisible(lim, "Limite_Este", V(r.xMax + e / 2f, h / 2f, r.center.y), V(e, h, r.height));
        }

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

            Plano(pe.T, "Patio_Ladrillo", PatioLadrillo, 0.015f, mLadrillo);
            Plano(pe.T, "Zona_Marcada", z, 0.025f, mZonaEncuentro);

            // Banco techado
            float bx = PatioLadrillo.center.x, bz = PatioLadrillo.yMax - 3f;
            Mueble(pe, "Banco", bx, bz, 0, 3.5f, 0.45f, 0.55f, mMadera);
            foreach (var dx in new[] { -2f, 2f })
                foreach (var dz in new[] { -1.2f, 1.2f })
                    Caja("Poste_Techo", pe.Muebles, V(bx + dx, 1.25f, bz + dz), V(0.12f, 2.5f, 0.12f), mMetal);
            Caja("Techo_Banco", pe.T, V(bx, 2.55f, bz), V(4.6f, 0.1f, 3.0f), mCoral, false);

            // Letrero "PUNTO DE ENCUENTRO"
            float lx = z.xMax + 1.0f, lz = z.center.y;
            // Una sola placa con texto en las dos caras; los postes la enmarcan por los lados (no tapan el texto).
            const float anchoPE = 2.0f, altoPE = 0.8f;
            foreach (float lado in new[] { -1f, 1f })
                Caja("Poste_Letrero", pe.Muebles, V(lx, 1.25f, lz + lado * (anchoPE / 2f + 0.05f)), V(0.1f, 2.5f, 0.1f), mMetal);
            Letrero(pe.T, "Letrero_PuntoEncuentro", "PUNTO DE\nENCUENTRO", V(lx, 2.0f, lz), Vector3.right, mZonaEncuentro, Color.white,
                anchoPE, altoPE, dobleCara: true, grosor: 0.04f, apoyar: false); // va entre sus dos postes

            // Sirena exterior (más suave) en un poste junto a la zona, mirando al edificio
            float sz = z.yMin - 0.6f;
            Caja("Poste_Sirena", pe.Muebles, V(lx, (AlturaSirena + 0.3f) / 2f, sz), V(0.12f, AlturaSirena + 0.3f, 0.12f), mMetal);
            Sirena(pe.T, "Sirena_Exterior_PuntoEncuentro", V(lx + 0.06f, AlturaSirena, sz), Vector3.right, VolumenSirenaExterior);

            // Destinos en cuadrícula dentro de la zona marcada
            int nx = 4, nz = 5;
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                    Destino(pe, z.xMin + z.width * (i + 0.5f) / nx, z.yMin + z.height * (k + 0.5f) / nz);
        }

        static void ConstruirSalidas(Transform raiz, float xEmerg)
        {
            var g = Grupo("Salidas", raiz);
            var sp = NuevaSala(g, "Salida_Principal", PuertaPrincipalX - 2f, -LargoPuente - 2f, PuertaPrincipalX + 2f, -LargoPuente, 0f);
            Destino(sp, PuertaPrincipalX, -LargoPuente - 1f);
            Destino(sp, PuertaPrincipalX - 1.5f, -LargoPuente - 1.5f);
            Destino(sp, PuertaPrincipalX + 1.5f, -LargoPuente - 1.5f);
            var umbralP = new GameObject("Umbral_Puerta");
            umbralP.transform.SetParent(sp.T, false);
            umbralP.transform.position = V(PuertaPrincipalX, ElevacionPB, 0f);

            float z0 = W + LargoRampaEmergencia;
            var se = NuevaSala(g, "Salida_Emergencia", xEmerg - 2f, z0, xEmerg + 2f, z0 + 2f, 0f);
            Destino(se, xEmerg, z0 + 1f);
            Destino(se, xEmerg - 1.5f, z0 + 1.5f);
            Destino(se, xEmerg + 1.5f, z0 + 1.5f);
            var umbralE = new GameObject("Umbral_Puerta");
            umbralE.transform.SetParent(se.T, false);
            umbralE.transform.position = V(xEmerg, ElevacionPB, W);
        }

        static void Plano(Transform p, string n, Rect r, float y, Material m)
            => Caja(n, p, V(r.center.x, y - 0.005f, r.center.y), V(r.width, 0.01f, r.height), m, false);

        static void BarandaRampa(Transform p, float x, float zA, float zB, float yA, float yB)
        {
            Vector3 a = V(x, yA + 1.0f, zA), b = V(x, yB + 1.0f, zB);
            var go = Rampa("Baranda", p, a, b, 0.06f, 0.06f, mMetal);
            Cilindro("Poste", p, V(x, yA, zA), 0.06f, 1.0f, mMetal);
            Cilindro("Poste", p, V(x, yB, zB), 0.06f, 1.0f, mMetal);
            NoCaminable(go);
        }

        static void Arbol(Transform p, float x, float z)
        {
            var g = Grupo("Arbol", p);
            Cilindro("Tronco", g, V(x, 0, z), 0.35f, 2.4f, mTronco);
            var copa = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            copa.name = "Copa";
            copa.transform.SetParent(g, false);
            copa.transform.position = V(x, 3.4f, z);
            copa.transform.localScale = V(3f, 2.6f, 3f);
            copa.GetComponent<MeshRenderer>().sharedMaterial = mFollaje;
            Object.DestroyImmediate(copa.GetComponent<Collider>());
        }

        static void Invisible(Transform p, string n, Vector3 c, Vector3 s)
        {
            var go = Caja(n, p, c, s, mConcreto);
            go.GetComponent<MeshRenderer>().enabled = false;
        }

        // =====================================================================
        //  Mobiliario
        // =====================================================================
        static void Pupitre(Sala s, float x, float z)
        {
            Mueble(s, "Pupitre", x, z, 0, 0.6f, 0.75f, 0.45f, mMadera);
            Mueble(s, "Silla", x, z - 0.45f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
        }

        static void Computadora(Sala s, float x, float z, float yMesa = 0.75f)
        {
            Mueble(s, "Monitor", x, z + 0.1f, yMesa, 0.5f, 0.35f, 0.05f, mOscuro, false);
            Mueble(s, "CPU", x + 0.38f, z + 0.05f, yMesa, 0.18f, 0.4f, 0.4f, mOscuro, false);
        }

        static void AmueblarAula(Sala s, bool lab)
        {
            float m = T / 2f + 0.35f;
            float xi0 = s.X0 + m, xi1 = s.X1 - m, cx = s.CX, pasillo = 1.0f;
            float zFrente = s.Z1 - 2.4f;
            float sepZ = lab ? 1.5f : 1.1f;
            float zPrimera = s.Z0 + 2.2f;

            void Bloque(float a, float b, float z)
            {
                if (b - a < 0.6f) return;
                if (lab)
                {
                    Mueble(s, "Mesa_Lab", (a + b) / 2f, z, 0, b - a, 0.75f, 0.6f, mMadera);
                    int n = Mathf.Max(1, Mathf.FloorToInt((b - a) / 0.9f));
                    for (int i = 0; i < n; i++)
                    {
                        float x = a + (b - a) * (i + 0.5f) / n;
                        Computadora(s, x - 0.15f, z);
                        Mueble(s, "Silla", x, z - 0.6f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
                    }
                }
                else
                {
                    int n = Mathf.Max(1, Mathf.FloorToInt((b - a + 0.25f) / 0.85f));
                    for (int i = 0; i < n; i++) Pupitre(s, a + (b - a) * (i + 0.5f) / n, z);
                }
            }

            for (float z = zPrimera; z <= zFrente - 0.6f; z += sepZ)
            {
                Bloque(xi0, cx - pasillo / 2f, z);
                Bloque(cx + pasillo / 2f, xi1, z);
            }

            // Frente: proyector + pantalla a la izquierda, pizarra acrílica a la derecha, escritorio del docente
            float w = s.Ancho, zMuro = s.Z1 - T / 2f - 0.03f;
            Mueble(s, "Pizarra", s.X0 + 0.72f * w, zMuro, 0.9f, Mathf.Min(2.4f, w * 0.42f), 1.2f, 0.04f, mPizarra);
            Mueble(s, "Pantalla_Proyector", s.X0 + 0.28f * w, zMuro, 0.9f, Mathf.Min(1.8f, w * 0.38f), 1.2f, 0.03f, mPantalla);
            Mueble(s, "Proyector", s.X0 + 0.28f * w, s.Z1 - 4.0f, AltoMuro - 0.4f, 0.35f, 0.15f, 0.3f, mOscuro, false);
            Mueble(s, "Escritorio_Docente", s.X1 - 1.0f, s.Z1 - 1.6f, 0, 1.1f, 0.75f, 0.6f, mMadera);
            if (lab) Computadora(s, s.X1 - 1.15f, s.Z1 - 1.6f);

            Destino(s, s.X0 + 1.0f, s.Z0 + 1.0f);              // junto a la puerta
            Destino(s, cx, s.Z0 + 1.6f);
            Destino(s, cx, (zPrimera + zFrente) / 2f);         // pasillo central
            Destino(s, cx, zFrente);
            Destino(s, s.X0 + 0.28f * w, s.Z1 - 1.0f);         // frente
        }

        static void AmueblarAulaPequena(Sala s)
        {
            float zFrente = s.Z1 - 1.4f;
            for (float z = s.Z0 + 1.5f; z <= zFrente - 0.4f; z += 1.1f)
            {
                Pupitre(s, s.X0 + 0.8f, z);
                Pupitre(s, s.X1 - 0.8f, z);
            }
            Mueble(s, "Pizarra", s.CX, s.Z1 - T / 2f - 0.03f, 0.9f, Mathf.Min(2.0f, s.Ancho * 0.6f), 1.2f, 0.04f, mPizarra);
            Destino(s, s.X0 + 0.9f, s.Z0 + 0.5f);
            Destino(s, s.CX, s.CZ);
            Destino(s, s.CX, s.Z1 - 1.0f);
        }

        static void AmueblarAuditorio(Sala s)
        {
            float cx = s.CX;
            // Escenario + pantalla
            float zEsc = s.Z1 - 2.4f;
            Mueble(s, "Escenario", cx, (zEsc + s.Z1) / 2f, 0, s.Ancho - 0.4f, 0.4f, s.Z1 - zEsc - 0.2f, mMadera);
            Mueble(s, "Pantalla", cx, s.Z1 - T / 2f - 0.03f, 1.0f, Mathf.Min(5f, s.Ancho * 0.5f), 2.2f, 0.03f, mPantalla);
            Mueble(s, "Atril", cx + 2.0f, zEsc + 0.8f, 0.4f, 0.5f, 1.1f, 0.4f, mMadera);
            // Filas de butacas con pasillos laterales y central
            float lateral = 1.0f, central = 1.2f;
            for (float z = s.Z0 + 2.0f; z <= zEsc - 1.2f; z += 0.95f)
            {
                float a0 = s.X0 + T / 2f + lateral, a1 = cx - central / 2f;
                float b0 = cx + central / 2f, b1 = s.X1 - T / 2f - lateral;
                Mueble(s, "Fila_Butacas", (a0 + a1) / 2f, z, 0, a1 - a0, 0.45f, 0.5f, mTela);
                Mueble(s, "Fila_Butacas", (b0 + b1) / 2f, z, 0, b1 - b0, 0.45f, 0.5f, mTela);
                Mueble(s, "Respaldo", (a0 + a1) / 2f, z - 0.22f, 0.45f, a1 - a0, 0.45f, 0.06f, mTela, false);
                Mueble(s, "Respaldo", (b0 + b1) / 2f, z - 0.22f, 0.45f, b1 - b0, 0.45f, 0.06f, mTela, false);
            }
            Destino(s, s.X0 + 1.0f, s.Z0 + 0.9f);
            Destino(s, s.X1 - 1.6f, s.Z0 + 0.9f);
            Destino(s, cx, s.Z0 + 2.5f);
            Destino(s, cx, s.CZ);
            Destino(s, cx, zEsc - 0.6f);
            Destino(s, s.X0 + T / 2f + lateral / 2f + 0.1f, s.CZ);
            Destino(s, s.X1 - T / 2f - lateral / 2f - 0.1f, s.CZ);
        }

        static void AmueblarBiblioteca(Sala s)
        {
            // Recepción a la izquierda al entrar
            float xr1 = PuertaBibliotecaX - AnchoPuertaDoble / 2f - 0.4f;
            Mueble(s, "Recepcion_Mostrador", (s.X0 + T / 2f + 0.3f + xr1) / 2f, s.Z0 + 1.3f, 0, xr1 - s.X0 - 0.6f, 1.05f, 0.6f, mMadera);
            Mueble(s, "Recepcion_Mostrador_Lateral", xr1 - 0.3f, s.Z0 + 0.8f, 0, 0.6f, 1.05f, 1.0f, mMadera);
            Computadora(s, s.X0 + 1.4f, s.Z0 + 1.3f, 1.05f);
            // Estantes en el muro izquierdo y en el fondo
            for (float z = s.Z0 + 3.0f; z <= s.Z1 - 1.0f; z += 2.0f)
                Mueble(s, "Estante", s.X0 + T / 2f + 0.25f, z, 0, 0.45f, 2.0f, 1.8f, mMadera);
            for (float x = s.X0 + 2.0f; x <= s.X1 - 1.0f; x += 2.2f)
                Mueble(s, "Estante", x, s.Z1 - T / 2f - 0.25f, 0, 1.8f, 2.0f, 0.45f, mMadera);
            // Mesas con sillas
            for (float x = s.X0 + 4.5f; x <= s.X1 - 1.8f; x += 3.2f)
                for (float z = s.Z0 + 3.0f; z <= s.Z1 - 2.4f; z += 2.4f)
                {
                    Mueble(s, "Mesa", x, z, 0, 1.8f, 0.75f, 0.9f, mMadera);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Mueble(s, "Silla", x - 0.45f, z + i * 0.7f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
                        Mueble(s, "Silla", x + 0.45f, z + i * 0.7f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
                    }
                }
            // Destinos en los pasillos entre mesas
            Destino(s, PuertaBibliotecaX, s.Z0 + 1.0f);
            Destino(s, s.X0 + 2.0f, s.Z0 + 2.2f);
            for (float x = s.X0 + 4.5f + 1.6f; x <= s.X1 - 1.8f; x += 3.2f)
                for (float z = s.Z0 + 2.0f; z <= s.Z1 - 2.0f; z += 3.0f)
                    Destino(s, x, z);
        }

        static void AmueblarCentroComputo(Sala s, bool racks)
        {
            bool largoEnX = s.Ancho >= s.Fondo;
            if (largoEnX)
            {
                for (float x = s.X0 + 1.0f; x <= s.X1 - 1.0f; x += 1.3f)
                {
                    Mueble(s, "Escritorio", x, s.Z1 - T / 2f - 0.4f, 0, 1.2f, 0.75f, 0.7f, mMadera);
                    Computadora(s, x, s.Z1 - T / 2f - 0.4f);
                    Mueble(s, "Silla", x, s.Z1 - 1.3f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
                }
                Mueble(s, "Mesa_Central", s.CX, s.CZ - 0.6f, 0, Mathf.Min(3f, s.Ancho - 3f), 0.75f, 1.0f, mMadera);
                Destino(s, s.CX, s.Z0 + 1.0f);
                Destino(s, s.X0 + 1.0f, s.CZ);
                Destino(s, s.X1 - 1.0f, s.CZ);
            }
            else
            {
                for (float z = s.Z0 + 1.0f; z <= s.Z1 - 1.0f; z += 1.3f)
                {
                    if (racks && z > s.Z1 - 3.5f) break;
                    if (Mathf.Abs(z - s.CZ) < 1.0f && !racks) continue; // libre frente a la puerta
                    Mueble(s, "Escritorio", s.X1 - T / 2f - 0.4f, z, 0, 0.7f, 0.75f, 1.2f, mMadera);
                    Mueble(s, "Monitor", s.X1 - T / 2f - 0.5f, z, 0.75f, 0.05f, 0.35f, 0.5f, mOscuro, false);
                    Mueble(s, "Silla", s.X1 - 1.25f, z, 0, 0.42f, 0.45f, 0.42f, mPlastico);
                }
                Destino(s, s.X0 + 0.9f, s.CZ);
                Destino(s, s.CX - 0.3f, s.Z0 + 1.5f);
                Destino(s, s.CX - 0.3f, s.Z1 - 1.5f);
            }
            if (racks)
            {
                for (float x = s.X0 + 0.8f; x <= s.X1 - 0.8f; x += 0.75f)
                    Mueble(s, "Rack_Red", x, s.Z1 - T / 2f - 0.55f - (largoEnX ? 1.6f : 0f), 0, 0.6f, 2.0f, 0.9f, mOscuro);
            }
        }

        static void AmueblarCPD(Sala s)
        {
            for (float x = s.X0 + 0.9f; x <= s.X1 - 0.9f; x += 0.75f)
                Mueble(s, "Rack_Servidor", x, s.Z1 - T / 2f - 0.6f, 0, 0.6f, 2.0f, 1.0f, mOscuro);
            Mueble(s, "Escritorio", s.CX, s.Z0 + 2.4f, 0, 2.4f, 0.75f, 0.7f, mMadera);
            Computadora(s, s.CX - 0.6f, s.Z0 + 2.4f);
            Computadora(s, s.CX + 0.6f, s.Z0 + 2.4f);
            Mueble(s, "Silla", s.CX, s.Z0 + 1.7f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
            Destino(s, s.X0 + 1.0f, s.Z0 + 1.0f);
            Destino(s, s.CX, s.CZ + 0.5f);
            Destino(s, s.X1 - 1.0f, s.Z0 + 1.2f);
        }

        static void AmueblarOficina(Sala s)
        {
            Mueble(s, "Escritorio", s.CX, s.Z1 - 2.0f, 0, 1.6f, 0.75f, 0.8f, mMadera);
            Computadora(s, s.CX, s.Z1 - 2.0f);
            Mueble(s, "Silla", s.CX, s.Z1 - 1.3f, 0, 0.45f, 0.5f, 0.45f, mPlastico);
            Mueble(s, "Silla_Visita", s.CX - 0.5f, s.Z1 - 2.9f, 0, 0.45f, 0.45f, 0.45f, mPlastico);
            Mueble(s, "Silla_Visita", s.CX + 0.5f, s.Z1 - 2.9f, 0, 0.45f, 0.45f, 0.45f, mPlastico);
            Mueble(s, "Estante", s.X1 - T / 2f - 0.25f, s.CZ, 0, 0.45f, 1.9f, 2.0f, mMadera);
            Mueble(s, "Mesa_Reuniones", s.CX - 0.3f, s.Z0 + 3.2f, 0, 1.4f, 0.75f, 1.0f, mMadera);
            Destino(s, s.X0 + 1.0f, s.Z0 + 1.0f);
            Destino(s, s.CX, s.CZ + 0.3f);
        }

        static void AmueblarDocentes(Sala s)
        {
            float largo = Mathf.Max(1.2f, s.Ancho - 2.4f);
            Mueble(s, "Mesa_Docentes", s.CX, s.CZ + 0.4f, 0, largo, 0.75f, 1.2f, mMadera);
            for (float x = s.CX - largo / 2f + 0.4f; x <= s.CX + largo / 2f - 0.3f; x += 0.8f)
            {
                Mueble(s, "Silla", x, s.CZ + 0.4f - 0.85f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
                Mueble(s, "Silla", x, s.CZ + 0.4f + 0.85f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
            }
            Destino(s, s.CX, s.Z0 + 0.8f);
            Destino(s, s.X0 + 0.7f, s.CZ);
            Destino(s, s.X1 - 0.7f, s.CZ);
        }

        static void AmueblarTienda(Sala s)
        {
            Mueble(s, "Mostrador", s.CX + 0.5f, s.Z0 + 2.6f, 0, s.Ancho - 3.0f, 1.0f, 0.6f, mMadera);
            for (float x = s.X0 + 1.0f; x <= s.X1 - 1.0f; x += 1.4f)
                Mueble(s, "Estante", x, s.Z1 - T / 2f - 0.25f, 0, 1.2f, 1.9f, 0.45f, mMadera);
            for (float z = s.Z0 + 4.2f; z <= s.Z1 - 1.5f; z += 1.6f)
                Mueble(s, "Estante", s.X1 - T / 2f - 0.25f, z, 0, 0.45f, 1.9f, 1.2f, mMadera);
            Destino(s, s.X0 + 1.6f, s.Z0 + 1.2f);
            Destino(s, s.CX, s.Z0 + 1.6f);
            Destino(s, s.CX, s.Z1 - 2.0f);
        }

        static void AmueblarEstudio(Sala s)
        {
            for (float x = s.X0 + 1.4f; x <= s.X1 - 1.2f; x += 2.4f)
            {
                float z = s.CZ + 0.2f;
                Mueble(s, "Mesa_Estudio", x, z, 0, 1.6f, 0.75f, 0.9f, mMadera);
                Mueble(s, "Silla", x - 0.4f, z - 0.7f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
                Mueble(s, "Silla", x + 0.4f, z - 0.7f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
                Mueble(s, "Silla", x - 0.4f, z + 0.7f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
                Mueble(s, "Silla", x + 0.4f, z + 0.7f, 0, 0.42f, 0.45f, 0.42f, mPlastico);
            }
            Mueble(s, "Pizarra", s.CX, s.Z1 - T / 2f - 0.03f, 0.9f, 2.4f, 1.2f, 0.04f, mPizarra);
            Destino(s, s.CX, s.Z0 + 0.6f);
            Destino(s, s.X0 + 2.6f, s.CZ);
            Destino(s, s.CX, s.Z1 - 0.9f);
        }

        static void AmueblarBano(Sala s, bool hombres)
        {
            float xc0 = s.X1 - T / 2f - 1.5f, xc1 = s.X1 - T / 2f;
            float zIni = hombres ? Mathf.Max(s.Z0 + 4.0f, s.Z1 - 4.5f) : s.Z0 + 0.4f;
            float zFin = hombres ? s.Z1 - 0.2f : s.Z1 - 0.4f;
            int n = Mathf.Max(1, Mathf.FloorToInt((zFin - zIni) / 1.1f));
            float paso = (zFin - zIni) / n;
            for (int i = 0; i <= n; i++)
                Mueble(s, "Mampara", (xc0 + xc1) / 2f, zIni + i * paso, 0.1f, 1.5f, 1.9f, 0.05f, mAzulejo);
            for (int i = 0; i < n; i++)
                Mueble(s, "Inodoro", xc1 - 0.35f, zIni + (i + 0.5f) * paso, 0, 0.6f, 0.45f, 0.4f, mPizarra);
            if (hombres)
                for (float z = s.Z0 + 0.8f; z < zIni - 0.5f; z += 0.9f)
                    Mueble(s, "Urinario", xc1 - 0.2f, z, 0.5f, 0.35f, 0.6f, 0.4f, mPizarra);
            // Lavamanos junto al muro de acceso
            float zLav = hombres ? s.Z1 - 0.5f : s.Z0 + T / 2f + 0.3f;
            Mueble(s, "Lavamanos", s.X0 + 1.7f, zLav, 0, 1.8f, 0.85f, 0.5f, mPizarra);
            Destino(s, s.X0 + 0.9f, hombres ? (DivisionBanosZ + FondoVestibulo) / 2f : DivisionBanosZ / 2f);
            Destino(s, (s.X0 + xc0) / 2f, s.CZ);
        }
    }
}
