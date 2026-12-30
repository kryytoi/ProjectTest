using UnityEngine;
namespace ProjectTest.Gameplay{
    internal static class ImpactSounds{
        static readonly AudioSource[] channels=new AudioSource[9];
        static int next;
        static void Play(Vector3 at,string label,float volume,float pitch){
            next=(next+1)%channels.Length;
            var src=channels[next];
            if(!src){
                src=channels[next]=new GameObject("Foley • impact").AddComponent<AudioSource>();
                src.playOnAwake=false;src.spatialBlend=.86f;src.minDistance=1.5f;src.maxDistance=23;
                src.rolloffMode=AudioRolloffMode.Logarithmic;src.dopplerLevel=0;
            }
            src.outputAudioMixerGroup=CoastAudio.Effects;
            src.transform.position=at;src.clip=Resources.Load<AudioClip>("Foley/"+label);
            src.pitch=pitch;src.volume=volume;src.Play();
        }
        public static void Door(Vector3 at,bool metal,bool open)=>Play(at,metal?(open?"Door2":"Door3"):(open?"Door0":"Door1"),.61f,open?.94f:.82f);
        public static void Step(Vector3 p)=>Play(p,Random.value<.5f?"Road1":"Soil0",.39f,Random.Range(.66f,.81f));
        public static void Hit(Vector3 p)=>Play(p,"Thump",.73f,Random.Range(.88f,1.08f));
        public static void Switch(Vector3 p)=>Play(p,"Bolt",.55f,.71f);
    }
}