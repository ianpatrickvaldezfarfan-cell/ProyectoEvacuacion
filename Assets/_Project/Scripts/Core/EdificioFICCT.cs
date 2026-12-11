using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FICCT.Core
{
    /// <summary>
    /// Acceso en tiempo de ejecución al edificio generado por FICCTBuilder, SIEMPRE por nombre.
    /// El edificio ("FICCT_Edificio") se regenera desde el editor; el gameplay nunca guarda referencias
    /// del Inspector a objetos de dentro de él, sino que los busca aquí:
    ///   EdificioFICCT.BuscarSala("P2_Aula_23")          → Transform de la sala
    ///   EdificioFICCT.Destinos("P2_Aula_23")            → Transform[] de sus "Destinos"
    ///   EdificioFICCT.DestinoAleatorio("PuntoEncuentro")
    ///   EdificioFICCT.SalasConPrefijo("P4_Lab_")
    /// Una "sala" es cualquier objeto que tenga un hijo llamado "Destinos" (incluye PuntoEncuentro y las salidas).
    /// </summary>
    public static class EdificioFICCT
    {
        public const string NombreRaiz = "FICCT_Edificio";
        public const string SalaPuntoEncuentro = "PuntoEncuentro";
        public const string SalidaPrincipal = "Salida_Principal";
        public const string SalidaEmergencia = "Salida_Emergencia";
        /// <summary>Galería abierta de la PB hacia el estacionamiento (entre los pilotes).</summary>
        public const string SalidaLateral = "Salida_Lateral";
        /// <summary>Todas las salidas del edificio (salas bajo "Salidas" con destinos y "Umbral_Puerta").</summary>
        public static readonly string[] Salidas = { SalidaPrincipal, SalidaLateral, SalidaEmergencia };

        /// <summary>Nombre legible de una salida ("la salida principal"...).</summary>
        /// <summary>Nombre para títulos y la pantalla de resultados.</summary>
        public static string TituloSalida(string salida) =>
            salida == SalidaPrincipal ? "Salida principal" :
            salida == SalidaEmergencia ? "Salida de emergencia (fondo)" :
            salida == SalidaLateral ? "Salida lateral (galería)" : salida;

        /// <summary>La salida cuyos puntos de llegada (afuera) están más cerca de 'p' (null si no hay edificio).</summary>
        public static string SalidaMasCercana(Vector3 p)
        {
            string mejor = null;
            float min = float.PositiveInfinity;
            foreach (var s in Salidas)
                foreach (var d in Destinos(s))
                {
                    var v = d.position - p; v.y = 0f;
                    if (v.sqrMagnitude < min) { min = v.sqrMagnitude; mejor = s; }
                }
            return mejor;
        }

        public static string NombreSalida(string salida) =>
            salida == SalidaPrincipal ? "la salida principal" :
            salida == SalidaEmergencia ? "la salida de emergencia" :
            salida == SalidaLateral ? "la salida lateral (galería)" : salida;

        static Transform _raiz;
        static Dictionary<string, Transform> _salas;

        public static Transform Raiz
        {
            get
            {
                if (_raiz == null)
                {
                    _salas = null;
                    var go = GameObject.Find(NombreRaiz);
                    _raiz = go != null ? go.transform : null;
                }
                return _raiz;
            }
        }

        public static bool Disponible => Raiz != null;

        /// <summary>Olvida la caché (p.ej. tras regenerar o cambiar de escena).</summary>
        public static void Reiniciar() { _raiz = null; _salas = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void AlCargar()
        {
            Reiniciar();
            SceneManager.sceneLoaded -= AlCargarEscena;
            SceneManager.sceneLoaded += AlCargarEscena;
        }

        static void AlCargarEscena(Scene s, LoadSceneMode m) => Reiniciar();

        static Dictionary<string, Transform> Salas
        {
            get
            {
                if (Raiz == null) return new Dictionary<string, Transform>();
                if (_salas == null)
                {
                    _salas = new Dictionary<string, Transform>();
                    foreach (var t in _raiz.GetComponentsInChildren<Transform>(true))
                        if (t.name == "Destinos" && t.parent != null && !_salas.ContainsKey(t.parent.name))
                            _salas.Add(t.parent.name, t.parent);
                }
                return _salas;
            }
        }

        public static IEnumerable<string> NombresSalas => Salas.Keys;

        public static Transform BuscarSala(string nombre)
        {
            if (Salas.TryGetValue(nombre, out var t) && t != null) return t;
            if (t == null && _salas != null && _salas.ContainsKey(nombre)) Reiniciar();
            return null;
        }

        public static Transform[] Destinos(string sala)
        {
            var s = BuscarSala(sala);
            var d = s != null ? s.Find("Destinos") : null;
            if (d == null) return System.Array.Empty<Transform>();
            var r = new Transform[d.childCount];
            for (int i = 0; i < r.Length; i++) r[i] = d.GetChild(i);
            return r;
        }

        public static Transform DestinoAleatorio(string sala)
        {
            var d = Destinos(sala);
            return d.Length == 0 ? null : d[Random.Range(0, d.Length)];
        }

        public static List<Transform> SalasConPrefijo(string prefijo)
        {
            var r = new List<Transform>();
            foreach (var kv in Salas) if (kv.Key.StartsWith(prefijo) && kv.Value != null) r.Add(kv.Value);
            return r;
        }

        /// <summary>Todos los objetos del edificio cuyo nombre empieza por 'prefijo' (p.ej. "Puerta_", "Senal_Salida").</summary>
        public static List<Transform> BuscarPorPrefijo(string prefijo)
        {
            var r = new List<Transform>();
            if (Raiz == null) return r;
            foreach (var t in _raiz.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(prefijo)) r.Add(t);
            return r;
        }

        /// <summary>Volumen de la zona marcada del punto de encuentro (alto fijo para incluir a una persona de pie).</summary>
        public static bool TryZonaPuntoEncuentro(out Bounds zona, float alto = 4f)
        {
            zona = default;
            var pe = BuscarSala(SalaPuntoEncuentro);
            var marca = pe != null ? pe.Find("Zona_Marcada") : null;
            var rend = marca != null ? marca.GetComponent<Renderer>() : null;
            if (rend == null) return false;
            var b = rend.bounds;
            zona = new Bounds(new Vector3(b.center.x, b.min.y + alto / 2f - 0.5f, b.center.z), new Vector3(b.size.x, alto, b.size.z));
            return true;
        }

        /// <summary>Huella del edificio (la plataforma de la PB, "Plataforma_PB"): sirve para saber si alguien ya salió.</summary>
        public static bool TryHuellaEdificio(out Bounds huella)
        {
            huella = default;
            var lista = BuscarPorPrefijo("Plataforma_PB");
            var rend = lista.Count > 0 ? lista[0].GetComponent<Renderer>() : null;
            if (rend == null) return false;
            huella = rend.bounds;
            return true;
        }

        /// <summary>Prefijo de piso de una sala ("PB", "P1"... "P4"); null si no es de un piso (salidas, punto de encuentro).</summary>
        public static string PisoDeSala(string sala)
        {
            int i = sala != null ? sala.IndexOf('_') : -1;
            if (i <= 0) return null;
            var p = sala.Substring(0, i);
            return p == "PB" || (p.Length == 2 && p[0] == 'P' && char.IsDigit(p[1])) ? p : null;
        }
    }
}
