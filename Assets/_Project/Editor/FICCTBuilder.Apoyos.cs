// FICCTBuilder.Apoyos.cs — Apoyo de los objetos montados (luminarias, luces de emergencia, sirenas, pulsadores,
// extintores, señales, carteles y mapas) sobre una superficie real.
//
// Cada objeto se registra con Montar(t, dirección): "up" para lo que va en el techo; la dirección hacia el muro para
// lo que va en una pared. Al terminar de construir, ApoyarMontajes:
//   1. Pone colisores temporales a toda la geometría visible que no tenga uno (puertas, carpinterías...), para que el
//      raycast "vea" lo mismo que el jugador. Los colisores con el renderer apagado (rampas, muros invisibles) no
//      cuentan como superficie.
//   2. Para cada objeto lanza un raycast desde 30 cm delante de su cara visible hacia la superficie de apoyo y lo
//      desplaza para que su cara trasera (la de sus límites) quede a 2 mm de ella. Las señales colgantes no se
//      mueven: se les agregan dos varillas hasta el techo.
//   3. Valida: avisa en consola de cualquier objeto que quede a más de 5 cm de una superficie (o sin ninguna detrás).
//   4. Quita los colisores temporales.

using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace FICCT.EditorTools
{
    public static partial class FICCTBuilder
    {
        /// <summary>Distancia máxima permitida entre un objeto montado y su superficie (m).</summary>
        public const float ToleranciaApoyo = 0.05f;
        /// <summary>Separación con la que se apoya (evita z-fighting entre la cara trasera y el muro).</summary>
        public const float SeparacionApoyo = 0.002f;
        const float DistanciaPrevia = 0.3f;     // el raycast empieza 30 cm delante del objeto
        const float CorreccionMaximaPermitida = 1.0f;

        struct Montaje { public Transform T; public Vector3 Dir; public bool Colgado; }
        static readonly List<Montaje> _montajes = new List<Montaje>();

        /// <summary>Resultado de la última construcción (lo usan las pruebas).</summary>
        public static readonly List<string> AvisosApoyo = new List<string>();
        public static int MontajesRevisados { get; private set; }
        public static int MontajesCorregidos { get; private set; }
        public static int MontajesColgados { get; private set; }
        public static float CorreccionMaxima { get; private set; }

        static void Montar(Transform t, Vector3 haciaSuperficie, bool colgado = false) =>
            _montajes.Add(new Montaje { T = t, Dir = haciaSuperficie.normalized, Colgado = colgado });

        static void ApoyarMontajes(Transform raiz)
        {
            AvisosApoyo.Clear();
            MontajesRevisados = MontajesCorregidos = MontajesColgados = 0;
            CorreccionMaxima = 0f;

            var temporales = new List<Collider>();
            foreach (var r in raiz.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || r.GetComponent<Collider>() != null || r.GetComponent<TMP_Text>() != null) continue;
                temporales.Add(r.gameObject.AddComponent<BoxCollider>());
            }
            var raices = new HashSet<Transform>(_montajes.Select(m => m.T));
            var ignorar = new HashSet<Collider>();
            foreach (var m in _montajes)
                foreach (var c in m.T.GetComponentsInChildren<Collider>(true)) ignorar.Add(c);
            Physics.SyncTransforms();

            try
            {
                // Padres antes que hijos (el cartel de un pulsador se ajusta después de mover el pulsador).
                foreach (var m in _montajes.OrderBy(m => Profundidad(m.T)))
                {
                    if (!Medir(m, raices, ignorar, out float hueco, out var golpe)) continue; // lo informa la validación
                    if (m.Colgado)
                    {
                        if (hueco > ToleranciaApoyo * 0.5f) { Colgar(m, raices, golpe); MontajesColgados++; }
                    }
                    else
                    {
                        float mover = hueco - SeparacionApoyo;
                        if (Mathf.Abs(mover) < 0.0005f) continue;
                        if (Mathf.Abs(mover) > CorreccionMaximaPermitida) continue;      // lo informa la validación
                        m.T.position += m.Dir * mover;
                        MontajesCorregidos++;
                        CorreccionMaxima = Mathf.Max(CorreccionMaxima, Mathf.Abs(mover));
                    }
                    Physics.SyncTransforms();
                }

                foreach (var m in _montajes)
                {
                    MontajesRevisados++;
                    if (!Medir(m, raices, ignorar, out float hueco, out _))
                        AvisosApoyo.Add($"{Ruta(m.T)}: no hay ninguna superficie hacia {Direccion(m.Dir)}");
                    else if (hueco > ToleranciaApoyo)
                        AvisosApoyo.Add($"{Ruta(m.T)}: a {hueco * 100f:0.0} cm de la superficie ({Direccion(m.Dir)})");
                    else if (hueco < -ToleranciaApoyo)
                        AvisosApoyo.Add($"{Ruta(m.T)}: hundido {-hueco * 100f:0.0} cm en la superficie ({Direccion(m.Dir)})");
                }
            }
            finally
            {
                foreach (var c in temporales) if (c != null) Object.DestroyImmediate(c);
                Physics.SyncTransforms();
            }

            // Rendimiento: lo montado queda pegado a una superficie, su sombra no se ve y solo suma casters al mapa de sombras.
            foreach (var m in _montajes)
                if (m.T != null)
                    foreach (var r in m.T.GetComponentsInChildren<Renderer>(true))
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (AvisosApoyo.Count > 0)
                Debug.LogWarning($"[FICCT] {AvisosApoyo.Count} objeto(s) montado(s) a más de {ToleranciaApoyo * 100f:0} cm de una superficie:\n  " +
                                 string.Join("\n  ", AvisosApoyo));
            Debug.Log($"[FICCT] Apoyos: {MontajesRevisados} objetos montados; {MontajesCorregidos} ajustados con raycast " +
                      $"(máx. {CorreccionMaxima * 100f:0.0} cm), {MontajesColgados} señales colgadas con varillas, " +
                      $"{AvisosApoyo.Count} fuera de tolerancia.");
        }

        /// <summary>
        /// Distancia entre la cara trasera del objeto (según sus límites) y la primera superficie visible en 'Dir'.
        /// Negativa = hundido en ella.
        /// </summary>
        static bool Medir(Montaje m, HashSet<Transform> raices, HashSet<Collider> ignorar, out float hueco, out RaycastHit golpe)
        {
            hueco = 0f;
            golpe = default;
            if (!Limites(m.T, raices, out var b)) return false;
            Vector3 d = m.Dir;
            float e = Mathf.Abs(d.x) * b.extents.x + Mathf.Abs(d.y) * b.extents.y + Mathf.Abs(d.z) * b.extents.z;
            Vector3 origen = b.center - d * (e + DistanciaPrevia);
            var hits = Physics.RaycastAll(origen, d, DistanciaPrevia + 2f * e + 3f, ~0, QueryTriggerInteraction.Ignore);
            float mejor = float.MaxValue;
            foreach (var h in hits)
            {
                // Lo que está delante del objeto no es su apoyo; los colisores sin renderer visible tampoco.
                if (ignorar.Contains(h.collider) || h.distance < DistanciaPrevia - 0.02f) continue;
                var r = h.collider.GetComponent<Renderer>();
                if (r == null || !r.enabled) continue;
                if (h.distance < mejor) { mejor = h.distance; golpe = h; }
            }
            if (mejor == float.MaxValue) return false;
            hueco = mejor - (DistanciaPrevia + 2f * e);
            return true;
        }

        static bool Limites(Transform t, HashSet<Transform> raices, out Bounds b)
        {
            b = default;
            bool hay = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || r.GetComponent<TMP_Text>() != null || DeOtroMontaje(r.transform, t, raices)) continue;
                if (!hay) { b = r.bounds; hay = true; }
                else b.Encapsulate(r.bounds);
            }
            return hay;
        }

        static bool DeOtroMontaje(Transform x, Transform t, HashSet<Transform> raices)
        {
            for (var p = x; p != null && p != t; p = p.parent)
                if (raices.Contains(p)) return true;
            return false;
        }

        /// <summary>Señal colgante: dos varillas desde el borde superior hasta el techo, con su florón.</summary>
        static void Colgar(Montaje m, HashSet<Transform> raices, RaycastHit techo)
        {
            if (!Limites(m.T, raices, out var b)) return;
            float y0 = b.max.y, y1 = techo.point.y;
            Vector3 derecha = m.T.right;
            float separacion = Mathf.Min(b.size.x, b.size.z) < 0.2f ? Mathf.Max(b.size.x, b.size.z) * 0.35f : b.extents.magnitude * 0.3f;
            for (int i = -1; i <= 1; i += 2)
            {
                Vector3 c = new Vector3(b.center.x, 0f, b.center.z) + derecha * (separacion * i);
                var v = Caja("Varilla", m.T, new Vector3(c.x, (y0 + y1) / 2f, c.z), V(0.012f, y1 - y0, 0.012f), mMetal, false);
                v.transform.rotation = m.T.rotation;
                v.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                var f = Caja("Floron", m.T, new Vector3(c.x, y1 - 0.006f, c.z), V(0.06f, 0.012f, 0.06f), mMetal, false);
                f.transform.rotation = m.T.rotation;
                f.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static int Profundidad(Transform t)
        {
            int n = 0;
            for (var p = t.parent; p != null; p = p.parent) n++;
            return n;
        }

        static string Ruta(Transform t) => (t.parent != null ? t.parent.name + "/" : "") + t.name;

        static string Direccion(Vector3 d) =>
            d.y > 0.7f ? "el techo" : d.y < -0.7f ? "el piso" : $"el muro ({d.x:+0;-0;0}, {d.z:+0;-0;0})";
    }
}
