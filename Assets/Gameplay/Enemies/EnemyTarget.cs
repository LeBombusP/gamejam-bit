using UnityEngine;

public sealed class EnemyTarget : MonoBehaviour
{
    public bool IsDead { get; private set; }

    public void Die(Vector3? hitPoint = null)
    {
        if (IsDead)
            return;

        IsDead = true;
        if (TryGetComponent(out EnemyDissolve dissolve))
            dissolve.Play(hitPoint);
        else
            gameObject.SetActive(false);
    }
}
