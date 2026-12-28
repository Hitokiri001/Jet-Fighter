using UnityEngine;
using UnityEngine.InputSystem;
using Cinemachine;

[RequireComponent(typeof(Rigidbody))]
public sealed class AircraftFlightController : MonoBehaviour
{
    [SerializeField] AircraftFlightConfig config;
    [SerializeField] InputActionAsset inputActions;
    [SerializeField] Transform cameraTarget;
    [SerializeField] bool engineRunning;
    [SerializeField, Range(0f, 1f)] float throttle;
    [SerializeField] bool logInputDiagnostics = true;

    Rigidbody body;
    float pitchInput;
    float yawInput;
    float throttleInput;
    float currentPitchAngle;
    float currentBankAngle;
    float pendingMousePitchDegrees;
    float pendingMouseYawDegrees;
    float mousePitchReleaseTimer;
    float mouseTurnReleaseTimer;
    float mouseBankTargetAngle;
    float nextInputTraceTime;
    float nextMouseMovementTraceTime;
    float sonicBoomTimer;
    float sonicBoomCooldownTimer;
    float sonicRecoveryTimer;
    float sonicRecoveryStartSpeed;
    float sonicReturnSpeed;
    [SerializeField, Min(0f)] float health;
    bool mobileThrottleUp;
    bool mobileThrottleDown;
    bool mobileYawLeft;
    bool mobileYawRight;
    bool screenGestureActive;
    bool screenPitchHeld;
    bool sonicBoomBoosting;
    bool airborne;
    bool airbrake;
    bool afterburner;
    InputActionMap flightMap;
    InputAction throttleAction;
    InputAction pitchAction;
    InputAction mousePitchAction;
    InputAction mouseTurnAction;
    InputAction turnAction;
    InputAction engineAction;
    InputAction airbrakeAction;
    InputAction afterburnerAction;

    public float Airspeed => body == null ? 0f : body.velocity.magnitude;
    public float Throttle => throttle;
    public bool EngineRunning => engineRunning;
    public float Health => health;
    public float MaximumHealth => config == null ? 100f : config.maximumHealth;
    public float MaximumSpeed => config == null ? 180f : config.maxSpeed;
    public float SonicBoomSpeedMultiplier => config == null ? 2f : config.sonicBoomSpeedMultiplier;
    public float HealthNormalized => MaximumHealth <= 0f ? 0f : Mathf.Clamp01(health / MaximumHealth);
    public float AltitudeNormalized => config == null || config.maximumAltitude <= 0f ? 0f : Mathf.Clamp01(transform.position.y / config.maximumAltitude);
    public float SonicBoomCooldownNormalized => config == null || config.sonicBoomCooldown <= 0f
        ? 1f
        : 1f - Mathf.Clamp01(sonicBoomCooldownTimer / config.sonicBoomCooldown);
    public bool IsStalled => airborne && Airspeed < config.stallSpeed;
    public bool SonicBoomBoosting => sonicBoomBoosting;
    public float SonicBoomTimeRemaining => sonicBoomBoosting ? sonicBoomTimer : sonicRecoveryTimer;
    public float SonicBoomCooldownRemaining => sonicBoomCooldownTimer;
    public bool SonicBoomReady => engineRunning && !sonicBoomBoosting && sonicRecoveryTimer <= 0f && sonicBoomCooldownTimer <= 0f;

    void Awake()
    {
        if (config == null) config = ScriptableObject.CreateInstance<AircraftFlightConfig>();
        health = health <= 0f ? config.maximumHealth : Mathf.Clamp(health, 0f, config.maximumHealth);
        body = GetComponent<Rigidbody>();
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.drag = 0f;
        body.angularDrag = config.angularDamping;
        body.maxAngularVelocity = 4f;
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        Vector3 levelForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (levelForward.sqrMagnitude > 0.001f)
            body.rotation = Quaternion.LookRotation(levelForward, Vector3.up);
        body.isKinematic = true;
        if (cameraTarget == null) cameraTarget = transform;
        CacheFlightActions();
        ConfigureChaseCamera();
    }

