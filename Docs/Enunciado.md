# Enunciado — Segundo parcial: simulacro de incendio en la FICCT con Unity

1. **Ambiente de la FICCT:** edificio de al menos 4 pisos, varias aulas, un laboratorio, una
   escalera y el patio como punto de encuentro. Al menos dos salidas, una de emergencia.
   Colisiones coherentes: no se atraviesan paredes y no se sale del escenario.
   (El juego completo es en primera persona.)
2. **Más personas en movimiento:** al menos 20 personas con NavMesh repartidas en distintas aulas
   y pisos. Antes de la alarma tienen actividad propia (caminar por el pasillo, entrar y salir
   de aulas); al sonar la alarma evacúan al punto de encuentro. No todas iguales: variar
   velocidad y ruta, y al menos una persona que se desorienta o se queda quieta hasta que el
   jugador la guía.
3. **Misiones extra:** al menos 3 personas atrapadas o heridas; el jugador interactúa con ellas
   (tecla E) para que lo sigan hasta la salida. Al menos una misión más a elección (activar el
   pulsador de alarma, cerrar una puerta para frenar el humo o revisar que un aula quede
   vacía). Pantalla de resultados: tiempo de evacuación, personas salvadas, misiones cumplidas
   y si fue éxito o fracaso; desde ahí se puede reiniciar.

   4.1 **Extintor:** el jugador recoge un extintor y lo usa con raycast y partículas para apagar
   fuegos pequeños. Los fuegos grandes no se apagan y obligan a evacuar.

   4.2 **Propagación del fuego y del humo:** el fuego crece y aparece en zonas nuevas con el tiempo
   (temporizadores o corrutinas). En el humo el jugador pierde vida más rápido de pie que
   agachado.

   4.3 **Ruta bloqueada:** en un momento de la emergencia una salida o pasillo queda bloqueado
   (derrumbe, fuego o humo denso). Las personas con NavMesh recalculan su ruta usando
   NavMeshObstacle con carve.

   4.4 **Señalización e iluminación de emergencia:** señales de salida con un material hecho en
   Shader Graph que cambie de color o parpadee según el estado (normal, emergencia, salida
   bloqueada). Al empezar la emergencia se cortan las luces normales y quedan solo las de
   emergencia.

## Entregables

- Repositorio Git con el proyecto completo de Unity y un historial de commits que muestre el avance.
- Ejecutable (build) para Windows o macOS que funcione sin abrir Unity.
- Archivo README con los controles, las misiones y una lista que indique dónde está implementado
  cada requerimiento.
- Video corto de 2 a 3 minutos con una partida completa.
