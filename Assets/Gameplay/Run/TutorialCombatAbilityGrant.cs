using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class TutorialCombatAbilityGrant : MonoBehaviour
{
    [SerializeField] private SonicWaveAbility sonicWave;

    private void OnTriggerEnter(Collider other)
    {
        if (sonicWave == null || !other.TryGetComponent(out PlayerController player) ||
            !player.GameplayInputEnabled || !other.TryGetComponent(out Loadout loadout))
            return;

        loadout.Equip(sonicWave);
        GetComponent<BoxCollider>().enabled = false;
    }
}
