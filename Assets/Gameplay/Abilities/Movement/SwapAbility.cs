using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Enemy Swap")]
public sealed class SwapAbility : ActiveAbility
{
    [SerializeField, Min(0.01f)] private float rangeMeters = 25f;
    [SerializeField, Min(0.01f)] private float aimRadiusMeters = 0.4f;
    [SerializeField] private ParticleSystem effect;
    [SerializeField, Min(0f)] private float shakeStrength = 1.5f;

    public override AbilitySlot Slot => AbilitySlot.Movement;

    public override bool TryActivate(PlayerController player)
    {
        PlayerCombat combat = player.Combat;
        EnemyTarget enemy = combat.FindAimedTarget(rangeMeters, aimRadiusMeters, out _);
        if (enemy == null)
            return false;

        Bounds bounds = enemy.GetComponentInChildren<Collider>().bounds;
        combat.Effects.Spawn(effect, player.Aim.position, Quaternion.identity);
        combat.Effects.Spawn(effect, bounds.center, Quaternion.identity);
        player.PlaceFeetAt(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
        combat.HitEnemy(enemy);
        player.Shake(shakeStrength);
        return true;
    }
}
