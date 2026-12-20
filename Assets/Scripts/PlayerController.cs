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
    [SerializeField] private float GroundAcceleration = 42f;
    [SerializeField] private float AirAcceleration = 18f;
    [SerializeField] private float BaseFov = 72f;
    [SerializeField] private float SprintFovBoost = 7f;
    [SerializeField] private float BounceFovBoost = 11f;
    [SerializeField] private float ThirdPersonDistance = 4.2f;
    [SerializeField] private float ThirdPersonHeight = 1.95f;
    [SerializeField] private Joystick touchJoystick;
    [SerializeField] private ParkourTouchLook touchLook;

    private const float JumpBuffer = 0.16f;
    private const float CoyoteTime = 0.12f;
    private Camera mainCamera;
    private CharacterController characterController;
    private InputAction moveInput;
    private InputAction runInput;
    private InputAction jumpInput;
    private MovingPlatform activePlatform;
    private Transform avatarRoot;
    private Transform leftLeg;
    private Transform rightLeg;
    private Transform leftArm;
    private Transform rightArm;
    private Vector3 cameraBaseLocalPos;
    private Vector2 currentHorizontalVelocity;
    private float currentMoveSpeed;
    private float verticalSpeed;
    private float lookAngle;
    private float jumpTime;
    private float groundedTime;
    private float bounceSpeed;
    private float bobTimer;
    private float landingDip;
    private float currentRoll;
    private float currentFov;
    private float bounceFovPulse;
    private float cameraModeBlend;
    private float currentThirdPersonDist;
    private float stridePhase;
    private float avatarScaleY = 1f;
    private bool isThirdPerson;
    private bool isBounceActive;
    private bool wasGrounded = true;
    private bool controlsPaused;

    public bool AcceptsInput => isActiveAndEnabled && !controlsPaused;
    public bool IsThirdPerson => isThirdPerson;
    public event System.Action<bool> CameraModeChanged;

    public void BindAvatar(Transform root, Transform lLeg, Transform rLeg, Transform lArm, Transform rArm)
    {
        avatarRoot = root;
        leftLeg = lLeg;
        rightLeg = rLeg;
        leftArm = lArm;
        rightArm = rArm;
        if (avatarRoot != null)
            avatarRoot.gameObject.SetActive(isThirdPerson);
    }

    public void ToggleCameraMode()
    {
        SetCameraMode(!isThirdPerson);
    }

    public void SetCameraMode(bool thirdPerson)
    {
        if (isThirdPerson == thirdPerson) return;
        isThirdPerson = thirdPerson;
        if (avatarRoot != null)
            avatarRoot.gameObject.SetActive(isThirdPerson);
        CameraModeChanged?.Invoke(isThirdPerson);
    }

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
        if (mainCamera != null)
        {
            cameraBaseLocalPos = mainCamera.transform.localPosition;
            currentFov = BaseFov;
            currentThirdPersonDist = ThirdPersonDistance;
            mainCamera.fieldOfView = BaseFov;
        }
        characterController = GetComponent<CharacterController>();
        moveInput = InputSystem.actions?.FindAction("Move");
        runInput = InputSystem.actions?.FindAction("Sprint");
        jumpInput = InputSystem.actions?.FindAction("Jump");
        currentMoveSpeed = WalkSpeed;
    }

    private void Update()
    {
        if (!AcceptsInput) return;
        if (Keyboard.current?.vKey.wasPressedThisFrame == true)
            ToggleCameraMode();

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
        currentRoll = 0f;
        currentFov = BaseFov;
        currentThirdPersonDist = ThirdPersonDistance;
        if (mainCamera != null)
        {
            mainCamera.fieldOfView = BaseFov;
            UpdateCameraFeel(Vector2.zero, true, 1f);
        }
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
        currentHorizontalVelocity = Vector2.zero;
        verticalSpeed = 0f;
        jumpTime = 0f;
        groundedTime = 0f;
        bounceSpeed = 0f;
        bobTimer = 0f;
        landingDip = 0f;
        bounceFovPulse = 0f;
        stridePhase = 0f;
        avatarScaleY = 1f;
        isBounceActive = false;
        wasGrounded = true;
        activePlatform = null;
    }

    private void HandleMovement(Vector2 input, float speed)
    {
        float step = Mathf.Min(Time.deltaTime, 0.05f);
        bool grounded = characterController.isGrounded;
        float preImpactVerticalSpeed = verticalSpeed;
        groundedTime = grounded ? CoyoteTime : Mathf.Max(0, groundedTime - step);
        Vector3 travel = grounded && activePlatform != null ? activePlatform.PlatformDelta : Vector3.zero;
        float moveVertical;

        if (bounceSpeed > 0f || (jumpTime > 0f && groundedTime > 0f))
        {
            isBounceActive = bounceSpeed > 0f;
            verticalSpeed = isBounceActive ? bounceSpeed : JumpForce;
            if (isBounceActive) bounceFovPulse = 1f;
            avatarScaleY = isBounceActive ? 1.18f : 1.10f;
            bounceSpeed = 0f;
            jumpTime = 0f;
            groundedTime = 0f;
            moveVertical = verticalSpeed;
        }
        else if (grounded)
        {
            if (!wasGrounded && preImpactVerticalSpeed < -4f)
            {
                float impact = Mathf.Clamp(-preImpactVerticalSpeed * 0.012f, 0.04f, 0.22f);
                landingDip = impact;
                avatarScaleY = Mathf.Clamp(1f - impact * 0.75f, 0.80f, 1f);
            }
            isBounceActive = false;
            verticalSpeed = -2f;
            moveVertical = verticalSpeed;
        }
        else
        {
            // Variable jump height: releasing jump early gives tighter air control.
            bool jumpHeld = jumpInput?.IsPressed() ?? (Keyboard.current?.spaceKey.isPressed == true);
            if (!isBounceActive && verticalSpeed > 0f && !jumpHeld)
                verticalSpeed *= Mathf.Exp(-6.5f * step);

            // Velocity-Verlet (midpoint) integration for deterministic jump height across framerates.
            float halfGravity = 0.5f * Gravity * step;
            verticalSpeed -= halfGravity;
            moveVertical = verticalSpeed;
            verticalSpeed -= halfGravity;
        }

        jumpTime = Mathf.Max(0, jumpTime - step);
        Vector2 targetVelocity = input * speed;
        float accel = grounded ? GroundAcceleration : AirAcceleration;
        currentHorizontalVelocity = Vector2.MoveTowards(currentHorizontalVelocity, targetVelocity, accel * step);
        Vector3 horizontal = transform.forward * currentHorizontalVelocity.y + transform.right * currentHorizontalVelocity.x;

        activePlatform = null;
        CollisionFlags collision = characterController.Move((horizontal + Vector3.up * moveVertical) * step + travel);
        if ((collision & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
            verticalSpeed = 0f;

        wasGrounded = grounded;
        UpdateCameraFeel(input, grounded, step);
        UpdateAvatarAnimation(input, grounded, step);
    }

    private void UpdateCameraFeel(Vector2 input, bool grounded, float step)
    {
        if (mainCamera == null) return;

        float smoothFast = 1f - Mathf.Exp(-14f * step);
        float smoothMed = 1f - Mathf.Exp(-9f * step);
        float planarSpeed = currentHorizontalVelocity.magnitude;
        float speedRatio = Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, RunningSpeed));

        // Smooth blend between First-Person (0) and Third-Person (1)
        cameraModeBlend = Mathf.Lerp(cameraModeBlend, isThirdPerson ? 1f : 0f, smoothMed);

        // Subtle headbob when moving on ground in first-person
        Vector3 bobOffset = Vector3.zero;
        if (grounded && planarSpeed > 0.35f)
        {
            float bobRate = Mathf.Lerp(7.5f, 12.5f, speedRatio);
            bobTimer += step * bobRate;
            float bobAmp = Mathf.Lerp(0.025f, 0.065f, speedRatio) * (1f - cameraModeBlend);
            bobOffset.y = Mathf.Sin(bobTimer) * bobAmp;
            bobOffset.x = Mathf.Cos(bobTimer * 0.5f) * bobAmp * 0.55f;
        }
        else
        {
            bobTimer = 0f;
        }

        // Smooth landing dip recovery
        landingDip = Mathf.MoveTowards(landingDip, 0f, step * 1.25f);
        Vector3 fpTarget = cameraBaseLocalPos + bobOffset + Vector3.down * landingDip;

        // Third-person orbit position with collision pullback
        Quaternion lookRot = Quaternion.Euler(lookAngle, 0f, 0f);
        Vector3 pivotLocal = new Vector3(0f, ThirdPersonHeight - landingDip * 0.5f, 0f);
        Vector3 backDirLocal = lookRot * Vector3.back;
        float desiredDist = ThirdPersonDistance;

        if (cameraModeBlend > 0.02f)
        {
            Vector3 pivotWorld = transform.TransformPoint(pivotLocal);
            Vector3 backDirWorld = transform.TransformDirection(backDirLocal);
            if (Physics.SphereCast(pivotWorld, 0.22f, backDirWorld, out RaycastHit hit,
                    desiredDist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(transform))
                    desiredDist = Mathf.Clamp(hit.distance - 0.15f, 0.6f, desiredDist);
            }
        }

        currentThirdPersonDist = Mathf.Lerp(currentThirdPersonDist, desiredDist, smoothFast);
        Vector3 tpTarget = pivotLocal + backDirLocal * currentThirdPersonDist;

        Vector3 blendedTarget = Vector3.Lerp(fpTarget, tpTarget, cameraModeBlend);
        mainCamera.transform.localPosition = Vector3.Lerp(mainCamera.transform.localPosition, blendedTarget, smoothFast);

        // Subtle strafe Dutch roll + pitch
        float targetRoll = -input.x * (isThirdPerson ? 0.9f : 1.8f);
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, smoothMed);
        mainCamera.transform.localRotation = Quaternion.Euler(lookAngle, 0f, currentRoll);

        // Dynamic FOV kick on sprint & bounce
        bounceFovPulse = Mathf.MoveTowards(bounceFovPulse, 0f, step * 2.2f);
        float sprintFactor = Mathf.Clamp01((planarSpeed - WalkSpeed) / Mathf.Max(0.1f, RunningSpeed - WalkSpeed));
        float targetFov = BaseFov + sprintFactor * SprintFovBoost + bounceFovPulse * BounceFovBoost + cameraModeBlend * 3f;
        currentFov = Mathf.Lerp(currentFov, targetFov, 1f - Mathf.Exp(-8f * step));
        mainCamera.fieldOfView = currentFov;
    }

    private void UpdateAvatarAnimation(Vector2 input, bool grounded, float step)
    {
        if (avatarRoot == null || !avatarRoot.gameObject.activeSelf) return;

        float smooth = 1f - Mathf.Exp(-12f * step);
        float planarSpeed = currentHorizontalVelocity.magnitude;
        float speedRatio = Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, RunningSpeed));

        // Subtle squash & stretch recovery
        avatarScaleY = Mathf.Lerp(avatarScaleY, 1f, 1f - Mathf.Exp(-10f * step));
        float xzScale = 1f / Mathf.Sqrt(Mathf.Max(0.5f, avatarScaleY));
        avatarRoot.localScale = new Vector3(xzScale, avatarScaleY, xzScale);

        // Smooth forward/side lean based on velocity
        float pitchLean = grounded ? (currentHorizontalVelocity.y / Mathf.Max(1f, RunningSpeed)) * 8f : -Mathf.Clamp(verticalSpeed * 1.2f, -12f, 12f);
        float rollLean = -(currentHorizontalVelocity.x / Mathf.Max(1f, RunningSpeed)) * 10f;
        avatarRoot.localRotation = Quaternion.Slerp(avatarRoot.localRotation, Quaternion.Euler(pitchLean, 0f, rollLean), smooth);

        // Procedural arm & leg swing
        float legAngle = 0f;
        if (grounded && planarSpeed > 0.25f)
        {
            stridePhase += step * Mathf.Lerp(8f, 14f, speedRatio);
            legAngle = Mathf.Sin(stridePhase) * Mathf.Lerp(18f, 42f, speedRatio);
        }
        else if (!grounded)
        {
            legAngle = 22f;
        }

        Quaternion legA = Quaternion.Euler(legAngle, 0f, 0f);
        Quaternion legB = Quaternion.Euler(-legAngle, 0f, 0f);
        if (leftLeg != null) leftLeg.localRotation = Quaternion.Slerp(leftLeg.localRotation, legA, smooth);
        if (rightLeg != null) rightLeg.localRotation = Quaternion.Slerp(rightLeg.localRotation, legB, smooth);
        if (leftArm != null) leftArm.localRotation = Quaternion.Slerp(leftArm.localRotation, legB * Quaternion.Euler(0f, 0f, 5f), smooth);
        if (rightArm != null) rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, legA * Quaternion.Euler(0f, 0f, -5f), smooth);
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
        mainCamera.transform.localRotation = Quaternion.Euler(lookAngle, 0f, currentRoll);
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