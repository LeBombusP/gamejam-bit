using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class PlayerCombat : MonoBehaviour
{
    private readonly struct SwordSwing
    {
        public readonly int State;
        public readonly float ContactStartFraction;
        public readonly float ContactEndFraction;
        public readonly (Vector3 Base, Vector3 Tip)[] Samples;

        public SwordSwing(int state, float contactStartFraction, float contactEndFraction, (Vector3, Vector3)[] samples)
        {
            State = state;
            ContactStartFraction = contactStartFraction;
            ContactEndFraction = contactEndFraction;
            Samples = samples;
        }
    }

    [SerializeField] private LayerMask enemyLayers;
    [SerializeField] private Animator katanaAnimator;
    [SerializeField] private Material handMaterial;
    [SerializeField] private Material katanaMaterial;
    [SerializeField] private string swordBonePath = "Katana/KatanaBone/Bone";
    [SerializeField] private Vector3 swordTipOffsetMeters = new(0.127f, 0.935f, 0f);
    [SerializeField] private Vector2 firstSwingContactFrames = new(9.25f, 12f);
    [SerializeField] private Vector2 secondSwingContactFrames = new(0f, 8f);
    [SerializeField] private Vector2 quickSwingContactFrames = new(0.5f, 8f);
    [SerializeField, Min(0.01f)] private float swordReachMeters = 1.65f;
    [SerializeField, Min(0.01f)] private float swordRadiusMeters = 0.24f;
    [SerializeField, Min(0f)] private float swordComboGraceSeconds = 0.25f;
    [SerializeField, Min(0f)] private float swordBlendSeconds = 0.015f;
    [SerializeField, Min(0f)] private float idleBlendSeconds = 0.2f;
    [SerializeField, Range(0.01f, 1f)] private float parryGuardEndFraction = 0.7627119f;
    [SerializeField, Min(0.01f)] private float parryRadiusMeters = 1.45f;
    [SerializeField, Min(0f)] private float parryMissCooldownSeconds = 0.85f;
    [SerializeField, Min(0.01f)] private float gizmoFeedbackSeconds = 0.32f;
    [SerializeField, Range(0f, 1f)] private float killSlowDownTimeScale = 0.3f;
    [SerializeField, Min(0f)] private float killSlowDownSeconds = 0.15f;

    [SerializeField] private ParticleSystem absorbEffect;
    [SerializeField] private ParticleSystem parryEffect;
    [SerializeField] private EffectSettings effects;

    [SerializeField] private Transform musketMuzzle;
    [SerializeField] private LineRenderer musketTracer;
    [SerializeField, Min(0.01f)] private float musketTracerSeconds = 0.12f;

    private readonly HashSet<EnemyTarget> dashTargets = new();
    private readonly HashSet<EnemyTarget> swordTargets = new();
    private Collider[] swordOverlaps = new Collider[16];
    private PlayerController player;
    private CharacterController body;
    private Loadout loadout;
    private SwordSwing[] swordSwings;
    private SwordSwing activeSwing;
    private float modeledSwordReachMeters;
    private float swordComboRemainingSeconds;
    private int nextSwing;
    private int nextSwordSample;
    private int katanaAction;
    private bool swordQueued;
    private bool parryQueued;
    private bool katanaPaused;
    private float katanaPlaybackRate = 1f;
    private float parryLengthSeconds;
    private float gizmoFeedbackRemainingSeconds;
    private Color gizmoFeedbackColor;
    private float tracerRemainingSeconds;
    private float slowDownEndSeconds;

    private const int SwordSamplesPerFrame = 4;
    private static readonly int EmissiveColor = Shader.PropertyToID("_EmissiveColor");
    private static readonly Color HitColor = new(0.15f, 0.55f, 1f);
    private static readonly Color MissedParryColor = new(0.65f, 0.2f, 1f);
    private static readonly int SwordIdle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int ParryStance = Animator.StringToHash("Base Layer.Parry");
    private static readonly int ParryReflect = Animator.StringToHash("Base Layer.Reflect");

    public event Action LethalHit;
    public bool GodModeEnabled { get; set; }
    public LayerMask EnemyLayers => enemyLayers;
    public EffectSettings Effects => effects;
    internal Transform MusketMuzzle => musketMuzzle != null ? musketMuzzle : player.Aim;
    public float ParryWindowRemainingSeconds { get; private set; }
    public float ParryCooldownRemainingSeconds { get; private set; }
    internal bool FinishingKatanaAction { get; private set; }
    private Vector3 ParryCenter => body.transform.TransformPoint(body.center);

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        body = GetComponent<CharacterController>();
        loadout = GetComponent<Loadout>();
    }

    internal void SetAreaEmission(Color tint)
    {
        if (katanaAnimator == null)
            return;

        Color linearTint = tint.linear;
        var properties = new MaterialPropertyBlock();
        foreach (Renderer renderer in katanaAnimator.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int index = 0; index < materials.Length; index++)
            {
                Material material = materials[index];
                if (material == null || (material != handMaterial && material != katanaMaterial) ||
                    !material.HasProperty(EmissiveColor))
                    continue;

                renderer.GetPropertyBlock(properties, index);
                properties.SetVector(EmissiveColor, linearTint * material.GetColor(EmissiveColor).maxColorComponent);
                renderer.SetPropertyBlock(properties, index);
            }
        }

        foreach (Light light in katanaAnimator.GetComponentsInChildren<Light>(true))
            light.color = tint;
    }

    private void Start()
    {
        if (katanaAnimator == null || katanaAnimator.runtimeAnimatorController == null)
            return;

        var clips = new Dictionary<string, AnimationClip>();
        foreach (AnimationClip clip in katanaAnimator.runtimeAnimatorController.animationClips)
            clips[clip.name] = clip;

        if (clips.TryGetValue("Parry", out AnimationClip parry))
            parryLengthSeconds = parry.length;

        if (!clips.TryGetValue("Attack_1", out AnimationClip first) ||
            !clips.TryGetValue("Attack_2", out AnimationClip second) ||
            !clips.TryGetValue("Attack_1_Quick", out AnimationClip quick))
            return;

        var rig = Instantiate(katanaAnimator.gameObject, katanaAnimator.transform.parent, false);
        rig.SetActive(false);
        Transform bone = rig.transform.Find(swordBonePath);
        if (bone != null)
        {
            swordSwings = new[]
            {
                SampleSwordSwing(rig, bone, first, firstSwingContactFrames),
                SampleSwordSwing(rig, bone, second, secondSwingContactFrames),
                SampleSwordSwing(rig, bone, quick, quickSwingContactFrames)
            };
        }
        Destroy(rig);
    }

    private SwordSwing SampleSwordSwing(GameObject rig, Transform bone, AnimationClip clip, Vector2 contactFrames)
    {
        float startSeconds = Mathf.Clamp(contactFrames.x / clip.frameRate, 0f, clip.length);
        float endSeconds = Mathf.Clamp(contactFrames.y / clip.frameRate, startSeconds, clip.length);
        int steps = Mathf.Max(1, Mathf.CeilToInt((endSeconds - startSeconds) * clip.frameRate * SwordSamplesPerFrame));
        var samples = new (Vector3 Base, Vector3 Tip)[steps + 1];

        for (int step = 0; step <= steps; step++)
        {
            clip.SampleAnimation(rig, Mathf.Lerp(startSeconds, endSeconds, (float)step / steps));
            Vector3 tip = bone.TransformPoint(swordTipOffsetMeters);
            samples[step] = (rig.transform.InverseTransformPoint(bone.position), rig.transform.InverseTransformPoint(tip));
            modeledSwordReachMeters = Mathf.Max(modeledSwordReachMeters, Vector3.Distance(player.Aim.position, tip));
        }

        return new SwordSwing(Animator.StringToHash($"Base Layer.{clip.name}"),
            startSeconds / clip.length, endSeconds / clip.length, samples);
    }

    public bool ResolveIncomingHit(bool projectile = false)
    {
        if (!player.GameplayInputEnabled)
            return false;

        if (TryParry(projectile))
            return true;

        if (GodModeEnabled)
            return false;

        if (loadout.TryAbsorbHit())
        {
            effects.Spawn(absorbEffect, player.Aim.position, player.Aim.rotation, player.Aim);
            player.Audio.PlayExtraHitLost();
        }
        else
            LethalHit?.Invoke();

        return false;
    }

    internal void Die()
    {
        if (player.GameplayInputEnabled && !GodModeEnabled)
            LethalHit?.Invoke();
    }

    internal bool TryParryProjectile(Vector3 origin, Vector3 direction, float radiusMeters, float travelMeters,
        out float contactMeters)
    {
        contactMeters = 0f;
        if (ParryWindowRemainingSeconds <= 0f)
            return false;

        Vector3 center = ParryCenter;
        Vector3 offset = origin - center;
        float combinedRadiusMeters = parryRadiusMeters + radiusMeters;
        float separation = offset.sqrMagnitude - combinedRadiusMeters * combinedRadiusMeters;
        if (separation > 0f)
        {
            float projection = Vector3.Dot(offset, direction);
            float discriminant = projection * projection - separation;
            if (projection >= 0f || discriminant < 0f)
                return false;

            contactMeters = -projection - Mathf.Sqrt(discriminant);
            if (contactMeters > travelMeters)
                return false;
        }

        Vector3 contact = origin + direction * contactMeters;
        return !player.IsBlocked(center, contact) && TryParry(true);
    }

    private bool TryParry(bool projectile)
    {
        if (ParryWindowRemainingSeconds <= 0f)
            return false;

        player.Audio.PlayParry(projectile);
        ParryWindowRemainingSeconds = 0f;
        PlayKatanaAction(ParryReflect);
        effects.Spawn(parryEffect, player.Aim.position, player.Aim.rotation, player.Aim);
        ShowGizmoFeedback(Color.green);
        loadout.OnParried();
        player.Shake();
        return true;
    }

    internal void TryOpenParry()
    {
        if (parryLengthSeconds <= 0f || ParryCooldownRemainingSeconds > 0f || katanaAction == ParryStance)
            return;

        if (katanaAction == 0)
            StartParry();
        else
            parryQueued = true;
    }

    private void StartParry()
    {
        float baseWindowSeconds = parryLengthSeconds * parryGuardEndFraction;
        ParryWindowRemainingSeconds = loadout.Modify(PerkStat.ParryWindowSeconds, baseWindowSeconds);
        if (ParryWindowRemainingSeconds <= 0f)
            return;

        nextSwing = 0;
        swordComboRemainingSeconds = 0f;
        PlayKatanaAction(ParryStance, baseWindowSeconds / ParryWindowRemainingSeconds);
    }

    internal void ClearPendingActions()
    {
        ParryWindowRemainingSeconds = 0f;
        katanaAction = 0;
        katanaPlaybackRate = 1f;
        activeSwing = default;
        swordComboRemainingSeconds = 0f;
        nextSwing = 0;
        swordQueued = false;
        parryQueued = false;
        FinishingKatanaAction = false;
        UpdateKatanaSpeed();
        if (katanaAnimator != null && katanaAnimator.isInitialized)
            katanaAnimator.Play(SwordIdle, 0, 0f);

        tracerRemainingSeconds = 0f;
        if (musketTracer != null)
            musketTracer.enabled = false;
        if (gizmoFeedbackColor == Color.red)
            gizmoFeedbackRemainingSeconds = 0f;
    }

    internal void FinishKatanaAction()
    {
        if (katanaAction == 0 || !katanaAnimator.isActiveAndEnabled)
            return;

        swordQueued = false;
        parryQueued = false;
        ParryWindowRemainingSeconds = 0f;
        FinishingKatanaAction = true;
        UpdateKatanaSpeed();
    }

    internal void SetGameplayAnimationsPaused(bool paused)
    {
        katanaPaused = paused;
        UpdateKatanaSpeed();
    }

    private void UpdateKatanaSpeed()
    {
        if (katanaAnimator != null)
            katanaAnimator.speed = katanaPaused && !FinishingKatanaAction ? 0f : katanaPlaybackRate;
    }

    internal void Advance(float deltaSeconds)
    {
        gizmoFeedbackRemainingSeconds = Mathf.Max(0f, gizmoFeedbackRemainingSeconds - deltaSeconds);
        ParryCooldownRemainingSeconds = Mathf.Max(0f, ParryCooldownRemainingSeconds - deltaSeconds);
        swordComboRemainingSeconds = Mathf.Max(0f, swordComboRemainingSeconds - deltaSeconds);
        if (tracerRemainingSeconds > 0f)
        {
            tracerRemainingSeconds -= deltaSeconds;
            musketTracer.widthMultiplier = tracerRemainingSeconds / musketTracerSeconds;
            if (tracerRemainingSeconds <= 0f)
                musketTracer.enabled = false;
        }
    }

    private void LateUpdate()
    {
        if (Time.timeScale < 1f && Time.unscaledTime >= slowDownEndSeconds)
            Time.timeScale = 1f;

        if (katanaAction == 0 || (!player.CanContinueGameplayStep && !FinishingKatanaAction))
            return;

        AnimatorStateInfo state = katanaAnimator.GetNextAnimatorStateInfo(0);
        if (state.fullPathHash != katanaAction)
            state = katanaAnimator.GetCurrentAnimatorStateInfo(0);
        if (state.fullPathHash != katanaAction)
            return;

        float progress = Mathf.Clamp01(state.normalizedTime);
        if (activeSwing.Samples != null && !FinishingKatanaAction)
            ResolveSwordSweep(progress);

        if (ParryWindowRemainingSeconds > 0f)
        {
            ParryWindowRemainingSeconds = Mathf.Max(0f, parryGuardEndFraction - progress) * parryLengthSeconds /
                katanaPlaybackRate;
            if (ParryWindowRemainingSeconds == 0f)
            {
                ParryCooldownRemainingSeconds = loadout.BuffetActive ? 0f : parryMissCooldownSeconds;
                ShowGizmoFeedback(MissedParryColor);
            }
        }

        if (progress >= 1f)
            CompleteKatanaAction();
    }

    private void CompleteKatanaAction()
    {
        bool completedSwing = activeSwing.Samples != null;
        if (completedSwing)
            swordComboRemainingSeconds = swordComboGraceSeconds;

        katanaAction = 0;
        activeSwing = default;

        if (parryQueued)
        {
            parryQueued = false;
            StartParry();
            if (katanaAction != 0)
                return;
        }

        if (swordQueued)
        {
            swordQueued = false;
            StartSwordSwing(completedSwing);
            return;
        }

        katanaPlaybackRate = 1f;
        FinishingKatanaAction = false;
        UpdateKatanaSpeed();
        katanaAnimator.CrossFadeInFixedTime(SwordIdle, idleBlendSeconds, 0, 0f);
    }

    internal void TrySwingSword()
    {
        if (swordSwings == null)
            return;

        if (katanaAction == 0)
            StartSwordSwing();
        else
            swordQueued = true;
    }

    private void StartSwordSwing(bool continueCombo = false)
    {
        if (!continueCombo && swordComboRemainingSeconds <= 0f)
            nextSwing = 0;
        activeSwing = swordSwings[nextSwing];
        nextSwing = nextSwing == swordSwings.Length - 1 ? 1 : nextSwing + 1;
        nextSwordSample = 0;
        swordTargets.Clear();
        PlayKatanaAction(activeSwing.State, loadout.AttackSpeedMultiplier);
        player.Audio.PlayKatanaSwing();
    }

    private void PlayKatanaAction(int state, float playbackRate = 1f)
    {
        katanaAction = state;
        katanaPlaybackRate = playbackRate;
        UpdateKatanaSpeed();
        katanaAnimator.CrossFadeInFixedTime(state, swordBlendSeconds, 0, 0f);
    }

    private void ResolveSwordSweep(float progress)
    {
        var samples = activeSwing.Samples;
        Transform rig = katanaAnimator.transform;
        Vector3 origin = player.Aim.position;
        float reachScale = loadout.Modify(PerkStat.SwordReachMeters, swordReachMeters) / modeledSwordReachMeters;

        while (nextSwordSample < samples.Length &&
               progress >= Mathf.Lerp(activeSwing.ContactStartFraction, activeSwing.ContactEndFraction,
                   (float)nextSwordSample / (samples.Length - 1)))
        {
            var previous = samples[Mathf.Max(0, nextSwordSample - 1)];
            var current = samples[nextSwordSample++];
            Vector3 startBase = rig.TransformPoint(previous.Base);
            Vector3 endBase = rig.TransformPoint(current.Base);
            Vector3 startTip = Vector3.LerpUnclamped(origin, rig.TransformPoint(previous.Tip), reachScale);
            Vector3 endTip = Vector3.LerpUnclamped(origin, rig.TransformPoint(current.Tip), reachScale);
            float travelMeters = Mathf.Max(Vector3.Distance(startBase, endBase), Vector3.Distance(startTip, endTip));
            int steps = Mathf.Max(1, Mathf.CeilToInt(travelMeters / swordRadiusMeters));
            for (int step = 1; step <= steps; step++)
            {
                float fraction = (float)step / steps;
                HitAlongBlade(origin, Vector3.Lerp(startBase, endBase, fraction), Vector3.Lerp(startTip, endTip, fraction));
            }
        }
    }

    private void HitAlongBlade(Vector3 origin, Vector3 bladeBase, Vector3 bladeTip)
    {
        int count = Physics.OverlapCapsuleNonAlloc(bladeBase, bladeTip, swordRadiusMeters, swordOverlaps, enemyLayers,
            QueryTriggerInteraction.Collide);
        while (count == swordOverlaps.Length)
        {
            Array.Resize(ref swordOverlaps, count * 2);
            count = Physics.OverlapCapsuleNonAlloc(bladeBase, bladeTip, swordRadiusMeters, swordOverlaps, enemyLayers,
                QueryTriggerInteraction.Collide);
        }

        for (int index = 0; index < count; index++)
        {
            Collider collider = swordOverlaps[index];
            if (!collider.gameObject.activeInHierarchy)
                continue;

            var target = collider.GetComponentInParent<EnemyTarget>();
            if (target == null || swordTargets.Contains(target) ||
                player.IsBlocked(origin, collider.ClosestPoint(origin)))
                continue;

            swordTargets.Add(target);
            HitEnemy(target, collider.ClosestPoint((bladeBase + bladeTip) * 0.5f));
        }
    }

    internal void ShowMusketTracer(Vector3 end)
    {
        if (musketTracer == null)
            return;

        musketTracer.SetPosition(0, MusketMuzzle.position);
        musketTracer.SetPosition(1, end);
        tracerRemainingSeconds = musketTracerSeconds;
        musketTracer.widthMultiplier = 1f;
        musketTracer.enabled = true;
    }

    internal EnemyTarget FindAimedTarget(float rangeMeters, float radiusMeters, out Vector3 end)
    {
        Transform aim = player.Aim;
        Vector3 origin = aim.position;
        Vector3 direction = aim.forward;
        foreach (Collider collider in Physics.OverlapSphere(origin, radiusMeters, enemyLayers,
                     QueryTriggerInteraction.Collide))
        {
            var target = collider.GetComponentInParent<EnemyTarget>();
            if (target == null)
                continue;

            Vector3 nearestPoint = collider.ClosestPoint(origin);
            if (player.IsBlocked(origin, nearestPoint))
                continue;

            end = nearestPoint;
            return target;
        }

        if (Physics.SphereCast(origin, radiusMeters, direction, out RaycastHit obstacle, rangeMeters,
                player.GeometryLayers, QueryTriggerInteraction.Ignore))
            rangeMeters = obstacle.distance;

        EnemyTarget closestTarget = null;
        foreach (RaycastHit hit in Physics.SphereCastAll(origin, radiusMeters, direction, rangeMeters,
                     enemyLayers, QueryTriggerInteraction.Collide))
        {
            if (hit.distance <= 0f || hit.distance >= rangeMeters)
                continue;

            var target = hit.collider.GetComponentInParent<EnemyTarget>();
            if (target == null)
                continue;

            closestTarget = target;
            rangeMeters = hit.distance;
        }

        end = origin + direction * rangeMeters;
        return closestTarget;
    }

    internal void ClearDashTargets() => dashTargets.Clear();

    internal void BeginDashAttack()
    {
        ClearDashTargets();
        ShowGizmoFeedback(Color.red);
    }

    internal bool TryHitWithReflectedProjectile(Collider collider)
    {
        var target = collider.GetComponentInParent<EnemyTarget>();
        if (target == null)
            return false;

        HitEnemy(target);
        return true;
    }

    internal void HitAlongDash(Vector3 bottom, Vector3 top, float radiusMeters, Vector3 direction, float distanceMeters)
    {
        foreach (Collider collider in Physics.OverlapCapsule(bottom, top, radiusMeters, enemyLayers,
                     QueryTriggerInteraction.Collide))
            HitDashTarget(collider);

        if (distanceMeters <= 0f)
            return;

        foreach (RaycastHit hit in Physics.CapsuleCastAll(bottom, top, radiusMeters, direction, distanceMeters,
                     enemyLayers, QueryTriggerInteraction.Collide))
            HitDashTarget(hit.collider);
    }

    private void HitDashTarget(Collider collider)
    {
        if (!collider.gameObject.activeInHierarchy)
            return;

        var target = collider.GetComponentInParent<EnemyTarget>();
        if (target != null && dashTargets.Add(target))
            HitEnemy(target);
    }

    internal void HitEnemy(EnemyTarget target, Vector3? hitPoint = null)
    {
        if (target.IsDead)
            return;

        ShowGizmoFeedback(HitColor);
        player.Audio.PlayEnemyDeath();
        target.Die(hitPoint);
        Time.timeScale = killSlowDownTimeScale;
        slowDownEndSeconds = Time.unscaledTime + killSlowDownSeconds;
    }

    internal void ShowGizmoFeedback(Color color)
    {
        gizmoFeedbackColor = color;
        gizmoFeedbackRemainingSeconds = gizmoFeedbackSeconds;
    }

    private void OnDrawGizmosSelected()
    {
        player ??= GetComponent<PlayerController>();
        body ??= GetComponent<CharacterController>();
        if (player == null || player.Aim == null || body == null)
            return;

        Gizmos.color = ParryWindowRemainingSeconds > 0f ? Color.yellow : Color.white;
        Gizmos.DrawWireSphere(body.transform.TransformPoint(body.center), parryRadiusMeters);

        Transform bone = katanaAnimator != null ? katanaAnimator.transform.Find(swordBonePath) : null;
        if (bone == null)
            return;

        float reachScale = modeledSwordReachMeters > 0f
            ? loadout.Modify(PerkStat.SwordReachMeters, swordReachMeters) / modeledSwordReachMeters
            : 1f;
        Vector3 tip = Vector3.LerpUnclamped(player.Aim.position, bone.TransformPoint(swordTipOffsetMeters), reachScale);
        Gizmos.color = gizmoFeedbackRemainingSeconds > 0f ? gizmoFeedbackColor :
            activeSwing.Samples != null || player.DashInProgress ? Color.red : Color.white;
        Gizmos.DrawWireSphere(bone.position, swordRadiusMeters);
        Gizmos.DrawWireSphere(tip, swordRadiusMeters);
        Gizmos.DrawLine(bone.position, tip);
    }
}
