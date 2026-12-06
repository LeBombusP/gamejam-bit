using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Dash")]
public sealed class DashAbility : ActiveAbility
{
    [SerializeField, Min(0.01f)] private float speedMetersPerSecond = 29f;
    [SerializeField, Min(0.01f)] private float durationSeconds = 0.19f;

    public override AbilitySlot Slot => AbilitySlot.Movement;

    public override bool TryActivate(PlayerController player) =>
        player.TryStartDash(speedMetersPerSecond, durationSeconds);
}
