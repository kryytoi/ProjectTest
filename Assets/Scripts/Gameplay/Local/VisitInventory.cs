using System.Collections.Generic;
using ProjectTest.Menu;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    // An inactive inventory runs exactly the same stacking, capacity, cooking and
    // cost code on the owner for a visitor. Its data never goes to the owner's bag.
    public sealed partial class PlayerInventory
    {
        internal InventorySave PackVisit() => new InventorySave {
            entries=data.entries,weapon=data.weapon,vest=data.vest,helmet=data.helmet,legArmor=data.legArmor,
            blueprints=data.blueprints,winterReceipt=data.winterReceipt
        };
        internal bool Visit(InventorySave value)
        {
            if(value==null || value.entries==null || value.entries.Count>Capacity ||
                value.blueprints!=null && value.blueprints.Count>128)return false;
            var seen=new HashSet<string>();
            foreach(var e in value.entries)
                if(e==null || e.Definition==null || e.quantity<=0 || e.quantity>e.Definition.MaxStack ||
                    string.IsNullOrEmpty(e.uid) || e.uid.Length>64 || !seen.Add(e.uid))return false;
            if(!InventorySlots.Prepare(value.entries,Capacity))return false;
            // Keep references held by a reload, hotbar or open item inspector alive.
            if(data?.entries!=null){
                for(int i=0;i<value.entries.Count;i++){
                    var update=value.entries[i];
                    var current=Find(update.uid);
                    if(current==null || current.itemId!=update.itemId)continue;
                    current.quantity=update.quantity;
                    current.loaded=update.loaded;
                    current.slot=update.slot;
                    value.entries[i]=current;
                }
            }
            value.blueprints??=new List<string>();
            value.road=data?.road;
            data=value;
            ValidateEquipment();
            Changed?.Invoke();
            return true;
        }
        internal void NewVisitor()
        {
            var pack=new InventorySave();
            InventorySlots.TryAdd(pack.entries,Capacity,"axe",1);
            InventorySlots.TryAdd(pack.entries,Capacity,"pickaxe",1);
            pack.weapon=pack.entries[0].uid;
            Visit(pack);
        }
    }
}
