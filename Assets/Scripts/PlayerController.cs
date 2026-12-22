using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private float WalkSpeed = 5.8f;
    [SerializeField] private float RunningSpeed = 9.2f;
    [SerializeField] private float JumpForce = 9.2f;
    [SerializeField] private float Gravity = 27.5f;
    [SerializeField] private float LookSensitivity = 0.16f;
    [SerializeField] private float LookAngleLimit = 82f;
    [SerializeField] private float LookSmoothing = 26f;
    [SerializeField] private float GroundAcceleration = 42f;
    [SerializeField] private float GroundDeceleration = 32f;
    [SerializeField] private float AirAcceleration = 22f;
    [SerializeField] private float BaseFov = 72f;
    [SerializeField] private float SprintFovBoost = 7.5f;
    [SerializeField] private float BounceFovBoost = 11.5f;
    [SerializeField] private float SlideSpeedBoost = 11.2f;
    [SerializeField] private float SlideEndSpeed = 7.4f;
    [SerializeField] private float SlideDuration = 0.36f;
    [SerializeField] private float SlideCooldown = 0.28f;
    [SerializeField] private float VaultDuration = 0.44f;
    [SerializeField] private float ThirdPersonDistance = 4.6f;
    [SerializeField] private float ThirdPersonHeight = 1.92f;
    [SerializeField] private float ThirdPersonShoulder = 0.35f;
    [SerializeField] private Joystick touchJoystick;
    [SerializeField] private ParkourTouchLook touchLook;

    private const float StandingHeight = 1.74f;
    private const float StandingCenterY = 0.87f;
    private const float StandingEyeY = 1.61f;
    private const float SlideHeight = 0.88f;
    private const float SlideCenterY = 0.44f;
    private const float SlideEyeY = 0.78f;
    private const float JumpBuffer = 0.16f;
    private const float CoyoteTime = 0.12f;

    [System.Serializable]
    public struct AvatarRig
    {
        public Transform Root;
        public Transform Hips;
        public Transform Torso;
        public Transform Head;
        public Transform Ponytail;
        public Transform PonytailTip;
        public Transform LeftUpperArm;
        public Transform LeftForeArm;
        public Transform RightUpperArm;
        public Transform RightForeArm;
        public Transform LeftThigh;
        public Transform LeftShin;
        public Transform RightThigh;
        public Transform RightShin;
    }

    private Camera mainCamera;
    private CharacterController characterController;
    private InputAction moveInput;
    private InputAction runInput;
    private InputAction jumpInput;
    private MovingPlatform activePlatform;
    [SerializeField] private AvatarRig avatar;
    private Vector3 cameraBaseLocalPos;
    private Vector3 smoothedPivotWorld;
    private Vector3 worldHorizontalVelocity;
    private Vector3 knockbackVelocity;
    private Vector3 slideWorldDirection = Vector3.forward;
    private Vector2 lastMoveInput;
    private float currentMoveSpeed;
    private float verticalSpeed;
    private float targetPitch;
    private float currentPitch;
    private float targetYaw;
    private float currentYaw;
    private float avatarYaw;
    private float avatarTurnVelocity;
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
    private float currentEyeY = StandingEyeY;
    private float slideTimer;
    private float slideCooldownTimer;
    private float slideBlend;
    private float vaultTimer;
    private float vaultBlend;
    private float landAnimBlend;
    private float airRiseBlend;
    private float airFallBlend;
    private float slideStartSpeed;
    private float staggerTimer;
    private float staggerCooldown;
    private float shakeIntensity;
    private float hangProgress;
    private float hangCooldown;
    private float hangBlend;
    private float hangDuration = 1.0f;
    private Vector3 hangStartPos;
    private Vector3 hangEndPos;
    private Vector3 hangDir = Vector3.forward;
    private bool isHanging;
    private bool isSliding;
    private bool isThirdPerson;
    private bool isBounceActive;
    private bool wasGrounded = true;
    private bool controlsPaused;
    private bool pivotInitialized;

    public bool AcceptsInput => isActiveAndEnabled && !controlsPaused;
    public bool IsThirdPerson => isThirdPerson;
    public bool IsSliding => isSliding;
    public bool IsHanging => isHanging;
    public float SlideRemainingNormalized => isSliding ? Mathf.Clamp01(slideTimer / Mathf.Max(0.01f, SlideDuration)) : 0f;
    public float SlideCooldownNormalized => Mathf.Clamp01(slideCooldownTimer / Mathf.Max(0.01f, SlideCooldown));
    public event System.Action<bool> CameraModeChanged;

    public void BindAvatar(AvatarRig rig)
    {
        avatar = rig;
        if (avatar.Root != null)
            avatar.Root.gameObject.SetActive(isThirdPerson);
    }

    public void ToggleCameraMode()
    {
        SetCameraMode(!isThirdPerson);
    }

    public void SetCameraMode(bool thirdPerson)
    {
        ParkourLevelCatalog.IsThirdPerson = thirdPerson;
        if (isThirdPerson == thirdPerson) return;
        isThirdPerson = thirdPerson;
        if (avatar.Root != null)
            avatar.Root.gameObject.SetActive(isThirdPerson);
        CameraModeChanged?.Invoke(isThirdPerson);
    }

    public void StartHang(Vector3 barStartWorld, Vector3 barEndWorld)
    {
        if (!AcceptsInput || isHanging || hangCooldown > 0f)
            return;

        if (isSliding) EndSlide();

        Vector3 span = barEndWorld - barStartWorld;
        span.y = 0f;
        float dist = span.magnitude;
        if (dist < 0.5f) return;

        hangDir = span / dist;
        // Project player entry point onto the bar so grabbing mid-jump feels seamless & never teleports backward
        float along = Vector3.Dot(transform.position - barStartWorld, hangDir);
        along = Mathf.Clamp(along, 0f, dist * 0.65f);
        Vector3 entryBar = barStartWorld + hangDir * along;

        hangStartPos = new Vector3(entryBar.x, barStartWorld.y - StandingHeight * 0.92f, entryBar.z);
        hangEndPos = new Vector3(barEndWorld.x, barEndWorld.y - StandingHeight * 0.92f, barEndWorld.z);
        hangDuration = Mathf.Max(0.45f, Vector3.Distance(hangStartPos, hangEndPos) / 7.2f);
        hangProgress = 0f;
        isHanging = true;
        verticalSpeed = 0f;
        bounceSpeed = 0f;
        jumpTime = 0f;
        worldHorizontalVelocity = hangDir * 7.2f;
    }

    private void ReleaseHang(bool jumpBoost)
    {
        if (!isHanging) return;
        isHanging = false;
        hangCooldown = 0.55f;
        worldHorizontalVelocity = hangDir * (jumpBoost ? 8.6f : 6.4f);
        verticalSpeed = jumpBoost ? JumpForce * 0.88f : 4.2f;
        bounceFovPulse = Mathf.Max(bounceFovPulse, 0.25f);
    }

    public void TriggerSlide()
    {
        if (!AcceptsInput || isSliding || slideCooldownTimer > 0f || !characterController.isGrounded || vaultTimer > 0f)
            return;

        Vector3 wishWorld = GetCameraRelativeInput(lastMoveInput);
        if (wishWorld.sqrMagnitude > 0.04f)
            slideWorldDirection = wishWorld.normalized;
        else if (worldHorizontalVelocity.sqrMagnitude > 0.25f)
            slideWorldDirection = worldHorizontalVelocity.normalized;
        else
            slideWorldDirection = Quaternion.Euler(0f, isThirdPerson ? avatarYaw : currentYaw, 0f) * Vector3.forward;

        isSliding = true;
        slideTimer = SlideDuration;

        // Smooth initial burst with capped momentum so slide feels powerful yet controlled
        slideStartSpeed = Mathf.Clamp(Mathf.Max(SlideSpeedBoost, worldHorizontalVelocity.magnitude + 1.8f), RunningSpeed * 0.9f, SlideSpeedBoost + 1.2f);
        worldHorizontalVelocity = slideWorldDirection * slideStartSpeed;
        SetColliderHeight(SlideHeight, SlideCenterY);
    }

    public void TriggerVault(float forwardBoost = 10.2f)
    {
        if (!AcceptsInput || vaultTimer > 0f)
            return;

        if (isSliding && CanStandUp())
            EndSlide();

        vaultTimer = VaultDuration;
        isBounceActive = false;
        verticalSpeed = Mathf.Max(verticalSpeed, 7.8f);
        Vector3 wishWorld = GetCameraRelativeInput(lastMoveInput);
        Vector3 dir = wishWorld.sqrMagnitude > 0.04f
            ? wishWorld.normalized
            : (worldHorizontalVelocity.sqrMagnitude > 0.25f ? worldHorizontalVelocity.normalized : Quaternion.Euler(0f, currentYaw, 0f) * Vector3.forward);
        worldHorizontalVelocity = dir * Mathf.Clamp(Mathf.Max(worldHorizontalVelocity.magnitude, forwardBoost), forwardBoost, forwardBoost + 0.8f);
        jumpTime = 0f;
        groundedTime = 0f;
        bounceFovPulse = Mathf.Max(bounceFovPulse, 0.35f);
    }

    public void ApplyKnockback(Vector3 worldImpulse, float upwardPop = 4.2f)
    {
        if (!AcceptsInput || staggerCooldown > 0f)
            return;

        staggerCooldown = 0.45f;
        staggerTimer = 0.34f;
        shakeIntensity = 0.16f;
        knockbackVelocity = worldImpulse;
        if (characterController.isGrounded || verticalSpeed < upwardPop)
            verticalSpeed = upwardPop;
        if (isSliding && CanStandUp())
            EndSlide();
    }

    private Vector3 GetCameraRelativeInput(Vector2 input)
    {
        Quaternion camYawRot = Quaternion.Euler(0f, currentYaw, 0f);
        Vector3 forward = camYawRot * Vector3.forward;
        Vector3 right = camYawRot * Vector3.right;
        return forward * input.y + right * input.x;
    }

    private void SetColliderHeight(float height, float centerY)
    {
        characterController.height = height;
        characterController.center = new Vector3(0f, centerY, 0f);
    }

    private bool CanStandUp()
    {
        float radius = characterController.radius * 0.92f;
        Vector3 bottom = transform.position + Vector3.up * (SlideHeight + 0.02f);
        Vector3 top = transform.position + Vector3.up * (StandingHeight - radius);
        return !Physics.CheckCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore);
    }

    private void EndSlide()
    {
        isSliding = false;
        slideTimer = 0f;
        slideCooldownTimer = SlideCooldown;
        SetColliderHeight(StandingHeight, StandingCenterY);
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
        isThirdPerson = ParkourLevelCatalog.IsThirdPerson;
        if (avatar.Root != null) avatar.Root.gameObject.SetActive(isThirdPerson);
        cameraModeBlend = isThirdPerson ? 1f : 0f;
        targetYaw = currentYaw = avatarYaw = transform.eulerAngles.y;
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

        if (Keyboard.current != null &&
            (Keyboard.current.cKey.wasPressedThisFrame || Keyboard.current.leftCtrlKey.wasPressedThisFrame))
            TriggerSlide();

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

        // Smoothly damp camera yaw & pitch for ultra-clean FPP and TPP look response
        float lookLerp = 1f - Mathf.Exp(-LookSmoothing * step);
        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, lookLerp);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, lookLerp);

        // Keep player body facing camera forward in FPP; in TPP, body smoothly faces travel direction!
        if (!isThirdPerson)
        {
            float prevYaw = avatarYaw;
            avatarYaw = currentYaw;
            avatarTurnVelocity = Mathf.Lerp(avatarTurnVelocity, Mathf.DeltaAngle(prevYaw, avatarYaw) / step, 1f - Mathf.Exp(-10f * step));
            transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
            if (avatar.Root != null)
                avatar.Root.localRotation = Quaternion.identity;
        }
        else
        {
            transform.rotation = Quaternion.identity;
            Vector3 faceDir = isSliding ? slideWorldDirection : worldHorizontalVelocity;
            faceDir.y = 0f;
            float prevAvatarYaw = avatarYaw;
            if (faceDir.sqrMagnitude > 0.16f)
            {
                float desiredYaw = Mathf.Atan2(faceDir.x, faceDir.z) * Mathf.Rad2Deg;
                float turnSpeed = isSliding ? 14f : 13.5f;
                avatarYaw = Mathf.LerpAngle(avatarYaw, desiredYaw, 1f - Mathf.Exp(-turnSpeed * step));
            }
            avatarTurnVelocity = Mathf.Lerp(avatarTurnVelocity, Mathf.DeltaAngle(prevAvatarYaw, avatarYaw) / step, 1f - Mathf.Exp(-10f * step));
            if (avatar.Root != null)
                avatar.Root.rotation = Quaternion.Euler(0f, avatarYaw, 0f);
        }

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
        targetYaw = currentYaw = avatarYaw = point.eulerAngles.y;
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
        worldHorizontalVelocity = Vector3.zero;
        knockbackVelocity = Vector3.zero;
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
        currentEyeY = StandingEyeY;
        slideTimer = 0f;
        slideCooldownTimer = 0f;
        slideBlend = 0f;
        vaultTimer = 0f;
        vaultBlend = 0f;
        landAnimBlend = 0f;
        airRiseBlend = 0f;
        airFallBlend = 0f;
        staggerTimer = 0f;
        staggerCooldown = 0f;
        shakeIntensity = 0f;
        avatarTurnVelocity = 0f;
        hangProgress = 0f;
        hangCooldown = 0f;
        hangBlend = 0f;
        isHanging = false;
        isSliding = false;
        isBounceActive = false;
        wasGrounded = true;
        activePlatform = null;
        if (characterController != null)
            SetColliderHeight(StandingHeight, StandingCenterY);
    }

    private void HandleMovement(Vector2 input, float speed)
    {
        float step = Mathf.Min(Time.deltaTime, 0.05f);
        if (slideCooldownTimer > 0f)
            slideCooldownTimer = Mathf.Max(0f, slideCooldownTimer - step);
        if (vaultTimer > 0f)
            vaultTimer = Mathf.Max(0f, vaultTimer - step);
        if (staggerTimer > 0f)
            staggerTimer = Mathf.Max(0f, staggerTimer - step);
        if (staggerCooldown > 0f)
            staggerCooldown = Mathf.Max(0f, staggerCooldown - step);
        if (hangCooldown > 0f)
            hangCooldown = Mathf.Max(0f, hangCooldown - step);

        // Smooth overhead bar hang glide (Ninja Warrior monkey bar traversal)
        if (isHanging)
        {
            hangProgress += step / hangDuration;
            float eased = hangProgress * hangProgress * (3f - 2f * hangProgress);
            Vector3 targetPos = Vector3.Lerp(hangStartPos, hangEndPos, eased);
            Vector3 delta = targetPos - transform.position;
            characterController.Move(delta);
            worldHorizontalVelocity = hangDir * 7.2f;
            verticalSpeed = 0f;
            wasGrounded = false;

            if (jumpTime > 0f)
            {
                jumpTime = 0f;
                ReleaseHang(true);
            }
            else if (hangProgress >= 1f)
            {
                ReleaseHang(false);
            }
            return;
        }

        bool grounded = characterController.isGrounded;
        float preImpactVerticalSpeed = verticalSpeed;
        groundedTime = grounded ? CoyoteTime : Mathf.Max(0, groundedTime - step);
        Vector3 travel = grounded && activePlatform != null ? activePlatform.PlatformDelta : Vector3.zero;
        float moveVertical;

        // Finite, strictly time-bounded slide (holding key NEVER extends slide indefinitely!)
        if (isSliding)
        {
            slideTimer -= step;
            if (slideTimer <= 0f || !grounded)
            {
                if (CanStandUp() || !grounded)
                    EndSlide();
            }
        }

        if (bounceSpeed > 0f || (jumpTime > 0f && groundedTime > 0f))
        {
            isBounceActive = bounceSpeed > 0f;
            bool slideHop = isSliding && !isBounceActive;
            if (isSliding && CanStandUp())
                EndSlide();

            verticalSpeed = isBounceActive ? bounceSpeed : JumpForce;
            if (slideHop)
                worldHorizontalVelocity = Vector3.ClampMagnitude(worldHorizontalVelocity * 1.08f, SlideSpeedBoost);
            if (isBounceActive) bounceFovPulse = 1f;
            bounceSpeed = 0f;
            jumpTime = 0f;
            groundedTime = 0f;
            moveVertical = verticalSpeed;
        }
        else if (grounded)
        {
            if (!wasGrounded && preImpactVerticalSpeed < -3.5f)
            {
                float impact = Mathf.Clamp(-preImpactVerticalSpeed * 0.0115f, 0.03f, 0.22f);
                landingDipVelocity = impact * 13f;
                landAnimBlend = Mathf.Clamp01(-preImpactVerticalSpeed / 14f);
            }
            isBounceActive = false;
            verticalSpeed = -2.4f;
            moveVertical = verticalSpeed;
        }
        else
        {
            // Variable jump height: releasing jump early gives tighter air control.
            bool jumpHeld = jumpInput?.IsPressed() ?? (Keyboard.current?.spaceKey.isPressed == true);
            if (!isBounceActive && vaultTimer <= 0f && staggerTimer <= 0f && verticalSpeed > 0f && !jumpHeld)
                verticalSpeed *= Mathf.Exp(-7.5f * step);

            // Velocity-Verlet (midpoint) integration for deterministic jump height across framerates.
            float halfGravity = 0.5f * Gravity * step;
            verticalSpeed -= halfGravity;
            moveVertical = verticalSpeed;
            verticalSpeed -= halfGravity;
        }

        jumpTime = Mathf.Max(0, jumpTime - step);
        Vector3 wishWorld = GetCameraRelativeInput(input);
        if (isSliding)
        {
            // Smooth eased deceleration curve from initial burst down to controlled slide exit speed
            float progress = 1f - Mathf.Clamp01(slideTimer / Mathf.Max(0.01f, SlideDuration));
            float easeOut = 1f - (1f - progress) * (1f - progress);
            float slideSpeed = Mathf.Lerp(slideStartSpeed, SlideEndSpeed, easeOut);
            if (slideTimer <= 0f)
                slideSpeed = Mathf.Min(slideSpeed, 4.4f);

            // Subtle steering during slide without breaking committed direction
            if (wishWorld.sqrMagnitude > 0.04f)
                slideWorldDirection = Vector3.Slerp(slideWorldDirection, wishWorld.normalized, 1f - Mathf.Exp(-2.2f * step));
            slideWorldDirection.y = 0f;
            if (slideWorldDirection.sqrMagnitude < 0.001f) slideWorldDirection = Vector3.forward;
            slideWorldDirection.Normalize();
            worldHorizontalVelocity = slideWorldDirection * slideSpeed;
        }
        else
        {
            float moveScale = staggerTimer > 0f ? 0.35f : 1f;
            Vector3 targetVelocity = wishWorld * (speed * moveScale);
            float accel = grounded
                ? (targetVelocity.sqrMagnitude > worldHorizontalVelocity.sqrMagnitude ? GroundAcceleration : GroundDeceleration)
                : AirAcceleration;
            worldHorizontalVelocity = Vector3.MoveTowards(worldHorizontalVelocity, targetVelocity, accel * step);
        }

        // Smoothly decay obstacle knockback push
        knockbackVelocity = Vector3.MoveTowards(knockbackVelocity, Vector3.zero, (grounded ? 20f : 9f) * step);

        activePlatform = null;
        Vector3 totalMove = (worldHorizontalVelocity + knockbackVelocity + Vector3.up * moveVertical) * step + travel;
        CollisionFlags collision = characterController.Move(totalMove);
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
        float planarSpeed = worldHorizontalVelocity.magnitude;
        float speedRatio = Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, RunningSpeed));

        // Decay impact shake on bump
        shakeIntensity = Mathf.MoveTowards(shakeIntensity, 0f, step * 0.9f);
        Vector3 shakeOffset = shakeIntensity > 0.001f
            ? new Vector3(
                Mathf.Sin(Time.time * 58f) * shakeIntensity,
                Mathf.Cos(Time.time * 47f) * shakeIntensity * 0.7f,
                0f)
            : Vector3.zero;

        // Critically-damped spring feel for landing dip
        landingDip += landingDipVelocity * step;
        landingDipVelocity -= (landingDip * 95f + landingDipVelocity * 14f) * step;
        landingDip = Mathf.Clamp(landingDip, -0.05f, 0.24f);

        // Smooth blend for slide crouch pose & camera height
        slideBlend = Mathf.Lerp(slideBlend, isSliding ? 1f : 0f, 1f - Mathf.Exp(-14f * step));
        currentEyeY = Mathf.Lerp(StandingEyeY, SlideEyeY, slideBlend);

        // Smooth blend between First-Person (0) and Third-Person (1)
        cameraModeBlend = Mathf.Lerp(cameraModeBlend, isThirdPerson ? 1f : 0f, smoothMode);

        // Subtle headbob + calm breathing idle in first-person
        Vector3 bobOffset = Vector3.zero;
        breathTimer += step * 1.45f;
        float breathY = Mathf.Sin(breathTimer) * 0.012f * (1f - cameraModeBlend) * (1f - slideBlend);
        if (grounded && planarSpeed > 0.35f && !isSliding)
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
        Vector3 fpLocal = new Vector3(cameraBaseLocalPos.x, currentEyeY, cameraBaseLocalPos.z) + bobOffset;
        Vector3 fpWorldPos = transform.position + yawRot * fpLocal + Vector3.down * landingDip;

        // Third-person world pose around a smoothly damped pivot (zero micro-jitter on steps/platforms)
        float tpPivotY = Mathf.Lerp(ThirdPersonHeight, 1.12f, slideBlend) - landingDip * 0.45f;
        Vector3 targetPivotWorld = transform.position + Vector3.up * tpPivotY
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

        // Blend position cleanly in world space (smooth ease curve) + bump camera shake
        float easedBlend = cameraModeBlend * cameraModeBlend * (3f - 2f * cameraModeBlend);
        mainCamera.transform.position = Vector3.Lerp(fpWorldPos, tpWorldPos, easedBlend) + shakeOffset;

        // Subtle banking roll + dynamic slide/vault bank
        float bankInput = isThirdPerson ? Mathf.Clamp(-avatarTurnVelocity * 0.01f, -1f, 1f) : -lastMoveInput.x;
        float targetRoll = bankInput * Mathf.Lerp(1.6f, 1.4f, easedBlend)
                         + slideBlend * Mathf.Lerp(-3.0f, -1.5f, easedBlend)
                         + vaultBlend * Mathf.Lerp(4.2f, 2.2f, easedBlend);
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, smoothMed);
        mainCamera.transform.rotation = Quaternion.Euler(currentPitch, currentYaw, currentRoll);

        // Dynamic FOV kick on sprint, slide, vault & bounce
        bounceFovPulse = Mathf.MoveTowards(bounceFovPulse, 0f, step * 2.1f);
        float sprintFactor = Mathf.Clamp01((planarSpeed - WalkSpeed) / Mathf.Max(0.1f, RunningSpeed - WalkSpeed));
        float targetFov = BaseFov + sprintFactor * SprintFovBoost + slideBlend * 5.8f + vaultBlend * 4.0f + bounceFovPulse * BounceFovBoost + easedBlend * 2.5f;
        currentFov = Mathf.Lerp(currentFov, targetFov, 1f - Mathf.Exp(-7.5f * step));
        mainCamera.fieldOfView = currentFov;
    }

    private void UpdateAvatarAnimation(bool grounded, float step)
    {
        if (avatar.Root == null || !avatar.Root.gameObject.activeSelf) return;

        float smoothPose = 1f - Mathf.Exp(-15f * step);
        float smoothState = 1f - Mathf.Exp(-11f * step);
        float planarSpeed = worldHorizontalVelocity.magnitude;
        float speedRatio = Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, RunningSpeed));

        // Displacement-driven stride phase so feet NEVER ice-skate!
        if (grounded && planarSpeed > 0.2f && !isSliding)
            stridePhase += planarSpeed * step * 1.48f;

        // Smooth state blends (Idle / Run / JumpRise / JumpFall / Land / Slide / Vault / Hang)
        float targetRise = (!grounded && verticalSpeed >= 0f && vaultTimer <= 0f && !isHanging) ? 1f : 0f;
        float targetFall = (!grounded && verticalSpeed < 0f && vaultTimer <= 0f && !isHanging) ? 1f : 0f;
        float targetVault = vaultTimer > 0f ? 1f : 0f;
        float targetHang = isHanging ? 1f : 0f;
        float staggerBlend = Mathf.Clamp01(staggerTimer / 0.34f);

        airRiseBlend = Mathf.Lerp(airRiseBlend, targetRise, smoothState);
        airFallBlend = Mathf.Lerp(airFallBlend, targetFall, smoothState);
        vaultBlend = Mathf.Lerp(vaultBlend, targetVault, 1f - Mathf.Exp(-18f * step));
        hangBlend = Mathf.Lerp(hangBlend, targetHang, 1f - Mathf.Exp(-16f * step));
        landAnimBlend = Mathf.MoveTowards(landAnimBlend, 0f, step * 3.6f);

        float sin = Mathf.Sin(stridePhase);
        float cos = Mathf.Cos(stridePhase);
        float sinAbs = Mathf.Abs(sin);

        float nonGroundMask = Mathf.Clamp01(airRiseBlend + airFallBlend + vaultBlend);
        float moveWeight = grounded ? Mathf.Clamp01(planarSpeed / 1.8f) * (1f - slideBlend) * (1f - vaultBlend) : 0f;
        float idleWeight = Mathf.Clamp01(1f - moveWeight - slideBlend - nonGroundMask);

        // --- HIPS ---
        float runHipY = 0.86f + (sinAbs - 0.35f) * 0.088f * moveWeight - landAnimBlend * 0.19f;
        float airHipY = 0.89f + airRiseBlend * 0.05f - airFallBlend * 0.04f;
        float vaultHipY = 1.02f;
        float hipY = Mathf.Lerp(runHipY, airHipY, nonGroundMask);
        hipY = Mathf.Lerp(hipY, vaultHipY, vaultBlend);
        hipY = Mathf.Lerp(hipY, 0.39f, slideBlend);

        float turnLean = Mathf.Clamp(-avatarTurnVelocity * 0.045f, -12f, 12f);
        float hipRoll = cos * 4.5f * moveWeight + vaultBlend * 24f + turnLean * 0.5f;
        float hipYaw = -sin * 10.5f * moveWeight + slideBlend * -14f + vaultBlend * -22f;
        if (avatar.Hips != null)
        {
            avatar.Hips.localPosition = Vector3.Lerp(avatar.Hips.localPosition, new Vector3(0f, hipY, 0f), smoothPose);
            avatar.Hips.localRotation = Quaternion.Slerp(avatar.Hips.localRotation, Quaternion.Euler(0f, hipYaw, hipRoll), smoothPose);
        }

        // --- TORSO --- (forward sprint lean, graceful curve bank, stagger bump recoil!)
        float breath = Mathf.Sin(breathTimer) * 1.4f * idleWeight;
        float torsoPitch = Mathf.Lerp(3f, 21f, speedRatio) * moveWeight
                         + landAnimBlend * 25f
                         + airRiseBlend * 14f
                         + airFallBlend * 22f
                         + vaultBlend * 32f
                         + slideBlend * -54f
                         - staggerBlend * 26f
                         + breath;
        float torsoYaw = sin * 17f * moveWeight + slideBlend * -16f + vaultBlend * 18f;
        float torsoRoll = turnLean * (1f - slideBlend) + vaultBlend * -22f + staggerBlend * 14f;
        if (avatar.Torso != null)
            avatar.Torso.localRotation = Quaternion.Slerp(avatar.Torso.localRotation, Quaternion.Euler(torsoPitch, torsoYaw, torsoRoll), smoothPose);

        // --- HEAD --- (stabilized gracefully forward)
        if (avatar.Head != null)
        {
            float headPitch = Mathf.Clamp(currentPitch * 0.25f, -15f, 15f) + slideBlend * 44f - torsoPitch * 0.52f;
            float headYaw = -torsoYaw * 0.6f + Mathf.Clamp(avatarTurnVelocity * 0.04f, -18f, 18f);
            avatar.Head.localRotation = Quaternion.Slerp(avatar.Head.localRotation, Quaternion.Euler(headPitch, headYaw, -torsoRoll * 0.4f), smoothPose);
        }

        // --- PONYTAIL (dynamic secondary motion!) ---
        if (avatar.Ponytail != null)
        {
            float tailLift = 20f + speedRatio * 34f * moveWeight + Mathf.Clamp(-verticalSpeed * 2.2f, -16f, 28f) * airRiseBlend
                           + airFallBlend * 38f + slideBlend * 12f + Mathf.Abs(sin) * 14f * moveWeight;
            float tailSwayY = sin * 14f * moveWeight + Mathf.Clamp(-avatarTurnVelocity * 0.14f, -34f, 34f);
            avatar.Ponytail.localRotation = Quaternion.Slerp(avatar.Ponytail.localRotation,
                Quaternion.Euler(tailLift, tailSwayY, turnLean * -1.2f), 1f - Mathf.Exp(-10f * step));
        }
        if (avatar.PonytailTip != null)
        {
            float tipLag = 12f + speedRatio * 22f * moveWeight + Mathf.Sin(stridePhase * 2f - 0.8f) * 16f * moveWeight + airFallBlend * 22f;
            float tipWhip = Mathf.Clamp(-avatarTurnVelocity * 0.16f, -30f, 30f) + cos * 12f * moveWeight;
            avatar.PonytailTip.localRotation = Quaternion.Slerp(avatar.PonytailTip.localRotation,
                Quaternion.Euler(tipLag, tipWhip, 0f), 1f - Mathf.Exp(-8f * step));
        }

        // --- LEGS (asymmetric drive + heel-kick gait like Vector!) ---
        float strideAmp = Mathf.Lerp(26f, 58f, speedRatio);
        float lDrive = -sin;
        float rDrive = sin;
        float runLThigh = lDrive * strideAmp * moveWeight;
        float runRThigh = rDrive * strideAmp * moveWeight;
        // High knee bend on recovery swing + slight flexion on contact
        float runLShin = (Mathf.Clamp01(sin + 0.25f) * Mathf.Lerp(45f, 102f, speedRatio) + 8f) * moveWeight;
        float runRShin = (Mathf.Clamp01(-sin + 0.25f) * Mathf.Lerp(45f, 102f, speedRatio) + 8f) * moveWeight;

        // Idle athletic stance
        float idleLThigh = -6f * idleWeight;
        float idleRThigh = 4f * idleWeight;
        float idleLShin = 10f * idleWeight;
        float idleRShin = 6f * idleWeight;

        // Landing squat absorption
        float landThigh = -34f * landAnimBlend;
        float landShin = 54f * landAnimBlend;

        // Jump Rise (tucked front knee, extended trailing leg) vs Jump Fall (reaching forward for landing)
        float riseLThigh = -48f * airRiseBlend;
        float riseRThigh = 16f * airRiseBlend;
        float riseLShin = 78f * airRiseBlend;
        float riseRShin = 26f * airRiseBlend;

        float fallLThigh = -26f * airFallBlend;
        float fallRThigh = -12f * airFallBlend;
        float fallLShin = 28f * airFallBlend;
        float fallRShin = 42f * airFallBlend;

        // Speed Vault pose (both legs swept tucked cleanly to the right!)
        float vLThigh = -68f * vaultBlend;
        float vRThigh = -54f * vaultBlend;
        float vLShin = 94f * vaultBlend;
        float vRShin = 106f * vaultBlend;

        float lThigh = runLThigh + idleLThigh + landThigh + riseLThigh + fallLThigh + vLThigh;
        float rThigh = runRThigh + idleRThigh + landThigh + riseRThigh + fallRThigh + vRThigh;
        float lShin = runLShin + idleLShin + landShin + riseLShin + fallLShin + vLShin;
        float rShin = runRShin + idleRShin + landShin + riseRShin + fallRShin + vRShin;

        // Slide pose (lead leg straight forward, trail leg bent low beneath)
        lThigh = Mathf.Lerp(lThigh, -86f, slideBlend);
        rThigh = Mathf.Lerp(rThigh, -22f, slideBlend);
        lShin = Mathf.Lerp(lShin, 10f, slideBlend);
        rShin = Mathf.Lerp(rShin, 98f, slideBlend);

        // Overhead monkey-bar hang pose: legs swing gracefully with slight tuck
        float hangLegSwing = Mathf.Sin(Time.time * 5.2f) * 18f * hangBlend;
        lThigh = Mathf.Lerp(lThigh, -18f + hangLegSwing, hangBlend);
        rThigh = Mathf.Lerp(rThigh, -8f - hangLegSwing, hangBlend);
        lShin = Mathf.Lerp(lShin, 46f, hangBlend);
        rShin = Mathf.Lerp(rShin, 34f, hangBlend);

        float vaultSweepZ = vaultBlend * 22f;
        if (avatar.LeftThigh != null) avatar.LeftThigh.localRotation = Quaternion.Slerp(avatar.LeftThigh.localRotation, Quaternion.Euler(lThigh, 0f, vaultSweepZ), smoothPose);
        if (avatar.RightThigh != null) avatar.RightThigh.localRotation = Quaternion.Slerp(avatar.RightThigh.localRotation, Quaternion.Euler(rThigh, 0f, vaultSweepZ), smoothPose);
        if (avatar.LeftShin != null) avatar.LeftShin.localRotation = Quaternion.Slerp(avatar.LeftShin.localRotation, Quaternion.Euler(lShin, 0f, 0f), smoothPose);
        if (avatar.RightShin != null) avatar.RightShin.localRotation = Quaternion.Slerp(avatar.RightShin.localRotation, Quaternion.Euler(rShin, 0f, 0f), smoothPose);

        // --- ARMS (dynamic counter-swing + elbow bend + vault plant hand!) ---
        float armAmp = Mathf.Lerp(26f, 64f, speedRatio);
        float idleArm = Mathf.Sin(breathTimer) * 2.2f * idleWeight;
        float runLUpper = sin * armAmp * moveWeight;
        float runRUpper = -sin * armAmp * moveWeight;
        float runElbow = -Mathf.Lerp(22f, 94f, speedRatio) * moveWeight;

        float airLUpper = -44f * airRiseBlend + -18f * airFallBlend;
        float airRUpper = 28f * airRiseBlend + -28f * airFallBlend;
        float airLFore = -58f * airRiseBlend + -36f * airFallBlend;
        float airRFore = -42f * airRiseBlend + -36f * airFallBlend;

        // One-hand plant vault pose: left arm plants downward, right arm swings high for balance
        float lUpper = runLUpper + idleArm + airLUpper + landAnimBlend * -22f;
        float rUpper = runRUpper - idleArm + airRUpper + landAnimBlend * -22f;
        float lFore = runElbow + airLFore + landAnimBlend * -38f;
        float rFore = runElbow + airRFore + landAnimBlend * -38f;

        lUpper = Mathf.Lerp(lUpper, 12f, vaultBlend);
        rUpper = Mathf.Lerp(rUpper, -76f, vaultBlend);
        lFore = Mathf.Lerp(lFore, -12f, vaultBlend);
        rFore = Mathf.Lerp(rFore, -48f, vaultBlend);

        lUpper = Mathf.Lerp(lUpper, -36f, slideBlend);
        rUpper = Mathf.Lerp(rUpper, 30f, slideBlend);
        lFore = Mathf.Lerp(lFore, -24f, slideBlend);
        rFore = Mathf.Lerp(rFore, -40f, slideBlend);

        // Overhead monkey-bar hang pose: both arms reach straight up gripping the bar!
        float hangArmSwing = Mathf.Sin(Time.time * 7.5f) * 14f * hangBlend;
        lUpper = Mathf.Lerp(lUpper, -162f + hangArmSwing, hangBlend);
        rUpper = Mathf.Lerp(rUpper, -162f - hangArmSwing, hangBlend);
        lFore = Mathf.Lerp(lFore, -14f, hangBlend);
        rFore = Mathf.Lerp(rFore, -14f, hangBlend);

        if (avatar.LeftUpperArm != null) avatar.LeftUpperArm.localRotation = Quaternion.Slerp(avatar.LeftUpperArm.localRotation, Quaternion.Euler(lUpper, 0f, 6f + slideBlend * 22f + vaultBlend * 12f), smoothPose);
        if (avatar.RightUpperArm != null) avatar.RightUpperArm.localRotation = Quaternion.Slerp(avatar.RightUpperArm.localRotation, Quaternion.Euler(rUpper, 0f, -6f - slideBlend * 18f - vaultBlend * 24f), smoothPose);
        if (avatar.LeftForeArm != null) avatar.LeftForeArm.localRotation = Quaternion.Slerp(avatar.LeftForeArm.localRotation, Quaternion.Euler(lFore, 0f, 0f), smoothPose);
        if (avatar.RightForeArm != null) avatar.RightForeArm.localRotation = Quaternion.Slerp(avatar.RightForeArm.localRotation, Quaternion.Euler(rFore, 0f, 0f), smoothPose);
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