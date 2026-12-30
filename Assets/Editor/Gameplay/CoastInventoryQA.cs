using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay.Editor
{
    public static class CoastInventoryQA
    {
        private static void Check(bool success, string detail)
        {
            if (!success) throw new InvalidOperationException("Coast inventory QA • " + detail);
        }

        // Must run in the test world, on the two-item starter profile. Never switch profiles here.
        public static void Verify(PlayerInventory p)
        {
            Check(CoastRules.TestMode && p != null && p.ProfileKey == PlayerInventory.TestKey,
                "requires the isolated CoastTest profile, enabled before PlayerInventory.Awake");
            Check(PlayerInventory.Capacity == 24 && p.Entries.Count == 2 &&
                  p.At(0)?.itemId == "axe" && p.At(1)?.itemId == "pickaxe", "starter slots");
            var axe = p.At(0);
            var pickaxe = p.At(1);
            try
            {
                Check(p.Use(pickaxe.uid) && p.Equipped == pickaxe, "equip pickaxe");
                Check(p.Move(1, 0) && p.At(0) == pickaxe && p.At(1) == axe && p.Equipped == pickaxe,
                    "swap items without losing equipment");
                Check(p.Move(0, 1) && p.Equip(axe.uid), "return tools");

                int limit = ItemCatalog.Get("wood").MaxStack;
                Check(limit >= 10 && p.TryAdd("wood", limit + 9) && p.At(2)?.quantity == limit &&
                      p.At(3)?.quantity == 9, "stack limit and overflow");
                Check(!p.TryAdd("wood", 0) && !p.Consume("wood", limit + 10) &&
                      !p.Move(3, 24) && !p.Split(3, 9), "reject invalid amounts and indices");
                Check(p.Split(3, 4) && p.At(3).quantity == 5 && p.At(4)?.quantity == 4 &&
                      p.At(3).uid != p.At(4).uid, "split stack");
                Check(p.Move(4, 3) && p.At(4) == null && p.At(3).quantity == 9, "merge stacks");
                Check(p.Move(3, 23) && p.At(3) == null && p.At(23)?.quantity == 9, "move to last slot");

                var store = new List<InventoryEntry> { new InventoryEntry { itemId = "ember", quantity = 2 } };
                Predicate<string> emberOnly = id => id == "ember";
                Check(InventorySlots.Prepare(store, 2) && store[0].slot == 0, "hydrate container slots");
                Check(!p.Transfer(store, 2, false, 2, canDeposit: emberOnly) &&
                      !p.Transfer(store, 2, true, 0, 2, canDeposit: emberOnly) &&
                      p.Count("wood") == limit + 9 && store[0].quantity == 2, "reject restricted swaps both ways");
                Check(p.Transfer(store, 2, true, 0, 3, 1, emberOnly) && p.Count("ember") == 1 &&
                      store[0].quantity == 1, "partial withdrawal");
                Check(p.Transfer(store, 2, false, 3, 0, 1, emberOnly) && p.Count("ember") == 0 &&
                      store[0].quantity == 2, "deposit and merge embers");
                Check(p.TryAdd("mp7", 1, 19) && p.At(3)?.loaded == 19 && p.Equip(p.At(3).uid), "equip loaded weapon");
                Check(p.Transfer(store, 2, false, 3, 1) && p.Equipped == null &&
                      InventorySlots.At(store, 1)?.loaded == 19, "clear equipment when deposited");
                Check(p.Transfer(store, 2, true, 1) && p.At(3)?.loaded == 19, "recover loaded magazine");
                Check(p.TryAdd("c4", 2) && p.Use(p.At(4).uid) && p.Equipped?.itemId == "c4" &&
                      p.Consume("c4", 2) && p.Equipped == null, "equip and use charges");

                var old = JsonUtility.FromJson<InventorySave>("{\"version\":2,\"vest\":\"v\",\"helmet\":\"h\",\"entries\":[" +
                    "{\"itemId\":\"vest\",\"uid\":\"v\",\"quantity\":1,\"slot\":0},{\"itemId\":\"helmet\",\"uid\":\"h\",\"quantity\":1,\"slot\":1}]}");
                Check(InventorySlots.Prepare(old.entries, 2) && old.entries[0].itemId == "iron_chest" &&
                      old.entries[0].uid == old.vest && old.entries[1].itemId == "leather_helmet" &&
                      old.entries[1].uid == old.helmet, "migrate v2 entries and keep equipped UIDs");
                var legacyBox = JsonUtility.FromJson<CoastBoxState>("{\"contents\":[{\"itemId\":\"vest\",\"quantity\":1}]}");
                Check(InventorySlots.Prepare(legacyBox.contents, 2) && legacyBox.contents[0].itemId == "iron_chest",
                    "migrate legacy container contents");
                int pieces = 0;
                foreach (var def in ItemCatalog.All)
                {
                    if (def.Kind != ItemKind.Armor) continue;
                    int offset = def.Armor == ArmorSlot.Helmet ? 0 : def.Armor == ArmorSlot.Chestplate ? 5 : -5;
                    Check(def.MaxStack == 1 && def.ArmorTier >= 1 && def.ArmorTier <= 4 && def.Armor != ArmorSlot.None &&
                          Mathf.RoundToInt(def.Protection * 100) == def.ArmorTier * 15 + offset, "armor stats: " + def.Id);
                    pieces++;
                }
                Check(pieces == 12, "four armor tiers, three pieces each");
                Check(p.TryAdd("leather_helmet", 1) && p.TryAdd("iron_chest", 1) && p.TryAdd("assault_legs", 1) &&
                      p.Equip(p.At(4).uid) && p.Equip(p.At(5).uid) && p.Equip(p.At(6).uid), "equip three zones");
                p.Unequip(ArmorSlot.Chestplate);
                Check(p.Chestplate == null && p.ProtectionFor(ArmorSlot.Chestplate) == 0 &&
                      p.Helmet == p.At(4) && p.LegArmor == p.At(6) && p.Equip(p.At(5).uid), "remove only chestplate");
                Check(p.Transfer(store, 2, false, 6, 1) && p.LegArmor == null && p.Helmet == p.At(4) && p.Chestplate == p.At(5) &&
                      p.Transfer(store, 2, true, 1, 6) && p.LegArmor == null && p.Equip(p.At(6).uid), "transfer only leg armor");
                Check(p.TryAdd("steel_helmet", 1) && p.Equip(p.At(7).uid) && !p.IsEquipped(p.At(4)) &&
                      Mathf.Approximately(p.ProtectionFor(ArmorSlot.Helmet), .45f) &&
                      Mathf.Approximately(p.ProtectionFor(ArmorSlot.Chestplate), .35f) &&
                      Mathf.Approximately(p.ProtectionFor(ArmorSlot.LegArmor), .55f) &&
                      p.ProtectionFor(ArmorSlot.None) == 0, "replace helmet without stacking or protecting hunger");

                Check(p.TryAdd("leather_helmet", PlayerInventory.Capacity - p.Entries.Count) &&
                      !p.TryAdd("axe", 1) && !p.TryAdd("wood", limit) && p.Count("wood") == limit + 9,
                    "reject entire addition on overflow");
                Check(p.TryAdd("wood", 1) && p.At(23).quantity == 10 && !p.Split(23, 1), "fill existing stack in full bag");
                Check(p.Equip(axe.uid), "equip axe for save");
                p.Save();
                var saved = JsonUtility.FromJson<InventorySave>(PlayerPrefs.GetString(PlayerInventory.TestKey));
                Check(saved.weapon == axe.uid && saved.helmet == p.Helmet.uid && saved.vest == p.Chestplate.uid &&
                      saved.legArmor == p.LegArmor.uid && saved.entries.Count == PlayerInventory.Capacity &&
                      InventorySlots.At(saved.entries, 23)?.quantity == 10 &&
                      InventorySlots.At(saved.entries, 3)?.loaded == 19, "serialize position, equipment and loaded rounds");
            }
            finally
            {
                for (int i = p.Entries.Count - 1; i >= 0; i--)
                {
                    var item = p.Entries[i];
                    if (item != axe && item != pickaxe) p.RemoveEntry(item.uid);
                }
                if (axe.slot != 0) p.Move(axe.slot, 0);
                if (pickaxe.slot != 1) p.Move(pickaxe.slot, 1);
                p.Equip(axe.uid);
                p.Save();
            }
            Check(p.Entries.Count == 2 && p.Equipped == axe && p.At(1) == pickaxe, "restore starter state");
        }
    }
}
