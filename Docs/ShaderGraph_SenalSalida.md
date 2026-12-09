# Shader Graph `SenalSalida`: explicación nodo por nodo

Archivo: `Assets/_Project/Shaders/SenalSalida.shadergraph` (URP **Lit**, se abre con doble clic en el editor de Shader Graph).
Material por variante de señal: `Assets/_Project/Materials/FICCT/Senal_*.mat`.
Script que lo controla: `Assets/_Project/Scripts/Emergencia/SenalSalida.cs`.

## Qué hace

Una señal luminosa de **SALIDA** que cambia de aspecto según el estado del simulacro:

| Estado | Valor | Color | Brillo |
|---|---|---|---|
| Normal (antes de la alarma) | 0 | `ColorNormal` (verde) | fijo |
| Emergencia (alarma activada) | 1 | `ColorEmergencia` (verde brillante) | parpadeo **suave** (seno) |
| Salida bloqueada (derrumbe) | 2 | `ColorBloqueada` (rojo) | parpadeo **rápido** (encendido/apagado) |

El resultado va a **Emission**, así que la señal brilla en la oscuridad cuando se corta la luz. Con el Bloom del
volumen global `Gameplay/PostProceso` brilla además con un halo.

## Propiedades (Blackboard)

| Propiedad | Referencia | Tipo | Valor por defecto | Para qué sirve |
|---|---|---|---|---|
| Estado | `_Estado` | Float (slider 0–2) | 0 | Lo cambia el script con un MaterialPropertyBlock |
| ColorNormal | `_ColorNormal` | Color | verde (0, 0.55, 0.2) | Fondo en estado normal |
| ColorEmergencia | `_ColorEmergencia` | Color | verde brillante (0.2, 1, 0.35) | Fondo en emergencia |
| ColorBloqueada | `_ColorBloqueada` | Color | rojo (1, 0.06, 0.04) | Fondo cuando la salida está bloqueada |
| VelocidadParpadeo | `_VelocidadParpadeo` | Float | 3 | Multiplica el tiempo (rad/s del seno) |
| IntensidadEmision | `_IntensidadEmision` | Float | 2.5 | Cuánto brilla (valores > 1 activan el Bloom) |
| TexturaSenal | `_TexturaSenal` | Texture2D | blanca | Máscara: texto "SALIDA" + flecha en blanco sobre negro |

La textura **no se dibuja a mano**: la genera por código `Assets/_Project/Editor/GeneradorSenales.cs` (letras hechas con
segmentos y arcos con antialiasing, y la flecha como polígonos). Hay 5 variantes (`Assets/_Project/Textures/Senales/`):
SALIDA ↓, SALIDA ↑, SALIDA DE EMERGENCIA ↓/↑ y SALIDA – ESCALERA ←.

## El grafo, por grupos

El grafo está ordenado en tres grupos (recuadros con título en el editor).

### Grupo 1: "Color según Estado"

1. **Property `Estado`**: lee el número 0, 1 o 2.
2. **Comparison (Greater) `Estado > 0.5`**: devuelve un booleano *es emergencia o bloqueada*.
3. **Comparison (Greater) `Estado > 1.5`**: devuelve un booleano *es bloqueada*.
   Se compara con 0.5 y 1.5 (y no con `== 1`) para que funcione aunque el valor llegue como 0.999 por precisión de float.
4. **Property `ColorNormal`**, **`ColorEmergencia`** y **`ColorBloqueada`**: los tres colores.
5. **Branch #1**: `Predicate` = (Estado > 0.5), `True` = ColorEmergencia, `False` = ColorNormal.
   Sale el color *verde normal* o *verde brillante*.
6. **Branch #2**: `Predicate` = (Estado > 1.5), `True` = ColorBloqueada, `False` = resultado de Branch #1.
   Sale el **color del estado**: dos Branch encadenados equivalen a un `switch` de 3 casos.

### Grupo 2: "Parpadeo (Time → Sine)"

7. **Time**: salida `Time` = segundos desde que arrancó el juego (`_Time.y`).
8. **Property `VelocidadParpadeo`**.
9. **Multiply** `Time × VelocidadParpadeo`: la "fase" del parpadeo.
10. **Sine** (rama suave): `sin(fase)` oscila entre −1 y 1.
11. **Remap** `[-1, 1] → [0.45, 1]`: brillo suave que nunca se apaga del todo (entre 45 % y 100 %).
12. **Multiply** `fase × 4` (rama rápida): cuatro veces más rápido.
13. **Sine** (rama rápida).
14. **Step** (`Edge` = 0): convierte el seno en una onda cuadrada: 1 si `sin ≥ 0`, 0 si es negativo, o sea un
    **encendido/apagado** nítido, como una baliza.
15. **Remap** `[0, 1] → [0.1, 1]`: apagado = 10 % (se sigue leyendo un poco), encendido = 100 %.
16. **Branch #3**: `Predicate` = (Estado > 0.5), `True` = brillo suave, `False` = **1** (constante): en estado
    normal el brillo es **fijo**.
17. **Branch #4**: `Predicate` = (Estado > 1.5), `True` = brillo rápido, `False` = resultado de Branch #3.
    Sale el **brillo del estado** (1, suave o rápido).

### Grupo 3: "Texto SALIDA + flecha (máscara) y emisión"

18. **Property `TexturaSenal`**.
19. **Sample Texture 2D**: lee la textura con las UV del quad; se usa el canal **R** (0 = fondo, 1 = letras/flecha).
20. **Lerp** `A` = color del estado, `B` = blanco (1, 1, 1), `T` = máscara R:
    fondo con el color del estado y **letras y flecha en blanco** (con bordes suaves gracias al antialiasing).
    Va a **Base Color** (así la señal también se ve bien con luz).
