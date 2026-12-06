using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(ParticleSystem))]
public sealed class SpeedFeedback : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Volume motionBlurVolume;
    [SerializeField] private EffectSettings effects;
    [SerializeField] private BuffetScreenEffect buffetEffect;
    [SerializeField, Min(0f)] private float fieldOfViewIncreaseDegrees = 10f;
    [SerializeField, Min(0f)] private float fieldOfViewStartMetersPerSecond = 6.4f;
    [SerializeField, Min(0.01f)] private float fieldOfViewFullMetersPerSecond = 20f;
    [SerializeField, Min(0.01f)] private float fieldOfViewResponsePerSecond = 8f;
    [SerializeField, Min(0f)] private float motionBlurStartMetersPerSecond = 14f;
    [SerializeField, Min(0.01f)] private float motionBlurFullMetersPerSecond = 28f;
    [SerializeField, Min(0.01f)] private float motionBlurFadeOutSeconds = 0.15f;
    [SerializeField, Min(0f)] private float windStartMetersPerSecond = 8f;
    [SerializeField, Min(0.01f)] private float windFullMetersPerSecond = 30f;
    [SerializeField, Min(0f)] private float windMaximumParticlesPerSecond = 160f;
    [SerializeField, Min(0f)] private float windDistanceMeters = 7f;
    [SerializeField, Min(0f)] private float windDriftFraction = 0.05f;

    private ParticleSystem wind;
    private MotionBlur motionBlur;
    private float motionBlurBaseIntensity;
    private float baseFieldOfViewDegrees;
    private float fieldOfViewOffsetDegrees;

    private void Awake()
    {
        wind = GetComponent<ParticleSystem>();
        motionBlurVolume.profile.TryGet(out motionBlur);
        motionBlurBaseIntensity = motionBlur.intensity.value;
        baseFieldOfViewDegrees = playerCamera.fieldOfView;
    }

    private void LateUpdate()
    {
        Vector3 velocity = player.GameplayInputEnabled ? player.VelocityMetersPerSecond : Vector3.zero;
        float speed = velocity.magnitude;
        float fieldOfViewTarget = fieldOfViewIncreaseDegrees *
            Mathf.InverseLerp(fieldOfViewStartMetersPerSecond, fieldOfViewFullMetersPerSecond, speed);
        fieldOfViewOffsetDegrees = Mathf.Lerp(fieldOfViewOffsetDegrees, fieldOfViewTarget,
            1f - Mathf.Exp(-fieldOfViewResponsePerSecond * Time.deltaTime));
        playerCamera.fieldOfView = baseFieldOfViewDegrees + fieldOfViewOffsetDegrees + buffetEffect.FieldOfViewOffsetDegrees;

        motionBlur.intensity.value = motionBlurBaseIntensity * effects.MotionBlurMultiplier;
        float motionBlurWeight = Mathf.InverseLerp(motionBlurStartMetersPerSecond, motionBlurFullMetersPerSecond, speed);
        motionBlurVolume.weight = motionBlurWeight >= motionBlurVolume.weight
            ? motionBlurWeight
            : Mathf.MoveTowards(motionBlurVolume.weight, motionBlurWeight, Time.deltaTime / motionBlurFadeOutSeconds);

        ParticleSystem.MainModule main = wind.main;
        main.startSpeed = speed * windDriftFraction;
        ParticleSystem.EmissionModule emission = wind.emission;
        float windAmount = Mathf.InverseLerp(windStartMetersPerSecond, windFullMetersPerSecond, speed);
        emission.rateOverTime = windMaximumParticlesPerSecond * windAmount;
        player.Audio.SetWindVolume(windAmount);
        if (speed > windStartMetersPerSecond)
            transform.SetPositionAndRotation(playerCamera.transform.position + velocity / speed * windDistanceMeters,
                Quaternion.LookRotation(-velocity));
    }
}
