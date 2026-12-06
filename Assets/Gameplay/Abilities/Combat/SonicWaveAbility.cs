using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Sonic Wave")]
public sealed class SonicWaveAbility : ActiveAbility
{
    [SerializeField, Min(0.01f)] private float rangeMeters = 8f;
    [SerializeField, Range(1f, 180f)] private float coneAngleDegrees = 70f;
    [SerializeField] private ParticleSystem effect;

    public override AbilitySlot Slot => AbilitySlot.Combat;

    public override bool TryActivate(PlayerController player)
    {
        PlayerCombat combat = player.Combat;
        Transform aim = player.Aim;
        combat.ShowGizmoFeedback(Color.red);
        combat.Effects.Spawn(effect, aim.position, aim.rotation);
        foreach (Collider collider in Physics.OverlapSphere(aim.position, rangeMeters, combat.EnemyLayers,
                     QueryTriggerInteraction.Collide))
        {
            Vector3 nearestPoint = collider.ClosestPoint(aim.position);
            if (Vector3.Angle(aim.forward, nearestPoint - aim.position) > coneAngleDegrees * 0.5f ||
                player.IsBlocked(aim.position, nearestPoint))
                continue;

            var target = collider.GetComponentInParent<EnemyTarget>();
            if (target != null)
                combat.HitEnemy(target);
        }

        return true;
    }
}
