using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    [Serializable]
    public sealed class CoastLootEntry
    {
        public string item;
        [Min(1)] public int min, max;
        [Range(0, 100)] public float chance;
        public ItemRarity rarity;
    }

    [Serializable]
    public sealed class CoastTableData
    {
        public string id, title;
        public CoastLootEntry[] entries;

        // Independent rolls. Rarer entries have priority when a table would overflow the box.
        public void Roll(List<InventoryEntry> target, int capacity)
        {
            for (int rank = 3; rank >= 0; rank--)
                foreach (var row in entries)
                {
                    if (row.item == "ember" || (int)row.rarity != rank || row.chance <= 0 ||
                        (row.chance < 100 && UnityEngine.Random.value * 100 >= row.chance)) continue;
                    int count = UnityEngine.Random.Range(row.min, row.max + 1);
                    var item = ItemCatalog.Get(row.item);
                    if (item == null) continue;
                    int space = (capacity - target.Count) * item.MaxStack;
                    if (item.Stackable)
                        foreach (var stack in target)
                            if (stack.itemId == row.item) space += Mathf.Max(0, item.MaxStack - stack.quantity);
                    if (space > 0) InventorySlots.TryAdd(target, capacity, row.item, Mathf.Min(count, space));
                }
        }
    }

    [CreateAssetMenu(menuName = "Project Test/Coast/Loot Table")]
    public sealed class CoastLootTable : ScriptableObject
    {
        public CoastTableData data;
    }
}
