using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController), typeof(Loadout), typeof(PlayerCombat))]
public sealed class PlayerController : MonoBehaviour
{
    private const float ContactToleranceMeters = 0.001f;

    [SerializeField] private InputActionAsset inputActionAsset;
    [SerializeField] private Transform aim;
    [SerializeField] private Transform view;
    [SerializeField] private LayerMask geometryLayers;
    [SerializeField] private LineRenderer grappleLine;
    [SerializeField] private AudioManager audioManager;
    [SerializeField] private Vector3 grappleLineOffsetMeters = new(0f, -0.3f, 0.6f);
    [SerializeField, Min(0f)] private float grappleLineWidthPerMeter = 0.012f;

    [Header("Movement")]
    [SerializeField, Min(0.01f)] private float runSpeedMetersPerSecond = 6.4f;
    [SerializeField, Min(0.01f)] private float sprintSpeedMetersPerSecond = 11.2f;
    [SerializeField, Min(0f)] private float sprintAccelerationMetersPerSecondSquared = 3f;
    [SerializeField, Min(0f)] private float airAccelerationMetersPerSecondSquared = 28f;
    [SerializeField, Range(0f, 1f)] private float abilityMomentumKept = 0.35f;
    [SerializeField, Min(0f)] private float momentumDecayMetersPerSecondSquared = 9f;
    [SerializeField, Min(0f)] private float slowMomentumDecayMetersPerSecondSquared = 30f;
    [SerializeField, Min(0.01f)] private float gravityMetersPerSecondSquared = 26f;
    [SerializeField, Min(0.01f)] private float groundStickMetersPerSecond = 4f;
    [SerializeField, Min(0.01f)] private float jumpSpeedMetersPerSecond = 8.5f;
    [SerializeField, Min(1f)] private float fallGravityMultiplier = 1.3f;
    [SerializeField, Min(0f)] private float coyoteSeconds = 0.1f;
    [SerializeField, Min(0f)] private float jumpBufferSeconds = 0.1f;
    [SerializeField, Min(0)] private int wallJumpLimit = 2;
    [SerializeField, Min(0.01f)] private float wallCheckMeters = 0.18f;
    [SerializeField, Min(0.01f)] private float wallJumpOutMetersPerSecond = 7f;
    [SerializeField, Min(0.01f)] private float wallJumpUpMetersPerSecond = 8.5f;
    [SerializeField, Min(0f)] private float wallJumpLookMetersPerSecond = 10f;
    [SerializeField, Min(0.01f)] private float footstepStrideMeters = 2.2f;

    [Header("Camera")]
    [SerializeField, Min(0f)] private float mouseSensitivityDegreesPerPixel = 0.3f;
    [SerializeField, Range(1f, 90f)] private float pitchLimitDegrees = 89f;
    [SerializeField, Min(0f)] private float rollAmplitudeDegrees = 4f;
    [SerializeField, Min(0.01f)] private float rollSpeedDegreesPerSecond = 32f;
    [SerializeField, Min(0f)] private float shakeDegrees = 15f;
    [SerializeField, Min(0.01f)] private float shakeSeconds = 0.15f;
    [SerializeField, Min(0f)] private float landingDipMeters = 0.15f;
    [SerializeField, Min(0.01f)] private float landingDipSeconds = 0.3f;
    [SerializeField, Min(0.01f)] private float landingDipFullFallMetersPerSecond = 20f;

    private CharacterController body;
    private Loadout loadout;
    private PlayerCombat combat;
    private InputActionAsset controls;
    private InputActionMap gameplayInput;
    private InputAction moveInput;
    private InputAction lookInput;
    private InputAction jumpInput;
    private InputAction swordInput;
    private InputAction parryInput;
    private InputAction movementAbilityInput;
    private InputAction combatAbilityInput;
    private bool gameplayInputEnabled = true;
    private float jumpBufferRemainingSeconds;
    private float coyoteRemainingSeconds;
    private int inputClearedFrame = -1;

    private Vector3 velocity;
    private Vector3 groundNormal;
    private Vector3 wallNormal;
    private float stepOffsetMeters;
    private float walkableNormal;
    private int wallJumpsUsed;
    private float footstepDistanceMeters;
    private float yawDegrees;
    private float pitchDegrees;
    private float rollDegrees;
    private float shakeRemainingSeconds;
    private float shakeStrength = 1f;
    private Vector3 viewLocalPosition;
    private float landingDipDepthMeters;
    private float landingDipRemainingSeconds;

