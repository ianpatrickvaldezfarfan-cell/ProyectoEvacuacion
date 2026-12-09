using UnityEngine;
using UnityEngine.InputSystem;

namespace FICCT.Jugador
{
    /// <summary>
    /// Jugador en primera persona con CharacterController y el nuevo Input System (acciones definidas en código).
    ///   WASD / flechas: mover · Mouse: mirar · Shift: correr · Ctrl (mantener) o C (alternar): agacharse
    ///   E: interactuar (ver InteractorJugador) · Esc: liberar cursor · clic: volver a bloquearlo
    /// El pivote del objeto está a la altura de los pies.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class JugadorFPS : MonoBehaviour
    {
        [Header("Referencias")]
        public Transform camara;

        [Header("Movimiento")]
        public float velocidadCaminar = 3.2f;
        public float velocidadCorrer = 5.8f;
        public float velocidadAgachado = 1.6f;
        public float aceleracion = 14f;
        public float gravedad = -20f;
        [Tooltip("Empuje hacia abajo mientras se está en el suelo, para pegarse a rampas y escaleras al bajar.")]
        public float fuerzaAdherencia = 8f;

        [Header("Altura")]
        public float alturaDePie = 1.8f;
        public float alturaAgachado = 1.05f;
        [Tooltip("Distancia de los ojos a la parte superior de la cabeza.")]
        public float ojosBajoCabeza = 0.12f;
        public float velocidadAgacharse = 6f;

        [Header("Mirar")]
        [Tooltip("Grados por píxel de movimiento del mouse.")]
        public float sensibilidad = 0.1f;
        public bool invertirY;
        [Range(10f, 89f)] public float limitePitch = 85f;

        public bool ControlHabilitado { get; set; } = true;
        /// <summary>Cuerpo inerte (muerto): ignora toda entrada, no se agacha ni toca la cámara; solo cae por gravedad.</summary>
        public bool Inerte { get; set; }
        /// <summary>Un menú (pantalla de inicio / resultados) necesita el cursor: no se vuelve a bloquear al hacer clic.</summary>
        public bool CursorLibre
        {
            get => _cursorLibre;
            set { _cursorLibre = value; BloquearCursor(!value); }
        }
        bool _cursorLibre;
        public bool Agachado { get; private set; }
        public bool Corriendo { get; private set; }
        public bool EnSuelo => _cc != null && _cc.isGrounded;
        public CharacterController Controlador => _cc;
        public InputAction AccionInteractuar { get; private set; }

        CharacterController _cc;
        InputAction _mover, _mirar, _correr, _agacharMantener, _agacharAlternar;
        Vector3 _velHorizontal;
        float _velY, _yaw, _pitch, _alturaActual;
        bool _agachadoAlternado;

        // Entrada externa (pruebas automáticas, cinemáticas): reemplaza al teclado mientras está activa.
        bool _usarExterna;
        Vector2 _extMover;
        bool _extCorrer, _extAgachar;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (camara == null && Camera.main != null && Camera.main.transform.IsChildOf(transform)) camara = Camera.main.transform;

            _mover = new InputAction("Mover", InputActionType.Value);
            _mover.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _mover.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _mover.AddBinding("<Gamepad>/leftStick");

            _mirar = new InputAction("Mirar", InputActionType.Value, "<Mouse>/delta");

            _correr = new InputAction("Correr", InputActionType.Button, "<Keyboard>/leftShift");
            _correr.AddBinding("<Keyboard>/rightShift");
            _correr.AddBinding("<Gamepad>/leftStickPress");

            _agacharMantener = new InputAction("AgacharMantener", InputActionType.Button, "<Keyboard>/leftCtrl");
            _agacharMantener.AddBinding("<Keyboard>/rightCtrl");
            _agacharAlternar = new InputAction("AgacharAlternar", InputActionType.Button, "<Keyboard>/c");
            _agacharAlternar.AddBinding("<Gamepad>/buttonEast");

            AccionInteractuar = new InputAction("Interactuar", InputActionType.Button, "<Keyboard>/e");
            AccionInteractuar.AddBinding("<Gamepad>/buttonWest");
        }

        void OnEnable()
        {
            _mover.Enable(); _mirar.Enable(); _correr.Enable();
            _agacharMantener.Enable(); _agacharAlternar.Enable(); AccionInteractuar.Enable();
        }

        void OnDisable()
        {
            _mover.Disable(); _mirar.Disable(); _correr.Disable();
            _agacharMantener.Disable(); _agacharAlternar.Disable(); AccionInteractuar.Disable();
        }

        void OnDestroy()
        {
            _mover.Dispose(); _mirar.Dispose(); _correr.Dispose();
            _agacharMantener.Dispose(); _agacharAlternar.Dispose(); AccionInteractuar.Dispose();
        }

        void Start()
        {
            _yaw = transform.eulerAngles.y;
            _pitch = 0f;
            _alturaActual = alturaDePie;
            AplicarAltura();
            BloquearCursor(!_cursorLibre);
        }

        void Update()
        {
            ManejarCursor();
            if (ControlHabilitado && Cursor.lockState == CursorLockMode.Locked) Mirar();
            if (!Inerte) Agacharse(Time.deltaTime);
            Mover(Time.deltaTime);
        }

