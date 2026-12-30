using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    // One monotonically numbered command at a time for item transfers. World
    // snapshots travel before the reply on the same connection, never on UDP.
    [Serializable] internal sealed class CoastRequest
    {
        public string op,id,key,item,uid,target;
        public int seq,count,index,slot,level,mode;
        public Vector3 point;
        public float yaw;
        public bool flag;
    }
    [Serializable] internal sealed class VisitProfile
    {
        public InventorySave inventory;
        public float health=100,food=100;
        public Vector3 position;
    }
    [Serializable] internal sealed class JoinIdentity
    {
        public string id;
        public ProjectTest.Menu.PlayerOutfit.Appearance look;
    }
    [Serializable] internal sealed class WorldWelcome
    {
        public long now;
        public VisitProfile guest;
        public string layout;
        public ProjectTest.Menu.PlayerOutfit.Appearance look;
        public Vector3 spawn;
        public float ownerYaw;
    }
    [Serializable] internal sealed class LinkReceipt
    {
        public int seq;
        public bool ok;
        public string message;
        public InventorySave items;
        public LinkChest chest;
        public int progress=-1;
        public int horse=-1,truck=-1;
    }
    [Serializable] internal sealed class LinkChest
    {
        public string id,title;
        public List<InventoryEntry> contents;
        public Vector3 point;
        public int capacity,mode;
        [NonSerialized]public Action commit;
        public bool Accept(string item)=>mode==0 || mode==1 && item=="ember";
    }
    [Serializable] internal sealed class GroundItems
    {
        public List<CoastDrop> items;
        public List<VictoryCache> rewards;
    }
    [Serializable] internal sealed class PeerPose
    {
        public Vector3 point,steering;
        public float yaw,speed,pitch,health,food,rise;
        public int flags;
        public string weapon,helmet,chest,legs;
        public bool Has(int bit)=>(flags&bit)!=0;
    }
    [Serializable] internal sealed class PeerAction
    {
        public int action;
        public Vector3 start,point;
        public float duration;
        public string weapon;
    }
    [Serializable] internal sealed class ActorStrike
    {
        public Vector3 point;
        public int id;
        public string weapon,kind;
        public int pellets;
    }
    [Serializable] internal sealed class ToVisitor
    {
        public float damage;
        public Vector3 source;
        public ArmorSlot slot;
    }
}