    void OnEnable()
    {
        if (flightMap != null) flightMap.Enable();
    }

    void Update()
    {
        ReadControls();

        Keyboard keyboard = Keyboard.current;
        bool enginePressed = (engineAction != null && engineAction.WasPressedThisFrame())
            || (keyboard != null && keyboard.eKey.wasPressedThisFrame);
        if (enginePressed) ToggleEngine();

        if (!engineRunning)
        {
            throttle = 0f;
            throttleInput = 0f;
            pitchInput = Mathf.Lerp(pitchInput, 0f, 8f * Time.deltaTime);
            yawInput = 0f;
            return;
        }

        throttle = Mathf.Clamp01(throttle + throttleInput * config.throttleChangeRate * Time.deltaTime);
        throttleInput = 0f;
    }

    void FixedUpdate()
    {
        if (body == null || config == null) return;

        if (!engineRunning)
        {
            return;
        }

        if (sonicBoomCooldownTimer > 0f)
            sonicBoomCooldownTimer = Mathf.Max(0f, sonicBoomCooldownTimer - Time.fixedDeltaTime);

        if (sonicBoomBoosting)
        {
            sonicBoomTimer -= Time.fixedDeltaTime;
            if (sonicBoomTimer <= 0f)
            {
                sonicBoomBoosting = false;
                sonicRecoveryStartSpeed = body.velocity.magnitude;
                sonicRecoveryTimer = config.sonicBoomRecoveryDuration;
                Debug.Log("SONIC BOOM ended. Returning to normal speed.", this);
            }
        }

        float speed = body.velocity.magnitude;
        bool wantsTakeoff = speed >= config.stallSpeed && pitchInput > 0.08f;
        if (!airborne && wantsTakeoff) airborne = true;
        body.useGravity = airborne;

        if (throttle > 0f)
        {
            float thrust = config.thrustAcceleration * throttle * (afterburner ? config.afterburnerMultiplier : 1f);
            body.AddForce(transform.forward * thrust, ForceMode.Acceleration);
        }

        float speedRatio = Mathf.Clamp01(speed / config.maxSpeed);
        body.AddForce(-body.velocity * (config.drag * speed), ForceMode.Acceleration);
        if (airbrake && speed > 0.1f)
            body.AddForce(-body.velocity.normalized * config.airbrakeDragMultiplier * speedRatio * 20f, ForceMode.Acceleration);

        if (airborne)
        {
            float liftSpeedRatio = speed / config.stallSpeed;
            float stallPenalty = speed < config.stallSpeed ? 0.25f : 1f;
            float lift = config.liftAcceleration * liftSpeedRatio * liftSpeedRatio * stallPenalty;
            body.AddForce(Vector3.up * lift, ForceMode.Acceleration);
        }

        float nextPitchAngle = Mathf.Abs(pitchInput) > 0.01f
            ? Mathf.Clamp(currentPitchAngle + pitchInput * config.pitchRate * Time.fixedDeltaTime,
                -config.maximumPitchAngle, config.maximumPitchAngle)
            : Mathf.Abs(pendingMousePitchDegrees) > 0.001f
                ? Mathf.Clamp(currentPitchAngle + pendingMousePitchDegrees,
                    -config.maximumPitchAngle, config.maximumPitchAngle)
            : screenPitchHeld
                ? currentPitchAngle
            : mousePitchReleaseTimer > 0f
                ? currentPitchAngle
            : Mathf.MoveTowards(currentPitchAngle, 0f, config.pitchLevelRate * Time.fixedDeltaTime);
        if (mousePitchReleaseTimer > 0f)
            mousePitchReleaseTimer = Mathf.Max(0f, mousePitchReleaseTimer - Time.fixedDeltaTime);
        if (mouseTurnReleaseTimer > 0f)
            mouseTurnReleaseTimer = Mathf.Max(0f, mouseTurnReleaseTimer - Time.fixedDeltaTime);
        pendingMousePitchDegrees = 0f;
        float pitchStep = nextPitchAngle - currentPitchAngle;
        currentPitchAngle = nextPitchAngle;
        float yawRate = yawInput * config.yawRate;
        float mouseYawStep = pendingMouseYawDegrees;
        pendingMouseYawDegrees = 0f;
        Vector3 horizontalRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        body.AddForce(horizontalRight * yawInput * speed * config.yawRate * Mathf.Deg2Rad, ForceMode.Acceleration);
        float targetBankAngle = Mathf.Abs(yawInput) > 0.01f
            ? -yawInput * config.maximumBankAngle
            : mouseTurnReleaseTimer > 0f
                ? mouseBankTargetAngle
                : 0f;
        float nextBankAngle = Mathf.Lerp(currentBankAngle, targetBankAngle, config.bankResponse * Time.fixedDeltaTime);
        float bankStep = nextBankAngle - currentBankAngle;
        currentBankAngle = nextBankAngle;
        Quaternion yawStep = Quaternion.AngleAxis(yawRate * Time.fixedDeltaTime + mouseYawStep, Vector3.up);
        Quaternion pitchAndBankStep = Quaternion.AngleAxis(pitchStep, Vector3.right)
            * Quaternion.AngleAxis(bankStep, Vector3.forward);
        body.MoveRotation(yawStep * body.rotation * pitchAndBankStep);

        if (transform.position.y >= config.maximumAltitude && body.velocity.y > 0f)
        {
            Vector3 velocity = body.velocity;
            velocity.y = 0f;
            body.velocity = velocity;
        }
        if (sonicRecoveryTimer > 0f)
        {
            float duration = Mathf.Max(0.1f, config.sonicBoomRecoveryDuration);
            sonicRecoveryTimer = Mathf.Max(0f, sonicRecoveryTimer - Time.fixedDeltaTime);
            float blend = 1f - sonicRecoveryTimer / duration;
            float recoverySpeed = Mathf.Lerp(sonicRecoveryStartSpeed, sonicReturnSpeed, blend);
            Vector3 direction = body.velocity.sqrMagnitude > 0.001f ? body.velocity.normalized : transform.forward;
            body.velocity = direction * recoverySpeed;
        }

        float speedLimit = sonicBoomBoosting || sonicRecoveryTimer > 0f
            ? config.maxSpeed * config.sonicBoomSpeedMultiplier
            : config.maxSpeed;
        if (body.velocity.sqrMagnitude > speedLimit * speedLimit)
            body.velocity = body.velocity.normalized * speedLimit;
    }

