using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    public sealed partial class CoastFront
    {
        // A post is identified by its map cell and slot. The two streaming
        // circles share posts, even when the players change places.
        readonly List<CoastTarget> infected=new();
        readonly HashSet<int> occupied=new();
        readonly Dictionary<int,float> recentlyCleared=new();
        readonly List<int> expired=new();
        static readonly Vector2[] clusters={
            new(1351,-227),new(1183,791),new(602,25),new(147,682),new(1134,203),
            new(-833,-18),new(-1468,504),new(164,-290),new(-1230,-465),new(78,-822),
            new(-535,619),new(939,-141),new(-95,157),new(-1265,397),new(-376,664),
            new(1504,355),new(371,374),new(-882,-52),new(1109,784),new(1251,784)
        };
        bool otherTurn;
        float nextPatrol;
        public int RoamingCount=>infected.Count;
        void Populate(float now)
        {
            if(now<nextPatrol)return;
            nextPatrol=now+.34f;
            expired.Clear();
            foreach(var pair in recentlyCleared)if(pair.Value<=now)expired.Add(pair.Key);
            foreach(int key in expired)recentlyCleared.Remove(key);
            int localCount=0,remoteCount=0;
            var remote=SharedCoast.Other;
            for(int i=infected.Count-1;i>=0;i--){
                var unit=infected[i];
                if(!unit){infected.RemoveAt(i);continue;}
                bool local=(unit.transform.position-Player.position).sqrMagnitude<114*114;
                bool guest=remote && (unit.transform.position-remote.position).sqrMagnitude<114*114;
                if(unit.Broken || (!local && !guest)){
                    occupied.Remove(unit.Post);
                    if(unit.Broken)recentlyCleared[unit.Post]=now+150;
                    else Destroy(unit.gameObject);
                    infected.RemoveAt(i);
                    continue;
                }
                if(local)localCount++;
                if(guest)remoteCount++;
            }
            otherTurn=!otherTurn;
            bool partner=remote && otherTurn;
            Transform focus=partner?remote:Player;
            Vector2 point=new(focus.position.x,focus.position.z);
            int count=partner?remoteCount:localCount;
            int group=-1;float best=105*105;
            for(int k=0;k<clusters.Length;k++){
                float sq=(clusters[k]-point).sqrMagnitude;
                if(sq<best){best=sq;group=k;}
            }
            if(count>=(group>=0?10:5) || infected.Count>=(remote?18:10))return;
            // Keep the interior boss encounter clear of unrelated spawns.
            if((focus.position-centre).sqrMagnitude<40*40)return;
            if(group>=0){
                for(int n=0;n<18;n++){
                    float a=2.39996f*n+group;
                    var seed=clusters[group]+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*(19+2.56f*n);
                    if(SpawnWalker(1000+group*32+n,seed,point))return;
                }
            }
            // Sparse posts away from the named sites, including roads and woodland.
            int x=Mathf.RoundToInt(point.x/46),z=Mathf.RoundToInt(point.y/46);
            for(int dx=-2;dx<=2;dx++)for(int dz=-2;dz<=2;dz++){
                int key=100000+(x+dx+256)*512+z+dz+256;
                var seed=new Vector2((x+dx)*46+13*Mathf.Sin(key*.32f),(z+dz)*46+13*Mathf.Cos(key*.57f));
                if(SpawnWalker(key,seed,point))return;
            }
        }
        bool SpawnWalker(int key,Vector2 seed,Vector2 focus)
        {
            float d=(seed-focus).sqrMagnitude;
            if(d<18*18 || d>86*86 || occupied.Contains(key) || recentlyCleared.ContainsKey(key))return false;
            var anchor=new Vector3(seed.x,0,seed.y);
            if(!CoastWildlife.Surface(anchor,out var hit))return false;
            var p=hit.point+Vector3.up*.055f;
            if((SharedCoast.Nearer(p,Player).position-p).sqrMagnitude<18*18 ||
               (p-CoastWorld.Spawn).sqrMagnitude<32*32 || (p-centre).sqrMagnitude<35*35 ||
               KanePort.Restricted(p) || Physics.CheckCapsule(p+Vector3.up*.36f,p+Vector3.up*1.52f,.34f,~0,QueryTriggerInteraction.Ignore))return false;
            var cam=Camera.main;
            if(cam){
                var uv=cam.WorldToViewportPoint(p+Vector3.up);
                if(uv.z>0 && uv.z<56 && uv.x>-.06f && uv.x<1.06f && uv.y>0 && uv.y<1 &&
                    !Physics.Linecast(cam.transform.position,p+Vector3.up,CoastRules.FloorMask,QueryTriggerInteraction.Ignore))return false;
            }
            var role=(CoastRole)(5+key%4);
            var walker=Deploy(role,p);
            live.Remove(walker);infected.Add(walker);
            occupied.Add(key);walker.Post=key;
            if(posts.TryGetValue((key,role),out var prior) && prior.hp>0 && prior.reset>Time.time)
                walker.RestoreHealth(prior.hp);
            return true;
        }
    }
}
