using System;
using FMOD;
using FMODUnity;
using UnityEngine;

public sealed class MusicStreamingSettings : PlatformCallbackHandler
{
    [SerializeField, Min(0)] private int streamingScheduleDelaySamples = 2048;

    public override void PreInitialize(FMOD.Studio.System system, Action<RESULT, string> reportResult)
    {
        RESULT result = system.getAdvancedSettings(out var settings);
        reportResult(result, "FMOD.Studio.System.getAdvancedSettings");
        if (result != RESULT.OK)
            return;

        settings.streamingscheduledelay = streamingScheduleDelaySamples;
        result = system.setAdvancedSettings(settings, Settings.Instance.EncryptionKey);
        reportResult(result, "FMOD.Studio.System.setAdvancedSettings");
    }
}
