using ProjectTest.Mobile;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    // Read post-movement speed and contact state without changing the sampled skeleton.
    [DefaultExecutionOrder(310), DisallowMultipleComponent]
    public sealed class PlayerFoley : MonoBehaviour
    {
        enum Surface { Soil, Road, Boards, Slab, Plate, Sand, Wet }
        enum Cue { Soil0, Soil1, Road0, Road1, Boards0, Boards1, Slab0, Slab1, Plate0, Plate1,
            Sand0,Sand1,Wet0,Wet1,Swim0,Swim1,Crouch,
            Lift, Sweep, Timber, Ore, Eject, Insert, Bolt, SMG, Rifle, Buck, Soil2, Soil3, Road2, Road3, Boards2, Boards3, Slab2, Slab3, Plate2, Plate3, SMGAlt, RifleAlt, BuckAlt }
        readonly AudioClip[] clips = new AudioClip[(int)Cue.BuckAlt+1];
        readonly RaycastHit[] floorHits = new RaycastHit[12];
        MobilePlayerController motor;
        PlayerCombat combat;
        PlayerInventory bag;
        CharacterController capsule;
        AudioSource steps, gear, shots;
        Vector3 last;
        float travel, airTime, fallSpeed, lastStep;
        bool grounded, steppedLeft, ready, jumping;
        bool crouched, swimming;
        float stroke;
        int reloadPhase;
        uint noise = 7413;
        int stepCycle, shotCycle;

        void Start()
        {
            motor=GetComponent<MobilePlayerController>();
            capsule=GetComponent<CharacterController>();
            combat=GetComponent<PlayerCombat>();
            bag=GetComponent<PlayerInventory>();
            if(!capsule || !motor){enabled=false;return;}
            CoastAudio.Bind(transform);
            crouched=motor.IsCrouching;
            for(int j=0;j<clips.Length;j++){
                string path=(j>=(int)Cue.Sand0 && j<=(int)Cue.Crouch?"Foley/World/":"Foley/")+(Cue)j;
                clips[j]=Resources.Load<AudioClip>(path);
                if(!clips[j])Debug.LogWarning("Missing sound "+path,this);
            }
            steps=Voice(135);
            gear=Voice(112);
            shots=Voice(84);
            ready=true;
            ResetMovement();
        }

        AudioSource Voice(int priority)
        {
            var src=gameObject.AddComponent<AudioSource>();
            src.playOnAwake=false;
            src.outputAudioMixerGroup=CoastAudio.Effects;
            src.spatialBlend=0;
            src.priority=priority;
            return src;
        }

        void Play(AudioSource voice,Cue cue,float volume,float pitch=1)
        {
            if(!ready || !isActiveAndEnabled || !voice || !clips[(int)cue] || Time.timeScale<=0)return;
            // Keep the gameplay random stream (loot and combat) independent.
            noise=unchecked(noise*1664525u+1013904223u);
            voice.pitch=pitch*(.975f+(noise>>16)*(.05f/65535));
            if(voice==steps && voice.isPlaying)voice.Stop();
            voice.PlayOneShot(clips[(int)cue],volume);
        }
        public void Swing()=>Play(gear,Cue.Sweep,.26f);
        public void Impact(bool mining)=>Play(gear,mining?Cue.Ore:Cue.Timber,.71f);
        public void Shot(AmmoKind ammo)
        {
            bool alt=(++shotCycle&1)!=0;
            if(ammo==AmmoKind.NineMM)Play(shots,alt?Cue.SMGAlt:Cue.SMG,.57f);
            else if(ammo==AmmoKind.Gauge12)Play(shots,alt?Cue.BuckAlt:Cue.Buck,.82f);
            else Play(shots,alt?Cue.RifleAlt:Cue.Rifle,.67f);
        }

        void ReloadSounds()
        {
            if(!combat || !combat.Reloading || !bag || bag.Equipped==null){
                reloadPhase=0;return;
            }
            float duration=Mathf.Max(.1f,bag.Equipped.Definition.ReloadSeconds);
            float progress=1-combat.ReloadRemaining/duration;
            if(reloadPhase==0){Play(gear,Cue.Eject,.41f);reloadPhase=1;}
            if(reloadPhase==1 && progress>=.55f){Play(gear,Cue.Insert,.46f);reloadPhase=2;}
            if(reloadPhase==2 && progress>=.84f){Play(gear,Cue.Bolt,.48f);reloadPhase=3;}
        }

        Surface Ground(Vector3 p)
        {
            if(motor.InWater)return Surface.Wet;
            // Only cast on foot contacts. Include player-built floors on the
            // default layer, ignoring the character's own capsule and items.
            int n=Physics.RaycastNonAlloc(p+.41f*Vector3.up,Vector3.down,floorHits,.95f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float nearest=float.MaxValue;
            Collider floor=null;
            for(int j=0;j<n;j++){
                var hit=floorHits[j];
                if(hit.distance>=nearest || hit.normal.y<.38f || hit.collider.transform.IsChildOf(transform))continue;
                nearest=hit.distance;floor=hit.collider;
            }
            if(floor){
                var part=floor.GetComponentInParent<PlacedBuildPiece>();
                if(part && part.State!=null)
                    return part.State.grade<=1?Surface.Boards:part.State.grade==2?Surface.Slab:Surface.Plate;
                if(floor.gameObject.layer==CoastRules.ShellLayer){
                    var label=floor.name;
                    return label.Contains("Homestead") || label.Contains("Mirskoy") ? Surface.Boards : Surface.Slab;
                }
                if(floor is SphereCollider && floor.transform.GetComponentInParent<CoastResources>())return Surface.Slab;
            }
            if(CoastWorld.Instance && CoastWorld.Instance.OnRoad(p))return Surface.Road;
            return CoastWorld.Instance && p.y<2.65f?Surface.Sand:Surface.Soil;
        }

        void Step(float volume,float pitch)
        {
            steppedLeft=!steppedLeft;
            var surface=Ground(transform.position);
            int bank=(int)surface<5 && (++stepCycle&2)!=0 ? (int)Cue.Soil2 : 0;
            Play(steps,(Cue)(bank+(int)surface*2+(steppedLeft?1:0)),volume,pitch);
            lastStep=Time.time;
        }

        void ResetMovement()
        {
            last=transform.position;
            travel=airTime=fallSpeed=0;
            lastStep=Time.time-.2f;
            grounded=capsule && capsule.enabled && capsule.isGrounded;
            jumping=false;
        }
        void OnEnable(){if(ready)ResetMovement();}
        void OnDisable(){
            if(steps)steps.Stop();
            if(gear)gear.Stop();
            if(shots)shots.Stop();
            reloadPhase=0;
        }
        void OnDestroy(){
            if(steps)Destroy(steps);
            if(gear)Destroy(gear);
            if(shots)Destroy(shots);
        }

        void LateUpdate()
        {
            float dt=Time.deltaTime;
            if(!ready || !capsule || !motor)return;
            if(motor.IsDying || !capsule.enabled || !motor.enabled || motor.RideInput!=null){ResetMovement();return;}
            if(dt<=0)return;
            if(crouched!=motor.IsCrouching){
                crouched=motor.IsCrouching;
                if(!motor.InWater)Play(gear,Cue.Crouch,.23f,crouched?.9f:1.07f);
            }
            ReloadSounds();
            var delta=transform.position-last;
            last=transform.position;
            float distance=Mathf.Sqrt(delta.x*delta.x+delta.z*delta.z);
            if(distance>dt*8+.4f || Mathf.Abs(delta.y)>dt*42+.55f){ResetMovement();return;}
            float speed=distance/dt;
            if(motor.Swimming){
                stroke+=distance;
                if(!swimming || stroke>1.52f && Time.time-lastStep>.61f){
                    steppedLeft=!steppedLeft;
                    Play(steps,steppedLeft?Cue.Swim0:Cue.Swim1,swimming?.34f:.49f);
                    lastStep=Time.time;
                    stroke=0;
                }
                swimming=true;
                travel=airTime=fallSpeed=0;
                grounded=jumping=false;
                return;
            }
            swimming=false;
            bool down=capsule.isGrounded;
            if(!down){
                if(grounded){
                    jumping=delta.y/dt>2;
                    if(jumping){
                        Step(.32f,1.08f);
                        Play(gear,Cue.Lift,.19f);
                    }
                }
                airTime+=dt;
                fallSpeed=Mathf.Max(fallSpeed,-delta.y/dt);
                travel=0;
            }else{
                if(!grounded && airTime>.12f && (jumping || fallSpeed>3)){
                    float force=Mathf.Clamp01(fallSpeed/10);
                    Step(.35f+.31f*force,.83f);
                    Play(gear,Cue.Lift,.21f,.86f);
                }
                jumping=false;
                airTime=fallSpeed=0;
                if(speed<.16f)travel=0;
                else{
                    float running=Mathf.InverseLerp(1.6f,4.5f,speed);
                    float span=motor.IsCrouching?.69f:Mathf.Lerp(.82f,1.46f,running);
                    travel+=distance;
                    if(travel>=span && Time.time-lastStep>.16f){
                        travel%=span;
                        Step(motor.IsCrouching?.14f:Mathf.Lerp(.25f,.38f,running),.95f+.1f*running);
                    }
                }
            }
            grounded=down;
        }
    }
}
