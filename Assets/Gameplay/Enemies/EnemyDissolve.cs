using System.Collections;
using System.Linq;
using UnityEngine;

public sealed class EnemyDissolve : MonoBehaviour
{
    private static readonly int DissolveOrigin = Shader.PropertyToID("_DissolveOrigin");
    private static readonly int DissolveRadius = Shader.PropertyToID("_DissolveRadius");

    [SerializeField] private SkinnedMeshRenderer mask;
    [SerializeField] private ParticleSystem dust;
    [SerializeField, Min(0.01f)] private float dissolveSeconds = 1.2f;
    [SerializeField, Min(0f)] private float dustParticlesPerSecond = 350f;
    [SerializeField, Min(0f)] private float maskSpinRadiansPerSecond = 4f;
    [SerializeField, Min(0.01f)] private float maskScale = 2f;

    public void Play(Vector3? hitPoint)
    {
        foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
            behaviour.enabled = behaviour == this;
        foreach (Collider collider in GetComponentsInChildren<Collider>())
            collider.enabled = false;
        foreach (Animator animator in GetComponentsInChildren<Animator>())
            animator.speed = 0f;

        StartCoroutine(Dissolve(hitPoint));
    }

    private IEnumerator Dissolve(Vector3? hitPoint)
    {
        Renderer[] body = GetComponentsInChildren<SkinnedMeshRenderer>().Where(renderer => renderer != mask).ToArray<Renderer>();
        Bounds bounds = body[0].bounds;
        foreach (Renderer renderer in body)
            bounds.Encapsulate(renderer.bounds);

        Vector3 origin = hitPoint ?? new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        float endRadius = FarthestDistance(bounds, origin);
        float maskDropRadius = FarthestDistance(mask.bounds, origin);
        var properties = new MaterialPropertyBlock();
        properties.SetVector(DissolveOrigin, origin);
        for (float elapsedSeconds = 0f; elapsedSeconds < dissolveSeconds; elapsedSeconds += Time.deltaTime)
        {
            float radius = endRadius * elapsedSeconds / dissolveSeconds;
            properties.SetFloat(DissolveRadius, radius);
            foreach (Renderer renderer in body)
                renderer.SetPropertyBlock(properties);

            EmitDust(origin, radius, bounds);
            if (mask.enabled && radius > maskDropRadius)
                DropMask();

            yield return null;
        }

        foreach (Renderer renderer in body)
            renderer.enabled = false;
    }

    private static float FarthestDistance(Bounds bounds, Vector3 point) =>
        Vector3.Max(point - bounds.min, bounds.max - point).magnitude;

    private void EmitDust(Vector3 origin, float radius, Bounds bounds)
    {
        var particle = new ParticleSystem.EmitParams();
        for (int count = (int)(dustParticlesPerSecond * Time.deltaTime + Random.value); count > 0; count--)
        {
            particle.position = origin + Random.onUnitSphere * radius;
            if (bounds.Contains(particle.position))
                dust.Emit(particle, 1);
        }
    }

    private void DropMask()
    {
        var mesh = new Mesh();
        mask.BakeMesh(mesh, true);
        Quaternion rotation = mask.transform.rotation;
        var dropped = new GameObject(mask.name, typeof(MeshFilter), typeof(MeshRenderer));
        dropped.layer = LayerMask.NameToLayer("Debris");
        dropped.transform.SetPositionAndRotation(mask.transform.position + rotation * (mesh.bounds.center * (1f - maskScale)), rotation);
        dropped.transform.localScale = Vector3.one * maskScale;
        dropped.transform.SetParent(transform.parent, true);
        dropped.GetComponent<MeshFilter>().sharedMesh = mesh;
        dropped.GetComponent<MeshRenderer>().sharedMaterials = mask.sharedMaterials;
        dropped.AddComponent<BoxCollider>();
        dropped.AddComponent<Rigidbody>().angularVelocity = Random.insideUnitSphere * maskSpinRadiansPerSecond;
        mask.enabled = false;
    }
}
