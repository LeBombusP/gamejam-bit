using UnityEngine;

[CreateAssetMenu(menuName = "Settings/Effects")]
public sealed class EffectSettings : ScriptableObject
{
    [SerializeField, Min(0f)] private float particleMultiplier = 1f;
    [SerializeField, Min(0f)] private float motionBlurMultiplier = 1f;
    [SerializeField, Min(0f)] private float screenShakeMultiplier = 1f;

    public float MotionBlurMultiplier => motionBlurMultiplier;
    public float ScreenShakeMultiplier => screenShakeMultiplier;

    public void Spawn(ParticleSystem effect, Vector3 position, Quaternion rotation, Transform parent = null)
    {
        if (effect == null)
            return;

        ParticleSystem instance = Instantiate(effect, position, rotation, parent);
        ParticleSystem.MainModule main = instance.main;
        main.maxParticles = Mathf.Max(main.maxParticles, Mathf.CeilToInt(main.maxParticles * particleMultiplier));
        ParticleSystem.EmissionModule emission = instance.emission;
        var bursts = new ParticleSystem.Burst[emission.burstCount];
        emission.GetBursts(bursts);
        for (int index = 0; index < bursts.Length; index++)
            bursts[index].count = bursts[index].count.constant * particleMultiplier;

        emission.SetBursts(bursts);
    }
}
