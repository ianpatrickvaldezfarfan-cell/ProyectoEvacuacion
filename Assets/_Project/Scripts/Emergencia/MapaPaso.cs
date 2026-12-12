using System.Collections.Generic;
using FICCT.Core;
using UnityEngine;
using UnityEngine.AI;

namespace FICCT.Emergencia
{
    /// <summary>
    /// Plano de paso de un piso: cuadrícula de 20 cm con lo transitable del NavMesh antes del incendio. GestorFuego la usa
    /// antes de encender cada fuego para saber si, ya crecido y junto con los demás, dejaría a alguien sin salida
    /// (p. ej. dos fuegos en paredes opuestas de un pasillo). Se calcula al cargar la escena, sin fuegos.
    /// </summary>
    public class MapaPaso
    {
        const float Lado = 0.2f;
        /// <summary>Radio que quita del paso un fuego grande: recorte del NavMesh + radio de una persona + holgura.</summary>
        public const float RadioFuego = 1.3f + 0.28f + 0.1f;

        readonly float _x0, _z0, _y;
        readonly int _nx, _nz, _salida = -1;
        readonly bool[] _libre;
        readonly List<int> _puestos = new List<int>(); // Destinos del piso
        readonly bool[] _antes, _despues, _tapado;
        readonly Queue<int> _cola = new Queue<int>();

        public bool Valido => _salida >= 0;

        public MapaPaso(string piso)
        {
            var b = new Bounds();
            bool hay = false;
            var destinos = new List<Vector3>();
            foreach (var sala in EdificioFICCT.SalasConPrefijo(piso + "_"))
            {
                if (sala.name.Contains("Balcon")) continue;
                foreach (var d in EdificioFICCT.Destinos(sala.name))
                    if (NavMesh.SamplePosition(d.position, out var h, 1f, NavMesh.AllAreas)) destinos.Add(h.position);
                var lim = sala.Find("Limites");
                if (lim == null) continue;
                var bl = new Bounds(lim.position, lim.lossyScale);
                if (!hay) { b = bl; hay = true; } else b.Encapsulate(bl);
            }
            if (!hay || destinos.Count == 0) return;
            _x0 = b.min.x; _z0 = b.min.z; _y = destinos[0].y;
            _nx = Mathf.CeilToInt(b.size.x / Lado) + 1;
            _nz = Mathf.CeilToInt(b.size.z / Lado) + 1;
            _libre = new bool[_nx * _nz];
            _antes = new bool[_libre.Length]; _despues = new bool[_libre.Length]; _tapado = new bool[_libre.Length];
            for (int i = 0; i < _libre.Length; i++)
            {
                var p = Punto(i);
                _libre[i] = NavMesh.SamplePosition(p, out var h, 0.3f, NavMesh.AllAreas)
                            && Mathf.Abs(h.position.x - p.x) < 0.05f && Mathf.Abs(h.position.z - p.z) < 0.05f;
            }

            // Por dónde se sale del piso: el último punto de la ruta a la calle que sigue en este piso (la escalera).
            var ruta = new NavMeshPath();
            foreach (var s in EdificioFICCT.Salidas)
            {
                var ds = EdificioFICCT.Destinos(s);
                if (ds.Length == 0 || !NavMesh.SamplePosition(ds[0].position, out var m, 2f, NavMesh.AllAreas)) continue;
                foreach (var d in destinos)
                {
                    if (!NavMesh.CalculatePath(d, m.position, NavMesh.AllAreas, ruta) || ruta.status != NavMeshPathStatus.PathComplete) continue;
                    foreach (var c in ruta.corners)
                    {
                        int k = Casilla(c);
                        if (k < 0) break;
                        _salida = k;
                    }
                    break;
                }
                if (_salida >= 0) break;
            }
            foreach (var d in destinos)
            {
                int k = Casilla(d);
                if (k >= 0) _puestos.Add(k);
            }
        }

        Vector3 Punto(int i) => new Vector3(_x0 + (i % _nx) * Lado, _y, _z0 + (i / _nx) * Lado);

        /// <summary>Casilla transitable más cercana (a menos de 80 cm) o -1.</summary>
        int Casilla(Vector3 p)
        {
            if (_libre == null || Mathf.Abs(p.y - _y) > 0.5f) return -1;
            int cx = Mathf.RoundToInt((p.x - _x0) / Lado), cz = Mathf.RoundToInt((p.z - _z0) / Lado);
            int mejor = -1, mejorD = int.MaxValue;
            for (int dz = -4; dz <= 4; dz++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int x = cx + dx, z = cz + dz, d = dx * dx + dz * dz;
                    if (x < 0 || z < 0 || x >= _nx || z >= _nz || d >= mejorD || !_libre[z * _nx + x]) continue;
                    mejorD = d;
                    mejor = z * _nx + x;
                }
            return mejor;
        }

        /// <summary>
        /// ¿Un fuego en 'nuevo', sumado a 'fuegos' (todos ya crecidos), dejaría sin salida algún Destino del piso o a alguna
        /// de las 'personas' que ahora sí puede salir? No cuenta lo que queda dentro del propio fuego.
        /// </summary>
        public bool Encierra(Vector3 nuevo, List<Vector3> fuegos, List<Vector3> personas)
        {
            if (!Valido || Mathf.Abs(nuevo.y - _y) > 1.5f) return false;
            System.Array.Clear(_tapado, 0, _tapado.Length);
            foreach (var f in fuegos) Tapar(f);
            Recorrer(_antes);
            Tapar(nuevo);
            Recorrer(_despues);
            foreach (int k in _puestos)
                if (Aislada(k)) return true;
            foreach (var p in personas)
            {
                int k = Casilla(p);
                if (k >= 0 && Aislada(k)) return true;
            }
            return false;
        }

        bool Aislada(int k) => _antes[k] && !_despues[k] && !_tapado[k];

        void Tapar(Vector3 f)
        {
            if (Mathf.Abs(f.y - _y) > 1.5f) return;
            int r = Mathf.CeilToInt(RadioFuego / Lado);
            int cx = Mathf.RoundToInt((f.x - _x0) / Lado), cz = Mathf.RoundToInt((f.z - _z0) / Lado);
            for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(_nz - 1, cz + r); z++)
                for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(_nx - 1, cx + r); x++)
                {
                    float dx = _x0 + x * Lado - f.x, dz = _z0 + z * Lado - f.z;
                    if (dx * dx + dz * dz < RadioFuego * RadioFuego) _tapado[z * _nx + x] = true;
                }
        }

        /// <summary>Marca todo lo que llega a la salida del piso sin pasar por un fuego.</summary>
        void Recorrer(bool[] visto)
        {
            System.Array.Clear(visto, 0, visto.Length);
            _cola.Clear();
            visto[_salida] = true;
            _cola.Enqueue(_salida);
            while (_cola.Count > 0)
            {
                int k = _cola.Dequeue(), x = k % _nx, z = k / _nx;
                if (x > 0) Probar(k - 1);
                if (x < _nx - 1) Probar(k + 1);
                if (z > 0) Probar(k - _nx);
                if (z < _nz - 1) Probar(k + _nx);
            }
            void Probar(int v)
            {
                if (visto[v] || !_libre[v] || _tapado[v]) return;
                visto[v] = true;
                _cola.Enqueue(v);
            }
        }
    }
}