21. **Multiply** `color de la señal × brillo del estado`: aplica el parpadeo.
22. **Property `IntensidadEmision`**.
23. **Multiply** `× IntensidadEmision`: va a **Emission** del Master Stack.

### Master Stack (URP Lit)

| Bloque | Entrada |
|---|---|
| Vertex: Position / Normal / Tangent | por defecto (objeto) |
| Fragment: **Base Color** | Lerp (paso 20) |
| Fragment: Normal (Tangent Space) | por defecto |
| Fragment: Metallic | 0 |
| Fragment: Smoothness | 0.6 (acrílico) |
| Fragment: Ambient Occlusion | 1 |
| Fragment: **Emission** | Multiply final (paso 23) |

El target es **Universal Lit**, opaco, sin proyectar sombras (una señal colgada no debe ensuciar con sombras).

## Fórmula equivalente

```
e = Estado > 0.5        b = Estado > 1.5
color  = b ? ColorBloqueada : (e ? ColorEmergencia : ColorNormal)
fase   = Time * VelocidadParpadeo
suave  = remap(sin(fase), -1..1 → 0.45..1)
rapido = remap(step(0, sin(4 * fase)), 0..1 → 0.1..1)
brillo = b ? rapido : (e ? suave : 1)
mascara    = tex2D(TexturaSenal, uv).r
BaseColor  = lerp(color, 1, mascara)
Emission   = BaseColor * brillo * IntensidadEmision
```

## Cómo lo cambia el juego (MaterialPropertyBlock)

`SenalSalida.cs` (lo agrega `Gameplay/Senalizacion` a cada `Senal_Salida_*` que genera FICCTBuilder):

```csharp
_panel.GetPropertyBlock(_mpb);
_mpb.SetFloat("_Estado", (float)Estado);   // 0, 1 o 2
_panel.SetPropertyBlock(_mpb);
```

- Al iniciar la escena: Estado = 0 (Normal).
- `GameManager.OnEmergenciaIniciada` → Estado = 1 en todas las señales.
- `GameManager.OnSalidaBloqueada("Salida_Principal")` (derrumbe) → Estado = 2 en la señal de la salida principal y en
  las dos del hall de PB que apuntan a ella (lista `senalesSalidaPrincipal` de `Gameplay/Senalizacion`).

**¿Por qué MaterialPropertyBlock?** Todas las señales de una variante comparten **un solo material**. Con
`renderer.material` Unity crearía una copia por señal; con el property block cada renderer tiene su propio `_Estado`
sin duplicar materiales. (Como contrapartida, esos pocos renderers salen del SRP Batcher; son 9 señales, el costo es mínimo.)

## Preguntas típicas para la defensa

- **¿Por qué Lit y no Unlit?** Lit tiene el bloque *Emission* (lo pide el requisito) y además la señal reacciona a la
  luz de la sala como un objeto real. Con Unlit habría que meter todo en Base Color.
- **¿Por qué Branch y no Lerp para elegir el color?** Para que el estado sea discreto (0/1/2) y el grafo se lea como un
  `switch`. Un Lerp mezclaría colores en valores intermedios.
- **¿Por qué el parpadeo no usa un script?** Todo el parpadeo ocurre en la GPU con el nodo **Time**; el script solo
  cambia un número cuando cambia el estado, no cada frame.
- **¿Cómo brilla en la oscuridad?** La emisión no depende de las luces de la escena; al cortarse la luz (luz ambiente
  baja, focos del techo apagados) la señal sigue igual de brillante y el Bloom le da el halo.

## Iluminación de emergencia (contexto)

- Luces normales del techo: luminarias `Lampara_*` (tubo emisivo) en todas las salas + pocos focos reales `Luz_Techo_*`
  (Spot hacia abajo, sin sombras, alcance limitado a la sala).
- Al iniciar la emergencia, `Gameplay/Iluminacion` (`SistemaIluminacion.cs`) hace un **parpadeo de corte**, apaga focos
  y tubos (cambia el material del tubo por una versión sin emisión), baja la **luz ambiente** (sonda SH al 22 %) y los
  reflejos, y enciende las luces de emergencia `LuzEmergencia_*` (blancas en pasillos y halls, naranjas en escalera y
  salidas, al 65 % de su intensidad). El sol no cambia.
- Ambientación: **anochecer** (clase nocturna). Cielo procedural oscuro (`Materials/Cielo_Anochecer.mat`), sol casi en
  el horizonte, anaranjado y débil, y luz ambiente en degradado (Trilight) para que antes de la alarma el interior se vea
  bien iluminado. Con el apagón el ambiente baja al 22 % (escalado en espacio lineal) y el interior pierde ~47 % de brillo.
  Se aplica con el menú **FICCT > Ambientar anochecer** (o automáticamente desde *Crear o completar Gameplay*).
- **Rendimiento:** el proyecto usa **Forward+** (PC_Renderer), que no tiene el límite de 8 luces por objeto del Forward
  clásico (en el perfil Mobile, Forward, el límite es 4 por objeto); el máximo es de 256 luces visibles en escritorio.
  Aun así, con los 126 focos del edificio encendidos el editor bajaba a la mitad de FPS, así que
  `SistemaIluminacion` mantiene encendidos solo los **24 focos de techo y 20 de emergencia más cercanos a la cámara**
  (se recalcula cada 0,4 s, la distancia vertical pesa 4 veces porque otro piso casi no se ve). El resto del edificio
  se ve iluminado por **emisión** (286 tubos) y la luz ambiente, que no cuestan luces en tiempo real.
  Todo es configurable en el Inspector (`maxFocosTecho`, `maxLucesEmergencia`).
