using System;
using System.Collections.Generic;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    public sealed partial class ConstructionSystem
    {
        internal BuildingSave NetworkSnapshot=>world;
        internal void ApplyBuildings(BuildingSave update)
        {
            var active=new HashSet<string>();
            foreach(var next in update.pieces)active.Add(next.uid);
            for(int i=world.pieces.Count-1;i>=0;i--)
                if(!active.Contains(world.pieces[i].uid))RemovePiece(world.pieces[i],false);
            bases.Clear();world.bases.Clear();
            foreach(var house in update.bases)RegisterBase(house);
            foreach(var next in update.pieces){
                if(!placed.TryGetValue(next.uid,out var piece)){
                    var opt=Catalog.Find(next.id);
                    if(opt!=null)BindPiece(CreateInstance(opt),opt,next);
                    continue;
                }
                // Update in place to keep an open inspector and animated hinges alive.
                var old=piece.State;
                bool paint=next.hp!=old.hp || next.grade!=old.grade;
                old.baseId=next.baseId; old.supports=next.supports;old.hp=next.hp;old.grade=next.grade;
                old.contents.Clear();old.contents.AddRange(next.contents);
                old.batch=next.batch;old.readyAt=next.readyAt;old.product=next.product;
                old.open=next.open;
                if(piece.Door)piece.Door.SetOpen(next.open);
                if(paint)piece.RefreshCondition();
            }
            if(inspected)RefreshInspector();
            nextTargetScan=0;
            Physics.SyncTransforms();
        }
        internal LinkChest NetworkChest(string uid)
        {
            if(!placed.TryGetValue(uid,out var piece) || !piece || piece.Id!="cupboard" && piece.Id!="craft_crate")return null;
            bool fuel=piece.Id=="cupboard";
            var house=bases[piece.State.baseId];
            if(house.Expired(CoastRules.Now)||!InventorySlots.Prepare(piece.State.contents,fuel?6:12))return null;
            return new LinkChest{id="b"+uid,point=piece.transform.position,contents=piece.State.contents,capacity=fuel?6:12,
                mode=fuel?1:0,title=piece.Option.Title,commit=()=>{
                    if(fuel)house.Advance(CoastRules.Now,piece.State,CoastRules.Config.emberSeconds,CoastRules.Config.graceSeconds);
                    SaveWorld();
                }};
        }
        internal bool NetworkAction(CoastRequest req,Vector3 position,PlayerInventory payer,LinkReceipt answer)
        {
            if(req.op=="place")return NetworkPlace(req,position,payer,answer);
            if(string.IsNullOrEmpty(req.id)||!placed.TryGetValue(req.id,out var piece) || !piece ||
                (piece.transform.position-position).sqrMagnitude>6.5f*6.5f ||
                bases[piece.State.baseId].Expired(CoastRules.Now))return false;
            var state=piece.State;
            switch(req.op){
                case "door":
                    if(!piece.Door)return false;
                    SetDoor(piece,req.flag);
                    return true;
                case "upgrade":
                    if(piece.Option.Furnishing||req.level!=state.grade||state.grade>=BuildingRules.Grades.Length-1)return false;
                    var cost=BuildingRules.UpgradeCost(state.grade);
                    if(!cost.Pay(payer)){answer.message="Нужно "+cost;return false;}
                    state.grade++;state.hp=state.MaxHp;
                    piece.RefreshCondition();break;
                case "raid":
                    int damage=BuildingRules.Damage(state.grade,req.item);
                    if(damage<=0 || payer.Equipped?.itemId!=req.item || !payer.Consume(req.item,1))return false;
                    state.hp=Math.Max(0,state.hp-damage);
                    GameplayEffects.Flash(state.position+Vector3.up*piece.Size.y*.5f);
                    if(state.hp==0)Collapse(state);else piece.RefreshCondition();
                    break;
                case "smelt":
                    if(piece.Id!="furnace"||state.batch>0 || req.item!="iron" && req.item!="steel")return false;
                    string ore=req.item+"_ore";
                    int count=Math.Min(5,payer.Count(ore));
                    if(count<1 || !new BuildCost(ore,count,"coal",1).Pay(payer)){
                        answer.message="Нужны уголь и руда";return false;
                    }
                    state.product=req.item;state.batch=count;state.readyAt=CoastRules.Now+count*2;break;
                case "collect":
                    if(piece.Id!="furnace"||state.batch<=0||CoastRules.Now<state.readyAt||!payer.TryAdd(state.product,state.batch))return false;
                    state.product=null;state.batch=0;state.readyAt=0;break;
                default:return false;
            }
            if(inspected)RefreshInspector();
            SaveWorld();return true;
        }
        bool NetworkPlace(CoastRequest req,Vector3 builder,PlayerInventory payer,LinkReceipt answer)
        {
            var opt=Catalog.Find(req.item);
            Vector3 p=req.point;
            if(opt==null || !float.IsFinite(p.sqrMagnitude) || !float.IsFinite(req.yaw) ||
              (builder-p).sqrMagnitude>BuildReach*BuildReach || !CoastRules.CanBuild(p) || !opt.Cost.Available(payer))return false;
            PlacedBuildPiece support=null;
            BaseMaintenance house=null;
            if(!string.IsNullOrEmpty(req.id)){
                if(!placed.TryGetValue(req.id,out support) || !support || (support.transform.position-p).sqrMagnitude>40)return false;
                house=bases[support.State.baseId];
            }
            if(!support && !opt.GroundPiece)return false;
            if(opt.Id=="door"){
                if((support.Id!="door_wall" && support.Id!="arch") || (support.transform.position-p).sqrMagnitude>.0004f)return false;
                foreach(var other in placed.Values)if(other.Id=="door" && other.State.supports.Contains(req.id))return false;
                p=support.transform.position;
                if(Mathf.Abs(Mathf.DeltaAngle(support.transform.eulerAngles.y*2,req.yaw*2))>1)return false;
            }else if(opt.GroundPiece){
                // Validate the same five ground samples even if the owner is across the island.
                var yaw=Quaternion.Euler(0,req.yaw,0);
                for(int i=0;i<5;i++){
                    var test=p+yaw*(i==4?Vector3.zero:FoundationSupports.Corner(opt.Size,i));
                    if(!CoastRules.CanBuild(test) || !CoastRules.Ground(test,out var floor) || p.y-floor.y>.69f || floor.y>p.y+.07f)return false;
                }
                if(support && !support.State.grounded)return false;
                if(!support && opt.Id=="foundation"){
                    foreach(var existing in placed.Values){
                        if(existing.Id!="foundation" || !Neighbours(p,existing.State.position))continue;
                        if(house!=null && house.id!=existing.State.baseId)return false;
                        support=existing;house=bases[existing.State.baseId];
                    }
                }
            }else{
                var local=support.transform.InverseTransformPoint(p);
                float x=Mathf.Abs(local.x),z=Mathf.Abs(local.z);
                if(opt.Id=="cupboard" && !string.IsNullOrEmpty(house.cupboardId))return false;
                if(opt.Furnishing || opt.Id=="ramp_floor" || opt.Id=="column"){
                    if(!support.Option.Slab || x>1.5f || z>1.5f || Mathf.Abs(local.y-support.Size.y)>.05f)return false;
                }else if(opt.Wall){
                    if(!support.Option.Slab || Mathf.Abs(local.y-support.Size.y)>.04f ||
                        Mathf.Abs(x+z-1.5f)>.04f || Mathf.Min(x,z)>.03f)return false;
                }else if(opt.Slab){
                    if(support.Wall){
                        if(support.Option.GroundPiece || support.Size.y<2.95f || x>.03f ||
                            Mathf.Abs(z-(support.Id=="column"?0:1.5f))>.04f || Mathf.Abs(local.y-support.Size.y)>.04f)return false;
                    }else if(!support.Option.Slab || support.Id=="foundation" || !Neighbours(p,support.transform.position))return false;
                }else return false;
            }
            var instance=CreateInstance(opt);
            if(!instance)return false;
            instance.transform.SetPositionAndRotation(p,Quaternion.Euler(0,req.yaw,0));
            var shapes=instance.GetComponentsInChildren<Collider>();
            foreach(var c in shapes)c.enabled=false;
            var reason=invalidReason;
            bool ok=CheckPlacement(instance,shapes,opt,house,support,payer,builder);
            if(!ok)answer.message=invalidReason;
            invalidReason=reason;
            if(!ok || !opt.Cost.Pay(payer)){instance.SetActive(false);Destroy(instance);return false;}
            foreach(var c in shapes)c.enabled=true;
            AddStructure(instance,opt,p,req.yaw,house,support);
            Physics.SyncTransforms();SaveWorld();
            answer.message="Установлено  ·  "+opt.Title;
            return true;
        }
    }
}
