using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Volume))]
public sealed class BuffetScreenEffect : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private float fieldOfViewIncreaseDegrees = 10f;
    [SerializeField, Min(0.01f)] private float fadeSeconds = 0.3f;

    private Volume volume;

    internal float FieldOfViewOffsetDegrees => fieldOfViewIncreaseDegrees * volume.weight;

    private void Awake() => volume = GetComponent<Volume>();

    private void LateUpdate() =>
        volume.weight = Mathf.MoveTowards(volume.weight, player.Loadout.BuffetActive ? 1f : 0f, Time.deltaTime / fadeSeconds);
}
