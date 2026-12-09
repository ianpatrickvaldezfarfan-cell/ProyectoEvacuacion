// FICCTBuilder (parte): marcado de geometría estática para el static batching.
//
// El edificio tiene ~4000 renderers sueltos; con "Static Batching" activo en Player Settings, Unity los combina por
// material al cargar la escena y las pasadas de color y de sombras emiten muchas menos llamadas de dibujo.
// Se marca TODO lo que no se mueve en juego. Quedan fuera (se mueven u ocultan en tiempo de ejecución):
//   - puertas: el pivote que tiene una "Hoja" (PuertaInteractiva lo gira),
//   - pulsadores de alarma: los que tienen "Palanca" (se baja al activarlos),
//   - extintores de pared: los que tienen "Cuerpo" (el jugador los recoge),
//   - textos TextMeshPro (su malla se genera en tiempo de ejecución).
// Además, las piezas pequeñas (< 50 cm en todas sus medidas) dejan de proyectar sombra: casi no se nota y ahorra casters.
//
// Occlusion culling (Umbra): lo estático es "Occludee Static" y las piezas grandes y opacas (muros, losas, tabiques;
// no el vidrio) además "Occluder Static". HornearOclusion() lo calcula tras el NavMesh: desde un pasillo ya no se
// dibujan las aulas de detrás de los muros ni los otros pisos.
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace FICCT.EditorTools
{
    public static partial class FICCTBuilder
    {
        public static int RenderersEstaticos { get; private set; }
        public static int RenderersMoviles { get; private set; }
        public static int RenderersSinSombraPequenos { get; private set; }
        public static int Ocultadores { get; private set; }
        public static bool OclusionHorneada { get; private set; }

        /// <summary>Medida mínima (la mayor de las tres) para que una pieza opaca tape a otras en el occlusion culling.</summary>
        const float TamMinOcultador = 1.5f;

        /// <summary>Piezas con todas sus medidas por debajo de esto no proyectan sombra (patas, monitores, pomos...).</summary>
        const float TamMinSombra = 0.5f;

        static void MarcarEstaticos(Transform raiz)
        {
            var moviles = new HashSet<Transform>();
            foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
            {
                if (t.Find("Hoja") == null && t.Find("Palanca") == null && t.Find("Cuerpo") == null) continue;
                foreach (var h in t.GetComponentsInChildren<Transform>(true)) moviles.Add(h);
            }

            RenderersEstaticos = RenderersMoviles = RenderersSinSombraPequenos = Ocultadores = 0;
            foreach (var r in raiz.GetComponentsInChildren<MeshRenderer>(true))
            {
                var go = r.gameObject;
                // Rendimiento: la sombra del sol de una pieza pequeña apenas se ve y cuesta igual en el mapa de sombras.
                var tam = r.bounds.size;
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On && Mathf.Max(tam.x, Mathf.Max(tam.y, tam.z)) < TamMinSombra)
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    RenderersSinSombraPequenos++;
                }
                var flags = GameObjectUtility.GetStaticEditorFlags(go);
                if (moviles.Contains(go.transform) || r.GetComponent<TMP_Text>() != null)
                {
                    flags &= ~(StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                    RenderersMoviles++;
                }
                else
                {
                    flags |= StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
                    RenderersEstaticos++;
                    var mat = r.sharedMaterial;
                    bool vidrio = mat != null && (mat.name.Contains("Vidrio") || mat.renderQueue >= 2450);
                    if (!vidrio && Mathf.Max(tam.x, Mathf.Max(tam.y, tam.z)) >= TamMinOcultador)
                    {
                        flags |= StaticEditorFlags.OccluderStatic;
                        Ocultadores++;
                    }
                    else flags &= ~StaticEditorFlags.OccluderStatic;
                }
                GameObjectUtility.SetStaticEditorFlags(go, flags);
            }
        }

        static void HornearOclusion()
        {
            StaticOcclusionCulling.smallestOccluder = 2f;
            StaticOcclusionCulling.smallestHole = 0.25f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            OclusionHorneada = StaticOcclusionCulling.Compute();
            if (!OclusionHorneada) Debug.LogWarning("[FICCT] No se pudo hornear el occlusion culling.");
        }
    }
}
