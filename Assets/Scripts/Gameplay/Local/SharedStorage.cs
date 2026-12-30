using System;
using System.Collections.Generic;
using ProjectTest.Menu;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    public sealed partial class SharedCoast
    {
        string hostChest,lastChest;
        float nextChest,lastHarvest;
        LinkChest guestChest;

        internal static void PublishNode(CoastResources.Depletion node)
        {
            if(OwnerOnline)Current.Send("t",node);
        }
        bool GroundAction(CoastRequest req,LinkReceipt r)
        {
            Vector3 p=peer.transform.position;
            if(req.op=="drop"){
                var entry=visitor.Find(req.uid);
                if(entry==null || !float.IsFinite(req.point.sqrMagnitude) || (p-req.point).sqrMagnitude>5)return false;
                var drop=WorldPickup.Spawn(entry.itemId,entry.quantity,req.point,entry.loaded);
                if(!drop)return false;
                visitor.RemoveEntry(entry.uid);r.message="Выброшено  ·  "+entry.Definition.Name;
                return true;
            }
            foreach(var pickup in FindObjectsByType<WorldPickup>()){
                if(pickup.NetworkId!=req.id || (pickup.transform.position-p).sqrMagnitude>12)continue;
                if(!visitor.CanAdd(pickup.ItemId,pickup.Quantity)){r.message="Нет места в рюкзаке";return false;}
                if(!pickup.Take(visitor))return false;
                r.message="+"+pickup.Quantity+" "+ItemCatalog.Get(pickup.ItemId).Name;
                return true;
            }
            return false;
        }
        void ApplyGround(GroundItems snapshot)
        {
            var items=snapshot.items??new List<CoastDrop>();
            var current=new Dictionary<string,WorldPickup>();
            foreach(var p in FindObjectsByType<WorldPickup>())if(!string.IsNullOrEmpty(p.NetworkId))current[p.NetworkId]=p;
            foreach(var drop in items){
                if(current.Remove(drop.uid))continue;
                WorldPickup.Spawn(drop.id,drop.quantity,drop.point,drop.loaded,drop);
            }
            foreach(var p in current.Values)p.Retire();
            state.drops=items;
            GetComponent<VictoryLoot>().Sync(snapshot.rewards??new List<VictoryCache>());
        }
        LinkChest FindChest(string key,bool open)
        {
            if(string.IsNullOrEmpty(key)||key.Length<2||!peer)return null;
            string id=key.Substring(1);
            LinkChest chest=key[0] switch{
                'b'=>builds.NetworkChest(id),
                'l'=>loot.NetworkChest(id,peer.transform.position,open),
                'v'=>GetComponent<VictoryLoot>().NetworkChest(id),
                _=>null
            };
            return chest!=null && (chest.point-peer.transform.position).sqrMagnitude<18?chest:null;
        }
        bool ChestAction(CoastRequest req,LinkReceipt reply)
        {
            bool opening=req.op=="open";
            if(!opening && (req.id!=hostChest || string.IsNullOrEmpty(hostChest)))return false;
            var box=FindChest(req.id,opening);
            if(box==null)return false;
            if(opening){
                hostChest=box.id;reply.chest=box;
                lastChest=JsonUtility.ToJson(box);nextChest=Time.unscaledTime+.2f;
                return true;
            }
            bool fromBox=(req.mode&1)!=0,toBox=(req.mode&2)!=0;
            if((!fromBox && !toBox) || req.count<=0)return false;
            InventoryEntry source=fromBox?InventorySlots.At(box.contents,req.index):visitor.At(req.index);
            InventoryEntry dest=toBox?InventorySlots.At(box.contents,req.slot):visitor.At(req.slot);
            // Reject stale taps. The first client to remove a stack wins, even within one frame.
            if(source==null || source.uid!=req.uid || source.quantity!=req.level ||
                (dest?.uid??"")!=(req.target??"")){
                reply.message="Содержимое уже изменилось";nextChest=0;return false;
            }
            bool moved=fromBox && toBox
                ?InventorySlots.Move(box.contents,req.index,box.contents,box.capacity,req.slot,req.count)
                :visitor.Transfer(box.contents,box.capacity,fromBox,req.index,req.slot,req.count,box.Accept);
            if(!moved){reply.message="Нет места или перенос запрещён";return false;}
            box.commit?.Invoke();
            nextChest=0;
            return true;
        }
        void FlushChest()
        {
            if(hostChest==null || Time.unscaledTime<nextChest)return;
            nextChest=Time.unscaledTime+.22f;
            var chest=FindChest(hostChest,false);
            if(chest==null){room.Send("C{}");hostChest=null;return;}
            string encoded=JsonUtility.ToJson(chest);
            if(lastChest!=encoded){room.Send("C"+encoded);lastChest=encoded;}
        }
        void OpenGuestChest(LinkChest chest)
        {
            guestChest=chest;
            GameplayHud.OpenContainer(chest.title,chest.contents,chest.capacity,null,chest.Accept,
                ()=>this && guestChest==chest && room.Connected && bag && (bag.transform.position-chest.point).sqrMagnitude<=18,
                ()=>{if(guestChest!=chest)return;guestChest=null;room.Send("X");});
        }
        void RefreshGuestChest(LinkChest fresh)
        {
            if(guestChest==null)return;
            if(string.IsNullOrEmpty(fresh.id)){GameplayHud.CloseContainer();return;}
            if(guestChest.id!=fresh.id)return;
            guestChest.contents.Clear();guestChest.contents.AddRange(fresh.contents);
        }
        internal static bool MoveInChest(List<InventoryEntry> contents,bool fromBox,bool toBox,InventoryEntry source,int slot,int count)
        {
            var c=Current;
            if(!c || c.guestChest==null || !ReferenceEquals(c.guestChest.contents,contents))return false;
            var dest=toBox?InventorySlots.At(contents,slot):c.bag.At(slot);
            return Request(new CoastRequest{op="move",id=c.guestChest.id,mode=(fromBox?1:0)|(toBox?2:0),
                index=source.slot,uid=source.uid,level=source.quantity,slot=slot,count=count,target=dest?.uid});
        }
    }
}
