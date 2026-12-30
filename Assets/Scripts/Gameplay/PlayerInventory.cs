using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    [Serializable]
    public sealed class InventoryEntry : ISerializationCallbackReceiver
    {
        public string uid, itemId;
        public int quantity, loaded, slot = -1;
        public ItemDefinition Definition => ItemCatalog.Get(itemId);

        // Bags, building storage and Coast loot boxes all deserialize this same entry type.
        public void OnAfterDeserialize() => itemId = ItemCatalog.CanonicalId(itemId);
        public void OnBeforeSerialize() { }
    }

    [Serializable]
    public sealed class InventorySave
    {
        public int version = 2;
        public int winterReceipt;
        public List<InventoryEntry> entries = new List<InventoryEntry>();
        // Keep the v2 field "vest" as the equipped chestplate UID.
        public string weapon, vest, helmet, legArmor;
        public List<string> blueprints = new();
        public RoadSave road;
    }

    public sealed partial class PlayerInventory : MonoBehaviour
    {
        public const int Capacity = 24;
        public const string TestKey = "ProjectTest.CoastTest.Inventory.v2";
        public static string SaveKey => ProjectTest.Menu.LanRoom.IsGuest ? "ProjectTest.Coast.Visit" : CoastRules.TestMode ? TestKey :
            CoastRules.Active ? "ProjectTest.Coast.Inventory.v2" : "ProjectTest.Sample.Inventory.v2";
        public string ProfileKey { get; private set; }
        private InventorySave data;
        public event Action Changed;
        public IReadOnlyList<InventoryEntry> Entries => data.entries;
        public InventoryEntry Equipped => Find(data.weapon);
        public InventoryEntry Chestplate => Find(data.vest);
        public InventoryEntry Helmet => Find(data.helmet);
        public InventoryEntry LegArmor => Find(data.legArmor);
        public InventoryEntry Piece(ArmorSlot zone) => zone switch
        {
            ArmorSlot.Helmet => Helmet,
            ArmorSlot.Chestplate => Chestplate,
            ArmorSlot.LegArmor => LegArmor,
            _ => null
        };
        public float ProtectionFor(ArmorSlot zone) => Mathf.Clamp01(Piece(zone)?.Definition.Protection ?? 0f);

        private void Awake()
        {
            ProfileKey = SaveKey;
            if (!ProjectTest.Menu.LanRoom.IsGuest && PlayerPrefs.HasKey(ProfileKey))
            {
                try { data = JsonUtility.FromJson<InventorySave>(PlayerPrefs.GetString(ProfileKey)); }
                catch (ArgumentException) { Debug.LogWarning("Не удалось прочитать инвентарь Coast."); }
            }
            if (data == null)
            {
                data = new InventorySave();
                InventorySlots.TryAdd(data.entries, Capacity, "axe", 1);
                InventorySlots.TryAdd(data.entries, Capacity, "pickaxe", 1);
                data.weapon = data.entries[0].uid;
            }
            data.blueprints ??= new List<string>();
            if (data.entries == null) data.entries = new List<InventoryEntry>();
            data.entries.RemoveAll(e => e == null || e.Definition == null || e.quantity <= 0);
            InventorySlots.Prepare(data.entries, Capacity);
            ValidateEquipment();
        }

        public InventoryEntry At(int slot) => InventorySlots.At(data.entries, slot);
        public InventoryEntry Find(string uid)
        {
            if (string.IsNullOrEmpty(uid)) return null;
            foreach (var item in data.entries) if (item.uid == uid) return item;
            return null;
        }
        public int Count(string id)
        {
            int count = 0;
            foreach (var entry in data.entries) if (entry.itemId == id) count += entry.quantity;
            return count;
        }
        public bool CanAdd(string id, int quantity = 1) => InventorySlots.CanAdd(data.entries, Capacity, id, quantity);
        public bool TryAdd(string id, int quantity) => TryAdd(id, quantity, 0);
        public bool TryAdd(string id, int quantity, int loaded)
        {
            if (!InventorySlots.TryAdd(data.entries, Capacity, ItemCatalog.CanonicalId(id), quantity, loaded)) return false;
            Notify();
            return true;
        }
        public bool Move(int fromSlot, int toSlot, int quantity = int.MaxValue)
        {
            if(SharedCoast.Busy)return false;
            if (!InventorySlots.Move(data.entries, fromSlot, data.entries, Capacity, toSlot, quantity)) return false;
            Notify();
            return true;
        }
        public bool Split(int slot, int quantity)
        {
            var stack = At(slot);
            if (stack == null || quantity <= 0 || quantity >= stack.quantity) return false;
            int empty = InventorySlots.FirstFree(data.entries, Capacity);
            return empty >= 0 && Move(slot, empty, quantity);
        }
        public bool Transfer(List<InventoryEntry> storage, int capacity, bool fromStorage, int fromSlot,
            int toSlot = -1, int quantity = int.MaxValue, Predicate<string> canDeposit = null)
        {
            if (storage == null || ReferenceEquals(storage, data.entries)) return false;
            bool moved = fromStorage
                ? InventorySlots.Move(storage, fromSlot, data.entries, Capacity, toSlot, quantity, null, canDeposit)
                : InventorySlots.Move(data.entries, fromSlot, storage, capacity, toSlot, quantity, canDeposit);
            if (moved) Notify();
            return moved;
        }
        public bool Consume(string id, int quantity)
        {
            if (quantity <= 0 || Count(id) < quantity) return false;
            for (int i = data.entries.Count - 1; i >= 0 && quantity > 0; i--)
            {
                var entry = data.entries[i];
                if (entry.itemId != id) continue;
                int take = Mathf.Min(quantity, entry.quantity);
                entry.quantity -= take;
                quantity -= take;
                if (entry.quantity == 0) data.entries.RemoveAt(i);
            }
            Notify();
            return true;
        }
        public bool Use(string uid)
        {
            if(SharedCoast.Busy)return false;
            var item = Find(uid);
            if (item == null) return false;
            if (item.Definition.Kind != ItemKind.Consumable) return Equip(uid);
            if (!CoastVitals.Use(item.itemId)) return false;
            if (--item.quantity == 0) data.entries.Remove(item);
            Notify();
            return true;
        }
        public bool Equip(string uid)
        {
            if(SharedCoast.Busy)return false;
            var entry = Find(uid);
            if (entry == null) return false;
            var definition = entry.Definition;
            if (definition.CanHold) data.weapon = uid;
            else if (definition.Armor == ArmorSlot.Chestplate) data.vest = uid;
            else if (definition.Armor == ArmorSlot.Helmet) data.helmet = uid;
            else if (definition.Armor == ArmorSlot.LegArmor) data.legArmor = uid;
            else return false;
            Notify();
            return true;
        }
        public void Unequip(ArmorSlot slot)
        {
            if(SharedCoast.Busy)return;
            if (slot == ArmorSlot.Chestplate) data.vest = null;
            else if (slot == ArmorSlot.Helmet) data.helmet = null;
            else if (slot == ArmorSlot.LegArmor) data.legArmor = null;
            else if (slot == ArmorSlot.None) data.weapon = null;
            Notify();
        }
        public bool IsEquipped(InventoryEntry entry) => entry != null && !string.IsNullOrEmpty(entry.uid) &&
            (entry.uid == data.weapon || entry.uid == data.vest || entry.uid == data.helmet || entry.uid == data.legArmor);
        public bool RemoveEntry(string uid)
        {
            var entry = Find(uid);
            if (entry == null) return false;
            data.entries.Remove(entry);
            Notify();
            return true;
        }
        private void ValidateEquipment()
        {
            if (Equipped?.Definition.CanHold != true) data.weapon = null;
            if (Chestplate?.Definition.Armor != ArmorSlot.Chestplate) data.vest = null;
            if (Helmet?.Definition.Armor != ArmorSlot.Helmet) data.helmet = null;
            if (LegArmor?.Definition.Armor != ArmorSlot.LegArmor) data.legArmor = null;
        }
        internal bool TryWinterPrize(int receipt,string id,int count){
            if(data.winterReceipt>=receipt)return true;
            if(!InventorySlots.TryAdd(data.entries,Capacity,id,count))return false;
            data.winterReceipt=receipt;Notify();PlayerPrefs.Save();return true;
        }
        public void Notify()
        {
            ValidateEquipment();
            Save();
            Changed?.Invoke();
        }
        public void Save()
        {
            if (data != null && !string.IsNullOrEmpty(ProfileKey) && !ProjectTest.Menu.LanRoom.IsGuest) PlayerPrefs.SetString(ProfileKey, JsonUtility.ToJson(data));
        }
        private void OnApplicationPause(bool paused) { if (paused) { Save(); PlayerPrefs.Save(); } }
        private void OnDestroy() { Save(); PlayerPrefs.Save(); }
    }
}