    private Vector3 dashDirection;
    private float dashSpeedMetersPerSecond;
    private float dashRemainingSeconds;
    private GrappleAbility grapple;
    private Transform grappleTarget;
    private Vector3 grappleLocalAnchor;
    private float grappleSpeedMetersPerSecond;

    internal int PoseVersion { get; private set; }
    internal Vector3 VelocityMetersPerSecond { get; private set; }
    internal bool DashInProgress => dashRemainingSeconds > 0f;
    private float RunSpeedMetersPerSecond => runSpeedMetersPerSecond * loadout.SpeedMultiplier;
    private float SprintSpeedMetersPerSecond => sprintSpeedMetersPerSecond * loadout.SpeedMultiplier;

    public Transform Aim => aim;
    public LayerMask GeometryLayers => geometryLayers;
    public bool GameplayInputEnabled => gameplayInputEnabled && isActiveAndEnabled;
    internal bool CanContinueGameplayStep => GameplayInputEnabled && inputClearedFrame != Time.frameCount;
    internal PlayerCombat Combat => combat;
    internal AudioManager Audio => audioManager;
    internal Loadout Loadout => loadout;

    private void Awake()
    {
        body = GetComponent<CharacterController>();
        loadout = GetComponent<Loadout>();
        combat = GetComponent<PlayerCombat>();
        stepOffsetMeters = body.stepOffset;
        viewLocalPosition = view.localPosition;

        controls = Instantiate(inputActionAsset);
        controls.bindingMask = InputBinding.MaskByGroup("Keyboard&Mouse");
        gameplayInput = controls.FindActionMap("Player", true);
        moveInput = gameplayInput.FindAction("Move", true);
        lookInput = gameplayInput.FindAction("Look", true);
        jumpInput = gameplayInput.FindAction("Jump", true);
        swordInput = gameplayInput.FindAction("Attack", true);
        parryInput = gameplayInput.FindAction("Parry", true);
        movementAbilityInput = gameplayInput.FindAction("MovementAbility", true);
        combatAbilityInput = gameplayInput.FindAction("CombatAbility", true);

        TeleportTo(new Pose(transform.position, aim.rotation));
    }

    private void OnEnable() => ApplyInputState();
    private void OnDisable() => ApplyInputState();
    private void OnDestroy() => Destroy(controls);

    public void SetGameplayInputEnabled(bool enabled)
    {
        if (gameplayInputEnabled == enabled)
            return;

        gameplayInputEnabled = enabled;
        ApplyInputState();
    }

