# Simulacro de incendio — FICCT (UAGRM)

Simulación en primera persona de un simulacro de incendio en el edificio de la **Facultad de Ingeniería en
Ciencias de la Computación y Telecomunicaciones (FICCT)** de la Universidad Autónoma Gabriel René Moreno (UAGRM),
hecha en Unity 6 con URP.

Es una clase nocturna. Empieza un incendio por un cortocircuito en un laboratorio del P4. Suena la alarma, se corta
la luz y quedan solo las luces de emergencia. El fuego y el humo se propagan, y una de las salidas se derrumba. El
jugador debe evacuar hasta el punto de encuentro y, por el camino, rescatar al **Decano** y a las demás personas
atrapadas, sacar al personal de las oficinas del Decanato, guiar a quien se desorientó y apagar los fuegos pequeños con
un extintor. Los rescates del Decanato dan **puntos**. Mientras tanto, otras 33 personas controladas por NavMesh
evacúan por su cuenta.

- **Autor:** Ian Patrick Valdez Farfan
- **Materia:** Programación Gráfica — Segundo parcial ([enunciado](Docs/Enunciado.md))

---

## Video de demostración

**[Ver en YouTube](https://youtu.be/oS5b7jJJ_Y0)**: partida completa con rutina, alarma, extintor, rescates, humo,
derrumbe y pantalla de resultados.

## Informe

El informe del proyecto está en [Docs/Informe_Simulacro_FICCT.pdf](Docs/Informe_Simulacro_FICCT.pdf).

---

## Descargar

**[Release v1.1 — Simulacro FICCT para Windows](https://github.com/ianpatrickvaldezfarfan-cell/ProyectoEvacuacion/releases/tag/v1.1)**

La v1.1 incluye la modificación del docente: la oficina del Decano, su rescate y el sistema de puntos.

1. Descarga [`Simulacro_FICCT_Windows.zip`](https://github.com/ianpatrickvaldezfarfan-cell/ProyectoEvacuacion/releases/download/v1.1/Simulacro_FICCT_Windows.zip) (unos 40 MB) desde la Release.
2. Descomprímelo. Se crea la carpeta `Simulacro FICCT`.
3. Abre `Simulacro FICCT.exe`. Requiere Windows 10/11 de 64 bits y no hace falta tener Unity instalado.
   El juego abre en pantalla completa a la resolución del monitor; **F11** (o **Alt+Enter**) lo pasa a ventana y viceversa.

Si Windows muestra «Windows protegió su PC», pulsa **Más información → Ejecutar de todas formas**. Aparece porque el
ejecutable no está firmado.

---

## Requisitos

- **Unity 6000.6.12f1** (Unity 6) con **Universal Render Pipeline (URP)**.
- Git con **Git LFS** (los binarios del proyecto van en LFS).
- Paquetes usados por el juego (los instala Unity al abrir el proyecto, ver
  [Packages/manifest.json](Packages/manifest.json)):

| Paquete | Versión | Uso |
|---|---|---|
| Universal RP (`com.unity.render-pipelines.universal`) | 17.6.0 | Render, luces, post-proceso y **Shader Graph** (señales de salida) |
| AI Navigation (`com.unity.ai.navigation`) | 2.0.17 | NavMeshSurface, NavMeshAgent y NavMeshObstacle con carve |
| Input System (`com.unity.inputsystem`) | 1.20.1 | Controles del jugador; las acciones se definen en el código |
| uGUI (`com.unity.ugui`) | 2.6.0 | Pantallas de inicio y resultados; incluye **TextMesh Pro** (letreros 3D y marcadores) |

Los demás paquetes del manifiesto (soporte de IDE, Collab y los módulos de Unity) son del editor o de la plantilla.
El proyecto no usa paquetes de IA generativa: el único paquete `com.unity.ai.*` es AI Navigation.

## Cómo abrir el proyecto

1. Clona el repositorio. Si LFS no se activó al clonar, ejecuta `git lfs pull`.
   ```
   git clone https://github.com/ianpatrickvaldezfarfan-cell/ProyectoEvacuacion.git
   ```
2. En **Unity Hub → Add → Add project from disk**, elige la carpeta `ProyectoEvacuacion` y ábrela con
   **Unity 6000.6.12f1**.
3. Abre la escena **`Assets/_Project/Scenes/FICCT.unity`** y pulsa **Play**.

La escena ya trae el edificio, el NavMesh horneado y el occlusion culling. Si se cambian medidas del edificio, el menú
**FICCT** del editor lo regenera:

| Menú | Qué hace |
|---|---|
| FICCT → Construir edificio y hornear NavMesh | Borra y vuelve a crear solo `FICCT_Edificio`, y hornea el NavMesh y la oclusión |
| FICCT → Solo hornear NavMesh | Vuelve a hornear el NavMesh sin regenerar nada |
| FICCT → Crear o completar Gameplay | Crea lo que falte bajo la raíz `Gameplay` (no duplica nada) |
| FICCT → Ambientar anochecer | Aplica el cielo, el sol y la luz ambiente del anochecer |

## Cómo ejecutar la build

La build ya compilada está en la sección [Descargar](#descargar). Para generarla desde el proyecto:

1. En Unity: **File → Build Profiles → Windows**, arquitectura **x86_64**. La única escena es
   `Assets/_Project/Scenes/FICCT.unity`.
2. Pulsa **Build** y elige `Builds/FICCT_Simulacro/`. La carpeta `Builds/` está en `.gitignore`.
3. Ejecuta `Simulacro FICCT.exe` (el nombre del producto es «Simulacro FICCT»). No hace falta tener Unity abierto.

La build usa **Fullscreen Window** a la resolución nativa, con *Allow Fullscreen Switch* y ventana redimensionable.
Unity guarda en el registro de Windows el modo de pantalla de la última ejecución; para que una configuración vieja
no deje el juego en ventana, la primera ejecución de esta versión fuerza la pantalla completa (`ModoPantalla.cs`).

Para comprobar una build sin jugarla, se puede ejecutar
`"Simulacro FICCT.exe" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -verificar-pantallas prueba`.
El juego guarda capturas de su propio framebuffer (`prueba_inicio.png`, `prueba_hud.png` y `prueba_resultados.png`)
y se cierra solo. Con `-probar-f11` además alterna la pantalla completa dos veces y lo anota en el log.

---

## Controles

| Tecla | Acción |
|---|---|
| **W A S D** / flechas | Moverse |
| **Ratón** | Mirar |
| **Shift** (mantener) | Correr |
| **Ctrl** (mantener) o **C** (alternar) | Agacharse. Bajo el humo se respira mejor y se pierde vida más lento |
| **E** | Interactuar con lo que apunta la mira: abrir o cerrar puertas, activar el pulsador de alarma, recoger un extintor, hablar con una persona para que te siga |
| **Clic izquierdo** (mantener) | Usar el extintor (con uno en la mano) |
| **F1** | Iniciar la emergencia de inmediato (si no, empieza sola a los 60 s) |
| **Esc** | Liberar el cursor. Un clic en la vista lo vuelve a capturar |
| **F11** o **Alt+Enter** | Alternar entre pantalla completa y ventana |

También funciona con mando: stick izquierdo para moverse, botón oeste para interactuar y botón este para agacharse.

---

## Cómo se juega

1. **Pantalla de inicio:** muestra el título, el objetivo, los controles y el botón **Comenzar**.
2. **Antes de la alarma:** las personas siguen su rutina. Caminan por el pasillo, entran y salen de las aulas y se
   quedan un rato en cada sitio. Tienes 60 s para explorar. La emergencia empieza antes si pulsas **F1** o activas un
   pulsador de alarma.
3. **Emergencia:**
   - Empieza el fuego en `P4_Lab_43`, suenan las sirenas y se apagan las luces del techo.
   - Las señales de salida pasan a verde brillante y parpadean.
   - El HUD muestra el **objetivo actual**, la vida, la carga del extintor y los contadores.
   - A los 45 s la **salida principal se derrumba**: sus señales se ponen en rojo y quienes iban hacia ella cambian de
     salida.
4. **Final:** la partida termina al llegar al **punto de encuentro**, la zona verde marcada en el **patio de ladrillo
   de la plaza trasera, junto a la cancha**. Desde la salida de emergencia se llega cruzando la plaza trasera; desde
   la principal, rodeando el edificio por el paseo.
   Antes de cerrar el conteo se espera a quienes te siguen (hasta 45 s). También termina si la vida llega a 0.

### Misiones

| Misión | Cómo se cumple |
|---|---|
| **Rescatar al Decano** (+100 puntos): está en su oficina, `P3_Oficina_Decano`, tras la puerta de vidrio a la derecha del hall del P3 | Queda herido en el suelo al empezar la emergencia, con el marcador «¡AYUDA!», la etiqueta «Decano» (visible a menos de 12 m) y voz 3D. Con **E** se levanta y te sigue. Los puntos se suman cuando llega al punto de encuentro |
| **Ayudar al personal de las oficinas** (+10 puntos por persona): Vicedecano, secretaria y secretario, en la recepción y la oficina del Vicedecano del P3 | Quedan en shock y no evacúan solos. Al hablarles con **E** te siguen |
| **Rescatar a otras 3 personas atrapadas o heridas**: baño de hombres del P3, laboratorio 44 del P4 y biblioteca de PB | Están en el suelo con un marcador «¡AYUDA!» visible a menos de 12 m y gritan «¡Ayuda!» con voz 3D. Con **E** te siguen; cuentan como salvadas al llegar al punto de encuentro |
| **Guiar a la persona desorientada** (aula 25 del P2) | Se queda quieta o da vueltas con un marcador «?». Con **E** te sigue hasta la salida |
| **Activar la alarma** | Usa con **E** un pulsador rojo junto a la escalera **antes** de que la alarma suene sola |
| **Cerrar puertas contra el humo** | Una puerta cerrada deja pasar solo el 4 % del humo hacia esa sala |
| **Apagar fuegos pequeños** | Recoge un extintor (junto a la escalera de cada piso) y usa el chorro. Los fuegos grandes no se apagan |

### Criterio de éxito y fracaso

- **ÉXITO** = el jugador sigue **vivo** + **llega al punto de encuentro** + salvó **al menos 2 de las 4** personas
  atrapadas (el Decano cuenta como una de ellas).
- **FRACASO** = el jugador muere (por humo o fuego), o llega al punto de encuentro con menos de 2 personas salvadas.

### Sistema de puntos

| Rescate | Puntos | Campo en el Inspector (`Gameplay/GameManager`) |
|---|---|---|
| Decano | **100** | `Puntos Decano` |
| Cada persona de las oficinas del Decanato (3) | **10** | `Puntos Personal Oficina` |

Los puntos se suman cuando la persona **llega al punto de encuentro** guiada por el jugador, una sola vez por persona.
El máximo es 130. El HUD muestra el total y un aviso flotante («+100 Decano rescatado»). Los puntos no cambian el
criterio de éxito. Para que el rescate tenga riesgo, a los 20 s se enciende un fuego en el hall del P3 y a los 25 s otro
en la oficina del Decano (la fotocopiadora), cuyo humo empieza a hacer daño de pie hacia los 80–90 s. Ningún fuego se
enciende a menos de 2.4 m de la ruta de esas oficinas a la escalera, así que siempre se puede salir.

### Pantalla de resultados

Al terminar, el juego se pausa, se libera el cursor y se muestra:

- un gran **ÉXITO** o **FRACASO** con el motivo;
- **criterio de éxito**: si sobreviviste, si llegaste al punto de encuentro y cuántas personas salvaste;
- **evacuación**: tiempo de evacuación, personas evacuadas (incluidas las que rescataste), personas que no llegaron
  y si guiaste a la persona desorientada;
- **salidas usadas**: cuántas personas salieron por la principal, la lateral de la galería y la de emergencia del
  fondo, y si alguna quedó bloqueada. Cada persona cuenta una sola vez, al llegar al punto de encuentro, por la
  salida que usó. Las que rescataste van incluidas y señaladas en su fila, por ejemplo «14 personas (3 rescatadas)».
  Así, las tres filas suman exactamente las personas evacuadas;
- **puntos**: el total y su desglose (Decano 100, personal de oficinas N × 10, total);
- **misiones**: si activaste la alarma, cuántas puertas cerraste contra el humo y cuántos fuegos apagaste.

Desde ahí, **Reiniciar** recarga la escena sin volver a la portada y **Salir** cierra el juego.

---

## Dónde está implementado cada requerimiento

Todas las rutas son relativas a `Assets/_Project/`. La escena es [`Scenes/FICCT.unity`](Assets/_Project/Scenes/FICCT.unity).

| Req. | Qué pide | Dónde está implementado | Cómo funciona |
|---|---|---|---|
| **1** | Ambiente de la FICCT: ≥ 4 pisos, aulas, laboratorio, escalera, patio como punto de encuentro, ≥ 2 salidas (una de emergencia), colisiones coherentes | `Editor/FICCTBuilder*.cs` (10 archivos parciales), [`FICCT_LAYOUT.md`](FICCT_LAYOUT.md), escena `FICCT.unity` (raíz `FICCT_Edificio`) | Genera por código PB + 4 pisos según la distribución real, con aulas, laboratorios (P4), biblioteca, auditorio, oficinas, baños, escalera con rampas, plaza trasera y estacionamiento. Las salidas son la principal, la lateral (galería) y la de emergencia (fondo). El punto de encuentro es una zona marcada en el patio de ladrillo de la plaza trasera, junto a la cancha, con letrero y sirena exterior. Cada pieza tiene colisor y unos muros invisibles (`Limites_Invisibles`) cierran el terreno |
| 1 | Primera persona | `Scripts/Player/JugadorFPS.cs`, `InteractorJugador.cs`, `Interaccion/IInteractable.cs` | Usa CharacterController con gravedad, el nuevo Input System, correr y agacharse (bajan la cámara y el colisor), y un raycast desde la mira para interactuar con **E** |
| **2** | ≥ 20 personas con NavMesh, rutina, evacuación variada, una desorientada | `Scripts/NPC/GestorNPCs.cs`, `PersonaNPC.cs` | Crea 41 personas en salas de PB a P4: 33 normales, 1 desorientada, 4 atrapadas (una es el Decano) y 3 de las oficinas del Decanato. Antes de la alarma recorren los Destinos de su piso. Al sonar la alarma evacúan con velocidad (1.4–3 m/s) y retraso de reacción (0.5–7 s) aleatorios. Cada una tiene una **salida preferida** (~40 % principal, ~35 % lateral, ~25 % emergencia) y solo cambia si su salida se bloquea o el fuego le corta el paso. La ruta completa se calcula aparte y se le da al agente en tramos de 6 m, porque con rutas de varios pisos el agente se perdía cuando un fuego recortaba el NavMesh. Como salvaguarda, quien no avanza en 20 s recalcula hacia la salida alcanzable más cercana. La desorientada da vueltas hasta que el jugador le habla |
| **3** | ≥ 3 atrapadas con E, otra misión, pantalla de resultados con reinicio | `Scripts/NPC/PersonaNPC.cs`, `VozAyuda.cs`, `SintetizadorVoz.cs`, `Alarma/PulsadorAlarma.cs`, `Interaccion/PuertaInteractiva.cs`, `Core/GameManager.cs`, `UI/PantallasSimulacro.cs`, `Player/ObjetivosJugador.cs` | Las atrapadas están tumbadas con un marcador TMP y una voz 3D sintetizada. Con **E** siguen al jugador. Las misiones extra son tres: activar el pulsador de alarma, cerrar puertas contra el humo y apagar fuegos. El GameManager calcula el resultado y la pantalla uGUI lo muestra, con los botones Reiniciar y Salir |
| **4.1** | Extintor con raycast y partículas; fuegos grandes no se apagan | `Scripts/Player/ExtintorJugador.cs`, `Emergencia/ExtintorRecogible.cs`, `SistemaExtintores.cs`, `Fuego.cs` | Con **E** se recoge un extintor de pared, que se ve en la mano. El clic izquierdo lanza un chorro de partículas y un SphereCast desde la cámara que baja la «vida» de los fuegos pequeños. La carga dura 14 s y se ve en el HUD. Un fuego grande muestra «Fuego demasiado grande: ¡evacúa!» y hace daño al acercarse |
| **4.2** | El fuego crece y aparece en zonas nuevas; en el humo se pierde más vida de pie que agachado | `Scripts/Emergencia/GestorFuego.cs`, `Fuego.cs`, `GestorHumo.cs`, `Player/SaludJugador.cs` | Una corrutina enciende el fuego de origen en `P4_Lab_43`. Desde los 30 s aparecen 2 fuegos nuevos cada 15 s en salas y pasillo vecinos, y luego bajan por la escalera al P3. Antes de encender un fuego, `MapaPaso.cs` comprueba que no deje a nadie encerrado en ese piso. Cada fuego pequeño pasa a grande con el tiempo. El humo se simula como celdas por sala que se mezclan por pasillos, escalera y puertas. Su capa baja desde el techo: con los ojos dentro de ella se pierden 14 de vida/s, y agachado casi nada |
| **4.3** | Una salida queda bloqueada y las personas recalculan la ruta con NavMeshObstacle carve | `Scripts/Emergencia/BloqueoSalida.cs`, `NPC/PersonaNPC.cs`, `Emergencia/Fuego.cs` | A los 45 s de la emergencia caen escombros con física en la salida principal. Un **NavMeshObstacle con carve** corta el NavMesh y un colisor cierra el paso. Las personas que iban hacia esa salida recalculan su ruta y salen por otra. Los fuegos grandes también tienen carve y obligan a rodearlos |
| **4.4** | Señales de salida con Shader Graph según el estado; corte de luces normales y luces de emergencia | `Shaders/SenalSalida.shadergraph`, `Scripts/Emergencia/SenalSalida.cs`, `SistemaSenalizacion.cs`, `SistemaIluminacion.cs`, `Editor/GeneradorSenales.cs`, [`Docs/ShaderGraph_SenalSalida.md`](Docs/ShaderGraph_SenalSalida.md) | El grafo elige el color según la propiedad `Estado`: 0 es verde fijo, 1 es verde brillante con parpadeo suave (Time → Sine) y 2 es rojo con parpadeo rápido. El resultado va a Emission. `SenalSalida` cambia el estado con un MaterialPropertyBlock. Al iniciar la emergencia las luces del techo parpadean y se apagan, se encienden las de emergencia y baja la luz ambiente |
| **Modificación del docente** | Oficina del Decano con el Decano dentro, que haya que rescatarlo, y puntos: Decano = 100, otras personas de esas oficinas = 10 cada una | Oficinas: `Editor/FICCTBuilder.Decanato.cs`. Personajes: `Scripts/NPC/GestorNPCs.cs` (`GruposDecanato`, `CuerpoDecano`) y `PersonaNPC.cs` (roles `Decano` y `PersonalOficina`, estado `EnShock`). Puntos: `Core/GameManager.cs` (`PuntuarRescate`), `Player/HUDJugador.cs`, `ObjetivosJugador.cs` y `UI/PantallasSimulacro.cs`. Riesgo en el P3: `Emergencia/GestorFuego.cs` (`fuegosProgramados`, `PrepararRutasOficinas`) | El builder genera `P3_Oficina_Decano`, `P3_Oficina_Vicedecano` y la recepción `P3_Decanato`, con muebles, Destinos y NavMesh. El Decano queda herido en su oficina y el personal, en shock; con **E** siguen al jugador. Al llegar al punto de encuentro suman 100 y 10 puntos, que se ven en el HUD y en el desglose de los resultados |
| **Entregable** | Repositorio Git con historial de avance | Este repositorio | Cada etapa está en su propio commit, desde el edificio hasta las misiones (`git log`) |
| **Entregable** | Ejecutable sin abrir Unity | [Release v1.1](https://github.com/ianpatrickvaldezfarfan-cell/ProyectoEvacuacion/releases/tag/v1.1): `Simulacro_FICCT_Windows.zip` | Es una build de Windows x64 con `Simulacro FICCT.exe`. Se comprobó que arranca en la pantalla de inicio. Cómo regenerarla: [Cómo ejecutar la build](#cómo-ejecutar-la-build) |
| **Entregable** | README con controles, misiones y lista de requerimientos | Este archivo | Contiene las secciones de controles, misiones y la tabla de requerimientos |
| **Entregable** | Video de 2–3 min con una partida completa | [youtu.be/oS5b7jJJ_Y0](https://youtu.be/oS5b7jJJ_Y0) | Muestra una partida completa: rutina, alarma, rescates, extintor, derrumbe y resultados |

---

## Estructura de `Assets/_Project`

```
Assets/_Project/
├── Editor/          Herramientas del editor: generador del edificio, setup del gameplay, texturas de señales
├── Materials/       Cielo del anochecer y materiales del edificio (FICCT/), generados por el builder
├── Scenes/          FICCT.unity (escena única) + NavMesh y datos de occlusion culling horneados
├── Scripts/
│   ├── Alarma/      Sirenas 3D, pulsadores manuales, oclusión de sonido, síntesis de la sirena
│   ├── Core/        GameManager (estado y resultado) y EdificioFICCT (acceso al edificio por nombre)
│   ├── Emergencia/  Fuego, humo, extintores, derrumbe, señalización, iluminación, efectos y sonidos
│   ├── Interaccion/ Interfaces IInteractable / IAvisoMira y puertas interactivas
│   ├── NPC/         Personas con NavMesh, su creación y la voz sintetizada «¡Ayuda!»
│   ├── Player/      Jugador FPS, interacción, extintor en mano, vida, HUD y objetivos
│   └── UI/          Pantallas de inicio y resultados (uGUI + TextMesh Pro)
├── Settings/        Perfil de post-proceso (Volume)
├── Shaders/         SenalSalida.shadergraph
└── Textures/        Mapas «Usted está aquí» (Mapas/) y texturas de las señales (Senales/), generadas por código
```

**Arquitectura:** el edificio (`FICCT_Edificio`) se genera desde el editor y se puede regenerar en cualquier momento.
Todo el gameplay vive bajo otra raíz, `Gameplay`, y encuentra salas, puertas, sirenas, extintores y señales **por
nombre** en tiempo de ejecución, a través de `EdificioFICCT`. Así, regenerar el edificio no rompe ninguna referencia.

### Scripts principales

| Script | Descripción |
|---|---|
| `Editor/FICCTBuilder.cs` (+ `.PlantaBaja`, `.Pisos`, `.Exterior`, `.Elementos`, `.Decanato`, `.Mobiliario`, `.Mapas`, `.Apoyos`, `.Estaticos`) | Construye el edificio completo según `FICCT_LAYOUT.md`, con las medidas en variables. Coloca sirenas, pulsadores, extintores, señales, luces y mapas apoyados en superficies reales, y hornea el NavMesh y la oclusión |
| `Editor/GameplaySetup.cs` | Crea la raíz `Gameplay` con todos sus sistemas y la ambientación de anochecer |
| `Editor/GeneradorSenales.cs` | Dibuja por código las texturas de las señales «SALIDA» con flecha |
| `Core/GameManager.cs` | Lleva los estados Normal → Emergencia → Finalizado, el temporizador y los eventos C#. Cuenta evacuados, salvados, redirigidos, salidas usadas, misiones y puntos, y calcula el resultado |
| `Core/ModoPantalla.cs` | Tecla F11 para alternar pantalla completa y ventana, y pantalla completa forzada en la primera ejecución de la build |
| `Core/EdificioFICCT.cs` | Da acceso por nombre a salas, Destinos, salidas y punto de encuentro |
| `Player/JugadorFPS.cs` | Movimiento en primera persona con CharacterController y el nuevo Input System |
| `Player/InteractorJugador.cs` | Lanza un raycast desde la mira y muestra «E - …» al apuntar a algo con lo que se puede interactuar |
| `Player/SaludJugador.cs` | Lleva la vida del jugador. Al llegar a 0, el jugador cae y la partida termina en fracaso |
| `Player/ExtintorJugador.cs` | Gestiona el extintor en mano: el chorro de partículas, el SphereCast y la carga |
| `Player/HUDJugador.cs` / `ObjetivosJugador.cs` | El HUD (IMGUI, escalado según la resolución) muestra la mira, la vida, la carga, los avisos y el oscurecimiento por humo. `ObjetivosJugador` calcula el objetivo actual |
| `NPC/GestorNPCs.cs` | Crea a las personas, reparte velocidades y retrasos, y asigna la salida preferida |
| `NPC/PersonaNPC.cs` | Máquina de estados de cada persona: rutina, evacuación, desorientada, atrapada, en shock y siguiendo al jugador. Recalcula la ruta cuando hay bloqueos |
| `NPC/VozAyuda.cs` / `SintetizadorVoz.cs` | Generan una voz «¡Ayuda!» por síntesis de formantes y la reproducen en 3D con oclusión |
| `Alarma/SistemaAlarma.cs`, `SirenaAlarma.cs`, `SintetizadorSirena.cs`, `OclusionAudio.cs`, `PulsadorAlarma.cs` | Sirenas físicas con estrobo y audio 3D que se oye más apagado detrás de paredes y losas, la sirena generada por código y los pulsadores manuales |
| `Emergencia/GestorFuego.cs` / `Fuego.cs` | Gestionan el origen y la propagación del fuego, los fuegos pequeños (apagables) y grandes (con carve y daño) |
| `Emergencia/GestorHumo.cs` | Simula el humo por celdas, con la capa que baja del techo, las puertas que lo frenan, la niebla y el daño |
| `Emergencia/BloqueoSalida.cs` | Ejecuta el derrumbe de la salida principal con escombros y NavMeshObstacle carve |
| `Emergencia/SenalSalida.cs` / `SistemaSenalizacion.cs` | Cambian el estado de las señales del Shader Graph con un MaterialPropertyBlock |
| `Emergencia/SistemaIluminacion.cs` | Corta las luces normales, enciende las de emergencia y ajusta la luz ambiente |
| `Interaccion/PuertaInteractiva.cs` | Abre y cierra puertas con **E**. Las puertas cerradas frenan el humo |
| `UI/PantallasSimulacro.cs` | Construye por código las pantallas de inicio y de resultados en uGUI (referencia 1920x1080, se adapta a resoluciones menores) |
| `UI/VerificacionBuild.cs` | Solo con `-verificar-pantallas`: recorre inicio, HUD y resultados en la build, guarda capturas y cierra el juego |

---

## Créditos

Todo el contenido del juego está **generado por código** dentro de este proyecto, sin modelos, texturas, sonidos ni
otros assets externos:

- el edificio, el mobiliario, los materiales y las personas se hacen con primitivas;
- las texturas de señales y mapas se dibujan por código;
- las partículas de fuego, humo y extintor usan materiales creados en tiempo de ejecución;
- la sirena, el crepitar, la tos, el chorro, el derrumbe y la voz «¡Ayuda!» se sintetizan en tiempo de ejecución;
- el shader de las señales es un Shader Graph propio.

Lo único que no se creó en el proyecto son los paquetes oficiales de Unity listados arriba, incluida la fuente por
defecto de TextMesh Pro (LiberationSans SDF).

La distribución del edificio se basa en la FICCT real (ver [`FICCT_LAYOUT.md`](FICCT_LAYOUT.md)).
