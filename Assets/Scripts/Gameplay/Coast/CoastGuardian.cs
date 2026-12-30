using UnityEngine;
namespace ProjectTest.Gameplay
{
    // Keep the component type so existing hit detection and saved respawn clocks still work.
    public sealed partial class CoastGuardian : MonoBehaviour
    {
        static readonly Vector3 Station=new(-864,29.73f,88.694f);
        PlayerInventory bag;
        CharacterController playerCollider,actor;
        CoastVitals vitals;
        GameObject body;
        ScorpionMotion motion;
        float scan,fire,death=-100,melee=-1,shield;
        int shots,previous=-1;
        public float Shield=>shield;
        internal CoastFront front;
        public bool Healing=>motion && motion.Healing;
        public void Bind(PlayerInventory p,CoastVitals v){
            bag=p;vitals=v;transform.position=Station;playerCollider=p.GetComponent<CharacterController>();
            if(!v.State.scorpionVersion){v.State.scorpionVersion=true;v.State.guardianHealth=15000;}
        }
        void Spawn(){
            if(!actor){
                actor=gameObject.AddComponent<CharacterController>();actor.radius=.32f;actor.height=1.84f;
                actor.center=Vector3.up*.92f;actor.stepOffset=.27f;
                body=new GameObject("Scorpion");body.transform.SetParent(transform,false);
                motion=body.AddComponent<ScorpionMotion>();motion.Build();
            }
            if(vitals.State.guardianHealth<=0){
                vitals.State.guardianHealth=15000;vitals.State.healed=false;shield=0;
            }
            if(CoastRules.Ground(Station,out var surface))transform.position=surface+Vector3.up*.03f;
            actor.enabled=true;body.SetActive(true);motion.Rise();fire=Time.time+1;previous=-1;
        }
        void Update(){
            if(!bag || SharedCoast.Visiting)return;
            var focus=SharedCoast.Nearer(transform.position,bag.transform);
            var state=vitals.State;
            float t=Time.time;
            if(state.installedCrystals!=4 || state.guardianReturn>CoastRules.Now || (SharedCoast.Nearer(Station,bag.transform).position-Station).sqrMagnitude>95*95){
                if(body && body.activeSelf && t-death>1.3f){
                    actor.enabled=false;body.SetActive(false);vitals.BossLabel("");
                }
                return;
            }
            if(!body || !body.activeSelf)Spawn();
            Collider target=focus==bag.transform?playerCollider:focus.GetComponent<Collider>();
            if(!target || !target.enabled){
                var rider=bag.GetComponent<HorseRider>();
                if(!rider || !rider.Body || !rider.Body.enabled)return;
                target=rider.Body;
            }
            Vector3 delta=focus.position-transform.position;delta.y=0;
            float d=delta.magnitude;
            motion.Target=target.bounds.center;
            if(d>.15f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),Time.deltaTime*240);
            if(motion.Healing){
                state.guardianHealth=Mathf.Min(9000,state.guardianHealth+500*Time.deltaTime);
                if(state.guardianHealth>=9000){motion.Healing=false;shield=0;fire=t+.65f;}
            }
            motion.Protected=shield>0;
            float speed=d>28 || d<2 || motion.Healing?0:d>9?4.1f:1.75f;
            var prior=transform.position;
            actor.Move((transform.forward*speed-Vector3.up*3)*Mathf.Min(.08f,Time.deltaTime));
            var moved=transform.position-prior;moved.y=0;
            motion.Stride(moved.magnitude/Mathf.Max(.001f,Time.deltaTime));
            if(d>32){if(previous!=-1)vitals.BossLabel("");previous=-1;motion.Aiming=false;return;}
            int hp=Mathf.CeilToInt(state.guardianHealth);
            if((bag.transform.position-transform.position).sqrMagnitude>38*38){if(previous!=-1)vitals.BossLabel("");previous=-1;}
            else if(previous!=hp){
                vitals.BossHealth("СКОРПИОН",hp,15,Mathf.CeilToInt(shield));
                previous=hp;
            }
            if(t<scan)return;
            scan=t+.08f;
            var muzzle=motion.Muzzle+transform.forward*.09f;
            var bounds=target.bounds;
            bool clear=!Physics.Linecast(muzzle,bounds.center,out var obstruction,~0,QueryTriggerInteraction.Ignore) ||
                obstruction.transform.IsChildOf(focus) || obstruction.transform.IsChildOf(transform);
            motion.Aiming=clear && d>2 && d<24 && !motion.Healing;
            if(melee>0 && t>=melee){
                melee=-1;
                if(clear && d<2.45f && !motion.Healing)SharedCoast.Hurt(focus,vitals,30,ArmorSlot.Chestplate,transform.position);
            }
            if(!clear || motion.Healing || t<fire)return;
            if(d<=2){motion.Drill();attackCode++;lastMove=1;melee=t+.3f;fire=t+1.6f;}
            else if(motion.Aiming){
                if(++shots==5){shots=0;motion.Charge();attackCode++;lastMove=2;fire=t+1.6f;return;}
                motion.Shoot();attackCode++;lastMove=3;Shoot(muzzle,bounds);fire=t+2.35f;
            }
        }
        void Shoot(Vector3 muzzle, Bounds bounds)
        {
            var aim = bounds.center;
            aim.y = Mathf.Lerp(bounds.min.y, bounds.max.y, Random.Range(.17f, .96f));
            var direction = aim - muzzle;
            var spread = Random.insideUnitCircle * (.04f + direction.magnitude * .011f);
            aim += body.transform.right * spread.x + Vector3.up * spread.y;
            direction = (aim - muzzle).normalized;

            // Resolve the shot separately from the visibility check: spread can hit cover or miss.
            const float range = 40f;
            bool hit = Physics.Raycast(muzzle, direction, out var impact, range, ~0, QueryTriggerInteraction.Ignore);
            CoastAudio.Fire(muzzle);
            GameplayEffects.Tracer(muzzle, hit ? impact.point : muzzle + direction * range);
            if (!hit || !SharedCoast.HitPlayer(impact.collider.transform,bag.transform)) return;
            float height = Mathf.InverseLerp(bounds.min.y, bounds.max.y, impact.point.y);
            var zone = height >= .82f ? ArmorSlot.Helmet : height >= .45f ? ArmorSlot.Chestplate : ArmorSlot.LegArmor;
            SharedCoast.Hurt(impact.collider.transform,vitals,19.5f,zone,muzzle);
        }
        public void Hit(float amount){
            if(SharedCoast.Visiting){SharedCoast.EnemyHit("boss",0,transform.position+Vector3.up);return;}
            var s=vitals.State;
            if(!body || !body.activeSelf || amount<=0 || s.guardianHealth<=0)return;
            motion.Hurt();previous=-1;
            var blocked=Mathf.Min(shield,amount);shield-=blocked;
            if(motion.Healing && front)front.RequestGuard();
            s.guardianHealth=Mathf.Max(0,s.guardianHealth-(amount-blocked));
            if(!s.healed && s.guardianHealth<=7000 && s.guardianHealth>0){
                motion.Healing=true;s.healed=true;shield=1000;
            }
            if(s.guardianHealth>0)return;
            death=Time.time;melee=-1;actor.enabled=false;motion.Fall();
            s.guardianReturn=CoastRules.Now+CoastRules.Config.bossSeconds;
            vitals.BossLabel("");
            GetComponentInParent<VictoryLoot>().Drop(transform.position,false);
            GetComponentInParent<CoastSession>().Save();
        }
    }
}
