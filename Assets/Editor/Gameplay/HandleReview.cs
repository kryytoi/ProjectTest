using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ProjectTest.Gameplay.Editor
{
    // Sample skin against the FBX cross-section including the raised grip wraps.
    // All lengths are in Unity metres. Only run from the editor review scene.
    internal sealed class HandleReview
    {
        readonly MeshFilter tool;
        readonly SkinnedMeshRenderer skin;
        readonly Mesh snapshot=new Mesh();
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<int> samples=new List<int>();
        readonly Transform[] wrist = new Transform[2], elbow=new Transform[2], middle=new Transform[2];
        readonly int[] hand;
        readonly string[] labels;
        readonly Dictionary<string,float> deepest=new();
        struct Slice
        {
            public float xmin,xmax,zmin,zmax;
            public void Include(Vector3 p) {
                xmin=Mathf.Min(xmin,p.x);xmax=Mathf.Max(xmax,p.x);
                zmin=Mathf.Min(zmin,p.z);zmax=Mathf.Max(zmax,p.z);
            }
        }
        readonly Slice[] rings=new Slice[400];
        public float Worst,MaxBend;
        public int Frames;
        public string Summary="";
        public HandleReview(MeshFilter filter,Transform root) {
            tool=filter;
            // The controller can also have an empty wardrobe component. Select
            // the imported skin by the actual weights, excluding tailored layers.
            int best=0;
            foreach(var candidate in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                if(!candidate.sharedMesh || !candidate.sharedMesh.isReadable) continue;
                var finger=candidate.bones.Select(b=>b && b.name.Contains("Hand") && !b.name.EndsWith("Hand")).ToArray();
                int score=candidate.sharedMesh.boneWeights.Count(w=>w.boneIndex0<finger.Length && finger[w.boneIndex0]);
                if(score>best){skin=candidate;best=score;}
            }
            if(!skin)throw new System.InvalidOperationException("No Mixamo skin with weighted fingers");
            var bones=skin.bones;
            int[] joint=new int[bones.Length];
            for(int i=0;i<bones.Length;i++){
                if(!bones[i])continue;
                string name=bones[i].name;
                int s=name.Contains("Left")?0:1;
                if(name.EndsWith("ForeArm"))elbow[s]=bones[i];
                if(name.EndsWith("Hand"))wrist[s]=bones[i];
                if(name.EndsWith("HandMiddle1"))middle[s]=bones[i];
                if(name.Contains("Hand") && !name.EndsWith("Hand"))joint[i]=s+1;
            }
            var weights=skin.sharedMesh.boneWeights;
            hand=new int[weights.Length];
            labels=new string[weights.Length];
            for(int i=0;i<weights.Length;i++){
                int side=joint[weights[i].boneIndex0];
                if(side==0)continue;
                samples.Add(i);hand[i]=side-1;
                labels[i]=bones[weights[i].boneIndex0].name.Split(':').Last().Replace("Hand","");
            }
            var mesh=tool.sharedMesh;
            using var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var points=new Unity.Collections.NativeArray<Vector3>(mesh.vertexCount,Unity.Collections.Allocator.Temp);
            data[0].GetVertices(points);
            // Intersect every edge against horizontal planes at 1 mm intervals.
            for(int sub=0;sub<mesh.subMeshCount;sub++){
                using var idx=new Unity.Collections.NativeArray<int>((int)mesh.GetIndexCount(sub),Unity.Collections.Allocator.Temp);
                data[0].GetIndices(idx,sub);
                for(int k=0;k<idx.Length;k++){
                    Vector3 a=points[idx[k]],b=points[idx[k%3==2?k-2:k+1]];
                    if(a.y>b.y)(a,b)=(b,a);
                    int lo=Mathf.Max(0,Mathf.CeilToInt(a.y*1000)),hi=Mathf.Min(399,Mathf.FloorToInt(b.y*1000));
                    for(int j=lo;j<=hi;j++)rings[j].Include(Vector3.Lerp(a,b,Mathf.InverseLerp(a.y,b.y,j*.001f)));
                }
            }
        }
        public void Sample(float phase,bool support){
            skin.BakeMesh(snapshot);
            snapshot.GetVertices(vertices);
            var m=tool.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix;
            float[] depth={0,0},angle={0,0};
            for(int i=support?0:1;i<2;i++){
                angle[i]=Vector3.Angle(wrist[i].position-elbow[i].position,middle[i].position-wrist[i].position);
                MaxBend=Mathf.Max(MaxBend,angle[i]);
            }
            foreach(int i in samples){
                int s=hand[i]; if(!support && s==0)continue;
                var p=m.MultiplyPoint3x4(vertices[i]);
                int j=Mathf.RoundToInt(p.y*1000);if(j<0 || j>=rings.Length)continue;
                var ring=rings[j];float a=(ring.xmax-ring.xmin)*.5f,b=(ring.zmax-ring.zmin)*.5f;
                if(a<.005f || b<.005f)continue;
                float u=(p.x-ring.xmin)/a-1,v=(p.z-ring.zmin)/b-1;
                float d=(1-Mathf.Sqrt(u*u+v*v))*Mathf.Min(a,b);
                if(!deepest.TryGetValue(labels[i],out var last)||d>last)deepest[labels[i]]=d;
                depth[s]=Mathf.Max(depth[s],d);
                Worst=Mathf.Max(Worst,d);
            }
            Frames++;
            Summary+=$"t={phase:F2} L/R mm {depth[0]*1000:F1}/{depth[1]*1000:F1} wrist {angle[0]:F0}/{angle[1]:F0}\n";
        }
        public void Finish(string id){
            Object.Destroy(snapshot);
            var mid=rings[231];var low=rings[94];
            System.IO.File.WriteAllText("Tools/Coast/Quarry/"+id+"-grip.txt",
                $"Finger samples {samples.Count} from {skin.name}, centres {low.xmin:F4} {low.xmax:F4} / {mid.xmin:F4} {mid.xmax:F4}\n"+Summary+
                string.Join(" ",deepest.OrderByDescending(p=>p.Value).Select(p=>$"{p.Key}={1000*p.Value:F1}")));
        }
    }
}
