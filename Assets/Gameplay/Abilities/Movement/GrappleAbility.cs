using UnityEngine;

[CreateAssetMenu(menuName = "Abilities/Grapple")]
public sealed class GrappleAbility : ActiveAbility
{
    [SerializeField, Min(0.01f)] private float rangeMeters = 30f;
    [SerializeField, Min(0f)] private float startSpeedMetersPerSecond = 4f;
    [SerializeField, Min(0f)] private float accelerationMetersPerSecondSquared = 30f;
    [SerializeField, Min(0f)] private float stopDistanceMeters = 1.2f;

    public override AbilitySlot Slot => AbilitySlot.Movement;
    public float RangeMeters => rangeMeters;
    public float StartSpeedMetersPerSecond => startSpeedMetersPerSecond;
    public float AccelerationMetersPerSecondSquared => accelerationMetersPerSecondSquared;
    public float StopDistanceMeters => stopDistanceMeters;

    public override bool TryActivate(PlayerController player) => player.TryStartGrapple(this);
}
