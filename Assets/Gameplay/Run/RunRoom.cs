using System.Linq;
using UnityEngine;

public sealed class RunRoom : MonoBehaviour
{
    [SerializeField] private Transform playerSpawn;
    [SerializeField] private GameObject gameplayRoot;
    [SerializeField] private Collider exit;

    private EnemyTarget[] enemies;
    private PlayerController player;

    public Pose SpawnPose => new(playerSpawn.position, playerSpawn.rotation);

    private void Awake() => enemies = FindEnemies();

    private EnemyTarget[] FindEnemies() => gameplayRoot.GetComponentsInChildren<EnemyTarget>(true);

    internal bool IsCleared =>
        exit != null ? exit.bounds.Contains(player.transform.position) : enemies.All(enemy => enemy.IsDead);

    internal int SlainCount => enemies.Count(enemy => enemy.IsDead);

    internal void BindPlayer(PlayerController player)
    {
        this.player = player;
        foreach (ArcherAttack archer in gameplayRoot.GetComponentsInChildren<ArcherAttack>(true))
            archer.SetPlayer(player);
        foreach (SwordsmanAttack swordsman in gameplayRoot.GetComponentsInChildren<SwordsmanAttack>(true))
            swordsman.SetPlayer(player);
    }

    internal void SetGameplayActive(bool active) => gameplayRoot.SetActive(active);

    internal bool TryValidate(out string error)
    {
        if (!gameObject.activeSelf)
        {
            error = "Keep the room root active.";
            return false;
        }

        if (playerSpawn == null || playerSpawn == transform || !playerSpawn.IsChildOf(transform))
        {
            error = "Assign a child Transform as Player Spawn.";
            return false;
        }

        if (gameplayRoot == null || gameplayRoot == gameObject || gameplayRoot.activeSelf ||
            !gameplayRoot.transform.IsChildOf(transform))
        {
            error = "Assign an inactive child GameObject as Gameplay Root.";
            return false;
        }

        if (FindEnemies().Length == 0)
        {
            error = "Put at least one EnemyTarget under Gameplay Root.";
            return false;
        }

        error = null;
        return true;
    }
}
