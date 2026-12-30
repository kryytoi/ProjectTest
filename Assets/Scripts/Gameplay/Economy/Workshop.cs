using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    internal readonly struct Blueprint
    {
        public readonly string id, first, second;
        public readonly int count, amount, extra, level, price;
        public BuildCost Cost => new(first,amount,second,extra);
        public Blueprint(string output,int count,string first,int amount,string second,int extra,int level=0,int price=0)
        {
            id=output;this.count=count;this.first=first;this.amount=amount;this.second=second;
            this.extra=extra;this.level=level;this.price=price;
        }
    }

    internal static class Workshop
    {
        internal static bool Near(PlayerInventory bag) =>
            ConstructionSystem.Instance && ConstructionSystem.Instance.AtWorkbench(bag);
        // Pages are delimited by the start indices in CraftingPanel.
        internal static readonly Blueprint[] All={
            new("axe",1,"wood",4,"stone",3),
            new("pickaxe",1,"wood",5,"stone",4),
            new("ammo9",30,"iron",2,"coal",2),
            new("ammo556",30,"iron",4,"coal",3),
            new("ammo12",12,"iron",2,"coal",3),
            new("parts",2,"iron",3,"wood",2),
            new("leather_helmet",1,"leather",2,"wood",1),
            new("leather_chest",1,"leather",5,"wood",2),
            new("leather_legs",1,"leather",3,"wood",1),
            new("iron_helmet",1,"iron",5,"leather",2,1,10),
            new("iron_chest",1,"iron",10,"leather",3,1,20),
            new("iron_legs",1,"iron",7,"leather",2,1,15),
            new("steel_helmet",1,"steel",6,"leather",2,2,25),
            new("steel_chest",1,"steel",12,"leather",4,2,40),
            new("steel_legs",1,"steel",8,"leather",3,2,30),
            new("assault_helmet",1,"steel",10,"parts",5,3,55),
            new("assault_chest",1,"steel",18,"parts",8,3,75),
            new("assault_legs",1,"steel",14,"parts",7,3,60),
            new("saddle",1,"leather",6,"parts",2),
            new("bandage",2,"leather",1,"wood",2),
            new("medkit",1,"food",1,"leather",1),
            new("dynamite",1,"coal",8,"parts",3,1,25),
            new("c4",1,"parts",8,"coal",15,2,50),
            new("cobalt",1,"steel",15,"parts",12,3,100),
            new("ppsh41",1,"iron",8,"parts",4,1,20),
            new("mp7",1,"iron",10,"parts",5,1,30),
            new("spas12",1,"iron",12,"parts",4,1,35),
            new("ak47",1,"iron",14,"parts",6,2,45),
            new("m4a1",1,"steel",8,"parts",6,2,50),
            new("m700",1,"steel",10,"parts",6,2,50),
            new("scar_l",1,"steel",11,"parts",8,2,55),
            new("aug",1,"steel",13,"parts",9,3,70),
            new("arx",1,"steel",16,"parts",10,3,80),
            new("barret",1,"steel",22,"parts",12,3,100),
            new("saiga12",1,"steel",14,"parts",7,3,75)
        };
    }

    public sealed partial class PlayerInventory
    {
        internal RoadSave Road => data.road ??= new RoadSave();
        internal int WorkshopLevel
        {
            get {
                int level=1;
                // Old or user-edited saves cannot skip a tier.
                for(int tier=1;tier<3;tier++){
                    bool done=false;
                    foreach(var r in Workshop.All)
                        if(r.level==tier && data.blueprints.Contains(r.id)){done=true;break;}
                    if(!done)break;
                    level++;
                }
                return level;
            }
        }
        internal bool Knows(Blueprint r)=>r.level==0 || (data.blueprints.Contains(r.id) && r.level<=WorkshopLevel);

        // Only legitimate recipe indices may enter either transaction.
        internal bool Study(int index)
        {
            if(SharedCoast.Busy || (uint)index>=Workshop.All.Length || !Workshop.Near(this))return false;
            var r=Workshop.All[index];
            if(r.level<=0 || r.price<=0 || r.level>WorkshopLevel || Knows(r) || Count("scrap")<r.price)return false;
            data.blueprints.Add(r.id);
            if(!Consume("scrap",r.price)){data.blueprints.Remove(r.id);return false;}
            PlayerPrefs.Save();
            return true;
        }

        // Calculate capacity *after* spending ingredients. Keep UIDs and equipped
        // object references untouched; the held weapon may be reloading.
        List<InventoryEntry> Plan(Blueprint r)
        {
            if(!Knows(r) || !r.Cost.Available(this))return null;
            var result=new List<InventoryEntry>(Capacity);
            int a=r.amount,b=r.extra;
            for(int i=data.entries.Count-1;i>=0;i--){
                var e=data.entries[i];int used=0;
                if(e.itemId==r.first){used=Math.Min(e.quantity,a);a-=used;}
                else if(e.itemId==r.second){used=Math.Min(e.quantity,b);b-=used;}
                if(used==e.quantity)continue;
                result.Add(used==0 && e.itemId!=r.id?e:new InventoryEntry{slot=e.slot,itemId=e.itemId,
                    uid=e.uid,quantity=e.quantity-used,loaded=e.loaded});
            }
            result.Reverse();
            return a==0 && b==0 && InventorySlots.CanAdd(result,Capacity,r.id,r.count)?result:null;
        }
        internal bool CanMake(Blueprint recipe)=>Plan(recipe)!=null;
        internal bool Make(int index)
        {
            if(SharedCoast.Busy || (uint)index>=Workshop.All.Length)return false;
            var r=Workshop.All[index];var staged=Plan(r);
            if(staged==null || !InventorySlots.TryAdd(staged,Capacity,r.id,r.count))return false;
            data.entries=staged;
            Notify();
            return true;
        }
    }
}
