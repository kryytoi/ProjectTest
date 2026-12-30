using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.Audio;

namespace ProjectTest.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class CoastAudio : MonoBehaviour
    {
        const int Channels=12;
        static CoastAudio current;
        static readonly string[] Buses={"Effects","Nature","Creature"};
        static readonly string[] Cues={"Cow","Horse","Hen","HenAlert","Lion","LionAlert","Zombie","ZombieAlert","Hoof0","Hoof1"};
        readonly AudioClip[] calls=new AudioClip[Cues.Length];
        readonly AudioSource[] voices=new AudioSource[Channels];
        readonly Transform[] owners=new Transform[Channels];
        readonly float[] last=new float[Cues.Length];
        readonly float[] levels={-1,-1,-1};
        readonly AudioMixerGroup[] groups=new AudioMixerGroup[3];
        readonly string[] keys=new string[3];
        readonly AudioSource[] beds=new AudioSource[4];
        readonly float[] targets=new float[4];
        readonly Collider[] near=new Collider[80];
        readonly string[] parameters={"EffectsLevel","NatureLevel","CreatureLevel"};
        AudioMixer mixer;
        AudioClip rifle,altRifle;
        bool alternate;
        MobilePlayerController motor;
        float sampleAt, lastShot=-1;
        int alternating;
        bool routed;
        public static bool MixerReady=>current && current.routed;

        internal static CoastAudio Bind(Transform player)
        {
            var field=player.GetComponent<CoastAudio>();
            if(!field)field=player.gameObject.AddComponent<CoastAudio>();
            if(current==field)return field;
            current=field;
            field.Init();
            return field;
        }
        public static AudioMixerGroup Effects=>current?current.groups[0]:null;
        public static AudioClip Clip(string name)=>Resources.Load<AudioClip>("Foley/World/"+name);

        void Init()
        {
            motor=GetComponent<MobilePlayerController>();
            mixer=Resources.Load<AudioMixer>("Foley/CoastMixer");
            routed=mixer!=null;
            for(int i=0;i<groups.Length;i++){
                keys[i]=GamePreferences.Prefix+parameters[i];
                if(!mixer)continue;
                var g=mixer.FindMatchingGroups(Buses[i]);
                if(g.Length==1)groups[i]=g[0];else routed=false;
            }
            for(int i=0;i<Cues.Length;i++){calls[i]=Clip(Cues[i]);last[i]=-10;}
            rifle=Resources.Load<AudioClip>("Foley/Rifle");
            altRifle=Resources.Load<AudioClip>("Foley/RifleAlt");
            for(int i=0;i<voices.Length;i++){
                var obj=new GameObject("World voice "+i);
                obj.transform.SetParent(transform,false);
                var s=voices[i]=obj.AddComponent<AudioSource>();
                s.playOnAwake=false;
                s.outputAudioMixerGroup=groups[2];
                s.spatialBlend=1;
                s.rolloffMode=AudioRolloffMode.Linear;
                s.dopplerLevel=0;
                s.minDistance=2.5f;
                s.priority=142;
            }
            for(int i=0;i<4;i++){
                var sound=beds[i]=gameObject.AddComponent<AudioSource>();
                sound.playOnAwake=false;
                sound.outputAudioMixerGroup=groups[1];
                sound.spatialBlend=0;
                sound.loop=true;
                sound.priority=200;
                sound.volume=0;
                sound.clip=i==0?Resources.Load<AudioClip>("GameMenu/Wind"):Clip(i==1?"Forest":i==2?"Water":"Gust");
            }
        }
        void Sample()
        {
            for(int i=0;i<3;i++){
                float level=Mathf.Clamp01(PlayerPrefs.GetFloat(keys[i],1));
                if(Mathf.Approximately(level,levels[i]))continue;
                levels[i]=level;
                if(!mixer || !mixer.SetFloat(parameters[i],level<.0001f?-80:20*Mathf.Log10(level)))routed=false;
            }
            var p=transform.position+Vector3.up*1.4f;
            float open=Physics.Raycast(p,Vector3.up,7,1<<CoastRules.ShellLayer,QueryTriggerInteraction.Ignore)?.18f:1;
            int count=Physics.OverlapSphereNonAlloc(p,20,near,1,QueryTriggerInteraction.Ignore);
            int trees=0;
            for(int i=0;i<count;i++)
                if(near[i] is CapsuleCollider && near[i].transform.parent && near[i].transform.parent.TryGetComponent<CoastResources>(out _))
                    trees++;
            float forest=Mathf.Clamp01(trees*.14f);
            float water=motor && motor.InWater?1:0;
            for(int i=0;i<8 && water<1;i++){
                Vector3 dir=Quaternion.Euler(0,45*i,0)*Vector3.forward;
                for(int j=1;j<=2;j++){
                    if(Physics.Raycast(p+Vector3.up*3+dir*(j*5),Vector3.down,out var surface,10,1<<4,QueryTriggerInteraction.Collide)){
                        // The ocean collider spans the entire island. Reject water under dry terrain.
                        if(!Physics.Raycast(surface.point+Vector3.up*9,Vector3.down,8.94f,CoastRules.FloorMask,QueryTriggerInteraction.Ignore))
                            water=Mathf.Max(water,j==1?.79f:.36f);
                        break;
                    }
                }
            }
            targets[0]=(.068f-.031f*forest)*open;
            targets[1]=forest*.099f*open;
            targets[2]=water*.158f*open;
            targets[3]=Mathf.InverseLerp(38,135,p.y)*.063f*open*(1-.65f*forest);
        }
        void Update()
        {
            if(Time.unscaledTime>=sampleAt){sampleAt=Time.unscaledTime+.36f;Sample();}
            for(int i=0;i<beds.Length;i++){
                var b=beds[i];if(!b || !b.clip)continue;
                float v=Time.timeScale>0?targets[i]:0f;
                b.volume=Mathf.MoveTowards(b.volume,v,Time.unscaledDeltaTime*.14f);
                if(b.volume>.0001f){if(!b.isPlaying)b.Play();}
                else if(b.isPlaying)b.Stop();
            }
            for(int i=0;i<Channels;i++){
                var s=voices[i];
                if(!s.isPlaying){owners[i]=null;continue;}
                // Keep a one-shot in world space if its target has despawned.
                if(owners[i])s.transform.position=owners[i].position+Vector3.up*.72f;
            }
        }
        int Free()
        {
            for(int i=0;i<Channels;i++)if(!voices[i].isPlaying)return i;
            return -1;
        }
        void Emit(int n,Transform owner,Vector3 p,AudioClip clip,float volume,float pitch,float range,int bus)
        {
            var src=voices[n];
            owners[n]=owner;
            src.transform.position=p;
            src.outputAudioMixerGroup=groups[bus];
            src.maxDistance=range;
            src.pitch=pitch;
            src.volume=volume;
            src.clip=clip;
            src.Play();
        }
        public static void Call(Transform animal,string kind,bool threat=false)
        {
            if(!current || !animal || Time.timeScale<=0)return;
            int cue=kind switch{
                "Cow"=>0,"Horse"=>1,"Hen"=>threat?3:2,
                "Lion" or "Lioness"=>threat?5:4,"Zombie"=>threat?7:6,_=>-1};
            if(cue<0)return;
            float range=kind=="Hen"?15:kind=="Zombie"?22:kind=="Lion"||kind=="Lioness"?47:30;
            current.Event(animal,cue,threat?.73f:.51f,kind=="Lioness"?1.13f:threat?1.06f:1,range,threat?.63f:1.1f);
        }
        public static void Hoof(Transform horse,bool running)
        {
            if(!current || !horse || Time.timeScale<=0)return;
            current.Event(horse,8+(current.alternating++&1),running?.48f:.32f,running?1.09f:.95f,22,.112f);
        }
        void Event(Transform animal,int cue,float gain,float pitch,float range,float cooldown)
        {
            if((animal.position-transform.position).sqrMagnitude>range*range ||
                Time.time-last[cue]<cooldown || !calls[cue])return;
            for(int i=0;i<Channels;i++){
                if(owners[i]!=animal || !voices[i].isPlaying)continue;
                if(cue<8 && voices[i].clip!=calls[8] && voices[i].clip!=calls[9])return;
                if(cue>=8 && voices[i].clip==calls[cue])return;
            }
            int n=Free();if(n<0)return;
            last[cue]=Time.time;
            Emit(n,animal,animal.position+Vector3.up*.72f,calls[cue],gain,pitch+(Mathf.Repeat(animal.position.x,1)-.5f)*.055f,range,2);
        }
        public static void Fire(Vector3 p)
        {
            if(!current || !current.rifle || Time.timeScale<=0 || Time.time-current.lastShot<.075f ||
                (current.transform.position-p).sqrMagnitude>78*78)return;
            int n=current.Free();if(n<0)return;
            current.lastShot=Time.time;
            current.alternate=!current.alternate;
            current.Emit(n,null,p,current.alternate?current.altRifle:current.rifle,.49f,.94f,78,0);
        }
        void OnDestroy(){if(current==this)current=null;}
    }
}