    private void ApplyInputState()
    {
        if (gameplayInput == null)
            return;

        inputClearedFrame = Time.frameCount;
        combat.SetGameplayAnimationsPaused(!GameplayInputEnabled);
        if (GameplayInputEnabled)
        {
            gameplayInput.Enable();
            CaptureCursor();
        }
        else
        {
            gameplayInput.Disable();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private static void CaptureCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void TeleportTo(Pose spawnPose)
    {
        PoseVersion++;
        Vector3 forward = spawnPose.rotation * Vector3.forward;
        Vector3 horizontal = Vector3.ProjectOnPlane(forward, Vector3.up);
        if (horizontal.sqrMagnitude < ContactToleranceMeters * ContactToleranceMeters)
            horizontal = Vector3.Cross(spawnPose.rotation * Vector3.right, Vector3.up);

        yawDegrees = Mathf.Atan2(horizontal.x, horizontal.z) * Mathf.Rad2Deg;
        pitchDegrees = -Mathf.Atan2(forward.y, new Vector2(forward.x, forward.z).magnitude) * Mathf.Rad2Deg;
        rollDegrees = 0f;
        shakeRemainingSeconds = 0f;
        loadout.EndBuffet();
        bool bodyEnabled = body.enabled;
        body.enabled = false;
        transform.position = spawnPose.position;
        ApplyLook();
        view.localRotation = Quaternion.identity;
        body.enabled = bodyEnabled;

        velocity = Vector3.zero;
        groundNormal = Vector3.zero;
        wallNormal = Vector3.zero;
        wallJumpsUsed = 0;
        jumpBufferRemainingSeconds = 0f;
        coyoteRemainingSeconds = 0f;
        landingDipRemainingSeconds = 0f;
        CancelMovementAbility();
        combat.ClearPendingActions();
        inputClearedFrame = Time.frameCount;
    }

    private void Update()
    {
        if (!CanContinueGameplayStep)
            return;

        float deltaSeconds = Time.deltaTime;
        if (deltaSeconds <= 0f)
            return;

        combat.Advance(deltaSeconds);
        loadout.Advance(deltaSeconds);

        bool swordPressed = swordInput.WasPressedThisFrame();
        if (swordPressed && Cursor.lockState != CursorLockMode.Locked)
            CaptureCursor();
        UpdateLook(lookInput.ReadValue<Vector2>());

        if (parryInput.WasPressedThisFrame())
            combat.TryOpenParry();
        if (swordPressed)
            combat.TrySwingSword();

        if (movementAbilityInput.WasPressedThisFrame())
            loadout.TryActivate(AbilitySlot.Movement);
        if (combatAbilityInput.WasPressedThisFrame())
            loadout.TryActivate(AbilitySlot.Combat);

        Vector3 start = transform.position;
        walkableNormal = Mathf.Cos(body.slopeLimit * Mathf.Deg2Rad);
        bool jumpPressed = jumpInput.WasPressedThisFrame();
        if (jumpPressed)
        {
            EndGrapple();
            jumpBufferRemainingSeconds = jumpBufferSeconds;
        }

        if (dashRemainingSeconds > 0f)
            MoveDash(deltaSeconds);
        else if (grapple != null)
            MoveGrapple(deltaSeconds);
        else
            MoveNormally(moveInput.ReadValue<Vector2>(), deltaSeconds);

        VelocityMetersPerSecond = (transform.position - start) / deltaSeconds;
        float lateralMetersPerSecond = Vector3.Dot(VelocityMetersPerSecond, transform.right);
        float desiredRollDegrees = -Mathf.Clamp(lateralMetersPerSecond / runSpeedMetersPerSecond, -1f, 1f)
            * rollAmplitudeDegrees;
        rollDegrees = Mathf.MoveTowards(rollDegrees, desiredRollDegrees, rollSpeedDegreesPerSecond * deltaSeconds);
        Vector2 shake = Random.insideUnitCircle * (shakeDegrees * shakeStrength * shakeRemainingSeconds / shakeSeconds);
        shakeRemainingSeconds = Mathf.Max(0f, shakeRemainingSeconds - deltaSeconds);
        view.localRotation = Quaternion.Euler(shake.x, shake.y, rollDegrees);
        landingDipRemainingSeconds = Mathf.Max(0f, landingDipRemainingSeconds - deltaSeconds);
        view.localPosition = viewLocalPosition +
            Vector3.down * (landingDipDepthMeters * Mathf.Sin(Mathf.PI * landingDipRemainingSeconds / landingDipSeconds));
    }

    internal void Shake(float strength = 1f)
    {
        shakeStrength = strength * combat.Effects.ScreenShakeMultiplier;
        shakeRemainingSeconds = shakeSeconds;
    }

    private void UpdateLook(Vector2 mouseDelta)
    {
        if (mouseDelta == Vector2.zero)
            return;

        yawDegrees = Mathf.Repeat(yawDegrees + mouseDelta.x * mouseSensitivityDegreesPerPixel, 360f);
        pitchDegrees = Mathf.Clamp(pitchDegrees - mouseDelta.y * mouseSensitivityDegreesPerPixel,
            -pitchLimitDegrees, pitchLimitDegrees);
        ApplyLook();
    }

    private void ApplyLook()
    {
        transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
        aim.localRotation = Quaternion.Euler(pitchDegrees, 0f, 0f);
    }

    private void MoveNormally(Vector2 input, float deltaSeconds)
    {
        bool grounded = groundNormal != Vector3.zero && velocity.y <= 0f;
        coyoteRemainingSeconds = grounded ? coyoteSeconds : Mathf.Max(0f, coyoteRemainingSeconds - deltaSeconds);
        bool jumpPressed = jumpBufferRemainingSeconds > 0f;
        jumpBufferRemainingSeconds = Mathf.Max(0f, jumpBufferRemainingSeconds - deltaSeconds);
        Vector3 wish = transform.rotation * Vector3.ClampMagnitude(new Vector3(input.x, 0f, input.y), 1f);
        Vector3 horizontal = new(velocity.x, 0f, velocity.z);
        Vector3 carried = horizontal;

        if (grounded)
        {
            Vector3 slopeWish = Vector3.ProjectOnPlane(wish, groundNormal).normalized * wish.magnitude;
            horizontal = slopeWish * Mathf.Clamp(carried.magnitude + sprintAccelerationMetersPerSecondSquared * deltaSeconds,
                RunSpeedMetersPerSecond, SprintSpeedMetersPerSecond);
            velocity.y = -groundStickMetersPerSecond;
        }
        else if (wish != Vector3.zero)
        {
            horizontal = Vector3.MoveTowards(horizontal, wish * Mathf.Max(carried.magnitude, RunSpeedMetersPerSecond),
                airAccelerationMetersPerSecondSquared * deltaSeconds);
        }

        if (carried.magnitude > RunSpeedMetersPerSecond && carried.magnitude > horizontal.magnitude)
        {
            float decayMetersPerSecondSquared = Mathf.Lerp(slowMomentumDecayMetersPerSecondSquared,
                momentumDecayMetersPerSecondSquared,
                Mathf.InverseLerp(RunSpeedMetersPerSecond, SprintSpeedMetersPerSecond, carried.magnitude));
            horizontal = Vector3.MoveTowards(carried, horizontal, decayMetersPerSecondSquared * deltaSeconds);
        }

        if (jumpPressed && coyoteRemainingSeconds > 0f && velocity.y <= 0f)
        {
            horizontal.y = 0f;
            velocity.y = jumpSpeedMetersPerSecond;
            grounded = false;
            coyoteRemainingSeconds = 0f;
            jumpBufferRemainingSeconds = 0f;
            audioManager.PlayJump();
        }
        else if (jumpPressed && wallJumpsUsed < wallJumpLimit && TryFindWall(out Vector3 away))
        {
            jumpBufferRemainingSeconds = 0f;
            wallJumpsUsed++;
            velocity.y = wallJumpUpMetersPerSecond;
            audioManager.PlayJump();
            Vector3 look = transform.forward;
            if (Vector3.Dot(look, away) < 0f)
                look = Vector3.Reflect(look, away);
            horizontal = away * wallJumpOutMetersPerSecond + look * wallJumpLookMetersPerSecond;
        }

        if (!grounded)
            velocity.y -= gravityMetersPerSecondSquared * deltaSeconds *
                          (velocity.y < 0f || !jumpInput.IsPressed() ? fallGravityMultiplier : 1f);

        float verticalSpeed = velocity.y;
        velocity = new Vector3(horizontal.x, verticalSpeed, horizontal.z);
        body.stepOffset = grounded ? stepOffsetMeters : 0f;
        CollisionFlags collisions = Move((horizontal + Vector3.up * verticalSpeed) * deltaSeconds);

        if ((collisions & CollisionFlags.Above) != 0 && velocity.y > 0f)
            velocity.y = 0f;

        float wallSpeed = Vector3.Dot(velocity, wallNormal);
        if (wallSpeed < 0f)
            velocity -= wallNormal * wallSpeed;
    }

    private bool TryFindWall(out Vector3 away)
    {
        away = wallNormal;
        if (away != Vector3.zero)
            return true;

        GetCapsule(out Vector3 bottom, out Vector3 top, out float radiusMeters);
        float nearestMeters = wallCheckMeters + body.skinWidth;

        for (int side = 0; side < 4; side++)
        {
            Vector3 direction = Quaternion.Euler(0f, side * 90f, 0f) * transform.forward;
            foreach (RaycastHit hit in Physics.CapsuleCastAll(bottom, top, radiusMeters, direction,
                         nearestMeters, geometryLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance <= 0f || hit.distance > nearestMeters || !IsWall(hit.normal))
                    continue;

                nearestMeters = hit.distance;
                away = FlattenNormal(hit.normal);
            }
        }

        return away != Vector3.zero;
    }

    internal void PlaceFeetAt(Vector3 feetPosition)
    {
        Vector3 feetOffset = transform.TransformVector(body.center) - Vector3.up * body.height * 0.5f;
        body.enabled = false;
        transform.position = feetPosition - feetOffset + Vector3.up * body.skinWidth;
        body.enabled = true;
        velocity = Vector3.zero;
        CancelMovementAbility();
    }

    internal void CancelMovementAbility()
    {
        dashRemainingSeconds = 0f;
        combat.ClearDashTargets();
        EndGrapple();
    }

    internal bool TryStartDash(float speedMetersPerSecond, float durationSeconds)
    {
        if (dashRemainingSeconds > 0f)
            return false;

        StartDash(aim.forward, speedMetersPerSecond, durationSeconds);
        return true;
    }

    internal bool IsGrappling => grapple != null;

    internal bool CanGrapple(GrappleAbility ability) => FindGrappleHit(ability, out _);

    private bool FindGrappleHit(GrappleAbility ability, out RaycastHit hit) =>
        Physics.Raycast(aim.position, aim.forward, out hit, ability.RangeMeters, geometryLayers | combat.EnemyLayers,
            QueryTriggerInteraction.Collide) && hit.distance > ability.StopDistanceMeters;

    internal bool TryStartGrapple(GrappleAbility ability)
    {
        if (dashRemainingSeconds > 0f || grapple != null || !FindGrappleHit(ability, out RaycastHit hit))
            return false;

        velocity = Vector3.zero;
        grapple = ability;
        grappleTarget = hit.collider.transform;
        grappleLocalAnchor = grappleTarget.InverseTransformPoint(hit.point);
        grappleSpeedMetersPerSecond = ability.StartSpeedMetersPerSecond;
        grappleLine.enabled = true;
        return true;
    }

    private void MoveGrapple(float deltaSeconds)
    {
        if (!grappleTarget.gameObject.activeInHierarchy)
        {
            EndGrapple();
            return;
        }

        Vector3 anchor = grappleTarget.TransformPoint(grappleLocalAnchor);
        Vector3 toAnchor = anchor - aim.position;
        if (groundNormal != Vector3.zero && Vector3.Dot(toAnchor, groundNormal) < 0f)
            toAnchor = Vector3.ProjectOnPlane(toAnchor, groundNormal);

        float remainingMeters = toAnchor.magnitude - grapple.StopDistanceMeters;
        grappleSpeedMetersPerSecond += grapple.AccelerationMetersPerSecondSquared * deltaSeconds;
        float distanceMeters = Mathf.Min(grappleSpeedMetersPerSecond * deltaSeconds, Mathf.Max(0f, remainingMeters));
        Vector3 direction = toAnchor.normalized;
        Vector3 start = transform.position;

        body.stepOffset = 0f;
        Move(direction * distanceMeters);

        bool stuck = Vector3.Dot(transform.position - start, direction) <= ContactToleranceMeters;
        velocity = stuck ? Vector3.zero : direction * (grappleSpeedMetersPerSecond * abilityMomentumKept);
        if (stuck || distanceMeters >= remainingMeters)
        {
            EndGrapple();
            return;
        }

        Vector3 lineStart = aim.TransformPoint(grappleLineOffsetMeters);
        grappleLine.SetPosition(0, lineStart);
        grappleLine.SetPosition(1, anchor);
        grappleLine.startWidth = grappleLineWidthPerMeter * Vector3.Distance(aim.position, lineStart);
        grappleLine.endWidth = grappleLineWidthPerMeter * Vector3.Distance(aim.position, anchor);
    }

    private void EndGrapple()
    {
        grapple = null;
        grappleLine.enabled = false;
    }

    private void StartDash(Vector3 direction, float speedMetersPerSecond, float durationSeconds)
    {
        velocity = Vector3.zero;
        dashDirection = direction;
        dashSpeedMetersPerSecond = speedMetersPerSecond;
        dashRemainingSeconds = durationSeconds;
        combat.BeginDashAttack();
    }

    private void MoveDash(float deltaSeconds)
    {
        float stepSeconds = Mathf.Min(deltaSeconds, dashRemainingSeconds);
        float distanceMeters = dashSpeedMetersPerSecond * stepSeconds;
        GetCapsule(out Vector3 bottom, out Vector3 top, out float radiusMeters);
        Vector3 start = transform.position;

        bool obstacleFound = Physics.CapsuleCast(bottom, top, radiusMeters, dashDirection, out RaycastHit obstacle,
            distanceMeters, geometryLayers, QueryTriggerInteraction.Ignore);
        if (obstacleFound && obstacle.normal.y >= walkableNormal)
        {
            dashDirection = AlongGround(obstacle.normal);
            obstacleFound = Physics.CapsuleCast(bottom, top, radiusMeters, dashDirection, out obstacle,
                distanceMeters, geometryLayers, QueryTriggerInteraction.Ignore);
        }

        if (obstacleFound)
            distanceMeters = Mathf.Max(0f, obstacle.distance - ContactToleranceMeters);

        combat.HitAlongDash(bottom, top, body.radius + body.skinWidth, dashDirection, distanceMeters);
        body.stepOffset = 0f;
        Move(dashDirection * distanceMeters);
        float traveledMeters = Mathf.Clamp(Vector3.Dot(transform.position - start, dashDirection), 0f, distanceMeters);
        bool landed = groundNormal != Vector3.zero && Vector3.Dot(dashDirection, groundNormal) < 0f;
        bool stopped = !landed && (obstacleFound || traveledMeters < distanceMeters - ContactToleranceMeters);

        if (landed)
            dashDirection = AlongGround(groundNormal);

        dashRemainingSeconds = stopped ? 0f : dashRemainingSeconds - stepSeconds;
        velocity = stopped ? Vector3.zero : dashDirection * (dashSpeedMetersPerSecond * abilityMomentumKept);
    }

    private Vector3 AlongGround(Vector3 normal)
    {
        Vector3 alongGround = Vector3.ProjectOnPlane(dashDirection, normal);
        if (alongGround.sqrMagnitude < 0.01f)
            alongGround = Vector3.ProjectOnPlane(transform.forward, normal);

        return alongGround.normalized;
    }

    private CollisionFlags Move(Vector3 displacement)
    {
        bool wasGrounded = groundNormal != Vector3.zero;
        float fallMetersPerSecond = -velocity.y;
        groundNormal = Vector3.zero;
        wallNormal = Vector3.zero;
        Vector3 start = transform.position;
        CollisionFlags collisions = body.Move(displacement);
        if (groundNormal != Vector3.zero && displacement.y <= 0f)
        {
            if (!wasGrounded)
            {
                landingDipDepthMeters = landingDipMeters *
                    Mathf.InverseLerp(groundStickMetersPerSecond, landingDipFullFallMetersPerSecond, fallMetersPerSecond);
                landingDipRemainingSeconds = landingDipSeconds;
                if (fallMetersPerSecond > groundStickMetersPerSecond)
                    PlayFootstep();
            }
            else if (!DashInProgress)
            {
                footstepDistanceMeters += Vector3.ProjectOnPlane(transform.position - start, Vector3.up).magnitude;
                if (footstepDistanceMeters >= footstepStrideMeters)
                    PlayFootstep();
            }

            wallJumpsUsed = 0;
            velocity.y = -groundStickMetersPerSecond;
        }

        return collisions;
    }

    private void PlayFootstep()
    {
        footstepDistanceMeters = 0f;
        audioManager.PlayFootstep();
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if ((geometryLayers.value & (1 << hit.gameObject.layer)) == 0)
            return;

        if (hit.normal.y >= walkableNormal && hit.collider.TryGetComponent(out Spikes spikes) && spikes.IsDeadlyAt(hit.point))
            combat.Die();

        if (hit.normal.y >= walkableNormal && hit.normal.y > groundNormal.y)
            groundNormal = hit.normal;
        else if (IsWall(hit.normal))
            wallNormal = FlattenNormal(hit.normal);
    }

    internal bool IsBlocked(Vector3 from, Vector3 to) =>
        Physics.Linecast(from, to, geometryLayers, QueryTriggerInteraction.Ignore);

    private bool IsWall(Vector3 normal) => Mathf.Abs(normal.y) < walkableNormal;
    private static Vector3 FlattenNormal(Vector3 normal) => new Vector3(normal.x, 0f, normal.z).normalized;

    private void GetCapsule(out Vector3 bottom, out Vector3 top, out float radiusMeters)
    {
        Vector3 center = transform.TransformPoint(body.center);
        Vector3 halfSegment = Vector3.up * Mathf.Max(0f, body.height * 0.5f - body.radius);
        bottom = center - halfSegment;
        top = center + halfSegment;
        radiusMeters = Mathf.Max(ContactToleranceMeters, body.radius - body.skinWidth);
    }
}