    void ReadControls()
    {
        Keyboard keyboard = Keyboard.current;
        float keyboardThrottle = keyboard == null ? 0f
            : (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        float keyboardPitch = keyboard == null ? 0f
            : (keyboard.upArrowKey.isPressed ? 1f : 0f) - (keyboard.downArrowKey.isPressed ? 1f : 0f);
        float keyboardTurn = keyboard == null ? 0f
            : (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        float actionThrottle = throttleAction == null ? 0f : throttleAction.ReadValue<float>();
        float actionPitch = pitchAction == null ? 0f : pitchAction.ReadValue<float>();
        float actionTurn = turnAction == null ? 0f : turnAction.ReadValue<float>();

        float selectedThrottle = Mathf.Abs(actionThrottle) > 0.01f ? actionThrottle : keyboardThrottle;
        float mobileThrottle = (mobileThrottleUp ? 1f : 0f) - (mobileThrottleDown ? 1f : 0f);
        float mobileYaw = (mobileYawRight ? 1f : 0f) - (mobileYawLeft ? 1f : 0f);
        throttleInput = Mathf.Abs(selectedThrottle) > 0.01f ? selectedThrottle : mobileThrottle;
        pitchInput = Mathf.Clamp(Mathf.Abs(actionPitch) > 0.01f ? actionPitch : keyboardPitch, -1f, 1f);
        yawInput = Mathf.Clamp(Mathf.Abs(actionTurn) > 0.01f ? actionTurn : Mathf.Abs(keyboardTurn) > 0.01f ? keyboardTurn : mobileYaw, -1f, 1f);
        Mouse mouse = Mouse.current;
        Vector2 rawMouseDelta = mouse == null ? Vector2.zero : mouse.delta.ReadValue();
        float rawMouseDeltaY = rawMouseDelta.y;
        float rawMouseDeltaX = rawMouseDelta.x;
        float actionMouseDeltaY = mousePitchAction == null ? 0f : mousePitchAction.ReadValue<float>();
        float actionMouseDeltaX = mouseTurnAction == null ? 0f : mouseTurnAction.ReadValue<float>();
        bool mouseButtonHeld = mouse != null && mouse.leftButton.isPressed;
        bool allowMouseFlightInput = !mouseButtonHeld && !screenGestureActive;
        float mouseDeltaY = Mathf.Abs(actionMouseDeltaY) > 0.001f
            ? actionMouseDeltaY
            : rawMouseDeltaY;
        float mouseDeltaX = Mathf.Abs(actionMouseDeltaX) > 0.001f
            ? actionMouseDeltaX
            : rawMouseDeltaX;
        if (!allowMouseFlightInput)
        {
            mouseDeltaY = 0f;
            mouseDeltaX = 0f;
        }
        if (logInputDiagnostics && Time.unscaledTime >= nextInputTraceTime)
        {
            Debug.Log($"Flight input trace: engine={engineRunning}, mousePresent={mouse != null}, rawDelta=({rawMouseDeltaX:0.00},{rawMouseDeltaY:0.00})px, actionsEnabled=({mouseTurnAction != null && mouseTurnAction.enabled},{mousePitchAction != null && mousePitchAction.enabled}), actionDelta=({actionMouseDeltaX:0.00},{actionMouseDeltaY:0.00}), screenGesture={screenGestureActive}, mouseBlocked={mouseButtonHeld}, flightDelta=({mouseDeltaX:0.00},{mouseDeltaY:0.00}).", this);
            nextInputTraceTime = Time.unscaledTime + 1f;
        }

        if (engineRunning)
        {
            if (Mathf.Abs(mouseDeltaY) > 0.001f)
            {
                pendingMousePitchDegrees += -mouseDeltaY * config.mousePitchDegreesPerPixel;
                mousePitchReleaseTimer = config.mousePitchReleaseDelay;
                if (logInputDiagnostics && Time.unscaledTime >= nextMouseMovementTraceTime)
                {
                    string source = Mathf.Abs(actionMouseDeltaY) > 0.001f
                        ? "Input System action"
                        : "Input System device";
                    Debug.Log($"Mouse pitch received: source={source}, deltaY={mouseDeltaY:0.00}px, pitchChange={-mouseDeltaY * config.mousePitchDegreesPerPixel:0.00}deg.", this);
                    nextMouseMovementTraceTime = Time.unscaledTime + 0.1f;
                }
            }
            if (Mathf.Abs(mouseDeltaX) > 0.001f)
            {
                pendingMouseYawDegrees += mouseDeltaX * config.mouseTurnDegreesPerPixel;
                mouseBankTargetAngle = -Mathf.Sign(mouseDeltaX) * config.maximumBankAngle;
                mouseTurnReleaseTimer = config.mouseTurnReleaseDelay;
            }
        }
        else
        {
            pendingMousePitchDegrees = 0f;
            pendingMouseYawDegrees = 0f;
        }
        airbrake = airbrakeAction != null && airbrakeAction.IsPressed();
        afterburner = afterburnerAction != null && afterburnerAction.IsPressed();
    }

    void CacheFlightActions()
    {
        flightMap = inputActions == null ? null : inputActions.FindActionMap("Flight", false);
        if (flightMap == null)
        {
            Debug.LogWarning("Flight Input Actions map not found. Keyboard fallback is active.", this);
            return;
        }
        throttleAction = flightMap.FindAction("Throttle", false);
        pitchAction = flightMap.FindAction("Pitch", false);
        mousePitchAction = flightMap.FindAction("MousePitch", false);
        mouseTurnAction = flightMap.FindAction("MouseTurn", false);
        turnAction = flightMap.FindAction("Turn", false);
        engineAction = flightMap.FindAction("Engine", false);
        airbrakeAction = flightMap.FindAction("Airbrake", false);
        afterburnerAction = flightMap.FindAction("Afterburner", false);
        if (throttleAction == null || pitchAction == null || turnAction == null || engineAction == null || mousePitchAction == null || mouseTurnAction == null)
            Debug.LogWarning("Flight Input Actions is missing one or more required actions. Keyboard fallback is active.", this);
        else
            Debug.Log("Flight Input Actions ready: Throttle, Pitch, MousePitch, MouseTurn, Turn, and Engine.", this);
    }

    public void ToggleEngine()
    {
        engineRunning = !engineRunning;
        body.isKinematic = !engineRunning;
        if (engineRunning) return;

        throttle = 0f;
        mobileThrottleUp = mobileThrottleDown = mobileYawLeft = mobileYawRight = false;
        sonicBoomBoosting = false;
        sonicBoomTimer = sonicRecoveryTimer = sonicBoomCooldownTimer = 0f;
        screenGestureActive = screenPitchHeld = false;
        pendingMousePitchDegrees = pendingMouseYawDegrees = 0f;

        body.isKinematic = false;
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        airborne = false;
        Vector3 levelForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (levelForward.sqrMagnitude > 0.001f)
            body.rotation = Quaternion.LookRotation(levelForward, Vector3.up);
        currentPitchAngle = 0f;
        currentBankAngle = 0f;
    }

    public void SetMobileHold(MobileFlightControl control, bool pressed)
    {
        switch (control)
        {
            case MobileFlightControl.ThrottleUp: mobileThrottleUp = pressed; break;
            case MobileFlightControl.ThrottleDown: mobileThrottleDown = pressed; break;
            case MobileFlightControl.TurnLeft: mobileYawLeft = pressed; break;
            case MobileFlightControl.TurnRight: mobileYawRight = pressed; break;
        }
    }

    public void BeginScreenGesture()
    {
        screenGestureActive = true;
        screenPitchHeld = false;
        mousePitchReleaseTimer = 0f;
    }

    public void AddScreenGestureDelta(Vector2 delta)
    {
        if (!engineRunning || config == null) return;
        float absX = Mathf.Abs(delta.x);
        float absY = Mathf.Abs(delta.y);
        if (absY > 0.001f)
        {
            pendingMousePitchDegrees += -delta.y * config.mousePitchDegreesPerPixel;
            if (absY >= absX) screenPitchHeld = true;
        }
        if (absX > 0.001f)
        {
            pendingMouseYawDegrees += delta.x * config.mouseTurnDegreesPerPixel;
            mouseBankTargetAngle = -Mathf.Sign(delta.x) * config.maximumBankAngle;
            mouseTurnReleaseTimer = config.mouseTurnReleaseDelay;
            if (absX > absY) screenPitchHeld = false;
        }
    }

    // Kept for the old HUD pitch surface until the Editor auto-apply rebuilds it.
    public void AddTouchPitchDelta(float deltaY)
    {
        if (!engineRunning || config == null) return;
        pendingMousePitchDegrees += -deltaY * config.mousePitchDegreesPerPixel;
        mousePitchReleaseTimer = config.mousePitchReleaseDelay;
    }

    public void EndScreenGesture()
    {
        screenGestureActive = false;
        screenPitchHeld = false;
        mousePitchReleaseTimer = 0f;
    }

    public bool TrySonicBoom()
    {
        if (!SonicBoomReady || body == null || config == null) return false;

        // From low speed, use stall speed as the baseline so the boost remains useful.
        sonicReturnSpeed = Mathf.Min(config.maxSpeed, Mathf.Max(body.velocity.magnitude, config.stallSpeed));
        float boostedSpeed = Mathf.Min(config.maxSpeed * config.sonicBoomSpeedMultiplier,
            sonicReturnSpeed * config.sonicBoomSpeedMultiplier);
        Vector3 direction = body.velocity.sqrMagnitude > 0.01f ? body.velocity.normalized : transform.forward;
        body.velocity = direction * boostedSpeed;
        sonicBoomTimer = config.sonicBoomDuration;
        sonicBoomCooldownTimer = config.sonicBoomCooldown;
        sonicRecoveryTimer = 0f;
        sonicBoomBoosting = true;
        Debug.Log($"SONIC BOOM! Airspeed immediately raised to {boostedSpeed:0} m/s for {sonicBoomTimer:0.0} seconds.", this);
        return true;
    }

    public void ApplyDamage(float amount)
    {
        if (amount <= 0f) return;
        health = Mathf.Max(0f, health - amount);
    }

    public void Repair(float amount)
    {
        if (amount <= 0f) return;
        health = Mathf.Min(MaximumHealth, health + amount);
    }

    void ConfigureChaseCamera()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            Debug.LogError("Aircraft flight camera setup failed: no enabled Camera tagged MainCamera was found.", this);
            return;
        }
        mainCamera.enabled = true;
        CinemachineBrain brain = mainCamera.GetComponent<CinemachineBrain>();
        if (brain == null) brain = mainCamera.gameObject.AddComponent<CinemachineBrain>();
        brain.enabled = true;
        brain.m_UpdateMethod = CinemachineBrain.UpdateMethod.LateUpdate;
        CinemachineVirtualCamera virtualCamera = FindObjectOfType<CinemachineVirtualCamera>();
        if (virtualCamera == null)
        {
            GameObject rig = new GameObject("Aircraft Chase Virtual Camera");
            virtualCamera = rig.AddComponent<CinemachineVirtualCamera>();
        }
        virtualCamera.enabled = true;
        virtualCamera.Follow = cameraTarget;
        virtualCamera.LookAt = cameraTarget;
        virtualCamera.Priority = 100;
        virtualCamera.m_StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Always;
        CinemachineInputProvider inputProvider = virtualCamera.GetComponent<CinemachineInputProvider>();
        if (inputProvider != null) inputProvider.enabled = false;
        CinemachinePOV pov = virtualCamera.GetCinemachineComponent<CinemachinePOV>();
        if (pov != null) pov.enabled = false;
        CinemachineTransposer oldTransposer = virtualCamera.GetCinemachineComponent<CinemachineTransposer>();
        if (oldTransposer != null && !(oldTransposer is CinemachineOrbitalTransposer)) oldTransposer.enabled = false;
        CinemachineOrbitalTransposer orbital = virtualCamera.GetCinemachineComponent<CinemachineOrbitalTransposer>();
        if (orbital == null) orbital = virtualCamera.AddCinemachineComponent<CinemachineOrbitalTransposer>();
        orbital.enabled = true;
        orbital.m_Heading = new CinemachineOrbitalTransposer.Heading(
            CinemachineOrbitalTransposer.Heading.HeadingDefinition.TargetForward, 4, 0f);
        orbital.m_FollowOffset = config.chaseOffset;
        orbital.m_XDamping = config.cameraDamping;
        orbital.m_YDamping = config.cameraDamping;
        orbital.m_ZDamping = config.cameraDamping;
        orbital.m_XAxis.m_MinValue = -180f;
        orbital.m_XAxis.m_MaxValue = 180f;
        orbital.m_XAxis.m_Wrap = true;
        orbital.m_XAxis.m_InputAxisName = string.Empty;
        orbital.m_XAxis.m_InputAxisValue = 0f;
        orbital.m_XAxis.m_MaxSpeed = 0f;
        orbital.m_RecenterToTargetHeading = new AxisState.Recentering(true, 1.1f, 1.3f);
        orbital.UpdateInputAxisProvider();

        CinemachineComposer composer = virtualCamera.GetCinemachineComponent<CinemachineComposer>();
        if (composer == null) composer = virtualCamera.AddCinemachineComponent<CinemachineComposer>();
        composer.enabled = true;
        composer.m_TrackedObjectOffset = Vector3.up * 1.5f;
        composer.m_HorizontalDamping = 0.25f;
        composer.m_VerticalDamping = 0.25f;
        virtualCamera.m_Lens.FieldOfView = 60f;
        Debug.Log($"Aircraft Cinemachine chase camera active: {mainCamera.name} (Brain) <- {virtualCamera.name} (Follow: {cameraTarget.name}).", this);
    }

    void OnDisable()
    {
        if (flightMap != null) flightMap.Disable();
        if (body == null || body.isKinematic) return;
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
    }

}
