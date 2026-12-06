using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Musket")]
public sealed class MusketAbility : ActiveAbility
{
    [SerializeField, Min(0.01f)] private float rangeMeters = 35f;
    [SerializeField, Min(0.01f)] private float shotRadiusMeters = 0.04f;
    [SerializeField] private ParticleSystem muzzleFlash;
    [SerializeField] private ParticleSystem impactSparks;
    [SerializeField] private ParticleSystem muzzleSmoke;
    [SerializeField, Min(0f)] private float smokeForwardMeters = 1.2f;
    [SerializeField, Min(0f)] private float shakeStrength = 0.6f;

    public override AbilitySlot Slot => AbilitySlot.Combat;

    public override bool TryActivate(PlayerController player)
    {
        PlayerCombat combat = player.Combat;
        combat.ShowGizmoFeedback(Color.red);
        EnemyTarget target = combat.FindAimedTarget(rangeMeters, shotRadiusMeters, out Vector3 end);
        Transform muzzle = combat.MusketMuzzle;
        combat.ShowMusketTracer(end);
        combat.Effects.Spawn(muzzleFlash, muzzle.position, player.Aim.rotation, muzzle);
        combat.Effects.Spawn(muzzleSmoke, player.Aim.position + player.Aim.forward * smokeForwardMeters, player.Aim.rotation);
        combat.Effects.Spawn(impactSparks, end, Quaternion.LookRotation(muzzle.position - end));
        player.Shake(shakeStrength);
        if (target != null)
            combat.HitEnemy(target);

        return true;
    }
}
