using System;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    [Serializable]internal sealed class Traffic
    {
        public RoadSave ledger;
        public int local=-1,guest=-1;
        public float speed;
    }

    public sealed partial class RoadEconomy
    {
        Car remoteCar;
        int occupied=-1;
        Vector3 input;
        float inputTime,remoteSpeed;
        internal bool HasGuestDriver=>remoteCar!=null;
        internal void DriveInput(Vector3 steering){
            input=Vector3.ClampMagnitude(steering,1);inputTime=Time.unscaledTime;
        }
        internal void ReleaseDriver(){remoteCar=null;remoteSpeed=0;input=Vector3.zero;}
        internal Traffic Snapshot()=>new Traffic{
            ledger=bag.Road,local=driver?.state.id??-1,guest=remoteCar?.state.id??-1,speed=remoteSpeed
        };
        internal void ApplyTraffic(Traffic data){
            occupied=data.local;
            foreach(var next in data.ledger.parking){
                var c=fleet.Find(x=>x.state.id==next.id);
                if(c==null){
                    bag.Road.parking.Add(next);
                    Park(next.id,next.point,Vector3.forward,Vector3.right);
                    continue;
                }
                c.state.fuel=next.fuel;c.state.point=next.point;c.state.heading=next.heading;
                if((c.root.position-next.point).sqrMagnitude>5 || c!=driver && occupied!=c.state.id)
                    c.root.SetPositionAndRotation(next.point,Quaternion.Euler(0,next.heading,0));
            }
            if(driver!=null)speed=data.speed;
            damage.Clear();
            bag.Road.drums=data.ledger.drums;
            foreach(var d in data.ledger.drums)damage[d.id]=d;
            foreach(var s in sites)if(s.drum)s.drum.SyncHitPoints(Durability(s.id,s.drum.Maximum));
        }
        void UpdateVisit()
        {
            if(SharedCoast.Visiting){
                float t=1-Mathf.Exp(-Time.deltaTime*23);
                foreach(var c in fleet){
                    if(c!=driver && c.state.id!=occupied)continue;
                    float distance=Vector3.Distance(c.root.position,c.state.point)*t;
                    c.root.SetPositionAndRotation(Vector3.Lerp(c.root.position,c.state.point,t),
                        Quaternion.Slerp(c.root.rotation,Quaternion.Euler(0,c.state.heading,0),t));
                    if(distance>.001f)foreach(Transform wheel in c.root)
                        if(wheel.name=="All terrain tyre")wheel.Rotate(Vector3.right,distance*126);
                }
                if(driver!=null)Follow();
                return;
            }
            if(remoteCar!=null)DriveCar(remoteCar,ref remoteSpeed,Time.unscaledTime-inputTime<.35f?input:Vector3.zero,Time.deltaTime,true);
        }
        internal void EnterVisitor(int id){
            var car=fleet.Find(c=>c.state.id==id);
            if(car!=null && driver==null)Board(car);
        }
        internal bool GuestDrive(CoastRequest req,Vector3 guest,PlayerInventory payer,LinkReceipt answer)
        {
            var c=fleet.Find(x=>x.state.id==req.index);
            if(c==null || c==driver || remoteCar!=null)return false;
            if(req.op=="refill"){
                if(req.slot<0 || req.slot>=pumps.Count || (pumps[req.slot].point-guest).sqrMagnitude>12)return false;
                if(!Refill(payer,pumps[req.slot],c)){answer.message="Проверь бак и запас нефти";return false;}
                return true;
            }
            Vector3 eye=guest+Vector3.up*1.1f;
            if((c.hull.ClosestPoint(eye)-eye).sqrMagnitude>6.25f)return false;
            remoteCar=c;answer.truck=c.state.id;
            return true;
        }
        internal void SharedDrum(int id,Vector3 guest,float reach,float amount)
        {
            foreach(var s in sites){
                if(s.id!=id || (s.position-guest).sqrMagnitude>reach*reach)continue;
                float before=Durability(s.id,s.kind==1?35:25);
                if(before<=0)return;
                float hp=Mathf.Max(0,before-amount);
                Damage(id,hp);
                if(s.drum)s.drum.SyncHitPoints(hp);
                GameplayEffects.Chips(s.position+Vector3.up*.55f,Vector3.up,true);
                if(hp==0){
                    WorldPickup.Spawn(s.kind==2?"oil":"scrap",OilDrum.Quantity(s.kind),s.position+Vector3.up*.33f);
                    CoastSession.Active.Save();
                }
                return;
            }
        }
    }
}
