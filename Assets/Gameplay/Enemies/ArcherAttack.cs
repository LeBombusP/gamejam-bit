using UnityEngine;

[RequireComponent(typeof(EnemyTarget))]
public sealed class ArcherAttack : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Transform bow;
    [SerializeField] private Renderer nockedArrow;
    [SerializeField] private BasicProjectile arrowPrefab;
    [SerializeField] private ParticleSystem attackWarning;
    [SerializeField, Min(0f)] private float firstShotDelaySeconds = 1.5f;
    [SerializeField, Min(0.01f)] private float shotIntervalSeconds = 2.4f;
    [SerializeField, Min(0.01f)] private float rangeMeters = 18f;
    [SerializeField, Min(0f)] private float turnDegreesPerSecond = 540f;
    [SerializeField, Min(0f)] private float arrowSpawnOffsetMeters = 0.18f;
    [SerializeField, Range(0f, 1f)] private float releaseFraction = 12f / 28f;
    [SerializeField, Range(0f, 1f)] private float nockFraction = 23f / 28f;

    private static readonly int Idle = Animator.StringToHash("Archer Idle");
    private static readonly int Ready = Animator.StringToHash("Bow Ready");
    private static readonly int Fire = Animator.StringToHash("Bow Fire");

    private PlayerController player;
    private int state;
    private float nextShotSeconds;
    private bool released;

    internal void SetPlayer(PlayerController player) => this.player = player;

    private void OnEnable()
    {
        nextShotSeconds = firstShotDelaySeconds;
        Play(Idle);
    }

    private void Update()
    {
        bool canAct = player != null && player.GameplayInputEnabled;
        animator.speed = canAct ? 1f : 0f;
        if (!canAct)
            return;

        nextShotSeconds = Mathf.Max(0f, nextShotSeconds - Time.deltaTime);
        if (state == Idle)
        {
            if (!TryAim(out _))
                return;

            Play(Ready);
        }

        Vector3 flatDirection = Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);
        if (flatDirection.sqrMagnitude > 0f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(flatDirection), turnDegreesPerSecond * Time.deltaTime);
    }

    private void LateUpdate()
    {
        if (player == null || !player.GameplayInputEnabled || state == Idle)
            return;

        AnimatorStateInfo animation = animator.GetCurrentAnimatorStateInfo(0);
        if (animation.shortNameHash != state)
            return;

        float progress = animation.normalizedTime;
        if (state == Fire && !released && progress >= releaseFraction)
        {
            released = true;
            nockedArrow.enabled = false;
            if (TryAim(out Vector3 direction))
            {
                Vector3 origin = bow.position + direction * arrowSpawnOffsetMeters;
                var arrow = Instantiate(arrowPrefab, origin, Quaternion.LookRotation(direction), transform.parent);
                arrow.Launch(player, direction);
            }
        }

        if (state == Fire && released && progress >= nockFraction)
            nockedArrow.enabled = true;

        if (progress < 1f)
            return;

        if (!TryAim(out _))
            Play(Idle);
        else if (nextShotSeconds <= 0f)
        {
            nextShotSeconds = shotIntervalSeconds;
            Play(Fire);
            attackWarning.Play();
            player.Audio.PlayEnemyAttackWarning();
        }
    }

    private bool TryAim(out Vector3 direction)
    {
        Vector3 origin = bow.position;
        Vector3 offset = player.Aim.position - origin;
        direction = offset.normalized;
        return offset.sqrMagnitude > 0f && offset.sqrMagnitude <= rangeMeters * rangeMeters &&
            !player.IsBlocked(origin, player.Aim.position);
    }

    private void Play(int animation)
    {
        state = animation;
        released = false;
        nockedArrow.enabled = true;
        animator.Play(animation, 0, 0f);
    }
}
