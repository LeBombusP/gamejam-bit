using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Buffet")]
public sealed class BuffetAbility : ActiveAbility
{
    [SerializeField, Min(1f)] private float timeMultiplier = 2f;
    [SerializeField, Min(0.01f)] private float speedMultiplier = 1.6f;
    [SerializeField, Min(0.01f)] private float attackSpeedMultiplier = 2f;
    [SerializeField, Min(0f)] private float shakeStrength = 1.5f;

    public override AbilitySlot Slot => AbilitySlot.Combat;
    public float TimeMultiplier => timeMultiplier;
    public float SpeedMultiplier => speedMultiplier;
    public float AttackSpeedMultiplier => attackSpeedMultiplier;

    public override string DescribeCost(float nominalCapacitySeconds) => $"Time x{timeMultiplier:0.##} until the room ends";

    public override bool TryActivate(PlayerController player)
    {
        if (player.Loadout.BuffetActive)
            return false;

        player.Loadout.StartBuffet(this);
        player.Shake(shakeStrength);
        return true;
    }
}