        // ------------------------------------------------------------------ cursor
        void ManejarCursor()
        {
            if (_cursorLibre)
            {
                if (Cursor.lockState != CursorLockMode.None) BloquearCursor(false);
                return;
            }
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) BloquearCursor(false);
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) BloquearCursor(true);
        }

        void OnApplicationFocus(bool foco) { if (foco && isActiveAndEnabled) BloquearCursor(!_cursorLibre); }

        public static void BloquearCursor(bool bloquear)
        {
            Cursor.lockState = bloquear ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !bloquear;
        }

        // ------------------------------------------------------------------ mirar
        void Mirar()
        {
            Vector2 d = _mirar.ReadValue<Vector2>() * sensibilidad;
            _yaw += d.x;
            _pitch += invertirY ? d.y : -d.y;
            AplicarRotacion();
        }

        void AplicarRotacion()
        {
            _pitch = Mathf.Clamp(_pitch, -limitePitch, limitePitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (camara != null) camara.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        /// <summary>Orienta el cuerpo (yaw) y la cámara (pitch) hacia un punto del mundo.</summary>
        public void MirarHacia(Vector3 punto)
        {
            Vector3 origen = camara != null ? camara.position : transform.position + Vector3.up * (_alturaActual - ojosBajoCabeza);
            Vector3 d = punto - origen;
            _yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            _pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            AplicarRotacion();
        }

        // ------------------------------------------------------------------ agacharse
        void Agacharse(float dt)
        {
            bool quiere;
            if (_usarExterna) quiere = _extAgachar;
            else
            {
                if (ControlHabilitado && _agacharAlternar.WasPressedThisFrame()) _agachadoAlternado = !_agachadoAlternado;
                quiere = ControlHabilitado && (_agacharMantener.IsPressed() || _agachadoAlternado);
            }
            if (!quiere && Agachado && !PuedeLevantarse()) quiere = true; // hay techo encima
            Agachado = quiere;

            float objetivo = Agachado ? alturaAgachado : alturaDePie;
            if (!Mathf.Approximately(_alturaActual, objetivo))
            {
                _alturaActual = Mathf.MoveTowards(_alturaActual, objetivo, velocidadAgacharse * dt);
                AplicarAltura();
            }
        }

        bool PuedeLevantarse()
        {
            float r = _cc.radius * 0.9f;
            Vector3 desde = transform.position + Vector3.up * (_alturaActual - _cc.radius);
            float dist = alturaDePie - _alturaActual + 0.05f;
            return !Physics.SphereCast(desde, r, Vector3.up, out _, dist, ~0, QueryTriggerInteraction.Ignore);
        }

        void AplicarAltura()
        {
            _cc.height = _alturaActual;
            _cc.center = new Vector3(0f, _alturaActual / 2f, 0f);
            if (camara != null) camara.localPosition = new Vector3(0f, _alturaActual - ojosBajoCabeza, 0f);
        }

        public float AlturaActual => _alturaActual;

        // ------------------------------------------------------------------ mover
        void Mover(float dt)
        {
            Vector2 entrada = Inerte ? Vector2.zero : _usarExterna ? _extMover : (ControlHabilitado ? _mover.ReadValue<Vector2>() : Vector2.zero);
            entrada = Vector2.ClampMagnitude(entrada, 1f);
            bool correr = !Inerte && (_usarExterna ? _extCorrer : (ControlHabilitado && _correr.IsPressed()));
            Corriendo = correr && !Agachado && entrada.y > 0.1f;

            float vel = Agachado ? velocidadAgachado : (Corriendo ? velocidadCorrer : velocidadCaminar);
            Vector3 deseada = (transform.right * entrada.x + transform.forward * entrada.y) * vel;
            _velHorizontal = Vector3.MoveTowards(_velHorizontal, deseada, aceleracion * dt);

            if (_cc.isGrounded && _velY < 0f) _velY = -fuerzaAdherencia;
            else _velY += gravedad * dt;

            var flags = _cc.Move((_velHorizontal + Vector3.up * _velY) * dt);
            if ((flags & CollisionFlags.Above) != 0 && _velY > 0f) _velY = 0f;
        }

        /// <summary>Mueve al jugador instantáneamente (desactiva el CharacterController durante el salto).</summary>
        public void Teletransportar(Vector3 posicionPies, float? yaw = null)
        {
            _cc.enabled = false;
            transform.position = posicionPies;
            _cc.enabled = true;
            _velHorizontal = Vector3.zero;
            _velY = 0f;
            if (yaw.HasValue) { _yaw = yaw.Value; AplicarRotacion(); }
        }

        /// <summary>Sustituye la entrada del teclado (pruebas automáticas, cinemáticas). Ver LimpiarEntradaExterna.</summary>
        public void EstablecerEntradaExterna(Vector2 mover, bool correr = false, bool agachar = false)
        {
            _usarExterna = true;
            _extMover = mover;
            _extCorrer = correr;
            _extAgachar = agachar;
        }

        public void LimpiarEntradaExterna() { _usarExterna = false; _extMover = Vector2.zero; _extCorrer = _extAgachar = false; }
    }
}
