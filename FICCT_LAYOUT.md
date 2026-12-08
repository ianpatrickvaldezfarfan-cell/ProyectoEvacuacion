# FICCT_LAYOUT.md — Especificación del edificio FICCT (UAGRM)

Fuente: descripción de Ian (estudiante de la FICCT), fotos del edificio y vista satelital.
Las medidas son ESTIMADAS: deben estar en variables editables del FICCTBuilder.
Los puntos marcados con (?) están por confirmar con fotos.

## 1. Forma general (exterior)

- Bloque rectangular largo: Planta Baja (PB) + 4 pisos (P1–P4).
- Medidas estimadas: largo 60 m, ancho 14 m, altura por piso 3.5 m.
- Núcleo de escaleras + ascensores en UN extremo del bloque (con celosía gris vertical en la fachada).
  Desde ese núcleo sale un pasillo largo que recorre todo el bloque.
- Fachada: blanca, con un marco rojo/coral en el frente y el borde del techo; filas de ventanas
  con parasoles blancos. En PB, columnas blancas tipo pilotes en el lado largo.
- Techo plano (losa) en el último piso.
- Entrada principal: con un pequeño puente/rampa sobre el jardín.

## 2. Exterior y punto de encuentro

- A un lado del bloque: patio de ladrillo rojo con banco techado → PUNTO DE ENCUENTRO (zona verde
  marcada con un letrero "Punto de encuentro").
- Al otro lado de la calle interna / detrás: cancha de fútbol (opcional, ambientación).
- Calle, parqueo y árboles alrededor (opcional, primitivas simples).
- Muros límite invisibles alrededor de todo el terreno (que el jugador no salga del escenario).

## 3. Planta Baja (PB)

Recorrido desde la entrada principal (puente):
- A la DERECHA de la entrada: espacio abierto con asientos.
- Al FONDO del hall de entrada: Centro Interno de Sistemas (sala cerrada con puerta).
- Núcleo vertical: ASCENSORES a la derecha, ESCALERAS a la izquierda.
- A la izquierda de las escaleras: Sala de Docentes.
- DETRÁS de los ascensores empieza el PASILLO LARGO de PB:
  1. Primera zona a la izquierda: BIBLIOTECA (la sala más grande del edificio, más grande que el
     auditorio). Llena de mesas y sillas. Al entrar, a la izquierda, una zona de RECEPCIÓN (mostrador).
  2. Siguiendo el pasillo, junto a la biblioteca (?): Centro Interno de Redes.
  3. Al lado: TIENDA (mostrador + estantes). Aquí termina el pasillo principal.
  4. A la izquierda de la tienda: pasillo pequeño con el Centro Interno de Informática.
  5. Al final de ese pasillo pequeño: pequeña plaza tipo pasillo que rodea la facultad hacia el exterior.

SALIDAS:
- Salida PRINCIPAL: la entrada con el puente.
- Salida de EMERGENCIA: el final del pasillo pequeño (junto al Centro de Informática) hacia la plaza
  exterior. Puerta con señal de salida de emergencia.

## 4. Pisos 1 a 4 (estructura común)

Al subir las escaleras: DE FRENTE el ascensor; a la IZQUIERDA arranca el pasillo largo con las aulas.

Pasillo largo con 6 AULAS en cada piso:
- Numeración: piso × 10 + n → P1: 11–16, P2: 21–26, P3: 31–36, P4: 41–46.
  Cartel con el número junto a cada puerta.
- Interior de cada aula: pupitres en filas mirando al frente; al FONDO a la IZQUIERDA un proyector
  (cubo en el techo + pantalla) y a la DERECHA una pizarra acrílica blanca.
- Al FINAL del pasillo: BAÑOS → Hombres a la izquierda, Mujeres a la derecha.

### Piso 1
- Al subir las escaleras: oficina CPD + una PUERTA DE VIDRIO hacia el BALCÓN de la facultad
  (balcón con mesas y asientos).
- Al fondo del pasillo, a la izquierda (antes de los baños): ESPACIO ABIERTO DE ESTUDIO con mesas
  y una pizarra.
- Aulas 11–16. Baños al final.

### Piso 2
- Al subir las escaleras: OFICINAS → Decanato y Dirección de Carrera.
- Al fondo, a la izquierda: ESPACIO ABIERTO DE ESTUDIO con mesas y pizarra.
- Aulas 21–26. Baños al final.

### Piso 3
- Al subir las escaleras: OFICINAS (Decanato / Dirección de Carrera).
- SIN espacio de estudio: en su lugar, AULAS MÁS PEQUEÑAS.
- Aulas 31–36 + aulas pequeñas. Baños al final.

### Piso 4 (último)
- Al subir las escaleras: AUDITORIO (sala muy grande para conferencias: escenario, pantalla,
  filas de sillas). Solo existe en este piso.
- Las aulas son LABORATORIOS de computación: mesas con computadoras (cubos monitor + CPU).
  → Cumple el requisito "un laboratorio".
- En lugar del espacio de estudio: aulas pequeñas.
- Labs 41–46. Baños al final.

## 5. Elementos para el simulacro (ubicaciones sugeridas)

- ASCENSORES: durante la alarma quedan "Fuera de servicio" (no usables, cartel rojo). Solo escaleras.
- ESCALERA: rampa transitable para NavMesh y jugador, con descansos entre pisos.
- Puertas de aula: abiertas por defecto; las puertas de las aulas, del balcón y de los baños son
  candidatas para la misión "cerrar puerta para frenar el humo".
- Pulsador de alarma: uno por piso junto a la escalera (misión extra opcional).
- Extintores: junto a la escalera de cada piso y en el pasillo de PB.
- Personas atrapadas (mínimo 3): por ejemplo, una en el baño de P3, una en un laboratorio de P4 y
  una en la biblioteca de PB.
- Origen del fuego sugerido: un laboratorio de P4 (cortocircuito en las computadoras) que se
  propaga por el pasillo de P4 y baja el humo por la escalera.
- Ruta bloqueada sugerida: la salida principal (puente) o el pasillo de PB queda bloqueado a
  mitad de la emergencia → los NPC recalculan hacia la salida de emergencia (NavMeshObstacle carve).
- Luces: luces normales del techo (tubos fluorescentes, como en las fotos) + luces de emergencia
  rojas/naranjas en el pasillo y la escalera.
- Señales de SALIDA (Shader Graph) en: cada piso junto a la escalera, el hall de PB, la salida
  principal y la salida de emergencia.

## 6. Materiales y colores (de las fotos)

- Paredes interiores: blanco hueso; algunas paredes gris oscuro cerca de los ascensores.
- Piso: cerámica gris claro.
- Puertas de aula: beige/crema.
- Ascensores: puertas metálicas doradas/beige.
- Cortinas de los laboratorios: azul.
- Patio exterior: ladrillo rojo. Jardín: verde.
- Fachada: blanco + marco rojo/coral.
