using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    // Both bags and containers serialize occupied slots only. List order has no gameplay meaning.
    public static class InventorySlots
    {
        public static InventoryEntry At(List<InventoryEntry> entries, int slot)
        {
            if (slot < 0) return null;
            foreach (var item in entries) if (item.slot == slot) return item;
            return null;
        }

        public static int FirstFree(List<InventoryEntry> entries, int capacity)
        {
            for (int i = 0; i < capacity; i++) if (At(entries, i) == null) return i;
            return -1;
        }

        // Loot tables may omit slot numbers and UIDs. Keep existing slots when a container reopens.
        public static bool Prepare(List<InventoryEntry> entries, int capacity)
        {
            if (entries == null || capacity <= 0 || entries.Count > capacity) return false;
            var occupied = new HashSet<int>();
            var ids = new HashSet<string>();
            foreach (var item in entries)
            {
                if (item == null || item.Definition == null || item.quantity <= 0) return false;
                if (item.slot < 0 || item.slot >= capacity || !occupied.Add(item.slot)) item.slot = -1;
                if (string.IsNullOrEmpty(item.uid) || !ids.Add(item.uid))
                {
                    item.uid = Guid.NewGuid().ToString("N");
                    ids.Add(item.uid);
                }
                item.loaded = Mathf.Clamp(item.loaded, 0, item.Definition.MagazineSize);
            }
            foreach (var item in entries) if (item.slot < 0) item.slot = FirstFree(entries, capacity);
            return true;
        }

        public static bool CanAdd(List<InventoryEntry> entries, int capacity, string id, int quantity)
        {
            var item = ItemCatalog.Get(id);
            if (quantity <= 0 || item == null) return false;
            long space = (long)(capacity - entries.Count) * item.MaxStack;
            foreach (var stack in entries)
                if (stack.itemId == id) space += Mathf.Max(0, item.MaxStack - stack.quantity);
            return space >= quantity;
        }

        // Preflight the entire addition, so rejecting a full backpack never leaves a partial award.
        public static bool TryAdd(List<InventoryEntry> entries, int capacity, string id, int quantity, int loaded = 0)
        {
            if (!CanAdd(entries, capacity, id, quantity)) return false;
            var item = ItemCatalog.Get(id);
            int limit = item.MaxStack;
            if (item.Stackable)
            {
                foreach (var stack in entries)
                {
                    if (stack.itemId != id || stack.quantity >= limit) continue;
                    int amount = Mathf.Min(limit - stack.quantity, quantity);
                    stack.quantity += amount;
                    quantity -= amount;
                    if (quantity == 0) return true;
                }
            }
            while (quantity > 0)
            {
                int amount = Mathf.Min(limit, quantity);
                entries.Add(new InventoryEntry {
                    uid = Guid.NewGuid().ToString("N"), itemId = id, quantity = amount,
                    slot = FirstFree(entries, capacity), loaded = Mathf.Clamp(loaded, 0, item.MagazineSize)
                });
                quantity -= amount;
                loaded = 0;
            }
            return true;
        }

        // A target of -1 means automatic placement. An explicit target also supports swapping.
        public static bool Move(List<InventoryEntry> source, int from, List<InventoryEntry> destination,
            int capacity, int target, int quantity = int.MaxValue, Predicate<string> accept = null,
            Predicate<string> returnFilter = null)
        {
            if (source == null || destination == null || target < -1 || target >= capacity || quantity <= 0)
                return false;
            bool same = ReferenceEquals(source, destination);
            var item = At(source, from);
            if (item == null || item.quantity <= 0 || item.Definition == null || (same && from == target)) return false;
            if (!same && accept != null && !accept(item.itemId)) return false;
            int count = Mathf.Min(item.quantity, quantity);
            if (target == -1)
            {
                if (same || !TryAdd(destination, capacity, item.itemId, count, item.loaded)) return false;
                item.quantity -= count;
                if (item.quantity == 0) source.Remove(item);
                return true;
            }
            var other = At(destination, target);
            if (other != null && other.itemId == item.itemId && item.Definition.Stackable)
            {
                count = Mathf.Min(count, item.Definition.MaxStack - other.quantity);
                if (count <= 0) return false;
                item.quantity -= count;
                other.quantity += count;
                if (item.quantity == 0) source.Remove(item);
                return true;
            }
            if (count < item.quantity)
            {
                if (other != null || !item.Definition.Stackable || count > item.Definition.MaxStack) return false;
                item.quantity -= count;
                destination.Add(new InventoryEntry {
                    uid = Guid.NewGuid().ToString("N"), slot = target, itemId = item.itemId, quantity = count
                });
                return true;
            }
            if (other != null)
            {
                // A swap out of a restricted cupboard must also validate the object sent back.
                if (!same && returnFilter != null && !returnFilter(other.itemId)) return false;
                other.slot = from;
                if (!same) { destination.Remove(other); source.Add(other); }
            }
            item.slot = target;
            if (!same) { source.Remove(item); destination.Add(item); }
            return true;
        }
    }
}
