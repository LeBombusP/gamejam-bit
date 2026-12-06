using UnityEngine;

[RequireComponent(typeof(CharacterController), typeof(EnemyTarget))]
public sealed class SwordsmanAttack : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Transform sword;
    [SerializeField] private ParticleSystem attackWarning;
    [SerializeField] private Vector3 bladeBaseOffsetMeters = new(0f, 0.24f, 0f);
    [SerializeField] private Vector3 bladeTipOffsetMeters = new(0f, 1.468f, 0f);
    [SerializeField, Min(0.01f)] private float bladeRadiusMeters = 0.22f;
    [SerializeField, Min(0f)] private float turnDegreesPerSecond = 540f;
    [SerializeField, Min(0f)] private float attackRangeMeters = 4f;
    [SerializeField, Min(0f)] private float proximityRangeMeters = 1.2f;
    [SerializeField, Min(0f)] private float lungeDistanceMeters = 3.25f;
    [SerializeField, Min(0f)] private float minimumSeparationMeters = 0.75f;
    [SerializeField, Min(0f)] private float maximumStepDownMeters = 0.5f;
    [SerializeField, Min(0f)] private float attackCooldownSeconds = 0.65f;
    [SerializeField, Range(0f, 1f)] private float contactStartFraction = 0.28f;
    [SerializeField, Range(0.01f, 1f)] private float groundImpactFraction = 15f / 19f;

    private static readonly int Idle = Animator.StringToHash("Idle");
    private static readonly int Charge = Animator.StringToHash("Attack Charge");
    private static readonly int Attack = Animator.StringToHash("Attack");
    private static readonly int Stuck = Animator.StringToHash("Stuck in Ground");
    private static readonly int Parried = Animator.StringToHash("Parried");

    private readonly Collider[] hitColliders = new Collider[8];
    private CharacterController body;
    private PlayerController player;
    private CharacterController playerBody;
    private int state;
    private bool hitPlayer;
    private float cooldownSeconds;
    private float verticalSpeedMetersPerSecond;
    private Vector3 attackDirection;
    private float attackDistanceMeters;
    private float previousAttackFraction;
    private Vector3 previousBladeBase;
    private Vector3 previousBladeTip;

    private void Awake() => body = GetComponent<CharacterController>();

    private void OnEnable()
    {
        verticalSpeedMetersPerSecond = 0f;
        ReturnToIdle();
    }

    internal void SetPlayer(PlayerController player)
    {
        this.player = player;
        playerBody = player.GetComponent<CharacterController>();
    }

    private void Update()
    {
        bool canAct = player != null && player.GameplayInputEnabled;
        animator.speed = canAct ? 1f : 0f;
        if (!canAct || state == Attack)
            return;

        Move(Vector3.zero);
        if (state == Charge)
        {
            Vector3 toPlayer = Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);
            if (toPlayer.sqrMagnitude > 0f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(toPlayer), turnDegreesPerSecond * Time.deltaTime);
        }

        if (state != Idle)
            return;

        cooldownSeconds = Mathf.Max(0f, cooldownSeconds - Time.deltaTime);
        float distanceSquared = (player.transform.position - transform.position).sqrMagnitude;
        if (cooldownSeconds <= 0f &&
            (distanceSquared <= proximityRangeMeters * proximityRangeMeters ||
             (distanceSquared <= attackRangeMeters * attackRangeMeters &&
              !player.IsBlocked(transform.TransformPoint(body.center), playerBody.bounds.center))))
        {
            Play(Charge);
            attackWarning.Play();
            player.Audio.PlayEnemyAttackWarning();
        }
    }

    private void LateUpdate()
    {
        if (player == null || !player.GameplayInputEnabled || state == Idle)
            return;

        AnimatorStateInfo animation = animator.GetCurrentAnimatorStateInfo(0);
        if (animation.shortNameHash != state)
            return;

        if (state == Attack)
        {
            AdvanceAttack(Mathf.Clamp01(animation.normalizedTime));
            if (state == Attack && animation.normalizedTime >= 1f)
            {
                if (hitPlayer)
                    ReturnToIdle();
                else
                    Play(Stuck);
            }
        }
        else if (animation.normalizedTime >= 1f)
        {
            if (state == Charge)
                StartAttack();
            else
                ReturnToIdle();
        }
    }

    private void StartAttack()
    {
        Vector3 toPlayer = Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);
        if (toPlayer.sqrMagnitude > 0f)
            transform.rotation = Quaternion.LookRotation(toPlayer);

        attackDirection = transform.forward;
        attackDistanceMeters = Mathf.Clamp(toPlayer.magnitude - minimumSeparationMeters, 0f, lungeDistanceMeters);
        previousBladeBase = sword.TransformPoint(bladeBaseOffsetMeters);
        previousBladeTip = sword.TransformPoint(bladeTipOffsetMeters);
        previousAttackFraction = 0f;
        hitPlayer = false;
        Play(Attack);
    }

    private void AdvanceAttack(float fraction)
    {
        float distanceMeters = attackDistanceMeters * (LungeProgress(fraction) - LungeProgress(previousAttackFraction));
        Move(attackDirection * distanceMeters);
        Vector3 bladeBase = sword.TransformPoint(bladeBaseOffsetMeters);
        Vector3 bladeTip = sword.TransformPoint(bladeTipOffsetMeters);
        if (!hitPlayer && fraction >= contactStartFraction && previousAttackFraction < groundImpactFraction)
        {
            float start = Mathf.InverseLerp(previousAttackFraction, fraction, contactStartFraction);
            float end = Mathf.InverseLerp(previousAttackFraction, fraction, groundImpactFraction);
            SweepBlade(Vector3.Lerp(previousBladeBase, bladeBase, start), Vector3.Lerp(previousBladeTip, bladeTip, start),
                Vector3.Lerp(previousBladeBase, bladeBase, end), Vector3.Lerp(previousBladeTip, bladeTip, end));
        }

        if (!hitPlayer && previousAttackFraction < groundImpactFraction && fraction >= groundImpactFraction)
            player.Audio.PlayEnemySwordMiss();

        previousBladeBase = bladeBase;
        previousBladeTip = bladeTip;
        previousAttackFraction = fraction;
    }

    private float LungeProgress(float fraction)
    {
        float remaining = 1f - Mathf.Clamp01(fraction / groundImpactFraction);
        return 1f - remaining * remaining;
    }

    private void SweepBlade(Vector3 startBase, Vector3 startTip, Vector3 endBase, Vector3 endTip)
    {
        float travelMeters = Mathf.Max(Vector3.Distance(startBase, endBase), Vector3.Distance(startTip, endTip));
        int samples = Mathf.Max(1, Mathf.CeilToInt(travelMeters / bladeRadiusMeters));
        int playerLayer = 1 << playerBody.gameObject.layer;
        for (int sample = 0; sample <= samples; sample++)
        {
            float fraction = (float)sample / samples;
            Vector3 bladeBase = Vector3.Lerp(startBase, endBase, fraction);
            Vector3 bladeTip = Vector3.Lerp(startTip, endTip, fraction);
            int count = Physics.OverlapCapsuleNonAlloc(bladeBase, bladeTip, bladeRadiusMeters, hitColliders, playerLayer,
                QueryTriggerInteraction.Ignore);
            for (int index = 0; index < count; index++)
            {
                if (hitColliders[index] != playerBody ||
                    player.IsBlocked(bladeBase, playerBody.bounds.center))
                    continue;

                hitPlayer = true;
                if (player.Combat.ResolveIncomingHit())
                    Play(Parried);
                return;
            }
        }
    }

    private void Move(Vector3 planarMeters)
    {
        if (planarMeters.sqrMagnitude > 0f)
        {
            float probeHeightMeters = body.stepOffset + body.skinWidth;
            Vector3 probe = transform.position + planarMeters + Vector3.up * probeHeightMeters;
            if (!Physics.Raycast(probe, Vector3.down, probeHeightMeters + maximumStepDownMeters, player.GeometryLayers,
                    QueryTriggerInteraction.Ignore))
                planarMeters = Vector3.zero;
        }

        if (body.isGrounded)
            verticalSpeedMetersPerSecond = 0f;
        verticalSpeedMetersPerSecond += Physics.gravity.y * Time.deltaTime;
        body.Move(planarMeters + Vector3.up * (verticalSpeedMetersPerSecond * Time.deltaTime));
    }

    private void ReturnToIdle()
    {
        cooldownSeconds = attackCooldownSeconds;
        Play(Idle);
    }

    private void Play(int animation)
    {
        state = animation;
        animator.Play(animation, 0, 0f);
    }
}
