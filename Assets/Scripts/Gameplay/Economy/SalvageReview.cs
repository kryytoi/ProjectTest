#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    public sealed partial class RoadEconomy
    {
        public struct Viewpoint
        {
            public string kind;
            public Vector3 point,half;
            public Quaternion rotation;
            public MeshRenderer renderer;
        }
        public string SurveyReview(out int failed)
        {
            failed=0;
            var ids=new HashSet<int>();
            var counts=new int[4];
            var groups=new Dictionary<int,List<Vector3>>();
            foreach(var s in sites){
                if(!ids.Add(s.id)||CoastWorld.Instance.OnRoad(s.position))failed++;
                int baseId=s.id>=20000?20000+(s.id-20000)/500*500:s.id>=11000?11000:s.id>=10000?10000:0;
                int group=s.id-(s.id-baseId)%3;
                if(!groups.TryGetValue(group,out var near))groups.Add(group,near=new());
                near.Add(s.position);
            }
            foreach(var pair in groups){
                var p=pair.Value;
                if(p.Count==3 && Mathf.Abs(Vector3.Cross(p[1]-p[0],p[2]-p[0]).y)<.4f)failed++;
                counts[Mathf.Min(3,p.Count)]++;
            }
            foreach(var site in yard){
                var step=site.orientation;
                for(int x=-2;x<=2;x++)for(int z=-4;z<=4;z++){
                    var p=site.point+step*new Vector3(x*site.half.x*.5f,0,z*site.half.z*.25f);
                    if(CoastWorld.Instance.OnRoad(p))failed++;
                }
            }
            foreach(var k in new HashSet<string>(catalogue))if(yard.All(t=>t.kind!=k))failed++;
            if(counts[1]==0 || counts[2]==0 || counts[3]==0 || sites.Count<150)failed++;
            return string.Join(" / ",yard.GroupBy(t=>t.kind).Select(t=>t.Key+" "+t.Count()))+
                " / "+sites.Count+" oil drums in "+counts[1]+" singles, "+counts[2]+" pairs, "+counts[3]+" irregular triples, invalid "+failed;
        }
        public Viewpoint InspectSite(string name,bool travel){
            var site=yard.Where(s=>s.kind==name && s.allowed).OrderBy(s=>(s.point-CoastWorld.Spawn).sqrMagnitude).FirstOrDefault();
            if(site==null)return default;
            if(travel){
                var eye=site.point+site.orientation*new Vector3(-5,0,-6);
                CoastWorld.Instance.Teleport(eye);
                Stream();Physics.SyncTransforms();
            }
            return new Viewpoint{kind=name,point=site.point,half=site.half,rotation=site.orientation,renderer=site.renderer};
        }
        public bool InspectLod(string name){
            if(name=="Wreck")return true;
            return steelwork.TryGetValue(name,out var high) && steelwork.TryGetValue(name+"_L",out var low)
                && high.GetIndexCount(0)>low.GetIndexCount(0) && low.GetIndexCount(0)>0;
        }
    }
}
#endif