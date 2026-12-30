using UnityEngine;
using ProjectTest.Mobile;
using System.Collections.Generic;
namespace ProjectTest.Gameplay
{
    public enum CoastRole {Guard,Sniper,Sharpshooter,Heavy,Loki,Worker,Medic,Veteran,Runner,Drone,Turret}

    [DefaultExecutionOrder(315)]
    public sealed partial class CoastTarget : MonoBehaviour
    {
        public CoastRole Role {get;private set;}
        public float HP {get;private set;}
        internal int Post=-1;
        internal void RestoreHealth(float hp)=>HP=Mathf.Clamp(hp,0,maximum);
        public bool Broken=>HP<=0;
        public bool Damaged=>HP>0 && HP<maximum;
        public bool Firing=>Time.time-lastShot<.22f;
        public bool ActiveGun=>Role==CoastRole.Turret && !Broken && front && front.Vitals.State.guardianReturn<=CoastRules.Now;
        CoastFront front;
        CharacterController motor;
        PlayerEquipmentView gear;
        Transform avatar,head,spine,left,right,spinner;
        Transform[] blades;
        Animation clips;
        Vector3 home,goal,move;
        public float MaxHealth=>maximum;
#if UNITY_EDITOR
        public float ReviewDamage=>power;
        public float ReviewFacingError=>head?Quaternion.Angle(neutralFacing,Quaternion.Inverse(transform.rotation)*head.rotation):0;
        public float ReviewHeadAngle=>head?Quaternion.Angle(restHead,head.localRotation):0;
#endif
        internal bool Reveal=>!Broken && ((melee && alerted) || Time.time-flinch<4 || (Role==CoastRole.Turret && Tracking && Damaged));
        float stepAt,lastSeen=-10;
        Vector3 lastPoint;
        int turn;
        float maximum,speed,range,power,next,think,roam,down,flinch=-10,lastShot=-10;
        int volley,slot;
        bool melee,sniper,alerted;
        Quaternion neutralFacing,rawHead,rawSpine,rawLeft,rawRight,restHead;
        bool posed;
        float lookYaw,lookPitch;
        // A legacy clip may omit unkeyed tracks. Never feed last frame's procedural
        // overlay back into those tracks, even across a pause, pool or clip transition.
        void Unpose()
        {
            if(!posed)return;
            posed=false;
            if(spine)spine.localRotation=rawSpine;
            if(head)head.localRotation=rawHead;
            if(!melee)return;
            if(left)left.localRotation=rawLeft;
            if(right)right.localRotation=rawRight;
        }
        void OnDisable()=>Unpose();
        internal Transform marker;
        internal Vector3 Origin=>Role==CoastRole.Turret?home:transform.position+Vector3.up*(motor?1.38f:0);
        public void Hit(float damage){
            if(Broken || damage<=0)return;
            if(SharedCoast.Visiting){SharedCoast.EnemyHit(Role==CoastRole.Turret?"gun":"npc",Role==CoastRole.Turret?slot:NetworkId,Origin);return;}
            HP=Mathf.Max(0,HP-damage);
            front.Remember(this);
            flinch=Time.time;think=0;
            if(melee){lastPoint=Focus.position;lastSeen=Time.time;if(Broken)SharedCoast.CreditKill();}
            if(Role==CoastRole.Turret){
                front.Vitals.State.sentryHp[slot]=HP;
                front.RefreshGuns();
                if(Broken)CoastSession.Active?.Save();
                GameplayEffects.Chips(home,Vector3.up,true);
                return;
            }
            if(!Broken)return;
            down=Time.time;
            if(motor)motor.enabled=false;
            else GetComponent<Collider>().enabled=false;
            if(Role==CoastRole.Guard)WorldPickup.Spawn("scrap",5,transform.position+Vector3.up*.24f);
            if(gear)gear.enabled=false;
            if(clips)clips.Stop();
            Destroy(gameObject,2.3f);
        }
        internal void Mount(CoastFront owner,int id,Vector3 centre){
            front=owner;slot=id;Role=CoastRole.Turret;home=centre;
            maximum=1000;HP=owner.Vitals.State.sentryHp[id];
            range=id%5>=3?48:36;power=id%5==0?15:id%5>=3?12:8;
            EquipSentry();
        }
        internal void StartLife(CoastFront owner,CoastRole role){
            front=owner;Role=role;home=goal=transform.position;
            next=Time.time+1.3f;think=Time.time+Random.value*.25f;
            int i=(int)role;
            melee=i>=5 && i<=8;if(melee)gameObject.AddComponent<WalkerBar>();sniper=i==1||i==2;
            maximum=new float[]{120,400,600,700,340,75,100,145,50,250}[i];
            // Fix HP at spawn, not every time an actor crosses a streaming boundary.
            if(role!=CoastRole.Drone && role!=CoastRole.Turret && CoastFront.AtAirfield(home))maximum*=.75f;
            HP=maximum;
            power=new float[]{6,32,75,5,8,9,14,22,5,7}[i];
            speed=new float[]{2.8f,0,0,1.55f,3,1.6f,2.15f,1.2f,5.3f,4}[i];
            range=new float[]{10,64,78,25,32,12,13,11,18,32}[i];
            if(role==CoastRole.Drone){
                gameObject.AddComponent<SphereCollider>().radius=.39f;
                blades=FieldKit.Drone(transform);return;
            }
            motor=gameObject.AddComponent<CharacterController>();
            motor.height=1.81f;motor.radius=.3f;motor.center=Vector3.up*.92f;motor.stepOffset=.3f;
            avatar=new GameObject("Uniform").transform;avatar.SetParent(transform,false);
            var model=owner.NewFighterBody(avatar);
            clips=model.GetComponent<Animation>();clips.cullingType=AnimationCullingType.AlwaysAnimate;clips.Sample();
            var tint=new Color32[]{new(95,107,72,255),new(106,98,71,255),new(68,86,101,255),new(81,74,66,255),
                new(28,29,39,255),new(131,89,52,255),new(149,158,142,255),new(71,79,61,255),new(105,55,43,255)}[i];
            model.GetComponent<MaleTextureClothing>().SetOutfit(tint,i==6?new Color(.21f,.37f,.38f):new Color(.13f,.15f,.16f),Color.gray*.28f);
            var rig=new Dictionary<string,Transform>();
            foreach(var bone in model.GetComponentsInChildren<Transform>())
                if(bone.name.Contains("mixamorig:"))rig[bone.name.Split(':')[1]]=bone;
            spine=rig["Spine2"];head=rig["Head"];left=rig["LeftArm"];right=rig["RightArm"];
            restHead=head.localRotation;
            neutralFacing=Quaternion.Inverse(transform.rotation)*head.rotation;
            var armor=new string[]{"iron","leather","steel","assault","assault",null,null,"iron",null}[i];
            if(armor!=null || !melee){
                gear=avatar.gameObject.AddComponent<PlayerEquipmentView>();
                gear.Guard(avatar,melee?null:new[]{"ak47","m700","barret","m4a1","arx"}[i],armor);
            }
            if(role==CoastRole.Heavy)avatar.localScale=new Vector3(1.19f,1.05f,1.16f);
            if(role==CoastRole.Runner)avatar.localScale=new Vector3(.87f,.95f,.88f);
            spinner=FieldKit.Uniform(role,head,spine,gear?gear.HeldWeapon:null);
        }
        void Update(){
            Unpose();
            if(!front)return;
            float time=Time.time,dt=Mathf.Min(.09f,Time.deltaTime);
            if(Broken){
                if(avatar){float t=Mathf.SmoothStep(0,1,(time-down)/.72f);avatar.localRotation=Quaternion.Euler(84*t,0,9*t);avatar.localPosition=Vector3.up*.18f*t;}
                else if(blades!=null){transform.position+=Vector3.down*dt*(time-down)*8;transform.Rotate(0,0,dt*210);}
                return;
            }
            if(Role==CoastRole.Turret){UpdateSentry(time,dt);return;}
            if(SharedCoast.Visiting){MoveReplica();return;}
            var difference=Focus.position-transform.position;
            difference.y=0;
            float distance=difference.magnitude;
            // A post on the far edge can be over 120 m away while the site is active.
            // ChangeSite owns unloading the roster. Only mobile reinforcements expire individually.
            if(Post<0 && distance>120){Destroy(gameObject);return;}
            if(time>=think){
                think=time+(distance>35?.32f:.13f);
                bool alert=distance<range && Mathf.Abs(FocusEye.y-Origin.y)<4 && front.Clear(Origin) &&
                    (!melee || alerted || distance<4 || time-lastSeen<3 || Vector3.Dot(transform.forward,difference.normalized)>-.17f);
                if(melee && alert && !alerted)CoastAudio.Call(transform,"Zombie",false);
                alerted=alert;
                if(alert){goal=lastPoint=Focus.position;lastSeen=time;}
                else if(melee && time-lastSeen<3)goal=lastPoint;
                else if(time>roam){
                    roam=time+Random.Range(3f,7f);
                    var r=Random.insideUnitCircle*(melee?7:3);
                    goal=home+new Vector3(r.x,0,r.y);
                }
                Vector3 heading=goal-transform.position;heading.y=0;
                bool approach=heading.magnitude>(alert?(melee?1.24f:range*.48f):1);
                move=approach?heading.normalized*speed*(alert?1:.42f):Vector3.zero;
                if(alert && time>next && Vector3.Dot(transform.forward,difference.normalized)>.74f){
                    if(melee){
                        if(distance<1.8f && Mathf.Abs(Origin.y-FocusEye.y)<1.2f){
                            CoastAudio.Call(transform,"Zombie",true);
                            SharedCoast.Hurt(Focus,front.Vitals,power,ArmorSlot.Chestplate,transform.position);lastShot=time;next=time+1.25f;
                        }
                    }else{
                        var start=gear?gear.MuzzlePosition:Origin+transform.forward*.48f;
                        if(gear)gear.Recoil();
                        front.Fire(start,power,sniper?(Role==CoastRole.Sniper?.21f:.025f):.14f);
                        lastShot=time;
                        int length=sniper?1:Role==CoastRole.Guard?5:Role==CoastRole.Heavy?16:8;
                        if(++volley>=length){volley=0;next=time+(sniper?3:Role==CoastRole.Guard?2:1.45f);}
                        else next=time+.105f;
                    }
                }
                if(melee && move.sqrMagnitude>.01f){
                    Vector3 direction=move.normalized;
                    bool Clear(Vector3 v)=>!Physics.SphereCast(transform.position+Vector3.up*.78f,.32f,v,out _,1.04f,CoastRules.FloorMask,QueryTriggerInteraction.Ignore)
                      && Physics.Raycast(transform.position+v*1.1f+Vector3.up*.9f,Vector3.down,2,CoastRules.FloorMask,QueryTriggerInteraction.Ignore);
                    if(!Clear(direction)){
                        if(turn==0)turn=Post%2==0?1:-1;
                        float walk=move.magnitude;move=Vector3.zero;
                        for(int i=1;i<=4;i++){
                            Vector3 candidate=Quaternion.Euler(0,turn*i*33,0)*direction;
                            if(Clear(candidate)){move=candidate*walk;break;}
                        }
                        if(move==Vector3.zero){turn=-turn;roam=0;}
                    }else turn=0;
                }
                if(clips)PlayerIdleAnimation.ApplyStride(clips,move.magnitude,3,false);
            }
            if(melee && time>=stepAt && motor.velocity.sqrMagnitude>.24f && distance<18){
                ImpactSounds.Step(transform.position);stepAt=time+Mathf.Clamp(.65f/speed,.24f,.64f);
            }
            var facing=melee && move.sqrMagnitude>.01f?move:goal-transform.position;
            if(melee && !alerted && move.sqrMagnitude<.01f)facing=Vector3.zero;facing.y=0;
            if(facing.sqrMagnitude>.03f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(facing),dt*185);
            if(blades!=null){
                foreach(var disk in blades)disk.Rotate(0,dt*1440,0);
                var step=(move+Vector3.up*Mathf.Clamp(FocusEye.y+1.25f+.32f*Mathf.Sin(time*2)-transform.position.y,-2,2))*dt;
                if(!Physics.SphereCast(transform.position,.35f,step.normalized,out _,step.magnitude+.08f,CoastRules.FloorMask))transform.position+=step;
            }else{
                if(!sniper)motor.Move((move-Vector3.up*3)*dt);
                if(gear)gear.npcPitch=-Mathf.Clamp(Mathf.Atan2(FocusEye.y-Origin.y,distance)*Mathf.Rad2Deg,-38,38);
                if(spinner && time-lastShot<.35f)spinner.Rotate(0,0,dt*940);
            }
        }
        void LateUpdate(){
            if(!avatar || Broken)return;
            Unpose();
            rawSpine=spine.localRotation;
            posed=true;
            var t=Time.time;
            float pulse=Mathf.Sin(Mathf.Clamp01((t-flinch)/.27f)*Mathf.PI);
            float swipe=Mathf.Sin(Mathf.Clamp01((t-lastShot)/.57f)*Mathf.PI);
            spine.rotation=Quaternion.AngleAxis((melee?19+swipe*12:0)-pulse*14,transform.right)*spine.rotation;
            rawHead=head.localRotation;
            // Keep the head reference in actor space. Spine sway and animation
            // transitions must not feed back into the neck or its next sample.
            Vector3 watch=transform.InverseTransformDirection(FocusEye-(transform.position+Vector3.up*1.6f));
            float targetYaw=alerted?Mathf.Clamp(Mathf.Atan2(watch.x,Mathf.Max(.3f,watch.z))*Mathf.Rad2Deg,-14,14):0;
            float targetPitch=alerted?Mathf.Clamp(-Mathf.Atan2(watch.y,Mathf.Max(1f,new Vector2(watch.x,watch.z).magnitude))*Mathf.Rad2Deg,-7,7):0;
            float smoothing=1-Mathf.Exp(-Time.deltaTime*6);
            lookYaw=Mathf.Lerp(lookYaw,targetYaw,smoothing);
            lookPitch=Mathf.Lerp(lookPitch,targetPitch,smoothing);
            head.rotation=transform.rotation*Quaternion.Euler(lookPitch+(melee?5+swipe*3:0)-pulse*5,lookYaw,0)*neutralFacing;
            if(!melee)return;
            rawLeft=left.localRotation; rawRight=right.localRotation;
            void Reach(Transform arm,float phase){
                var v=transform.forward+transform.up*(-.48f+.35f*Mathf.Sin(t*4+phase)+swipe*.63f)+transform.right*.19f*phase;
                var fore=arm.GetChild(0);
                arm.rotation=Quaternion.FromToRotation(fore.position-arm.position,v)*arm.rotation;
            }
            Reach(left,-1);Reach(right,1);
        }
    }
}
