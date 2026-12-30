using UnityEngine;

namespace ProjectTest.Gameplay
{
    public enum LootRoom { Field, Yellow, Red }
    public sealed class LootContainer : MonoBehaviour
    {
        public LootRoom Room;
        internal VictoryCache reward;
        public bool Opened { get; private set; }
        public string Prompt => reward!=null ? reward.Title : Opened ? "Ящик пуст" : Room==LootRoom.Field ? "Ящик" : "Ящик / "+(Room==LootRoom.Yellow ? "жёлтая комната" : "красная комната");
        public static string Roll(LootRoom room, float roll, int selection)
        {
            ItemRarity rarity = room==LootRoom.Field ? (roll<.01f ? ItemRarity.Red : ItemRarity.Green) :
                (roll<(room==LootRoom.Yellow ? .03f : .08f) ? ItemRarity.Red : ItemRarity.Purple);
            var candidates=new System.Collections.Generic.List<ItemDefinition>();
            foreach(var item in ItemCatalog.All) if(item.Kind==ItemKind.Weapon && item.Rarity==rarity) candidates.Add(item);
            return candidates[Mathf.Abs(selection%candidates.Count)].Id;
        }
        public void Open()
        {
            if(reward!=null){VictoryLoot.Open(this);return;}
            if(Opened) return; Opened=true;
            string id=Roll(Room,Random.value,Random.Range(0,10000));
            WorldPickup.Spawn(id,1,transform.position+Vector3.up*.85f+transform.right*.85f);
            WorldPickup.Spawn(ItemCatalog.AmmoId(ItemCatalog.Get(id).Ammo),Room==LootRoom.Field ? 45 : 90,
                transform.position+Vector3.up*.7f-transform.right*.85f);
            Transform lid=transform.Find("Lid"); if(lid!=null) lid.localRotation=Quaternion.Euler(-55,0,0);
            GameplayHud.ShowToast("Ящик открыт: "+ItemCatalog.Get(id).Name+" и патроны");
        }
    }
}
