using System;
using System.Collections.Generic;
using FICCT.Core;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace FICCT.NPC
{
    /// <summary>
    /// Crea a las personas del simulacro al iniciar Play, a partir de una lista (sala, rol, cantidad).
    /// Las salas y sus "Destinos" se buscan por nombre en FICCT_Edificio, así que regenerar el edificio
    /// no rompe nada mientras los nombres se mantengan. Va bajo "Gameplay/NPCs".
    /// </summary>
    public class GestorNPCs : MonoBehaviour
    {
        [Serializable]
        public class GrupoNPC
        {
            public string sala;
            public RolNPC rol = RolNPC.Normal;
            [Min(1)] public int cantidad = 1;
            public GrupoNPC() { }
            public GrupoNPC(string sala, int cantidad = 1, RolNPC rol = RolNPC.Normal) { this.sala = sala; this.cantidad = cantidad; this.rol = rol; }
        }

        [Tooltip("Dónde aparece cada persona al empezar. 'sala' es el nombre exacto en FICCT_Edificio (ej. P2_Aula_23).")]
        public List<GrupoNPC> grupos = GruposPorDefecto();

        [Header("Variedad")]
        [Tooltip("0 = aleatorio en cada partida")] public int semilla = 0;
        public Vector2 velocidadRutina = new Vector2(1.1f, 1.5f);
        public Vector2 velocidadEvacuacion = new Vector2(1.4f, 3.0f);
        public Vector2 retrasoReaccion = new Vector2(0.5f, 7f);
        [Range(0, 1)] public float probRutaCorta = 0.7f;
        public float velocidadSiguiendo = 3.6f;

        [Header("Salida preferida de cada persona (se reparte en estas proporciones)")]
        [Min(0)] public float preferenciaPrincipal = 0.40f;
        [Min(0)] public float preferenciaLateral = 0.35f;
        [Min(0)] public float preferenciaEmergencia = 0.25f;
        [Tooltip("Fracción de personas cuya preferencia se sortea al azar (con los mismos pesos) en vez de seguir el reparto exacto")]
        [Range(0, 1)] public float azarPreferencia = 0.15f;
        public float velocidadSiguiendoHerido = 2.4f;

        [Header("Marcadores (TextMeshPro con depth test)")]
        [Tooltip("Fuente TMP; si falta se usa la de TMP Settings")] public TMP_FontAsset fuenteIndicador;
        [Tooltip("Material con el shader TMP_SDF-URP Unlit (ZTest LEqual). Si falta se crea uno en tiempo de ejecución.")]
        public Material materialIndicador;
        public float distanciaIndicador = 12f;

        public List<PersonaNPC> Personas { get; } = new List<PersonaNPC>();

        static readonly Color[] Ropa =
        {
            new Color(0.80f, 0.15f, 0.15f), new Color(0.15f, 0.35f, 0.80f), new Color(0.15f, 0.60f, 0.25f),
            new Color(0.95f, 0.75f, 0.10f), new Color(0.55f, 0.20f, 0.65f), new Color(0.95f, 0.50f, 0.10f),
            new Color(0.10f, 0.65f, 0.70f), new Color(0.90f, 0.90f, 0.90f), new Color(0.25f, 0.25f, 0.28f),
            new Color(0.85f, 0.40f, 0.60f), new Color(0.45f, 0.30f, 0.15f), new Color(0.50f, 0.75f, 0.95f),
            new Color(0.60f, 0.80f, 0.20f), new Color(0.70f, 0.10f, 0.35f),
        };
        static readonly Color[] Piel =
        {
            new Color(0.96f, 0.80f, 0.69f), new Color(0.87f, 0.67f, 0.51f), new Color(0.76f, 0.57f, 0.42f),
            new Color(0.58f, 0.40f, 0.28f), new Color(0.40f, 0.27f, 0.18f),
        };
        static readonly Color[] Pantalon =
        {
            new Color(0.12f, 0.16f, 0.30f), new Color(0.18f, 0.18f, 0.18f), new Color(0.35f, 0.30f, 0.22f),
            new Color(0.30f, 0.35f, 0.45f), new Color(0.08f, 0.08f, 0.10f),
        };

        static Material _material;

        public static List<GrupoNPC> GruposPorDefecto() => new List<GrupoNPC>
        {
            // PB
            new GrupoNPC("PB_Biblioteca", 3), new GrupoNPC("PB_Hall_Entrada"), new GrupoNPC("PB_Centro_Sistemas"),
            new GrupoNPC("PB_Tienda"), new GrupoNPC("PB_Centro_Redes"), new GrupoNPC("PB_Oficina_Atencion"),
            new GrupoNPC("PB_Sala_Docentes"),
            // P1
            new GrupoNPC("P1_Aula_11"), new GrupoNPC("P1_Aula_13"), new GrupoNPC("P1_Aula_12"), new GrupoNPC("P1_Aula_16"),
            new GrupoNPC("P1_CPD"), new GrupoNPC("P1_UAGD"), new GrupoNPC("P1_Sala_Descanso"),
            // P2
            new GrupoNPC("P2_Aula_21"), new GrupoNPC("P2_Aula_22"), new GrupoNPC("P2_Aula_24"), new GrupoNPC("P2_Aula_26"),
            new GrupoNPC("P2_Direccion_Carrera"), new GrupoNPC("P2_Sala_Descanso"),
            // P3
            new GrupoNPC("P3_Aula_31"), new GrupoNPC("P3_Aula_33"), new GrupoNPC("P3_Aula_35"), new GrupoNPC("P3_Aula_36"),
            new GrupoNPC("P3_Aula_37"), new GrupoNPC("P3_Decanato"),
            // P4
            new GrupoNPC("P4_Lab_41"), new GrupoNPC("P4_Lab_43"), new GrupoNPC("P4_Lab_45"), new GrupoNPC("P4_Lab_46"),
            new GrupoNPC("P4_Auditorio", 2),
            // Desorientado
            new GrupoNPC("P2_Aula_25", 1, RolNPC.Desorientado),
            // Atrapadas / heridas
            new GrupoNPC("P3_Bano_Hombres", 1, RolNPC.Atrapado),
            new GrupoNPC("P4_Lab_44", 1, RolNPC.Atrapado),
            new GrupoNPC("PB_Biblioteca", 1, RolNPC.Atrapado),
        };

        // Iteraciones de búsqueda de rutas por frame (Unity usa 100): una ruta del P4 al exterior recorre miles de polígonos
        // y, con ~40 personas pidiendo ruta a la vez al sonar la alarma, la cola tardaba demasiado.
        const int IteracionesRutaPorFrame = 6000;

        void Start()
        {
            NavMesh.pathfindingIterationsPerFrame = Mathf.Max(NavMesh.pathfindingIterationsPerFrame, IteracionesRutaPorFrame);
            if (!EdificioFICCT.Disponible)
            {
                Debug.LogWarning("[GestorNPCs] No se encontró " + EdificioFICCT.NombreRaiz + "; no se crean personas.", this);
                return;
            }
            if (semilla != 0) Random.InitState(semilla);
            AgregarObstaculoAlJugador();

            int indice = 0;
            foreach (var g in grupos)
            {
                if (g == null || string.IsNullOrEmpty(g.sala)) continue;
                var destinos = new List<Transform>(EdificioFICCT.Destinos(g.sala));
                if (destinos.Count == 0)
                {
                    Debug.LogWarning($"[GestorNPCs] La sala '{g.sala}' no existe o no tiene Destinos.", this);
                    continue;
                }
                for (int i = 0; i < g.cantidad; i++)
                {
                    // Destinos distintos dentro del grupo mientras alcancen.
                    if (destinos.Count == 0) destinos.AddRange(EdificioFICCT.Destinos(g.sala));
                    int k = Random.Range(0, destinos.Count);
                    var d = destinos[k];
                    destinos.RemoveAt(k);
                    var p = Crear(++indice, g, d.position);
                    if (p != null) Personas.Add(p);
                }
            }
            AsignarSalidasPreferidas();
            Debug.Log($"[GestorNPCs] {Personas.Count} personas creadas.");
        }

        /// <summary>
        /// Cada persona tiene una salida "de siempre": se reparten según las proporciones (principal / lateral de la galería /
        /// emergencia del fondo) entre las personas mezcladas al azar, y a una fracción se le sortea con los mismos pesos.
        /// </summary>
        void AsignarSalidasPreferidas()
        {
            var salidas = new[] { EdificioFICCT.SalidaPrincipal, EdificioFICCT.SalidaLateral, EdificioFICCT.SalidaEmergencia };
            var pesos = new[] { preferenciaPrincipal, preferenciaLateral, preferenciaEmergencia };
            float total = pesos[0] + pesos[1] + pesos[2];
            if (total <= 0f) return;
            var gente = Personas.FindAll(p => p.rol == RolNPC.Normal);
            int n = gente.Count;
            // Cupos por el método del mayor resto
            var cupos = new int[3];
            var restos = new float[3];
            int asignados = 0;
            for (int i = 0; i < 3; i++)
            {
                float exacto = n * pesos[i] / total;
                cupos[i] = Mathf.FloorToInt(exacto);
                restos[i] = exacto - cupos[i];
                asignados += cupos[i];
            }
            for (; asignados < n; asignados++)
            {
                int k = 0;
                for (int i = 1; i < 3; i++) if (restos[i] > restos[k]) k = i;
                cupos[k]++; restos[k] = -1f;
            }
            var lista = new List<string>(n);
            for (int i = 0; i < 3; i++) for (int c = 0; c < cupos[i]; c++) lista.Add(salidas[i]);
            for (int i = lista.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (lista[i], lista[j]) = (lista[j], lista[i]); }
            for (int i = 0; i < n; i++)
            {
                string s = lista[i];
                if (Random.value < azarPreferencia)
                {
                    float r = Random.value * total;
                    s = r < pesos[0] ? salidas[0] : r < pesos[0] + pesos[1] ? salidas[1] : salidas[2];
                }
                gente[i].SalidaPreferida = s;
            }
        }

        PersonaNPC Crear(int indice, GrupoNPC g, Vector3 posicion)
        {
            if (!NavMesh.SamplePosition(posicion, out var hit, 1.5f, NavMesh.AllAreas))
            {
                Debug.LogWarning($"[GestorNPCs] Destino fuera del NavMesh en {g.sala} ({posicion}).", this);
                return null;
            }

            string sufijo = g.rol == RolNPC.Normal ? "" : "_" + g.rol;
            var go = new GameObject($"NPC_{indice:00}_{g.sala}{sufijo}");
            go.transform.SetParent(transform, false);
            // La posición se fija ANTES de agregar el NavMeshAgent (si no, no encuentra el NavMesh).
            go.transform.SetPositionAndRotation(hit.position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

            var col = go.AddComponent<CapsuleCollider>();
            col.isTrigger = true; // para que la mira del jugador lo detecte (E) sin bloquear el paso
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            col.radius = 0.3f;

            var obs = go.AddComponent<NavMeshObstacle>(); // se usa solo cuando está tumbado
            obs.carving = false;
            obs.enabled = false;

            CrearCuerpo(go.transform, g.rol);
            CrearIndicador(go.transform, g.rol == RolNPC.Atrapado);

            var ag = go.AddComponent<NavMeshAgent>();
            ag.radius = 0.28f;
            ag.height = 1.75f;
            ag.baseOffset = 0f;
            ag.acceleration = 8f;
            ag.angularSpeed = 400f;
            ag.stoppingDistance = 0.3f;
            ag.autoBraking = true;
            ag.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            ag.avoidancePriority = Random.Range(30, 70);

            var npc = go.AddComponent<PersonaNPC>();
            npc.rol = g.rol;
            npc.salaInicial = g.sala;
            npc.velocidadRutina = Random.Range(velocidadRutina.x, velocidadRutina.y);
            npc.velocidadEvacuacion = Random.Range(velocidadEvacuacion.x, velocidadEvacuacion.y);
            npc.retrasoReaccion = Random.Range(retrasoReaccion.x, retrasoReaccion.y);
            npc.probRutaCorta = probRutaCorta;
            npc.velocidadSiguiendo = g.rol == RolNPC.Atrapado ? velocidadSiguiendoHerido : velocidadSiguiendo;
            npc.distanciaIndicador = distanciaIndicador;
            if (g.rol == RolNPC.Atrapado)
            {
                // Voz 3D "¡Ayuda!" a la altura de la cabeza (tumbada, la cabeza queda hacia +Z).
                var voz = new GameObject("Voz", typeof(AudioSource), typeof(AudioLowPassFilter));
                voz.transform.SetParent(go.transform, false);
                voz.transform.localPosition = new Vector3(0f, 0.35f, 1.5f);
                voz.AddComponent<VozAyuda>();
            }
            return npc;
        }

        // ------------------------------------------------------------------ Cuerpo con primitivas

        void CrearCuerpo(Transform raiz, RolNPC rol)
        {
            var modelo = new GameObject("Modelo").transform;
            modelo.SetParent(raiz, false);

            var ropa = Ropa[Random.Range(0, Ropa.Length)];
            var piel = Piel[Random.Range(0, Piel.Length)];
            var pant = Pantalon[Random.Range(0, Pantalon.Length)];
            float escala = Random.Range(0.92f, 1.06f);
            modelo.localScale = Vector3.one * escala;

            Parte(PrimitiveType.Cube, "Piernas", modelo, new Vector3(0f, 0.38f, 0f), new Vector3(0.34f, 0.76f, 0.22f), pant);
            Parte(PrimitiveType.Capsule, "Cuerpo", modelo, new Vector3(0f, 1.1f, 0f), new Vector3(0.48f, 0.4f, 0.3f), ropa);
            Parte(PrimitiveType.Sphere, "Cabeza", modelo, new Vector3(0f, 1.6f, 0f), new Vector3(0.25f, 0.27f, 0.25f), piel);
            // "Visor": marca la dirección en la que mira (ojos/frente).
            Parte(PrimitiveType.Cube, "Visor", modelo, new Vector3(0f, 1.63f, 0.115f), new Vector3(0.16f, 0.05f, 0.04f), new Color(0.08f, 0.08f, 0.1f));
        }

        void Parte(PrimitiveType tipo, string nombre, Transform padre, Vector3 pos, Vector3 escala, Color color)
        {
            var go = GameObject.CreatePrimitive(tipo);
            go.name = nombre;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(padre, false);
            go.transform.localPosition = pos;
            go.transform.localScale = escala;
            var r = go.GetComponent<MeshRenderer>();
            // Un material compartido por color (sin MaterialPropertyBlock) para que el SRP Batcher agrupe los NPCs.
            r.sharedMaterial = MaterialColor(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        static readonly Dictionary<Color, Material> _porColor = new Dictionary<Color, Material>();

        static Material MaterialColor(Color color)
        {
            if (_porColor.TryGetValue(color, out var m) && m != null) return m;
            m = new Material(Material) { name = "NPC_" + ColorUtility.ToHtmlStringRGB(color) };
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            _porColor[color] = m;
            return m;
        }

        static Material Material
        {
            get
            {
                if (_material != null) return _material;
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Standard");
                _material = new Material(sh) { name = "NPC_Runtime" };
                if (_material.HasProperty("_Smoothness")) _material.SetFloat("_Smoothness", 0.25f);
                return _material;
            }
        }

        void CrearIndicador(Transform raiz, bool conBaliza)
        {
            var ind = new GameObject("Indicador");
            ind.transform.SetParent(raiz, false);
            ind.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            // TextMeshPro 3D con el material de los letreros (ZTest LEqual): ya no se ve a través de las paredes.
            var txt = new GameObject("Texto", typeof(RectTransform));
            txt.transform.SetParent(ind.transform, false);
            ((RectTransform)txt.transform).sizeDelta = new Vector2(1.5f, 0.42f);
            var tm = txt.AddComponent<TextMeshPro>();
            var fuente = fuenteIndicador != null ? fuenteIndicador : TMP_Settings.defaultFontAsset;
            if (fuente != null) tm.font = fuente;
            var mat = MaterialIndicador(fuente);
            if (mat != null) tm.fontSharedMaterial = mat;
            tm.text = "?";
            tm.alignment = TextAlignmentOptions.Center;
            tm.fontStyle = FontStyles.Bold;
            tm.textWrappingMode = TextWrappingModes.NoWrap;
            tm.enableAutoSizing = true;
            tm.fontSizeMin = 0.5f;
            tm.fontSizeMax = 8f;
            var mr = txt.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (conBaliza)
            {
                var l = new GameObject("Baliza").AddComponent<Light>();
                l.transform.SetParent(ind.transform, false);
                l.type = LightType.Point;
                l.range = 3.5f;
                l.intensity = 2f;
                l.shadows = LightShadows.None;
                l.enabled = false;
            }
            ind.SetActive(false);
        }

        Material _matIndicadorRuntime;

        Material MaterialIndicador(TMP_FontAsset fuente)
        {
            if (materialIndicador != null) return materialIndicador;
            if (_matIndicadorRuntime != null) return _matIndicadorRuntime;
            var sh = Shader.Find("TextMeshPro/SRP/TMP_SDF-URP Unlit");
            if (fuente == null || sh == null) return null;
            _matIndicadorRuntime = new Material(fuente.material) { name = "Indicador_TMP_Runtime", shader = sh };
            foreach (var p in new[] { "_OutlineColor1", "_OutlineColor2", "_OutlineColor3", "_UnderlayColor" })
                if (_matIndicadorRuntime.HasProperty(p)) _matIndicadorRuntime.SetColor(p, Color.clear);
            return _matIndicadorRuntime;
        }

        void AgregarObstaculoAlJugador()
        {
            var j = GameObject.FindGameObjectWithTag("Player");
            if (j == null || j.GetComponent<NavMeshObstacle>() != null) return;
            var o = j.AddComponent<NavMeshObstacle>();
            o.shape = NavMeshObstacleShape.Capsule;
            o.center = new Vector3(0f, 0.9f, 0f);
            o.radius = 0.35f;
            o.height = 1.8f;
            o.carving = false; // solo para que los NPCs lo esquiven
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReiniciarEstaticos() { _material = null; _porColor.Clear(); }
    }
}
