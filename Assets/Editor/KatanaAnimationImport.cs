using UnityEditor;
using UnityEngine;

public sealed class KatanaAnimationImport : AssetPostprocessor
{
    private void OnPostprocessAnimation(GameObject _, AnimationClip clip)
    {
        if (assetPath != "Assets/Animations/Animations/Katana/KatanaHoldAnimationCameraFix.fbx" ||
            clip.name != "IdleKatana")
            return;

        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
    }
}
