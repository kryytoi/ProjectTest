using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace ProjectTest.Gameplay
{
    public static class CoastRules
    {
        public static bool Active => SceneManager.GetActiveScene().name=="Coast";
        public static bool TestMode { get; set; }
        public static Func<long> Clock;
        internal static long GuestOffset;
        public static long Now => Clock?.Invoke() ?? (DateTimeOffset.UtcNow.ToUnixTimeSeconds()+
            (ProjectTest.Menu.LanRoom.IsGuest?GuestOffset:0));
        static CoastConfig main, test;
        public static CoastConfig Config
        {
            get
            {
                ref var v = ref (TestMode ? ref test : ref main);
                if (!v) v = Resources.Load<CoastConfig>(TestMode?"Coast/TestBalance":"Coast/Balance");
                if (!v) v = ScriptableObject.CreateInstance<CoastConfig>();
                return v;
            }
        }
        public static string SaveFolder
        {
            get
            {
                string dir=Path.Combine(Application.persistentDataPath, TestMode?"CoastTest":"Coast");
#if COAST_LAN_QA
                if(TestMode)dir=Path.Combine(dir,"Pair",PairCheck.RunId);
#endif
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
        public static void Write(string file, object data)
        {
            if(ProjectTest.Menu.LanRoom.IsGuest)return;
            var path=Path.Combine(SaveFolder,file);
            File.WriteAllText(path+".new",JsonUtility.ToJson(data));
            if(File.Exists(path)) File.Replace(path+".new",path,path+".bak");
            else File.Move(path+".new",path);
        }
        public static T Read<T>(string file) where T:class,new()
        {
            if(ProjectTest.Menu.LanRoom.IsGuest)return new T();
            foreach(var ext in new[]{"",".bak"})
            {
                var path=Path.Combine(SaveFolder,file+ext);
                if(!File.Exists(path)) continue;
                try { var obj=JsonUtility.FromJson<T>(File.ReadAllText(path)); if(obj!=null)return obj; }
                catch(Exception ex){Debug.LogWarning("Coast save: "+ex.Message);}
            }
            return new T();
        }
        public static GameObject Model(string id)
        {
            var prefab=Resources.Load<GameObject>("Coast/Models/"+id);
            if(!prefab) return null;
            return UnityEngine.Object.Instantiate(prefab);
        }
        // Only the imported ground and built-in architecture are in this mask.
        public const int LandLayer=28, ShellLayer=29;
        public const int FloorMask=(1<<LandLayer)|(1<<ShellLayer);
        public static bool Ground(Vector3 pos,out Vector3 hit)
        {
            if(Physics.Raycast(pos+Vector3.up*2.15f,Vector3.down,out var info,12f,FloorMask,QueryTriggerInteraction.Ignore) ||
               Physics.Raycast(new Vector3(pos.x,560,pos.z),Vector3.down,out info,670,1<<LandLayer,QueryTriggerInteraction.Ignore))
            { hit=info.point; return true; }
            hit=pos; return false;
        }
        public static bool CanBuild(Vector3 pos)
        {
            if(!Active)return true;
            if(KanePort.Restricted(pos) || CoastLootSystem.IsRestricted(pos) || (CoastWorld.Instance && CoastWorld.Instance.OnRoad(pos)))return false;
            if(!Physics.Raycast(new Vector3(pos.x,560,pos.z),Vector3.down,out var ground,670,1<<LandLayer,QueryTriggerInteraction.Ignore))return false;
            return ground.point.y>.35f && !Physics.Raycast(new Vector3(pos.x,560,pos.z),Vector3.down,560-ground.point.y+.05f,1<<4,QueryTriggerInteraction.Collide);
        }
    }
}
