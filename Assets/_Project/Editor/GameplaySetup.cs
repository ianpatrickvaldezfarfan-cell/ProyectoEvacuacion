// GameplaySetup.cs — Crea (o completa, sin sobrescribir) la raíz "Gameplay" de la escena FICCT y registra la escena
// en Build Settings como escena 0. Es independiente de FICCTBuilder: regenerar el edificio no toca "Gameplay".
//
// Menú: FICCT > Crear o completar Gameplay
using System.Linq;
using FICCT.Alarma;
using FICCT.Core;
using FICCT.Emergencia;
using FICCT.Interaccion;
using FICCT.Jugador;
using FICCT.NPC;
using FICCT.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FICCT.EditorTools
{
    public static class GameplaySetup
    {
        public const string NombreRaiz = "Gameplay";

        // Punto de aparición del jugador: hall de entrada de la PB (layout v2), mirando hacia el núcleo (+X).
        public static float SpawnX = 4.5f;
        public static float SpawnZ = 8f;
        public static float SpawnYaw = 90f;

        [MenuItem("FICCT/Crear o completar Gameplay")]
        public static void CrearDesdeMenu()
        {
            var esc = SceneManager.GetActiveScene();
            if (esc.path != FICCTBuilder.RutaEscena &&
                !EditorUtility.DisplayDialog("FICCT", "La escena activa no es " + FICCTBuilder.RutaEscena + ". ¿Crear Gameplay aquí de todos modos?", "Sí", "Cancelar"))
                return;
            Crear(esc);
            EditorSceneManager.SaveScene(esc);
        }

        /// <summary>Idempotente: solo crea lo que falta. Devuelve la raíz.</summary>
        public static GameObject Crear(Scene esc)
        {
            var raiz = esc.GetRootGameObjects().FirstOrDefault(g => g.name == NombreRaiz);
            if (raiz == null)
            {
                raiz = new GameObject(NombreRaiz);
                SceneManager.MoveGameObjectToScene(raiz, esc);
                Undo.RegisterCreatedObjectUndo(raiz, "Crear Gameplay");
            }
            var t = raiz.transform;

            if (t.Find("GameManager") == null)
            {
                var gm = Hijo(t, "GameManager");
                gm.AddComponent<GameManager>();
            }

            // La sirena 2D anterior ("Alarma") se reemplaza por las sirenas físicas del edificio.
            var vieja = t.Find("Alarma");
            if (vieja != null) Undo.DestroyObjectImmediate(vieja.gameObject);
            if (t.Find("SistemaAlarma") == null)
                Hijo(t, "SistemaAlarma").AddComponent<SistemaAlarma>();

            if (t.Find("Puertas") == null)
                Hijo(t, "Puertas").AddComponent<PuertasEdificio>();

            if (t.Find("Jugador") == null) CrearJugador(t);

            // Personas (se crean al iniciar Play a partir de la lista de GestorNPCs).
            if (t.Find("NPCs") == null)
                Hijo(t, "NPCs").AddComponent<GestorNPCs>();
            // Marcadores de los NPCs: misma fuente y material (con depth test) que los letreros del edificio.
            var gn = t.Find("NPCs").GetComponent<GestorNPCs>();
            if (gn != null)
            {
                var fuente = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(FICCTBuilder.RutaFuenteTMP);
                var matTexto = AssetDatabase.LoadAssetAtPath<Material>(FICCTBuilder.RutaMaterialTexto);
                if (gn.fuenteIndicador != fuente || gn.materialIndicador != matTexto)
                {
                    gn.fuenteIndicador = fuente;
                    gn.materialIndicador = matTexto;
                    EditorUtility.SetDirty(gn);
                }
            }

            // Ruta bloqueada: derrumbe de la salida principal ~45 s después de iniciar la emergencia.
            if (t.Find("RutaBloqueada") == null)
                Hijo(t, "RutaBloqueada").AddComponent<BloqueoSalida>();

            // Fuego (origen en P4_Lab_43 + propagación), humo y extintores.
            var fuego = t.Find("Fuego");
            if (fuego == null) fuego = Hijo(t, "Fuego").transform;
            var gf = fuego.GetComponent<GestorFuego>();
            if (gf == null) gf = fuego.gameObject.AddComponent<GestorFuego>();
            if (gf.shaderParticulas == null) gf.shaderParticulas = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (t.Find("Humo") == null) Hijo(t, "Humo").AddComponent<GestorHumo>();
            if (t.Find("Extintores") == null) Hijo(t, "Extintores").AddComponent<SistemaExtintores>();

            // Señalización (Shader Graph SenalSalida) e iluminación normal / de emergencia.
            var senal = t.Find("Senalizacion");
            if (senal == null) senal = Hijo(t, "Senalizacion").transform;
            var ss = senal.GetComponent<SistemaSenalizacion>();
            if (ss == null) ss = senal.gameObject.AddComponent<SistemaSenalizacion>();
            if (t.Find("Iluminacion") == null) Hijo(t, "Iluminacion").AddComponent<SistemaIluminacion>();
            AsegurarPostProceso(t);
            AplicarAnochecer(esc, false);
            // Pantallas de inicio y resultados (uGUI construida en tiempo de ejecución).
            if (t.Find("Pantallas") == null) Hijo(t, "Pantallas").AddComponent<PantallasSimulacro>();

            // Componentes del jugador que se agregaron después (vida, extintor en la mano).
            var jug = t.Find("Jugador");
            if (jug != null)
            {
                if (jug.GetComponent<SaludJugador>() == null) Undo.AddComponent<SaludJugador>(jug.gameObject);
                if (jug.GetComponent<ExtintorJugador>() == null) Undo.AddComponent<ExtintorJugador>(jug.gameObject);
            }

            // La cámara del jugador sustituye a la "Main Camera" por defecto de la escena.
            foreach (var g in esc.GetRootGameObjects())
                if (g != raiz && g.name == "Main Camera" && g.GetComponent<Camera>() != null && g.transform.childCount == 0)
                    Undo.DestroyObjectImmediate(g);

            MigrarReferencias(esc, t);

            AsegurarEnBuildSettings(FICCTBuilder.RutaEscena);
            EditorSceneManager.MarkSceneDirty(esc);
            return raiz;
        }

        // ------------------------------------------------------------------ migración de nombres (layout v1 → v2)
        /// <summary>Cambios hechos por la última llamada a MigrarReferencias (los usan las pruebas).</summary>
        public static readonly System.Collections.Generic.List<string> UltimaMigracion = new System.Collections.Generic.List<string>();

        /// <summary>
        /// Gameplay guarda nombres de salas y señales del edificio (serializados en la escena). Si el edificio cambió de
        /// distribución, los que ya no existen se reemplazan por los valores por defecto actuales y se informa en la
        /// consola. También recoloca al jugador si quedó fuera del hall de entrada de la PB. Sin edificio no hace nada.
        /// </summary>
        public static void MigrarReferencias(Scene esc, Transform t)
        {
            UltimaMigracion.Clear();
            var edificio = esc.GetRootGameObjects().FirstOrDefault(g => g.name == FICCTBuilder.NombreRaiz);
            if (edificio == null) return;
            var todos = edificio.GetComponentsInChildren<Transform>(true);
            var salas = new System.Collections.Generic.HashSet<string>(todos.Where(x => x.Find("Destinos") != null).Select(x => x.name));
            var senales = new System.Collections.Generic.HashSet<string>(todos.Where(x => x.name.StartsWith("Senal_Salida_")).Select(x => x.name));

            var gn = t.Find("NPCs")?.GetComponent<GestorNPCs>();
            if (gn != null)
            {
                var malas = gn.grupos.Where(g => g == null || !salas.Contains(g.sala)).Select(g => g?.sala ?? "(vacío)").ToList();
                if (malas.Count > 0 || gn.grupos.Count == 0)
                {
                    gn.grupos = GestorNPCs.GruposPorDefecto();
                    EditorUtility.SetDirty(gn);
                    UltimaMigracion.Add($"GestorNPCs.grupos: salas inexistentes ({string.Join(", ", malas.Distinct())}) → lista por defecto ({gn.grupos.Count} grupos)");
                }
            }

            // Oficinas del Decanato (P3): el Decano y su personal sustituyen a la persona normal que había en la recepción.
            if (gn != null && salas.Contains("P3_Oficina_Decano") && !gn.grupos.Any(g => g.rol == RolNPC.Decano))
            {
                gn.grupos.RemoveAll(g => g.sala == "P3_Decanato" && g.rol == RolNPC.Normal);
                gn.grupos.AddRange(GestorNPCs.GruposDecanato());
                EditorUtility.SetDirty(gn);
                UltimaMigracion.Add("GestorNPCs.grupos: se agregan el Decano y el personal de las oficinas del P3");
            }

            var gf = t.Find("Fuego")?.GetComponent<GestorFuego>();
            if (gf != null)
            {
                if (!salas.Contains(gf.salaOrigen))
                {
                    UltimaMigracion.Add($"GestorFuego.salaOrigen: '{gf.salaOrigen}' → 'P4_Lab_43'");
                    gf.salaOrigen = "P4_Lab_43";
                    EditorUtility.SetDirty(gf);
                }
                var malas = gf.salasFuegosSueltos.Where(s => !salas.Contains(s)).ToList();
                if (malas.Count > 0)
                {
                    gf.salasFuegosSueltos = new System.Collections.Generic.List<string>(GestorFuego.FuegosSueltosPorDefecto);
                    EditorUtility.SetDirty(gf);
                    UltimaMigracion.Add($"GestorFuego.salasFuegosSueltos: ({string.Join(", ", malas)}) → {string.Join(", ", gf.salasFuegosSueltos)}");
                }
            }

            var bs = t.Find("RutaBloqueada")?.GetComponent<BloqueoSalida>();
            if (bs != null && !salas.Contains(bs.salida))
            {
                UltimaMigracion.Add($"BloqueoSalida.salida: '{bs.salida}' → '{EdificioFICCT.SalidaPrincipal}'");
                bs.salida = EdificioFICCT.SalidaPrincipal;
                EditorUtility.SetDirty(bs);
            }

            var ss = t.Find("Senalizacion")?.GetComponent<SistemaSenalizacion>();
            if (ss != null)
            {
                bool Ajustar(System.Collections.Generic.List<string> lista, string[] defecto, string campo)
                {
                    var nueva = lista.Where(senales.Contains).Union(defecto.Where(senales.Contains)).ToList();
                    if (nueva.SequenceEqual(lista)) return false;
                    UltimaMigracion.Add($"SistemaSenalizacion.{campo}: [{string.Join(", ", lista)}] → [{string.Join(", ", nueva)}]");
                    lista.Clear();
                    lista.AddRange(nueva);
                    return true;
                }
                bool c = Ajustar(ss.senalesSalidaPrincipal, SistemaSenalizacion.PorDefectoPrincipal, "senalesSalidaPrincipal");
                c |= Ajustar(ss.senalesSalidaLateral, SistemaSenalizacion.PorDefectoLateral, "senalesSalidaLateral");
                c |= Ajustar(ss.senalesSalidaEmergencia, SistemaSenalizacion.PorDefectoEmergencia, "senalesSalidaEmergencia");
                if (c) EditorUtility.SetDirty(ss);
            }

            // Jugador: debe empezar en el hall de entrada de la PB.
            var jug = t.Find("Jugador");
            var hall = todos.FirstOrDefault(x => x.name == "PB_Hall_Entrada")?.Find("Limites");
            if (jug != null && hall != null)
            {
                var b = new Bounds(hall.position, hall.lossyScale);
                var p = jug.position;
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z)
                {
                    Undo.RecordObject(jug, "Recolocar jugador");
                    jug.SetPositionAndRotation(new Vector3(SpawnX, FICCTBuilder.ElevacionPB + 0.02f, SpawnZ), Quaternion.Euler(0f, SpawnYaw, 0f));
                    UltimaMigracion.Add($"Jugador: ({p.x:0.#}, {p.z:0.#}) fuera del hall de entrada → ({SpawnX}, {SpawnZ})");
                }
            }

            if (UltimaMigracion.Count > 0)
                Debug.Log("[GameplaySetup] Referencias actualizadas al edificio actual:\n  " + string.Join("\n  ", UltimaMigracion));
        }

        // ------------------------------------------------------------------ ambientación: anochecer (clase nocturna)
        public const string RutaCielo = "Assets/_Project/Materials/Cielo_Anochecer.mat";
        public static Vector3 RotacionSol = new Vector3(6f, 25f, 0f);          // casi en el horizonte, entra por la fachada frontal
        public static Color ColorSol = new Color(1f, 0.52f, 0.26f);
        public static float IntensidadSol = 0.3f;
        // Luz ambiente (degradado) ANTES de la alarma: el interior se ve bien iluminado; SistemaIluminacion la baja
        // a factorAmbiente (22 %) con el apagón.
        public static Color AmbienteCielo = new Color(0.42f, 0.43f, 0.48f);
        public static Color AmbienteHorizonte = new Color(0.39f, 0.37f, 0.35f);
        public static Color AmbienteSuelo = new Color(0.16f, 0.15f, 0.14f);
        public static float IntensidadReflejos = 0.4f;

        [MenuItem("FICCT/Ambientar anochecer")]
        public static void AnochecerDesdeMenu()
        {
            var esc = SceneManager.GetActiveScene();
            AplicarAnochecer(esc, true);
            EditorSceneManager.SaveScene(esc);
        }

        /// <summary>Cielo oscuro (procedural), sol bajo y anaranjado y luz ambiente en degradado.
        /// Sin 'forzar' solo se aplica una vez (si el cielo de la escena aún no es Cielo_Anochecer).</summary>
        public static void AplicarAnochecer(Scene esc, bool forzar)
        {
            var cielo = AssetDatabase.LoadAssetAtPath<Material>(RutaCielo);
            if (!forzar && cielo != null && RenderSettings.skybox == cielo) return;
            if (cielo == null)
            {
                cielo = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(cielo, RutaCielo);
            }
            cielo.SetFloat("_SunDisk", 2f);                // alta calidad
            cielo.SetFloat("_SunSize", 0.05f);
            cielo.SetFloat("_SunSizeConvergence", 4f);
            cielo.SetFloat("_AtmosphereThickness", 1.45f);   // horizonte más anaranjado
            cielo.SetColor("_SkyTint", new Color(0.32f, 0.36f, 0.5f));
            cielo.SetColor("_GroundColor", new Color(0.1f, 0.09f, 0.09f));
            cielo.SetFloat("_Exposure", 0.42f);              // cielo oscuro
            EditorUtility.SetDirty(cielo);

            // Sol: la luz direccional de la escena (fuera de FICCT_Edificio y de Gameplay)
            var sol = esc.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true))
                .FirstOrDefault(l => l.type == LightType.Directional);
            if (sol == null)
            {
                var go = new GameObject("Sol");
                SceneManager.MoveGameObjectToScene(go, esc);
                Undo.RegisterCreatedObjectUndo(go, "Crear Sol");
                sol = go.AddComponent<Light>();
                sol.type = LightType.Directional;
                sol.shadows = LightShadows.Soft;
            }
            Undo.RecordObject(sol, "Anochecer");
            Undo.RecordObject(sol.transform, "Anochecer");
            sol.transform.rotation = Quaternion.Euler(RotacionSol);
            sol.color = ColorSol;
            sol.intensity = IntensidadSol;
            sol.colorTemperature = 6570f;
            sol.useColorTemperature = false;

            RenderSettings.skybox = cielo;
            RenderSettings.sun = sol;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbienteCielo;
            RenderSettings.ambientEquatorColor = AmbienteHorizonte;
            RenderSettings.ambientGroundColor = AmbienteSuelo;
            RenderSettings.reflectionIntensity = IntensidadReflejos;
            DynamicGI.UpdateEnvironment();
            EditorSceneManager.MarkSceneDirty(esc);
            AssetDatabase.SaveAssets();
        }

        public const string RutaPerfilPostProceso = "Assets/_Project/Settings/PostProceso_FICCT.asset";

        /// <summary>Volumen global con Bloom (para que brillen las señales y luces emisivas) y post-proceso en la cámara.</summary>
        static void AsegurarPostProceso(Transform t)
        {
            var perfil = AssetDatabase.LoadAssetAtPath<VolumeProfile>(RutaPerfilPostProceso);
            if (perfil == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Settings")) AssetDatabase.CreateFolder("Assets/_Project", "Settings");
                perfil = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(perfil, RutaPerfilPostProceso);
            }
            if (!perfil.TryGet<Bloom>(out var bloom))
            {
                bloom = perfil.Add<Bloom>(true);
                bloom.threshold.Override(1.0f);
                bloom.intensity.Override(0.8f);
                bloom.scatter.Override(0.65f);
                AssetDatabase.AddObjectToAsset(bloom, perfil);
                EditorUtility.SetDirty(perfil);
                AssetDatabase.SaveAssets();
            }
            // Rendimiento: bloom a un cuarto de resolución (suficiente para el halo de señales y luces).
            if (!bloom.downscale.overrideState || bloom.downscale.value != BloomDownscaleMode.Quarter)
            {
                bloom.downscale.Override(BloomDownscaleMode.Quarter);
                EditorUtility.SetDirty(perfil);
                AssetDatabase.SaveAssets();
            }
            var pp = t.Find("PostProceso");
            if (pp == null) pp = Hijo(t, "PostProceso").transform;
            var vol = pp.GetComponent<Volume>();
            if (vol == null) vol = pp.gameObject.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = perfil;

            var cam = t.Find("Jugador/Camara");
            var c = cam != null ? cam.GetComponent<Camera>() : null;
            if (c != null)
            {
                var datos = c.GetUniversalAdditionalCameraData();
                datos.renderPostProcessing = true;
                EditorUtility.SetDirty(datos);
            }
        }

        static GameObject Hijo(Transform padre, string nombre)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            Undo.RegisterCreatedObjectUndo(go, "Crear " + nombre);
            return go;
        }

        static void CrearJugador(Transform padre)
        {
            var j = Hijo(padre, "Jugador");
            j.tag = "Player";
            j.transform.SetPositionAndRotation(new Vector3(SpawnX, FICCTBuilder.ElevacionPB + 0.02f, SpawnZ), Quaternion.Euler(0f, SpawnYaw, 0f));

            var cc = j.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.4f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;

            var camGo = new GameObject("Camara");
            camGo.transform.SetParent(j.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.68f, 0f);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.fieldOfView = 70f;
            camGo.AddComponent<AudioListener>();

            var fps = j.AddComponent<JugadorFPS>();
            fps.camara = camGo.transform;
            j.AddComponent<InteractorJugador>();
            j.AddComponent<HUDJugador>();
        }

        public static void AsegurarEnBuildSettings(string ruta)
        {
            var lista = EditorBuildSettings.scenes.Where(s => s.path != ruta).ToList();
            lista.Insert(0, new EditorBuildSettingsScene(ruta, true));
            EditorBuildSettings.scenes = lista.ToArray();
        }
    }
}
