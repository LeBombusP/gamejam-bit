using FMOD.Studio;
using FMODUnity;
using UnityEngine;

public sealed class AudioManager : MonoBehaviour
{
    [SerializeField] private EventReference footstep;
    [SerializeField] private EventReference jump;
    [SerializeField] private EventReference katanaSwing;
    [SerializeField] private EventReference swordParry;
    [SerializeField] private EventReference arrowParry;
    [SerializeField] private EventReference extraHitLost;
    [SerializeField] private EventReference enemyDeath;
    [SerializeField] private EventReference enemyAttackWarning;
    [SerializeField] private EventReference enemySwordMiss;
    [SerializeField] private EventReference cardConfirmation;
    [SerializeField] private EventReference cardBurn;
    [SerializeField] private EventReference wind;

    private EventInstance windInstance;

    internal void PlayFootstep() => RuntimeManager.PlayOneShot(footstep);
    internal void PlayJump() => RuntimeManager.PlayOneShot(jump);
    internal void PlayKatanaSwing() => RuntimeManager.PlayOneShot(katanaSwing);
    internal void PlayParry(bool projectile) => RuntimeManager.PlayOneShot(projectile ? arrowParry : swordParry);
    internal void PlayExtraHitLost() => RuntimeManager.PlayOneShot(extraHitLost);
    internal void PlayEnemyDeath() => RuntimeManager.PlayOneShot(enemyDeath);
    internal void PlayEnemyAttackWarning() => RuntimeManager.PlayOneShot(enemyAttackWarning);
    internal void PlayEnemySwordMiss() => RuntimeManager.PlayOneShot(enemySwordMiss);
    internal void PlayCardConfirmation() => RuntimeManager.PlayOneShot(cardConfirmation);
    internal void PlayCardBurn() => RuntimeManager.PlayOneShot(cardBurn);

    internal void SetWindVolume(float volume)
    {
        if (!windInstance.isValid())
            windInstance = RuntimeManager.CreateInstance(wind);

        windInstance.getPlaybackState(out PLAYBACK_STATE state);
        if (volume > 0f && state == PLAYBACK_STATE.STOPPED)
            windInstance.start();
        else if (volume <= 0f && state != PLAYBACK_STATE.STOPPED)
            windInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        windInstance.setVolume(volume);
    }

    private void OnDestroy()
    {
        windInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
        windInstance.release();
    }
}
