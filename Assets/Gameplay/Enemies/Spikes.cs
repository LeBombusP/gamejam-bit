using UnityEngine;

public sealed class Spikes : MonoBehaviour
{
    private const float ProbeHeightMeters = 0.1f;

    [SerializeField, Min(0f)] private float safeEdgeMeters = 0.35f;

    internal bool IsDeadlyAt(Vector3 contact) =>
        HasSpikesBelow(contact + Vector3.forward * safeEdgeMeters) &&
        HasSpikesBelow(contact + Vector3.back * safeEdgeMeters) &&
        HasSpikesBelow(contact + Vector3.left * safeEdgeMeters) &&
        HasSpikesBelow(contact + Vector3.right * safeEdgeMeters);

    private bool HasSpikesBelow(Vector3 point) =>
        Physics.Raycast(point + Vector3.up * ProbeHeightMeters, Vector3.down, out RaycastHit hit, ProbeHeightMeters * 2f,
            1 << gameObject.layer, QueryTriggerInteraction.Ignore) && hit.collider.GetComponent<Spikes>() != null;
}
