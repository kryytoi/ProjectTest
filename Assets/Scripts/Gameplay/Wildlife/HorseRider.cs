using ProjectTest.Mobile;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    // The motor still reads camera-relative stick input. Only one body moves at a time.
    [DefaultExecutionOrder(245)]
    public sealed class HorseRider:MonoBehaviour
    {
        public WildAnimal Mount {get;private set;}
        MobilePlayerController motor;
        PlayerInventory bag;
        CharacterController capsule;
        public CapsuleCollider Body {get;private set;}
        WildAnimal candidate;
        public bool Riding=>Mount && motor && motor.RideInput!=null;
        void Awake(){
            motor=GetComponent<MobilePlayerController>();bag=GetComponent<PlayerInventory>();
            capsule=GetComponent<CharacterController>();
        }
        public string Prompt(){
            if(Riding)return "Спешиться";
            candidate=null;
            if(!CoastWildlife.Instance || motor.InWater || motor.IsAirborne || motor.IsCrouching)return null;
            candidate=CoastWildlife.Instance.NearestHorse(transform.position);
            if(!candidate)return null;
            return candidate.Saddled?"В седло":bag.Count("saddle")>0?"Оседлать":"Нужно седло";
        }
        public bool Use(){
            if(Riding){
                if(!Leave(false))GameplayHud.ShowToast("Рядом нет свободного места для спешивания");
                return true;
            }
            if(!candidate)return false;
            if(SharedCoast.Visiting){
                return SharedCoast.Request(new CoastRequest{op=candidate.Saddled?"ride":"saddle",index=candidate.NetworkId});
            }
            if(!candidate.Saddled){
                if(bag.Count("saddle")<1)GameplayHud.ShowToast("Седло можно изготовить в разделе «Поход»");
                else if(candidate.TrySaddle()){
                    bag.Consume("saddle",1);CoastSession.Active.Save();
                    GameplayHud.ShowToast("Лошадь приручена");
                }
            }else if(candidate.Seat && candidate.TryMount())Enter(candidate);
            return true;
        }
        internal void Enter(WildAnimal horse){
                Mount=horse;candidate=null;
                capsule.enabled=false;
                if(!Body){
                    var hit=new GameObject("Mounted torso"){layer=gameObject.layer};
                    hit.transform.SetParent(transform,false);
                    Body=hit.AddComponent<CapsuleCollider>();Body.radius=.242f;
                    Body.height=1.06f;Body.center=Vector3.up*1.27f;
                }
                Body.enabled=true;motor.MountRoot=Mount.transform;motor.RideInput=Steer;motor.RideJump=Jump;
                Follow();
        }
        void Jump(){
            if(!Riding || !Mount.Alive)return;
            if(SharedCoast.Visiting)SharedCoast.JumpMount();
            else Mount.TryJump();
        }
        void Steer(Vector3 direction,float dt){
            if(SharedCoast.Visiting)SharedCoast.SteerMount(direction);
            else if(Mount && Mount.Mounted)Mount.Ride(direction);
        }
        void Follow(){
            motor.FaceDirection(Mount.transform.forward);
            transform.position=Mount.Seat.position-Vector3.up*.82f;
        }
        void LateUpdate(){
            if(!Riding)return;
            if(Mount && Mount.Mounted && Mount.Alive)Follow();
            else Leave(true);
        }
        public bool Landing(out Vector3 point){
            point=transform.position;
            if(!Mount)return false;
            var t=Mount.transform;
            for(int i=0;i<12;i++){
                var side=Quaternion.Euler(0,30*(i/2),0)*t.right*(i%2==0?1:-1);
                var target=t.position+side*(1.28f+.12f*(i/2));
                if(!CoastRules.Ground(target,out var ground)||Mathf.Abs(ground.y-t.position.y)>.72f)continue;
                if(Physics.Linecast(t.position+Vector3.up,ground+Vector3.up,CoastRules.FloorMask,QueryTriggerInteraction.Ignore) ||
                   Physics.CheckCapsule(ground+Vector3.up*.39f,ground+Vector3.up*1.59f,.32f,~0,QueryTriggerInteraction.Ignore))continue;
                point=ground+Vector3.up*.095f;return true;
            }
            return false;
        }
        public bool Leave(bool forced){
            if(!Riding)return true;
            if(!forced && Mount.Airborne)return false;
            if(!Landing(out var p)&&!forced)return false;
            if(SharedCoast.Visiting)SharedCoast.ReleaseMount();
            if(Mount)Mount.Dismount();
            Mount=null;motor.RideInput=null;motor.RideJump=null;motor.MountRoot=null;if(Body)Body.enabled=false;
            transform.position=p;capsule.enabled=true;
            return true;
        }
    }
}
