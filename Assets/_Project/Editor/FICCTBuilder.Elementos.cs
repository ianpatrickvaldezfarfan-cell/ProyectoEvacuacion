// FICCTBuilder.Elementos.cs — Piezas reutilizables del layout v2: puertas (simples/dobles, madera/vidrio, con banderola),
// carteles de aula "236 / aula NN", portaafiches, gabinetes contra incendio, banners, barandas, árboles y faroles.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FICCT.EditorTools
{
    public static partial class FICCTBuilder
    {
        // --- Gabinete contra incendio (caja roja con vidrio + tubería roja vertical) ---
        public static float AnchoGabinete = 0.7f, AltoGabinete = 0.9f, FondoGabinete = 0.22f, AlturaGabinete = 1.35f;

        /// <summary>
        /// Vano de puerta en un muro con hoja(s) "Puerta_{sala}{sufijo}" (o "_Izq"/"_Der" si es doble), marco y banderola.
        /// muroEnX: el muro es paralelo a X (está en Z = fijo); c = coordenada del centro del vano a lo largo del muro.
        /// sentido = +1 si la sala está del lado + del muro (las hojas abren hacia la sala).
        /// </summary>
        static Hueco Puerta(Sala s, bool muroEnX, float c, float fijo, int sentido, float ancho, bool doble, Material hoja,
            Material marco, bool banderola, bool ventanitas = false, string sufijo = "")
        {
            Vector3 eje = muroEnX ? Vector3.right : Vector3.forward;
            Vector3 normal = muroEnX ? V(0, 0, sentido) : V(sentido, 0, 0);
            Vector3 centro = muroEnX ? V(c, s.Y, fijo) : V(fijo, s.Y, c);
            string n = "Puerta_" + s.Nombre + sufijo;
            if (doble)
            {
                HojaPuerta(s.T, n + "_Izq", centro - eje * (ancho / 2f), normal, ancho / 2f, hoja, eje, ventanitas);
                HojaPuerta(s.T, n + "_Der", centro + eje * (ancho / 2f), normal, ancho / 2f, hoja, -eje, ventanitas);
            }
            else HojaPuerta(s.T, n, centro - eje * (ancho / 2f), normal, ancho, hoja, eje, ventanitas);
            MarcoPuerta(s.T, centro, eje, ancho, marco, banderola);
            return new Hueco(c, ancho, 0f, AltoPuerta + (banderola ? AltoBanderola : 0f), false);
        }

        /// <summary>Jambas + travesaño (y banderola de vidrio de 2 paños si corresponde) alrededor de un vano.</summary>
        static void MarcoPuerta(Transform padre, Vector3 centro, Vector3 eje, float ancho, Material marco, bool banderola)
        {
            var g = Grupo("Marco_Puerta", padre);
            float alto = AltoPuerta + (banderola ? AltoBanderola : 0f), prof = T + 0.04f;
            Vector3 Tam(float a, float h, float p) => Mathf.Abs(eje.x) > 0.5f ? V(a, h, p) : V(p, h, a);
            for (int i = -1; i <= 1; i += 2)
                Caja("Jamba", g, centro + eje * (i * (ancho / 2f + 0.03f)) + Vector3.up * (alto / 2f), Tam(0.06f, alto, prof), marco, false);
            Caja("Travesano", g, centro + Vector3.up * (AltoPuerta + 0.03f), Tam(ancho, 0.06f, prof), marco, false);
            if (!banderola) return;
            float hb = AltoBanderola - 0.06f;
            var v = Caja("Banderola", g, centro + Vector3.up * (AltoPuerta + 0.06f + hb / 2f), Tam(ancho, hb, 0.03f), mVidrio, false);
            v.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Caja("Parteluz", g, centro + Vector3.up * (AltoPuerta + 0.06f + hb / 2f), Tam(0.04f, hb, 0.05f), marco, false);
        }

        /// <summary>
        /// Puerta de aula de madera oscura (doble con ventanitas, o simple en las aulas pequeñas) con banderola, el cartel
        /// azul "236 / aula NN" arriba a la izquierda (visto desde el pasillo) y un portaafiches azul al otro lado.
        /// </summary>
        static Hueco PuertaAula(Sala s, float xc, float zMuro, int sentidoZ, bool doble, string numero, string nombreExtra = null)
        {
            float ancho = doble ? AnchoPuertaAula : AnchoPuerta;
            var h = Puerta(s, true, xc, zMuro, sentidoZ, ancho, doble, mPuerta, mPuerta, true, doble);
            var n = V(0, 0, -sentidoZ);                     // hacia el pasillo
            float zCara = zMuro - sentidoZ * (T / 2f);
            float izq = -sentidoZ;                          // izquierda de quien mira la puerta desde el pasillo (en X)
            Letrero(s.T, "Cartel_" + s.Nombre, CodigoModulo + "\naula " + numero,
                V(xc + izq * (ancho / 2f + 0.42f), s.Y + 2.0f, zCara), n, mCartelAzul, Color.white, 0.42f, 0.3f);
            // Portaafiches al otro lado de la puerta; si ahí se acaba el muro del aula (junto al núcleo), más allá del cartel
            float xpa = xc - izq * (ancho / 2f + 0.75f);
            if (xpa - 0.36f < s.X0 || xpa + 0.36f > s.X1) xpa = xc + izq * (ancho / 2f + 1.04f);
            Portaafiches(s.T, V(xpa, s.Y + 1.4f, zCara), n);
            if (nombreExtra != null)
                Letrero(s.T, "Cartel_" + s.Nombre + "_Nombre", nombreExtra,
                    V(xc, s.Y + AltoPuerta + AltoBanderola + 0.3f, zCara), n, mFachada, new Color(0.05f, 0.15f, 0.45f), 2.0f, 0.22f);
            return h;
        }

        /// <summary>Cartel con el nombre de un ambiente, sobre un vano (lado 'normal' del muro en 'superficie').</summary>
        static void CartelSobrePuerta(Transform padre, string nombre, string texto, Vector3 superficie, Vector3 normal, float ancho = 1.8f,
            Material placa = null, Color? color = null)
            => Letrero(padre, nombre, texto, superficie + Vector3.up * (AltoPuerta + AltoBanderola + 0.28f), normal,
                placa ?? mFachada, color ?? new Color(0.08f, 0.1f, 0.15f), ancho, 0.22f);

        static void Portaafiches(Transform padre, Vector3 superficie, Vector3 normal)
        {
            var g = new GameObject("Portaafiches");
            g.transform.SetParent(padre, false);
            g.transform.SetPositionAndRotation(superficie + normal * 0.015f, Quaternion.LookRotation(-normal, Vector3.up));
            Montar(g.transform, -normal);
            var m = Caja("Marco", g.transform, g.transform.position, V(0.62f, 0.85f, 0.03f), mCartelAzul, false);
            m.transform.localRotation = Quaternion.identity;
            var c = Caja("Corcho", g.transform, g.transform.position, V(0.54f, 0.77f, 0.01f), mCorcho, false);
            c.transform.localRotation = Quaternion.identity;
            c.transform.localPosition = V(0f, 0f, -0.016f);
            var a = Caja("Afiche", g.transform, g.transform.position, V(0.21f, 0.3f, 0.004f), mPizarra, false);
            a.transform.localRotation = Quaternion.identity;
            a.transform.localPosition = V(-0.1f, 0.15f, -0.023f);
        }

        /// <summary>Diario mural de corcho con marco de madera.</summary>
        static void DiarioMural(Transform padre, string nombre, Vector3 superficie, Vector3 normal, float ancho = 1.2f, float alto = 0.9f)
        {
            var g = new GameObject(nombre);
            g.transform.SetParent(padre, false);
            g.transform.SetPositionAndRotation(superficie + normal * 0.015f, Quaternion.LookRotation(-normal, Vector3.up));
            Montar(g.transform, -normal);
            var m = Caja("Marco", g.transform, g.transform.position, V(ancho, alto, 0.03f), mMadera, false);
            m.transform.localRotation = Quaternion.identity;
            var c = Caja("Corcho", g.transform, g.transform.position, V(ancho - 0.08f, alto - 0.08f, 0.01f), mCorcho, false);
            c.transform.localRotation = Quaternion.identity;
            c.transform.localPosition = V(0f, 0f, -0.016f);
        }

        /// <summary>Gabinete contra incendio rojo con vidrio y manguera, y la tubería roja vertical al lado (de piso a techo).
        /// 'superficiePiso' = punto de la cara del muro a nivel del piso; 'normal' = hacia el ambiente.</summary>
        static void GabineteIncendio(Transform padre, string nombre, Vector3 superficiePiso, Vector3 normal)
        {
            var n = normal.normalized;
            var g = new GameObject(nombre);
            g.transform.SetParent(padre, false);
            g.transform.SetPositionAndRotation(superficiePiso + n * (FondoGabinete / 2f) + Vector3.up * AlturaGabinete,
                Quaternion.LookRotation(n, Vector3.up));
            Montar(g.transform, -n);
            var caja = Caja("Caja", g.transform, g.transform.position, V(AnchoGabinete, AltoGabinete, FondoGabinete), mSirena, false);
            caja.transform.localRotation = Quaternion.identity;
            var vid = Caja("Vidrio", g.transform, g.transform.position, V(AnchoGabinete - 0.12f, AltoGabinete - 0.12f, 0.01f), mVidrio, false);
            vid.transform.localRotation = Quaternion.identity;
            vid.transform.localPosition = V(0f, 0f, FondoGabinete / 2f + 0.004f);
            var rollo = Cilindro("Manguera", g.transform, g.transform.position, 0.42f, 0.12f, mOscuro, false);
            rollo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rollo.transform.localPosition = V(0f, 0.05f, 0.02f);
            var tubo = Cilindro("Tuberia", g.transform, superficiePiso, 0.1f, AltoMuro, mSirena, false);
            tubo.transform.position = superficiePiso + n * 0.07f + Vector3.up * (AltoMuro / 2f) + Vector3.Cross(Vector3.up, n) * (AnchoGabinete / 2f + 0.12f);
            tubo.transform.localRotation = Quaternion.identity;
            Letrero(g.transform, "Cartel", "GABINETE CONTRA INCENDIO", superficiePiso + n * 0.02f + Vector3.up * (AlturaGabinete + AltoGabinete / 2f + 0.18f),
                n, mSirena, Color.white, AnchoGabinete, 0.12f);
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Banner de carrera (lona de color con texto blanco) colgado de una pared.</summary>
        static void Banner(Transform padre, string nombre, string texto, Vector3 superficie, Vector3 normal, Material m, float ancho = 2.4f, float alto = 1.3f)
            => Letrero(padre, nombre, texto, superficie, normal, m, Color.white, ancho, alto, grosor: 0.01f);

        /// <summary>Baranda de tubo entre dos puntos del piso (pasamanos a 1 m, caño intermedio y postes).</summary>
        static void Baranda(Transform p, string nombre, Vector3 a, Vector3 b, Material m, float alto = 1.0f, bool colisor = true)
        {
            var g = Grupo(nombre, p);
            var top = Rampa("Pasamanos", g, a + Vector3.up * alto, b + Vector3.up * alto, 0.06f, 0.06f, m);
            var med = Rampa("Cano", g, a + Vector3.up * alto * 0.5f, b + Vector3.up * alto * 0.5f, 0.04f, 0.04f, m);
            Object.DestroyImmediate(med.GetComponent<Collider>());
            if (!colisor) Object.DestroyImmediate(top.GetComponent<Collider>());
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 2f));
            for (int i = 0; i <= n; i++)
                Cilindro("Poste", g, Vector3.Lerp(a, b, i / (float)n), 0.06f, alto, m, colisor);
            NoCaminable(g.gameObject);
        }

        static void Arbol(Transform p, float x, float z, float escala = 1f)
        {
            var g = Grupo("Arbol", p);
            Cilindro("Tronco", g, V(x, 0, z), 0.35f * escala, 2.4f * escala, mTronco);
            var copa = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            copa.name = "Copa";
            copa.transform.SetParent(g, false);
            copa.transform.position = V(x, 3.4f * escala, z);
            copa.transform.localScale = V(3f, 2.6f, 3f) * escala;
            copa.GetComponent<MeshRenderer>().sharedMaterial = mFollaje;
            Object.DestroyImmediate(copa.GetComponent<Collider>());
        }

        /// <summary>Palmera en jardinera cuadrada de hormigón.</summary>
        static void Palmera(Transform p, float x, float z)
        {
            var g = Grupo("Palmera", p);
            Caja("Jardinera", g, V(x, 0.3f, z), V(1.4f, 0.6f, 1.4f), mConcreto);
            Cilindro("Tronco", g, V(x, 0.6f, z), 0.28f, 4.2f, mTronco);
            for (int i = 0; i < 6; i++)
            {
                var h = Caja("Hoja", g, V(x, 4.8f, z), V(0.35f, 0.06f, 2.4f), mFollaje, false);
                h.transform.rotation = Quaternion.Euler(18f, i * 60f, 0f);
                h.transform.position = V(x, 4.75f, z) + h.transform.forward * 1.0f;
            }
        }

        /// <summary>Farol negro de exterior (poste + cabezal emisivo, sin luz real).</summary>
        static void Farol(Transform p, float x, float z, float alto = 3.6f)
        {
            var g = Grupo("Farol", p);
            Cilindro("Poste", g, V(x, 0, z), 0.12f, alto, mFarol);
            Caja("Cabezal", g, V(x, alto + 0.2f, z), V(0.35f, 0.4f, 0.35f), mFarol, false);
            Caja("Vidrio", g, V(x, alto + 0.2f, z), V(0.28f, 0.3f, 0.28f), mFluorescente, false);
        }

        /// <summary>Banco de hormigón revestido en madera.</summary>
        static void BancoExterior(Transform p, float x, float z, float largo, bool largoEnX)
        {
            var g = Grupo("Banco", p);
            Vector3 Tam(float l, float h, float a) => largoEnX ? V(l, h, a) : V(a, h, l);
            Caja("Base", g, V(x, 0.2f, z), Tam(largo, 0.4f, 0.4f), mConcreto);
            Caja("Asiento", g, V(x, 0.43f, z), Tam(largo + 0.1f, 0.06f, 0.5f), mMadera, false);
        }

        static void Invisible(Transform p, string n, Vector3 c, Vector3 s)
        {
            var go = Caja(n, p, c, s, mConcreto);
            go.GetComponent<MeshRenderer>().enabled = false;
        }

        static void Plano(Transform p, string n, Rect r, float y, Material m)
            => Caja(n, p, V(r.center.x, y - 0.005f, r.center.y), V(r.width, 0.01f, r.height), m, false);

        /// <summary>Caja hija con posición/rotación locales (para composiciones dentro de un grupo rotado).</summary>
        static GameObject CajaLocal(string nombre, Transform padre, Vector3 local, Vector3 tam, Material m, float rotZ = 0f)
        {
            var go = Caja(nombre, padre, padre.position, tam, m, false);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            go.transform.localPosition = local;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Basureros de reciclaje (amarillo y azul) en el piso.</summary>
        static void Basureros(Sala s, float x, float z)
        {
            Cilindro("Basurero_Amarillo", s.Muebles, V(x - 0.22f, s.Y, z), 0.38f, 0.7f, mAmarillo);
            Cilindro("Basurero_Azul", s.Muebles, V(x + 0.22f, s.Y, z), 0.38f, 0.7f, mBannerAzul);
        }
    }
}
