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

        // Punto de aparición del jugador: hall de entrada de la PB, mirando hacia escaleras/ascensores.
        public static float SpawnX = 14f;
        public static float SpawnZ = 5f;
        public static float SpawnYaw = -90f;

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
            if (t.Find("Senalizacion") == null) Hijo(t, "Senalizacion").AddComponent<SistemaSenalizacion>();
            if (t.Find("Iluminacion") == null) Hijo(t, "Iluminacion").AddComponent<SistemaIluminacion>();
            AsegurarPostProceso(t);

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

            AsegurarEnBuildSettings(FICCTBuilder.RutaEscena);
            EditorSceneManager.MarkSceneDirty(esc);
            return raiz;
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
