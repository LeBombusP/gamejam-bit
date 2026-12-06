using System;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;
using UnityEngine.UI;

public sealed class VolumeSettings : MonoBehaviour
{
    [Serializable]
    private struct Channel
    {
        public string busPath;
        public Slider slider;
    }

    [SerializeField] private Channel[] channels;

    private void Awake()
    {
        foreach (Channel channel in channels)
        {
            channel.slider.SetValueWithoutNotify(PlayerPrefs.GetFloat(channel.busPath, 1f));
            channel.slider.onValueChanged.AddListener(volume => SetVolume(channel.busPath, volume));
            SetVolume(channel.busPath, channel.slider.value);
        }
    }

    private static void SetVolume(string busPath, float volume)
    {
        PlayerPrefs.SetFloat(busPath, volume);
        if (RuntimeManager.StudioSystem.getBus(busPath, out Bus bus) == FMOD.RESULT.OK)
            bus.setVolume(volume);
    }
}
