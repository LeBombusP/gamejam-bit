using System.Collections.Generic;
using UnityEngine;

internal sealed class RoomShuffleBag
{
    private readonly HashSet<RunRoom> prefabs;
    private readonly List<RunRoom> remaining = new();

    public RoomShuffleBag(HashSet<RunRoom> prefabs) => this.prefabs = prefabs;

    public void DrawInto(RunRoom[] trio)
    {
        var selected = new HashSet<RunRoom>();
        for (int room = 0; room < trio.Length; room++)
        {
            if (remaining.Count == 0)
                Refill();

            int index = remaining.FindLastIndex(prefab => !selected.Contains(prefab));
            RunRoom prefab = remaining[index];
            remaining.RemoveAt(index);
            selected.Add(prefab);
            trio[room] = prefab;
        }
    }

    private void Refill()
    {
        remaining.AddRange(prefabs);
        for (int index = remaining.Count - 1; index > 0; index--)
        {
            int other = Random.Range(0, index + 1);
            (remaining[index], remaining[other]) = (remaining[other], remaining[index]);
        }
    }
}
