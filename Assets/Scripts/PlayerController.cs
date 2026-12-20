using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private float WalkSpeed = 5.5f;
    [SerializeField] private float RunningSpeed = 9f;
    [SerializeField] private float JumpForce = 8.5f;
    [SerializeField] private float Gravity = 20f;
    [SerializeField] private float LookSensitivity = 0.16f;
    [SerializeField] private float LookAngleLimit = 82f;
    [SerializeField] private float LookSmoothing = 26f;
    [SerializeField] private float GroundAcceleration = 38f;
    [SerializeField] private float GroundDeceleration = 30f;
    [SerializeField] private float AirAcceleration = 20f;
    [SerializeField] private float BaseFov = 72f;
    [SerializeField] private float SprintFovBoost = 7.5f;
    [SerializeField] private float BounceFovBoost = 11.5f;
    [SerializeField] private float ThirdPersonDistance = 4.5f;
    [SerializeField] private float ThirdPersonHeight = 1.9f;
    [SerializeField] private float ThirdPersonShoulder = 0.35f;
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
    private Vector3 smoothedPivotWorld;
    private Vector2 currentHorizontalVelocity;
    private Vector2 lastMoveInput;
    private float currentMoveSpeed;
    private float verticalSpeed;
    private float targetPitch;
    private float currentPitch;
    private float targetYaw;
    private float currentYaw;
    private float jumpTime;
    private float groundedTime;
    private float bounceSpeed;
    private float bobTimer;
    private float breathTimer;
    private float landingDip;
    private float landingDipVelocity;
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
    private bool pivotInitialized;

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
        targetYaw = currentYaw = transform.eulerAngles.y;
        targetPitch = currentPitch = 0f;
        smoothedPivotWorld = transform.position + Vector3.up * ThirdPersonHeight;
        pivotInitialized = true;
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

        // Allow subtle sprint transition when grounded; retain momentum in air
        if (characterController.isGrounded)
        {
            float targetSpeed = sprint ? RunningSpeed : WalkSpeed;
            currentMoveSpeed = Mathf.MoveTowards(currentMoveSpeed, targetSpeed, 28f * Mathf.Min(Time.deltaTime, 0.05f));
        }

        lastMoveInput = Vector2.ClampMagnitude(move, 1f);
        HandleMovement(lastMoveInput, currentMoveSpeed);
    }

    private void LateUpdate()
    {
        float step = Mathf.Min(Time.deltaTime, 0.05f);
        if (step <= 0f) return;

        // Smoothly damp yaw & pitch for ultra-clean FPP and TPP look response
        float lookLerp = 1f - Mathf.Exp(-LookSmoothing * step);
        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, lookLerp);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, lookLerp);
        transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);

        UpdateCameraRig(step);
        UpdateAvatarAnimation(characterController.isGrounded, step);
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
        targetYaw = currentYaw = point.eulerAngles.y;
        targetPitch = currentPitch = 0f;
        currentRoll = 0f;
        currentFov = BaseFov;
        currentThirdPersonDist = ThirdPersonDistance;
        smoothedPivotWorld = point.position + Vector3.up * ThirdPersonHeight;
        pivotInitialized = true;
        if (mainCamera != null)
        {
            mainCamera.fieldOfView = BaseFov;
            UpdateCameraRig(1f);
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
        lastMoveInput = Vector2.zero;
        verticalSpeed = 0f;
        jumpTime = 0f;
        groundedTime = 0f;
        bounceSpeed = 0f;
        bobTimer = 0f;
        landingDip = 0f;
        landingDipVelocity = 0f;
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
            if (!wasGrounded && preImpactVerticalSpeed < -3.5f)
            {
                float impact = Mathf.Clamp(-preImpactVerticalSpeed * 0.011f, 0.03f, 0.20f);
                landingDipVelocity = impact * 12f;
                avatarScaleY = Mathf.Clamp(1f - impact * 0.72f, 0.80f, 1f);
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
        float accel = grounded
            ? (targetVelocity.sqrMagnitude > currentHorizontalVelocity.sqrMagnitude ? GroundAcceleration : GroundDeceleration)
            : AirAcceleration;
        currentHorizontalVelocity = Vector2.MoveTowards(currentHorizontalVelocity, targetVelocity, accel * step);
        Vector3 horizontal = transform.forward * currentHorizontalVelocity.y + transform.right * currentHorizontalVelocity.x;

        activePlatform = null;
        CollisionFlags collision = characterController.Move((horizontal + Vector3.up * moveVertical) * step + travel);
        if ((collision & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
            verticalSpeed = 0f;

        wasGrounded = grounded;
    }

    private void UpdateCameraRig(float step)
    {
        if (mainCamera == null) return;

        bool grounded = characterController.isGrounded;
        float smoothFast = 1f - Mathf.Exp(-18f * step);
        float smoothMed = 1f - Mathf.Exp(-10f * step);
        float smoothMode = 1f - Mathf.Exp(-8.5f * step);
        float planarSpeed = currentHorizontalVelocity.magnitude;
        float speedRatio = Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, RunningSpeed));

        // Critically-damped spring feel for landing dip
        landingDip += landingDipVelocity * step;
        landingDipVelocity -= (landingDip * 95f + landingDipVelocity * 14f) * step;
        landingDip = Mathf.Clamp(landingDip, -0.05f, 0.24f);

        // Smooth blend between First-Person (0) and Third-Person (1)
        cameraModeBlend = Mathf.Lerp(cameraModeBlend, isThirdPerson ? 1f : 0f, smoothMode);

        // Subtle headbob + calm breathing idle in first-person
        Vector3 bobOffset = Vector3.zero;
        breathTimer += step * 1.45f;
        float breathY = Mathf.Sin(breathTimer) * 0.012f * (1f - cameraModeBlend);
        if (grounded && planarSpeed > 0.35f)
        {
            float bobRate = Mathf.Lerp(7.2f, 12.2f, speedRatio);
            bobTimer += step * bobRate;
            float bobAmp = Mathf.Lerp(0.022f, 0.056f, speedRatio) * (1f - cameraModeBlend);
            bobOffset.y = Mathf.Sin(bobTimer) * bobAmp + breathY;
            bobOffset.x = Mathf.Cos(bobTimer * 0.5f) * bobAmp * 0.5f;
        }
        else
        {
            bobTimer = 0f;
            bobOffset.y = breathY;
        }

        // First-person world pose
        Quaternion yawRot = Quaternion.Euler(0f, currentYaw, 0f);
        Quaternion lookRot = Quaternion.Euler(currentPitch, currentYaw, 0f);
        Vector3 fpWorldPos = transform.position + yawRot * (cameraBaseLocalPos + bobOffset) + Vector3.down * landingDip;

        // Third-person world pose around a smoothly damped pivot (zero micro-jitter on steps/platforms)
        Vector3 targetPivotWorld = transform.position + Vector3.up * (ThirdPersonHeight - landingDip * 0.45f)
                                   + yawRot * (Vector3.right * ThirdPersonShoulder);
        if (!pivotInitialized)
        {
            smoothedPivotWorld = targetPivotWorld;
            pivotInitialized = true;
        }
        else
        {
            float pivotXZ = 1f - Mathf.Exp(-24f * step);
            float pivotY = 1f - Mathf.Exp(-14f * step);
            smoothedPivotWorld.x = Mathf.Lerp(smoothedPivotWorld.x, targetPivotWorld.x, pivotXZ);
            smoothedPivotWorld.z = Mathf.Lerp(smoothedPivotWorld.z, targetPivotWorld.z, pivotXZ);
            smoothedPivotWorld.y = Mathf.Lerp(smoothedPivotWorld.y, targetPivotWorld.y, pivotY);
        }

        Vector3 backDirWorld = lookRot * Vector3.back;
        float desiredDist = ThirdPersonDistance;
        if (cameraModeBlend > 0.02f)
        {
            if (Physics.SphereCast(smoothedPivotWorld, 0.24f, backDirWorld, out RaycastHit hit,
                    desiredDist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(transform))
                    desiredDist = Mathf.Clamp(hit.distance - 0.18f, 0.65f, desiredDist);
            }
        }

        currentThirdPersonDist = Mathf.Lerp(currentThirdPersonDist, desiredDist, smoothFast);
        Vector3 tpWorldPos = smoothedPivotWorld + backDirWorld * currentThirdPersonDist;

        // Blend position cleanly in world space (smooth ease curve)
        float easedBlend = cameraModeBlend * cameraModeBlend * (3f - 2f * cameraModeBlend);
        mainCamera.transform.position = Vector3.Lerp(fpWorldPos, tpWorldPos, easedBlend);

        // Subtle strafe roll
        float targetRoll = -lastMoveInput.x * Mathf.Lerp(1.6f, 0.7f, easedBlend);
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, smoothMed);
        mainCamera.transform.rotation = Quaternion.Euler(currentPitch, currentYaw, currentRoll);

        // Dynamic FOV kick on sprint & bounce
        bounceFovPulse = Mathf.MoveTowards(bounceFovPulse, 0f, step * 2.1f);
        float sprintFactor = Mathf.Clamp01((planarSpeed - WalkSpeed) / Mathf.Max(0.1f, RunningSpeed - WalkSpeed));
        float targetFov = BaseFov + sprintFactor * SprintFovBoost + bounceFovPulse * BounceFovBoost + easedBlend * 2.5f;
        currentFov = Mathf.Lerp(currentFov, targetFov, 1f - Mathf.Exp(-7.5f * step));
        mainCamera.fieldOfView = currentFov;
    }

    private void UpdateAvatarAnimation(bool grounded, float step)
    {
        if (avatarRoot == null || !avatarRoot.gameObject.activeSelf) return;

        float smooth = 1f - Mathf.Exp(-14f * step);
        float planarSpeed = currentHorizontalVelocity.magnitude;
        float speedRatio = Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, RunningSpeed));

        // Subtle squash & stretch recovery
        avatarScaleY = Mathf.Lerp(avatarScaleY, 1f, 1f - Mathf.Exp(-11f * step));
        float xzScale = 1f / Mathf.Sqrt(Mathf.Max(0.55f, avatarScaleY));
        avatarRoot.localScale = new Vector3(xzScale, avatarScaleY, xzScale);

        // Smooth forward/side lean + subtle breathing bob
        float pitchLean = grounded ? (currentHorizontalVelocity.y / Mathf.Max(1f, RunningSpeed)) * 9f : -Mathf.Clamp(verticalSpeed * 1.15f, -12f, 12f);
        float rollLean = -(currentHorizontalVelocity.x / Mathf.Max(1f, RunningSpeed)) * 10f;
        avatarRoot.localRotation = Quaternion.Slerp(avatarRoot.localRotation, Quaternion.Euler(pitchLean, 0f, rollLean), smooth);

        // Procedural arm & leg swing + idle calm posture
        float legAngle = 0f;
        if (grounded && planarSpeed > 0.2f)
        {
            stridePhase += step * Mathf.Lerp(8f, 14.5f, speedRatio);
            legAngle = Mathf.Sin(stridePhase) * Mathf.Lerp(16f, 44f, speedRatio);
        }
        else if (!grounded)
        {
            legAngle = Mathf.Clamp(verticalSpeed * 2.2f, -18f, 24f);
        }

        float idleSway = (grounded && planarSpeed <= 0.2f) ? Mathf.Sin(breathTimer) * 2.5f : 0f;
        Quaternion legA = Quaternion.Euler(legAngle, 0f, 0f);
        Quaternion legB = Quaternion.Euler(-legAngle, 0f, 0f);
        if (leftLeg != null) leftLeg.localRotation = Quaternion.Slerp(leftLeg.localRotation, legA, smooth);
        if (rightLeg != null) rightLeg.localRotation = Quaternion.Slerp(rightLeg.localRotation, legB, smooth);
        if (leftArm != null) leftArm.localRotation = Quaternion.Slerp(leftArm.localRotation, legB * Quaternion.Euler(idleSway, 0f, 5f), smooth);
        if (rightArm != null) rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, legA * Quaternion.Euler(-idleSway, 0f, -5f), smooth);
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
        targetPitch = Mathf.Clamp(targetPitch - delta.y * LookSensitivity, -LookAngleLimit, LookAngleLimit);
        targetYaw += delta.x * LookSensitivity;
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