using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    public readonly struct BuildCost
    {
        readonly string first, second;
        readonly int amount, extra;
        public BuildCost(string id, int quantity, string other = null, int otherAmount = 0)
        {
            first = id; amount = quantity; second = other; extra = otherAmount;
        }
        public bool Available(PlayerInventory inventory) =>
            inventory.Count(first) >= amount && (extra == 0 || inventory.Count(second) >= extra);
        public bool Pay(PlayerInventory inventory)
        {
            // Both ingredients are checked before the first inventory mutation.
            if (!Available(inventory) || !inventory.Consume(first, amount)) return false;
            if (extra == 0 || inventory.Consume(second, extra)) return true;
            inventory.TryAdd(first, amount);
            return false;
        }
        public override string ToString() =>
            amount + " " + Name(first) + (extra == 0 ? "" : " + " + extra + " " + Name(second));
        static string Name(string id)
        {
            switch (id)
            {
                case "wood": return "дер.";
                case "stone": return "кам.";
                case "iron": return "жел.";
                case "steel": return "стали";
                case "coal": return "угля";
                case "parts": return "дет.";
                default: return ItemCatalog.Get(id)?.Name ?? id;
            }
        }
    }

    [Serializable]
    public sealed class BuildingPieceState
    {
        public string uid, id, baseId;
        public Vector3 position;
        public float yaw;
        public bool grounded, open;
        public int grade, hp;
        public List<string> supports = new List<string>();
        public List<InventoryEntry> contents = new List<InventoryEntry>();
        public string product;
        public int batch;
        public long readyAt;
        public int MaxHp => BuildingRules.Health(grade);
        public int Embers
        {
            get
            {
                int count = 0;
                foreach (var e in contents) if (e.itemId == "ember") count += e.quantity;
                return count;
            }
        }
        public void Burn(int quantity)
        {
            for (int i = contents.Count - 1; i >= 0 && quantity > 0; i--)
            {
                InventoryEntry e = contents[i];
                if (e.itemId != "ember") continue;
                int taken = Math.Min(e.quantity, quantity);
                quantity -= taken; e.quantity -= taken;
                if (e.quantity == 0) contents.RemoveAt(i);
            }
        }
    }

    [Serializable]
    public sealed class BuildingSave
    {
        public int version = 2;
        public List<BuildingPieceState> pieces = new List<BuildingPieceState>();
        public List<BaseMaintenance> bases = new List<BaseMaintenance>();
    }

    public static class BuildingRules
    {
        public static readonly string[] Grades = { "Ветки", "Дерево", "Камень", "Железо", "Сталь" };
        static readonly int[] HealthByGrade = { 50, 150, 300, 500, 800 };
        static readonly int[] Resistance = { 0, 10, 20, 30, 40 };
        static readonly string[] Resource = { "wood", "wood", "stone", "iron", "steel" };
        static readonly int[] UpgradeAmounts = { 0, 25, 30, 15, 10 };
        public static int Health(int grade) => HealthByGrade[grade];
        public static BuildCost UpgradeCost(int grade) => new BuildCost(Resource[grade + 1], UpgradeAmounts[grade + 1]);
        public static int Damage(int grade, string explosive)
        {
            int raw = explosive == "dynamite" ? 100 : explosive == "c4" ? 250 : explosive == "cobalt" ? 500 : 0;
            return raw * (100 - Resistance[grade]) / 100;
        }

        // All load paths must end at a grounded piece. Cycles alone cannot hold a roof up.
        public static HashSet<string> Supported(List<BuildingPieceState> pieces)
        {
            var supported = new HashSet<string>();
            var dependants = new Dictionary<string, List<string>>();
            var queue = new Queue<string>();
            foreach (var piece in pieces)
            {
                if (piece.grounded) { supported.Add(piece.uid); queue.Enqueue(piece.uid); continue; }
                foreach (var parent in piece.supports)
                {
                    if (!dependants.TryGetValue(parent, out var children))
                        dependants.Add(parent, children = new List<string>());
                    children.Add(piece.uid);
                }
            }
            while (queue.Count > 0)
                if (dependants.TryGetValue(queue.Dequeue(), out var children))
                    foreach (string child in children) if (supported.Add(child)) queue.Enqueue(child);
            return supported;
        }
    }
}
