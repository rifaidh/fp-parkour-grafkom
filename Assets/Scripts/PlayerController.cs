using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private float WalkSpeed = 5.5f;
    [SerializeField] private float RunningSpeed = 9f;
    [SerializeField] private float JumpForce = 8.5f;
    [SerializeField] private float Gravity = 20f;
    [SerializeField] private float LookSensitivity = 0.2f;
    [SerializeField] private float LookAngleLimit = 85f;
    [SerializeField] private Joystick touchJoystick;
    [SerializeField] private ParkourTouchLook touchLook;

    private const float JumpBuffer = 0.14f;
    private const float CoyoteTime = 0.10f;
    private Camera mainCamera;
    private CharacterController characterController;
    private InputAction moveInput;
    private InputAction runInput;
    private InputAction jumpInput;
    private MovingPlatform activePlatform;
    private float currentMoveSpeed;
    private float verticalSpeed;
    private float lookAngle;
    private float jumpTime;
    private float groundedTime;
    private float bounceSpeed;
    private bool controlsPaused;

    public bool AcceptsInput => isActiveAndEnabled && !controlsPaused;

    public void BindTouch(Joystick joystick, ParkourTouchLook swipe)
    {
        touchJoystick = joystick;
        touchLook = swipe;
    }

    public void SetControlsPaused(bool paused)
    {
        controlsPaused = paused;
        jumpTime = 0f;
        if (touchLook != null) touchLook.ConsumeDelta();
    }

    private void Awake()
    {
        mainCamera = GetComponentInChildren<Camera>(true);
        characterController = GetComponent<CharacterController>();
        moveInput = InputSystem.actions?.FindAction("Move");
        runInput = InputSystem.actions?.FindAction("Sprint");
        jumpInput = InputSystem.actions?.FindAction("Jump");
        currentMoveSpeed = WalkSpeed;
    }

    private void Update()
    {
        if (!AcceptsInput) return;
        UpdateDesktopLook();
        if (touchLook != null && touchLook.isActiveAndEnabled)
            HandleLooking(touchLook.ConsumeDelta());

        if (jumpInput?.WasPressedThisFrame() == true ||
            (jumpInput == null && Keyboard.current?.spaceKey.wasPressedThisFrame == true))
            QueueJump();

        Vector2 move = moveInput?.ReadValue<Vector2>() ?? ReadKeyboard();
        if (touchJoystick != null && touchJoystick.isActiveAndEnabled &&
            touchJoystick.Direction.sqrMagnitude > move.sqrMagnitude)
            move = touchJoystick.Direction;

        bool sprint = runInput?.IsPressed() ?? (Keyboard.current?.shiftKey.isPressed == true);

        // Kunci perubahan kecepatan Sprint hanya saat menyentuh tanah (isGrounded)
        if (characterController.isGrounded)
            currentMoveSpeed = sprint ? RunningSpeed : WalkSpeed;

        HandleMovement(Vector2.ClampMagnitude(move, 1f), currentMoveSpeed);
    }

    public void QueueJump()
    {
        if (AcceptsInput)
            jumpTime = JumpBuffer;
    }

    public void Bounce(float speed)
    {
        if (AcceptsInput)
            bounceSpeed = Mathf.Max(speed, bounceSpeed);
    }

    public void Respawn(Transform point)
    {
        characterController.enabled = false;
        transform.SetPositionAndRotation(point.position, point.rotation);
        characterController.enabled = true;
        ClearMovement();
        lookAngle = 0f;
        mainCamera.transform.localRotation = Quaternion.identity;
    }

    private void OnDisable()
    {
        ClearMovement();
        if (touchLook != null)
            touchLook.ConsumeDelta();
    }

    private void ClearMovement()
    {
        currentMoveSpeed = WalkSpeed;
        verticalSpeed = 0f;
        jumpTime = 0f;
        groundedTime = 0f;
        bounceSpeed = 0f;
        activePlatform = null;
    }

    private void HandleMovement(Vector2 input, float speed)
    {
        float step = Time.deltaTime;
        bool grounded = characterController.isGrounded;
        groundedTime = grounded ? CoyoteTime : Mathf.Max(0, groundedTime - step);
        Vector3 travel = grounded && activePlatform != null ? activePlatform.PlatformDelta : Vector3.zero;

        if (bounceSpeed > 0f || (jumpTime > 0f && groundedTime > 0f))
        {
            verticalSpeed = bounceSpeed > 0f ? bounceSpeed : JumpForce;
            bounceSpeed = 0f;
            jumpTime = 0f;
            groundedTime = 0f;
        }
        else if (grounded)
        {
            verticalSpeed = -2f;
        }
        else
        {
            verticalSpeed -= Gravity * step;
        }

        jumpTime = Mathf.Max(0, jumpTime - step);
        Vector3 horizontal = (transform.forward * input.y + transform.right * input.x) * speed;

        activePlatform = null;
        CollisionFlags collision = characterController.Move((horizontal + Vector3.up * verticalSpeed) * step + travel);
        if ((collision & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
            verticalSpeed = 0f;
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y > 0.5f && hit.collider.TryGetComponent(out MovingPlatform platform))
            activePlatform = platform;
    }

    private void UpdateDesktopLook()
    {
        var mouse = Mouse.current;
        if (UnityEngine.Device.Application.isMobilePlatform || mouse == null) return;

        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            SetCursorLocked(false);
        else if (mouse.rightButton.wasPressedThisFrame)
            SetCursorLocked(true);

        if (Cursor.lockState == CursorLockMode.Locked)
            HandleLooking(mouse.delta.ReadValue());
    }

    public static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void HandleLooking(Vector2 delta)
    {
        if (delta == Vector2.zero) return;
        lookAngle = Mathf.Clamp(lookAngle - delta.y * LookSensitivity, -LookAngleLimit, LookAngleLimit);
        mainCamera.transform.localRotation = Quaternion.Euler(lookAngle, 0f, 0f);
        transform.Rotate(0f, delta.x * LookSensitivity, 0f);
    }

    private static Vector2 ReadKeyboard()
    {
        var keys = Keyboard.current;
        if (keys == null) return Vector2.zero;
        return new Vector2(
            (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f),
            (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f));
    }
}