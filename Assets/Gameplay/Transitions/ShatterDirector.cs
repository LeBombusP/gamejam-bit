using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

[RequireComponent(typeof(CustomPassVolume))]
public sealed class ShatterDirector : MonoBehaviour
{
    [Header("Timing")]
    [SerializeField, Min(0f)] private float shatterSeconds = 1f;
    [SerializeField, Min(0f)] private float reassembleSeconds = 1f;
    [SerializeField, Min(0f)] private float minimumHoldSeconds;
    [SerializeField] private AnimationCurve shatterCurve = AnimationCurve.Linear(0f, .19979858f, 1f, 1f);
    [SerializeField] private AnimationCurve reassembleCurve = AnimationCurve.Linear(0f, .70788574f, 1f, .06184578f);

    [Header("Break-up")]
    [SerializeField, Min(0.05f)] private float chunkSizeMeters = 0.05f;
    [SerializeField, Range(0f, 1f)] private float wholeObjectChance;
    [SerializeField, Min(0f)] private float wholeObjectRadiusMeters = 2.5f;
    [SerializeField, Range(0f, 0.9f)] private float stagger = 0.55f;
    [SerializeField, Range(0f, 0.5f)] private float objectChaos = 0.25f;
    [SerializeField, Range(0f, 0.5f)] private float chunkChaos = 0.15f;

    [Header("Motion")]
    [SerializeField, Min(0f)] private float flyDistanceMeters = 9f;
    [SerializeField] private float spin = 6f;
    [SerializeField] private float swirl = 0.6f;
    [SerializeField] private float shudderMeters = 0.06f;
    [SerializeField] private float hoverMeters = 0.4f;

    [Header("Look")]
    [SerializeField, ColorUsage(false, true)] private Color glowColor = new(0.2f, 0.9f, 2.2f);
    [SerializeField, Range(0f, 1f)] private float backGlow = 0.187f;
    [SerializeField, Range(0f, 1f)] private float heatTint = 1f;
    [SerializeField] private Color backdropColor = new(.045f, .065f, .13f);

    internal event Action<float, bool> AmountChanged;
    internal event Action ReassemblyQueued;

    private readonly System.Random random = new();
    private CustomPassVolume volume;
    private DrawRenderersCustomPass piecesPass;
    private bool drawPieces;
    private bool piecesPassSuppressed;
    private Color? backGlowTint;

    private void Awake()
    {
        volume = GetComponent<CustomPassVolume>();
        foreach (CustomPass pass in volume.customPasses)
        {
            if (pass is DrawRenderersCustomPass pieces)
                piecesPass = pieces;
        }

        ResetEffect();
    }

    private void OnDisable() => ResetEffect();

    internal void SetBackGlowTint(Color tint)
    {
        backGlowTint = tint.linear;
        if (volume != null && volume.enabled)
            ApplyBackGlowTint();
    }

    public IEnumerator Play(Action swapRoom, IEnumerator whileCovered = null)
    {
        Camera camera = volume != null && volume.targetCamera != null ? volume.targetCamera : Camera.main;
        if (!isActiveAndEnabled || volume == null || camera == null)
        {
            if (whileCovered != null)
                yield return whileCovered;
            swapRoom();
            yield break;
        }

        bool piecesPassEnabled = piecesPass != null && piecesPass.enabled;
        drawPieces = piecesPassEnabled && piecesPass.overrideMaterial != null &&
            SystemInfo.supportsGeometryShaders && piecesPass.overrideMaterial.shader.isSupported &&
            piecesPass.overrideMaterial.FindPass(piecesPass.overrideMaterialPassName) >= 0;
        piecesPassSuppressed = piecesPassEnabled && !drawPieces;
        if (piecesPassSuppressed)
            piecesPass.enabled = false;

        Shader.SetGlobalFloat("_SH_ScreenShards", drawPieces ? 0f : 1f);
        SetStyle();
        SetWave(camera, false);
        Push(0f);
        SetFade(0f);
        volume.enabled = true;
        try
        {
            yield return Animate(shatterCurve, shatterSeconds, false);
            Push(1f);
            SetFade(1f);
            yield return null;
            if (whileCovered != null)
                yield return whileCovered;

            float holdUntilSeconds = Time.unscaledTime + minimumHoldSeconds;
            swapRoom();
            if (Time.unscaledTime >= holdUntilSeconds)
                ReassemblyQueued?.Invoke();
            yield return null;
            while (Time.unscaledTime < holdUntilSeconds)
                yield return null;

            SetWave(camera, true);
            yield return Animate(reassembleCurve, reassembleSeconds, true);
        }
        finally
        {
            ResetEffect();
        }
    }

    private void ResetEffect()
    {
        Push(0f);
        if (volume != null)
            volume.enabled = false;
        if (piecesPassSuppressed)
        {
            piecesPass.enabled = true;
            piecesPassSuppressed = false;
        }
    }

    private IEnumerator Animate(AnimationCurve curve, float durationSeconds, bool reverse)
    {
        for (float elapsedSeconds = 0f; elapsedSeconds < durationSeconds; elapsedSeconds += Time.unscaledDeltaTime)
        {
            float progress = elapsedSeconds / durationSeconds;
            Push(curve.Evaluate(progress), reverse);
            SetFade(reverse ? 1f - progress : progress);
            yield return null;
        }
    }

    private void Push(float amount, bool reassembling = false)
    {
        float clampedAmount = Mathf.Clamp01(amount);
        Shader.SetGlobalFloat("_SH_Amount", clampedAmount);
        Shader.SetGlobalFloat("_SH_Time", Time.unscaledTime);
        AmountChanged?.Invoke(clampedAmount, reassembling);
    }

    private void SetFade(float fade) => Shader.SetGlobalFloat("_SH_Fade", drawPieces ? 1f : fade);

    private void SetWave(Camera camera, bool reverse)
    {
        Shader.SetGlobalVector("_SH_Origin", camera.transform.position);
        Shader.SetGlobalFloat("_SH_Reverse", reverse ? 1f : 0f);
        Shader.SetGlobalFloat("_SH_Seed", (float)(random.NextDouble() * 100.0));
    }

    private void ApplyBackGlowTint() => Shader.SetGlobalColor("_SH_BackGlowColor", backGlowTint ?? glowColor);

    private void SetStyle()
    {
        Shader.SetGlobalFloat("_SH_Stagger", stagger);
        Shader.SetGlobalFloat("_SH_ChunkSize", Mathf.Max(0.05f, chunkSizeMeters));
        Shader.SetGlobalFloat("_SH_WholeObject", wholeObjectChance);
        Shader.SetGlobalFloat("_SH_WholeRadius", wholeObjectRadiusMeters);
        Shader.SetGlobalFloat("_SH_ObjectChaos", objectChaos);
        Shader.SetGlobalFloat("_SH_ChunkChaos", chunkChaos);
        Shader.SetGlobalFloat("_SH_Distance", flyDistanceMeters);
        Shader.SetGlobalFloat("_SH_Spin", spin);
        Shader.SetGlobalFloat("_SH_Swirl", swirl);
        Shader.SetGlobalFloat("_SH_Shudder", shudderMeters);
        Shader.SetGlobalFloat("_SH_Float", hoverMeters);
        Shader.SetGlobalColor("_SH_GlowColor", glowColor);
        ApplyBackGlowTint();
        Shader.SetGlobalFloat("_SH_BackGlow", backGlow);
        Shader.SetGlobalFloat("_SH_HeatTint", heatTint);
        Shader.SetGlobalColor("_SH_BackdropColor", backdropColor);
    }
}
