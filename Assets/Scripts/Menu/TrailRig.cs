using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace ProjectTest.Menu
{
    /// <summary>
    /// The Idle export is a 1787.79 mm T-pose, even when the Animation is already playing.
    /// Work in that bind space, never in world coordinates. Compose with the body's actual
    /// (possibly calibrated) inverse binds so the skin and clothing follow the same deformation.
    /// </summary>
    internal sealed class TrailRig
    {
        internal readonly Transform[] Bones;
        internal readonly Matrix4x4[] Binds;
        internal readonly Vector3[] Samples;
        private readonly BoneWeight[] weights;
        private readonly Dictionary<string,int> indices = new();
        private readonly Dictionary<Vector3Int,List<int>> cells = new();
        private readonly bool leftIsNegative;
        private readonly float[] blend;
        private readonly int[] used = new int[12];
        private const float Cell = 72;

        internal static TrailRig From(Renderer[] renderers)
        {
            SkinnedMeshRenderer body = null;
            foreach (Renderer r in renderers)
                if (r is SkinnedMeshRenderer skin && skin.sharedMesh && skin.sharedMesh.isReadable &&
                    (!body || body.sharedMesh.vertexCount < skin.sharedMesh.vertexCount)) body = skin;
            if (!body || body.sharedMesh.vertexCount < 1000) return null;
            Mesh mesh = body.sharedMesh;
            Transform[] bones = body.bones;
            BoneWeight[] weights = mesh.boneWeights;
            if (bones.Length != mesh.bindposeCount || weights.Length != mesh.vertexCount) return null;
            var rig = new TrailRig(mesh,bones,weights);
            return rig.indices.ContainsKey("Head") && rig.indices.ContainsKey("Spine2") &&
                rig.indices.ContainsKey("RightFoot") && rig.indices.ContainsKey("LeftFoot") ? rig : null;
        }

        private TrailRig(Mesh mesh, Transform[] bones, BoneWeight[] skin)
        {
            Bones = bones;
            weights = skin;
            blend = new float[bones.Length];
            for (int i=0; i<bones.Length; i++)
                if (bones[i]) indices[bones[i].name.Replace("mixamorig:","")] = i;
            Samples = mesh.vertices;
            Bounds box = new Bounds(Samples[0],Vector3.zero);
            var sums = new Vector3[bones.Length];
            var counts = new int[bones.Length];
            for (int i=0; i<Samples.Length; i++)
            {
                box.Encapsulate(Samples[i]);
                int b = skin[i].boneIndex0;
                sums[b] += Samples[i]; counts[b]++;
            }
            // Resolve FBX axis conversions from the dominant bones, not the current pose.
            Vector3 Axis(string positive, string negative, Vector3 fallback)
            {
                if (!indices.TryGetValue(positive,out int p) || !indices.TryGetValue(negative,out int n) ||
                    counts[p] == 0 || counts[n] == 0) return fallback;
                Vector3 d = sums[p]/counts[p] - sums[n]/counts[n];
                int k = Abs(d.x) > Abs(d.y) ? 0 : 1;
                if (Abs(d.z) > Abs(d[k])) k = 2;
                var axis = Vector3.zero; axis[k] = Sign(d[k]);
                return axis;
            }
            Vector3 up = Axis("Head","Hips",Vector3.up);
            Vector3 right = Axis("RightForeArm","LeftForeArm",Vector3.right);
            Vector3 forward = Vector3.Cross(right,up);
            float units = Abs(Vector3.Dot(up,box.size))/1.787792f;
            // Anatomical Right is not necessarily viewer-right after FBX conversion.
            // The toe, unlike the heel, reaches the full depth bound of this model.
            float min = Infinity, max = -Infinity;
            foreach (Vector3 sample in Samples)
            {
                Vector3 p = sample - box.center;
                if (Vector3.Dot(p,up) > -.84f*units) continue;
                float depth = Vector3.Dot(p,forward);
                min = Min(min,depth); max = Max(max,depth);
            }
            leftIsNegative = max >= -min;
            if (!leftIsNegative) forward = -forward;
            // Reference depth: T-pose heel/back -157.26, longest toe +180.67 mm.
            Vector3 origin = box.center - (up * .893896f + forward * .011708f) * units;
            toMesh = Matrix4x4.TRS(origin, Quaternion.LookRotation(forward,up), Vector3.one*units);
            Matrix4x4 fromMesh = toMesh.inverse;
            Binds = mesh.bindposes;
            for (int b=0; b<Binds.Length; b++) Binds[b] *= toMesh;
            for (int i=0; i<Samples.Length; i++)
            {
                Vector3 p = Samples[i] = fromMesh.MultiplyPoint3x4(Samples[i]) * 1000;
                if (p.y > 1610 || Abs(p.x)>685) continue;
                Vector3Int cell = Vector3Int.FloorToInt(p/Cell);
                if (!cells.TryGetValue(cell,out var list)) cells[cell] = list = new List<int>();
                list.Add(i);
            }
        }

        readonly Matrix4x4 toMesh;
        // Press the cloth beneath rigid panels towards the centre of its own
        // limb. The original skeleton, UVs and exposed hands stay unchanged.
        internal Mesh FittedBody(Mesh original,bool top,bool lower)
        {
            if(!original || !original.isReadable || original.vertexCount!=Samples.Length || (!top && !lower))return original;
            var p=original.vertices;
            Vector3 Joint(string name)=>Binds[indices[name]].inverse.MultiplyPoint3x4(Vector3.zero)*1000;
            void Shape(string from,string end,float pinch,float trimStart,float trimEnd){
                if(!indices.TryGetValue(from,out int part)|| !indices.ContainsKey(end))return;
                var a=Joint(from);var axis=Joint(end)-a;
                float norm=1f/Max(1,axis.sqrMagnitude);
                for(int i=0;i<weights.Length;i++){
                    var w=weights[i];
                    float f=w.boneIndex0==part?w.weight0:w.boneIndex1==part?w.weight1:
                        w.boneIndex2==part?w.weight2:w.boneIndex3==part?w.weight3:0;
                    if(f<.005f)continue;
                    var d=Samples[i]-a;
                    float t=Vector3.Dot(d,axis)*norm;
                    float pressure=pinch*SmoothStep(0,1,InverseLerp(-.17f,trimStart,t))*
                        SmoothStep(1,0,InverseLerp(trimEnd,1.08f,t));
                    var adjust=Vector3.ClampMagnitude((axis*t-d)*pressure,17f);
                    p[i]+=toMesh.MultiplyVector(adjust*(.001f*f));
                }
            }
            foreach(string side in new[]{"Left","Right"}){
                if(lower){
                    Shape(side+"UpLeg",side+"Leg",.142f,.17f,.96f);
                    Shape(side+"Leg",side+"Foot",.21f,.09f,.76f);
                }
                if(top){
                    Shape(side+"Arm",side+"ForeArm",.134f,.08f,.96f);
                    Shape(side+"ForeArm",side+"Hand",.128f,.03f,.67f);
                }
            }
            if(top){
                Shape("Spine","Spine1",.044f,.06f,.94f);
                Shape("Spine1","Spine2",.058f,.06f,.94f);
                Shape("Spine2","Neck",.047f,.05f,.79f);
            }
            var fitted=Object.Instantiate(original);
            fitted.name=original.name+" / armoured";
            fitted.vertices=p;
            // Bind-space bounds remain valid for the smaller lining.
            return fitted;
        }

        internal void Attach(Transform item, string name, Vector3 center)
        {
            int bone = indices[name];
            Matrix4x4 bind = Binds[bone];
            item.SetParent(Bones[bone], false);
            item.SetLocalPositionAndRotation(bind.MultiplyPoint3x4(center*.001f), bind.rotation);
            item.localScale = bind.lossyScale;
        }

        // Smooth the nearest three bind samples in a small spatial hash. Reuse one scratch
        // array and keep the strongest four influences, just like the source skin importer.
        private BoneWeight Transfer(Vector3 p)
        {
            int a = -1, b = -1, c = -1;
            float da = Infinity, db = Infinity, dc = Infinity;
            Vector3Int center = Vector3Int.FloorToInt(p/Cell);
            for (int x=-1;x<=1;x++)
            for (int y=-1;y<=1;y++)
            for (int z=-1;z<=1;z++)
            {
                if (!cells.TryGetValue(center + new Vector3Int(x,y,z), out var samples)) continue;
                foreach (int i in samples)
                {
                    Vector3 sample = Samples[i];
                    if (p.y < 942 && sample.x * p.x < 0) continue;
                    float d = (sample-p).sqrMagnitude;
                    if (d >= dc) continue;
                    if (d < da) { dc=db; c=b; db=da; b=a; da=d; a=i; }
                    else if (d < db) { dc=db; c=b; db=d; b=i; }
                    else { dc=d; c=i; }
                }
            }
            if (a < 0)
            {
                for (int i=0; i<Samples.Length; i++)
                {
                    float d = (Samples[i]-p).sqrMagnitude;
                    if (d < da) { da=d; a=i; }
                }
                return weights[a];
            }
            int count = 0;
            void Add(int index, float weight)
            {
                if (weight <= 0) return;
                if (blend[index] == 0) used[count++] = index;
                blend[index] += weight;
            }
            void Sample(int i,float d)
            {
                if (i < 0) return;
                BoneWeight w = weights[i];
                float gain = 1/(36+d);
                Add(w.boneIndex0,w.weight0*gain); Add(w.boneIndex1,w.weight1*gain);
                Add(w.boneIndex2,w.weight2*gain); Add(w.boneIndex3,w.weight3*gain);
            }
            Sample(a,da); Sample(b,db); Sample(c,dc);
            if (count == 0) return weights[a];
            int n = Min(4,count);
            float total = 0;
            for (int i=0; i<n; i++)
            {
                for (int j=i+1; j<count; j++)
                    if (blend[used[j]] > blend[used[i]]) (used[i],used[j]) = (used[j],used[i]);
                total += blend[used[i]];
            }
            var result = new BoneWeight { boneIndex0=used[0], weight0=blend[used[0]]/total };
            if (n>1) { result.boneIndex1=used[1]; result.weight1=blend[used[1]]/total; }
            if (n>2) { result.boneIndex2=used[2]; result.weight2=blend[used[2]]/total; }
            if (n>3) { result.boneIndex3=used[3]; result.weight3=blend[used[3]]/total; }
            for (int i=0; i<count; i++) blend[used[i]]=0;
            return result;
        }

        // Keep the welt, eyelets and lacing on the same last. Flex the forefoot only at
        // the ball of the foot and ease the padded top into the shin above the ankle.
        private BoneWeight Boot(Vector3 p)
        {
            bool left = (p.x < 0) == leftIsNegative, toe = p.z > 70;
            int foot = indices[left ? "LeftFoot" : "RightFoot"];
            string joint = toe ? (left ? "LeftToeBase" : "RightToeBase") : (left ? "LeftLeg" : "RightLeg");
            float t = toe ? InverseLerp(70,152,p.z) : InverseLerp(93,197,p.y);
            if (!indices.TryGetValue(joint,out int end)) t=0;
            t = SmoothStep(0,1,t);
            return t <= .5f ? new BoneWeight { boneIndex0=foot, boneIndex1=end, weight0=1-t, weight1=t }
                            : new BoneWeight { boneIndex0=end, boneIndex1=foot, weight0=t, weight1=1-t };
        }

        internal void Skin(Mesh mesh, TrailMesh source, bool boots)
        {
            var w = new BoneWeight[source.Points.Count];
            for (int i=0; i<w.Length; i++) w[i] = boots ? Boot(source.Points[i]) : Transfer(source.Points[i]);
            mesh.bindposes = Binds;
            mesh.boneWeights = w;
        }
    }
}
