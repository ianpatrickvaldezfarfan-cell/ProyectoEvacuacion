using UnityEngine;

namespace FICCT.Alarma
{
    /// <summary>
    /// Oclusión simple de sonido compartida por las sirenas y las voces: cuenta los colisores sólidos (paredes, losas,
    /// puertas cerradas...) que corta el segmento fuente → oyente. Con 1 o más obstáculos baja el volumen y cierra un
    /// pasa-bajos (valores por defecto en SirenaAlarma / VozAyuda).
    /// </summary>
    public static class OclusionAudio
    {
        /// <summary>Obstáculos entre 'desde' y el oyente (máx. 3), sin contar al propio emisor ni al jugador.</summary>
        public static int Contar(Vector3 desde, Transform oyente, Transform propio, RaycastHit[] buffer, LayerMask capas)
        {
            Vector3 d = oyente.position - desde;
            float dist = d.magnitude;
            if (dist < 0.01f) return 0;
            int n = Physics.RaycastNonAlloc(desde, d / dist, buffer, dist, capas, QueryTriggerInteraction.Ignore);
            Transform raizOyente = oyente.root;
            int c = 0;
            for (int i = 0; i < n; i++)
            {
                var col = buffer[i].collider;
                if (col.transform.IsChildOf(raizOyente) || (propio != null && col.transform.IsChildOf(propio))) continue;
                c++;
            }
            return Mathf.Min(c, 3);
        }
    }
}
