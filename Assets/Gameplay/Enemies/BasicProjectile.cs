using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class BasicProjectile : MonoBehaviour
{
    [SerializeField] private MeshRenderer projectileRenderer;
    [SerializeField] private Material reflectedMaterial;
    [SerializeField, Min(0.01f)] private float radiusMeters = 0.12f;
    [SerializeField, Min(0.01f)] private float speedMetersPerSecond = 8f;
    [SerializeField, Min(0.01f)] private float reflectedSpeedMetersPerSecond = 13f;
    [SerializeField, Min(0.01f)] private float lifetimeSeconds = 3f;

    private PlayerController player;
    private Vector3 direction;
    private int launchPoseVersion;
    private float remainingSeconds;
    private bool reflected;

    internal void Launch(PlayerController player, Vector3 launchDirection)
    {
        this.player = player;
        direction = launchDirection;
        launchPoseVersion = player.PoseVersion;
        remainingSeconds = lifetimeSeconds;
    }

    private void Update()
    {
        if (player == null || player.PoseVersion != launchPoseVersion)
        {
            Destroy(gameObject);
            return;
        }

        if (!player.GameplayInputEnabled)
            return;

        float stepSeconds = Mathf.Min(Time.deltaTime, remainingSeconds);
        float currentSpeedMetersPerSecond = reflected ? reflectedSpeedMetersPerSecond : speedMetersPerSecond;
        float distanceMeters = currentSpeedMetersPerSecond * stepSeconds;
        Vector3 origin = transform.position;
        if (Physics.CheckSphere(origin, radiusMeters, player.GeometryLayers, QueryTriggerInteraction.Ignore))
        {
            Destroy(gameObject);
            return;
        }

        bool blocked = Physics.SphereCast(origin, radiusMeters, direction, out RaycastHit obstacle,
            distanceMeters, player.GeometryLayers, QueryTriggerInteraction.Ignore);
        if (blocked)
            distanceMeters = obstacle.distance;

        if (!reflected && player.Combat.TryParryProjectile(origin, direction, radiusMeters, distanceMeters,
                out float parryDistanceMeters))
        {
            transform.position = origin + direction * parryDistanceMeters;
            Reflect();
            return;
        }

        int targetLayers = reflected ? player.Combat.EnemyLayers.value : 1 << player.gameObject.layer;
        QueryTriggerInteraction targetTriggers = reflected ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore;
        if (Physics.CheckSphere(origin, radiusMeters, targetLayers, targetTriggers))
        {
            foreach (Collider collider in Physics.OverlapSphere(origin, radiusMeters, targetLayers, targetTriggers))
            {
                if (TryHit(collider))
                    return;
            }
        }

        if (distanceMeters > 0f &&
            Physics.SphereCast(origin, radiusMeters, direction, out RaycastHit hit, distanceMeters, targetLayers,
                targetTriggers) && (!blocked || hit.distance < distanceMeters))
        {
            transform.position = origin + direction * hit.distance;
            if (TryHit(hit.collider))
                return;
        }

        remainingSeconds -= stepSeconds;
        if (blocked || remainingSeconds <= 0f)
            Destroy(gameObject);
        else
            transform.position = origin + direction * distanceMeters;
    }

    private bool TryHit(Collider collider)
    {
        if (reflected)
        {
            if (!player.Combat.TryHitWithReflectedProjectile(collider))
                return false;

            Destroy(gameObject);
            return true;
        }

        if (collider.gameObject != player.gameObject || player.DashInProgress)
            return false;

        if (player.Combat.ResolveIncomingHit(true))
            Reflect();
        else
            Destroy(gameObject);

        return true;
    }

    private void Reflect()
    {
        reflected = true;
        direction = -direction;
        transform.rotation = Quaternion.LookRotation(direction);
        remainingSeconds = lifetimeSeconds;
        projectileRenderer.sharedMaterial = reflectedMaterial;
    }
}
