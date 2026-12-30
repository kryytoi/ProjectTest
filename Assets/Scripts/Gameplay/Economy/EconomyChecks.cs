#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using ProjectTest.Mobile;

namespace ProjectTest.Gameplay
{
    // Called only by the isolated Coast Play Mode harness. Leave the live
    // bag, parking positions, supports and recipe list exactly as found.
    public static class EconomyChecks
    {
        public static string Run(PlayerInventory bag){
            if(!CoastRules.TestMode || !bag || bag.ProfileKey!=PlayerInventory.TestKey || RoadEconomy.Driving)
                throw new InvalidOperationException("Run economy checks only in CoastTest on foot.");
            var road=bag.GetComponent<RoadEconomy>();
            return bag.ProbeEconomy(road);
        }
        internal static void Require(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Economy: "+detail);
        }
    }

    public sealed partial class ConstructionSystem
    {
        internal void ProbeBench(PlayerInventory bag,Action operation){
            var item=Catalog.Find("workbench");
            var obj=CreateInstance(item);
            var position=bag.transform.position+Vector3.forward*1.35f;
            AddStructure(obj,item,position,180,null,null);
            var state=obj.GetComponent<PlacedBuildPiece>().State;
            var house=bases[state.baseId];
            try{
                Physics.SyncTransforms();
                EconomyChecks.Require(AtWorkbench(bag),"cannot reach bench");
                operation();
            }finally{
                placed.Remove(state.uid);world.pieces.Remove(state);
                bases.Remove(house.id);world.bases.Remove(house);
                obj.SetActive(false);Destroy(obj);
            }
        }
    }

    public sealed partial class PlayerInventory
    {
        internal string ProbeEconomy(RoadEconomy road){
            void Check(bool success,string what)=>EconomyChecks.Require(success,what);
            var before=data;
            var position=transform.position;
            var motor=GetComponent<MobilePlayerController>();
            var oldRotation=motor.VisualRoot.rotation;
            bool oldUI=MobilePlayerController.UIBlocked;
            try{
                data=new InventorySave();
                foreach(var recipe in Workshop.All)
                    Check(ItemCatalog.Get(recipe.id) && ItemCatalog.Get(recipe.first) && ItemCatalog.Get(recipe.second)
                        && recipe.amount>0 && recipe.extra>0,"ingredients "+recipe.id);
                foreach(var item in ItemCatalog.All.Where(d=>d.Kind==ItemKind.Weapon || d.Kind==ItemKind.Armor))
                    Check(Workshop.All.Count(r=>r.id==item.Id)==1,"coverage "+item.Id);
                int p=Array.FindIndex(Workshop.All,r=>r.id=="ppsh41");
                int a=Array.FindIndex(Workshop.All,r=>r.id=="ak47");
                int tier3=Array.FindIndex(Workshop.All,r=>r.id=="barret");
                TryAdd("parts",50);TryAdd("iron",100);TryAdd("scrap",200);
                Check(!Make(p) && !Make(tier3) && Count("iron")==100,"study prerequisite");
                ConstructionSystem.Instance.ProbeBench(this,()=>{
                    Check(!Study(a) && !Study(tier3),"tier bypass");
                    Check(Study(p) && !Study(p) && Count("scrap")==180,"single research payment");
                    Check(Make(p) && Count("ppsh41")==1 && Count("iron")==92 && Count("parts")==46,"craft weapon");
                    Check(Study(a) && Study(tier3) && !Make(tier3),"steel shortage");
                    var check=JsonUtility.FromJson<InventorySave>(PlayerPrefs.GetString(ProfileKey));
                    Check(check.blueprints.Count==3 && check.blueprints.Contains("ppsh41"),"saved research");
                });
                while(data.entries.Count<Capacity)Check(TryAdd("axe",1),"prepare full inventory");
                Check(!Make(p) && Count("iron")==92 && Count("parts")==46,"full inventory rollback");
                data=new InventorySave();
                for(int k=0;k<3;k++){
                    var obj=RoadModels.Drum(k,null);
                    obj.transform.position=position+Vector3.up*3;
                    var drum=obj.AddComponent<OilDrum>();
                    drum.Place(road,-100-k,k);
                    Check(drum.HP==(k==1?35:25),"drum durability");
                    drum.Hit(25);if(k==1){Check(drum.HP==10,"yellow second strike");drum.Hit(10);}
                    drum.Hit(50);
                    obj.SetActive(false);Destroy(obj);
                }
                Check(Count("scrap")==60 && Count("oil")>=5 && Count("oil")<=20,"barrel drops");
                Check(road.pumps.Count==12 && road.pumps.Count(s=>s.working)==4,"pump inventory");
                Check(road.fleet.Count>0,"truck parking");
                bool filled=false,moved=false;
                foreach(var car in road.fleet){
                    var tank=car.state;var fuel=tank.fuel;var heading=tank.heading;
                    var parked=car.root.position;var rot=car.root.rotation;
                    try{
                        int oil=Count("oil");
                        foreach(var pump in road.pumps){
                            if(!pump.working)Check(!RoadEconomy.Refill(this,pump,car),"dry dispenser");
                            else if(!filled && RoadEconomy.Refill(this,pump,car)){
                                Check(Count("oil")<oil && tank.fuel>fuel && tank.fuel<=100,"transfer");
                                filled=true;
                            }
                        }
                        if(!moved){
                            MobilePlayerController.UIBlocked=false;
                            road.Board(car);
                            var amount=tank.fuel;
                            for(int j=0;j<12;j++)road.Steer(car.root.forward,.045f);
                            moved=(car.root.position-parked).sqrMagnitude>.04f && tank.fuel<amount;
                            road.Leave(true);
                            Check(!RoadEconomy.Driving && GetComponent<CharacterController>().enabled,"dismount");
                        }
                    }finally{
                        RoadEconomy.ExitVehicle();
                        tank.fuel=fuel;tank.heading=heading;tank.point=parked;
                        car.root.SetPositionAndRotation(parked,rot);
                        Physics.SyncTransforms();
                    }
                }
                Check(filled,"parked truck in reach of working pump");
                Check(moved,"joystick drive and fuel burn");
                return $"Economy: {Workshop.All.Length} recipes, T1-3, bench, storage, 3 drums, 12 pumps, {road.fleet.Count} trucks, refuel and drive";
            }finally{
                RoadEconomy.ExitVehicle();
                MobilePlayerController.UIBlocked=oldUI;
                transform.position=position;motor.VisualRoot.rotation=oldRotation;
                Physics.SyncTransforms();
                data=before;Notify();CoastSession.Active?.Save();
            }
        }
    }
}
#endif
