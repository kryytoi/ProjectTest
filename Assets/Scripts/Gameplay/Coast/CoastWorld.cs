using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ProjectTest.Menu;
namespace ProjectTest.Gameplay
{
    // Geometry from the supplied FBX only. Collisions and POIs are independent of visual streaming.
    public sealed class CoastWorld : MonoBehaviour
    {
        public static CoastWorld Instance {get; private set;}
        sealed class Cell
        {
            public string id;
            public Bounds bounds;
            public float distance;
            public bool flora;
            public GameObject root;
            public readonly List<Mesh> meshes=new List<Mesh>();
        }
        struct Segment {public Vector2 a,delta;public float squared,limit;}
        readonly Dictionary<Vector2Int,List<Segment>> roads=new Dictionary<Vector2Int,List<Segment>>();
        readonly List<Mesh> permanent=new List<Mesh>();
        readonly List<Cell> cells=new List<Cell>();
        Material[] palette;
        Material leaves,bark;
        Transform player;
        CoastResources nodes;
        Vector3 last;
        float refresh;
        readonly List<Cell> queued=new List<Cell>();
        public int ActiveCells {get;private set;}
        public static readonly Vector3 Spawn=new Vector3(1280,26,786);
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterBackdrop() => MainMenuController.BuildBackdrop = (host, anchor, forward) =>
            host.AddComponent<CoastWorld>().BindBackdrop(anchor, forward);

        // The menu owns only renderers, not collisions, player state or the streaming singleton.
        public Vector3 BindBackdrop(Vector3 desired,Vector3 forward)
        {
            CoastalLight.Ensure().Configure();
            palette=CoastData.Palette();
            leaves=CoastFoliage.CreateLeaves();bark=CoastFoliage.CreateBark();
            using var r=CoastData.Open("Mirskoy");
            int count=r.ReadInt32();
            bool shadows=GamePreferences.Shadows>0;
            for(int j=0;j<count;j++)
            {
                var name=r.Label();
                var mesh=CoastData.ReadMesh(r,name,palette,out var materials,false,name=="Wild grass"?leaves:null);
                permanent.Add(mesh);
                Display(transform,mesh,materials,shadows && (name=="Village"||name=="Props"||name=="Farm"));
            }
            var species=new Dictionary<string,(Mesh mesh,Material[] mats)>();
            using(var src=CoastData.Open("Prototypes"))
            {
                int n=src.ReadInt32();
                for(int j=0;j<n;j++)
                {
                    var name=src.Label();
                    var mesh=CoastData.ReadMesh(src,name,palette,out var mats,true);
                    if(CoastFoliage.Broadleaf(name))
                    {
                        var bounds=mesh.bounds;
                        Destroy(mesh);
                        mesh=CoastFoliage.Tree(name,bounds,false);
                        mats=new[]{bark,leaves};
                    }
                    else if(mats.Length==5 && mats[4].name.Contains("Fir crown"))
                    {
                        // Strip distant billboard impostor submesh for close-range backdrop conifers.
                        var clean=new Mesh{name=name};
                        clean.vertices=mesh.vertices;clean.uv=mesh.uv;clean.normals=mesh.normals;
                        clean.subMeshCount=4;
                        for(int s=0;s<4;s++)clean.SetTriangles(mesh.GetTriangles(s),s);
                        clean.RecalculateBounds();clean.UploadMeshData(true);
                        Destroy(mesh);
                        mesh=clean;
                        mats=new[]{mats[0],mats[1],mats[2],mats[3]};
                    }
                    else mesh.UploadMeshData(true);
                    species[name]=(mesh,mats);
                    permanent.Add(mesh);
                }
            }
            count=r.ReadInt32();
            for(int j=0;j<count;j++)
            {
                var kind=species[r.Label()];
                var pos=r.Vec();
                float yaw=r.ReadSingle(),scale=r.ReadSingle();
                Vector3 rel=pos-desired;
                if(Vector3.Dot(rel,forward)<-4f)continue;
                if(rel.sqrMagnitude<5.5f*5.5f)continue;
                var node=Display(transform,kind.mesh,kind.mats,shadows && GamePreferences.Quality>0 && rel.sqrMagnitude<35*35);
                node.localPosition=pos;
                node.localRotation=Quaternion.Euler(0,yaw,0);
                node.localScale=Vector3.one*scale;
            }
            return desired;
        }
        static Transform Display(Transform parent,Mesh mesh,Material[] materials,bool shadow)
        {
            var view=new GameObject(mesh.name);view.transform.SetParent(parent,false);
            view.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=view.AddComponent<MeshRenderer>();renderer.sharedMaterials=materials;
            renderer.shadowCastingMode=shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return view.transform;
        }
        public void Bind(Transform tracked,Vector3 start)
        {
            Instance=this;player=tracked;
            CoastalLight.Ensure().Configure();
            palette=CoastData.Palette();
            leaves=CoastFoliage.CreateLeaves();bark=CoastFoliage.CreateBark();
            Collisions("Ground");Collisions("Collision");Collisions("TrackBed");LoadRoads();
            Physics.SyncTransforms();
            using(var r=CoastData.Open("Index"))
            {
                int count=r.ReadInt32();
                for(int j=0;j<count;j++)
                {
                    var c=new Cell{id=r.Label()};
                    c.bounds.SetMinMax(r.Vec(),r.Vec());
                    c.flora=c.id.StartsWith("flora_");
                    c.distance=c.flora?CoastFoliage.GrassDistance+8:GamePreferences.Distance;
                    cells.Add(c);
                }
            }
            nodes=gameObject.AddComponent<CoastResources>();nodes.Bind(tracked,palette,permanent,leaves,bark);
            GamePreferences.Changed+=ApplyQuality;
            Teleport(start);
            if(Camera.main)Camera.main.farClipPlane=GamePreferences.Distance+24f;
        }
        void ApplyQuality()
        {
            CoastFoliage.ApplyQuality(leaves);
            float grassDist=CoastFoliage.GrassDistance+8f;
            float worldDist=GamePreferences.Distance;
            foreach(var c in cells)
                c.distance=c.flora?grassDist:worldDist;
            if(player)Stream(false);
            if(nodes)nodes.ApplyQuality();
            if(Camera.main)Camera.main.farClipPlane=worldDist+24f;
        }
        void Collisions(string key)
        {
            using var r=CoastData.Open(key);
            int count=r.ReadInt32();
            var root=new GameObject(key);root.transform.SetParent(transform,false);
            for(int j=0;j<count;j++)
            {
                var n=r.Label();
                var mesh=CoastData.ReadMesh(r,n,null,out _);
                // Replace grouped trunk and rock hulls by removable colliders on the pooled instances.
                if (n.StartsWith("Collider_")) {Destroy(mesh);continue;}
                if(key=="TrackBed"){
                    var pts=mesh.vertices;
                    // Preserve the breaks in the source route. Cap each physical
                    // end at the second sleeper rather than extending over a cliff.
                    void Buffer(int start,int step){
                        var p=(pts[start+1]+pts[start+2])*.5f;
                        var v=(pts[start+step+1]+pts[start+step+2])*.5f-p;
                        var stop=FieldKit.Make("Rail buffer",root.transform,p+v.normalized*1.48f);
                        stop.rotation=Quaternion.LookRotation(v,Vector3.up);
                        var beam=stop.gameObject.AddComponent<BoxCollider>();
                        beam.center=new Vector3(0,.7f,.08f);beam.size=new Vector3(2.56f,.92f,.57f);
                    }
                    Buffer(0,4);Buffer(pts.Length-4,-4);
                }
                permanent.Add(mesh);
                bool land=n.StartsWith("Land_"),water=n.StartsWith("Sea |")||n.StartsWith("Water |");
                var go=new GameObject(n){layer=land?CoastRules.LandLayer:water?4:CoastRules.ShellLayer};
                go.transform.SetParent(root.transform,false);
                if(n.StartsWith("Sea |"))
                {
                    // This is the flat ocean at y=0. Its source spans 24 km across the island.
                    var box=go.AddComponent<BoxCollider>();var size=mesh.bounds.size;
                    box.size=new Vector3(size.x,.05f,size.z);box.center=mesh.bounds.center-Vector3.up*.025f;
                }
                else go.AddComponent<MeshCollider>().sharedMesh=mesh;
                mesh.UploadMeshData(true);
            }
        }
        public void Teleport(Vector3 position)
        {
            RoadEconomy.ExitVehicle();
            GetComponent<KanePort>()?.Stream(position);
            player.GetComponent<HorseRider>()?.Leave(true);
            if(!float.IsFinite(position.sqrMagnitude) || position.y < -5f) position=Spawn;
            Vector3 surface;
            if(position.y>=-2f && position.y<.7f &&
               Physics.Raycast(position+Vector3.up*3,Vector3.down,out var ocean,6f,1<<4,QueryTriggerInteraction.Collide)
               && ocean.collider.name.StartsWith("Sea |") &&
               (!CoastRules.Ground(position,out var bottom)||bottom.y<ocean.point.y-1.4f))
                surface=ocean.point-Vector3.up*1.34f;
            else if(!CoastRules.Ground(position,out surface) || surface.y<.2f)
                if(!CoastRules.Ground(Spawn,out surface) || surface.y<.2f)
                    throw new System.InvalidOperationException("Coast spawn has no land collider");
            var motor=player.GetComponent<ProjectTest.Mobile.MobilePlayerController>();
            bool resume=motor && motor.enabled;
            if(resume)motor.enabled=false;
            var controller=player.GetComponent<CharacterController>();controller.enabled=false;
            player.position=surface+Vector3.up*.12f;
            controller.enabled=true;
            Physics.SyncTransforms();
            Stream(true); nodes.Refresh(true); GetComponent<CoastInteriors>()?.Refresh();
            if(resume)motor.enabled=true;
        }
        void LoadRoads()
        {
            using var r=CoastData.Open("Roads");
            int count=r.ReadInt32();
            for(int j=0;j<count;j++)
            {
                int n=r.ReadInt32();float w=r.ReadSingle()*.5f+1.65f;
                Vector2 a=default;
                for(int k=0;k<n;k++)
                {
                    var b=new Vector2(r.ReadSingle(),r.ReadSingle());
                    if(k>0)
                    {
                        var s=new Segment{a=a,delta=b-a,squared=(b-a).sqrMagnitude,limit=w*w};
                        var from=Vector2Int.FloorToInt((Vector2.Min(a,b)-Vector2.one*w)/48);
                        var to=Vector2Int.FloorToInt((Vector2.Max(a,b)+Vector2.one*w)/48);
                        for(int x=from.x;x<=to.x;x++)for(int y=from.y;y<=to.y;y++)
                        {
                            var id=new Vector2Int(x,y);
                            if(!roads.TryGetValue(id,out var list))roads[id]=list=new List<Segment>();
                            list.Add(s);
                        }
                    }
                    a=b;
                }
            }
        }
        public bool OnRoad(Vector3 pos)
        {
            Vector2 p=new Vector2(pos.x,pos.z);
            if(!roads.TryGetValue(Vector2Int.FloorToInt(p/48),out var list))return false;
            foreach(var s in list)
            {
                float t=Mathf.Clamp01(Vector2.Dot(p-s.a,s.delta)/Mathf.Max(.001f,s.squared));
                if((p-s.a-s.delta*t).sqrMagnitude<s.limit)return true;
            }
            return false;
        }
        void Update()
        {
            if(!player)return;
            // Pull in only one new block per frame, even when crossing several boundaries.
            if(queued.Count>0)
            {
                var cell=queued[queued.Count-1];queued.RemoveAt(queued.Count-1);
                if(!cell.root && cell.bounds.SqrDistance(player.position)<Mathf.Pow(cell.distance+8,2))Load(cell);
                return;
            }
            if(Time.unscaledTime<refresh)return;
            refresh=Time.unscaledTime+.26f;
            if(player.position.y < -4) Teleport(Spawn);
            if((player.position-last).sqrMagnitude>100)Stream(false);
        }
        void Stream(bool initial)
        {
            queued.Clear();
            var here=player.position;last=here;
            foreach(var c in cells)
            {
                float dist=c.bounds.SqrDistance(here);
                if(c.root)
                {
                    float limit=c.distance+(c.flora?24:48);
                    if(dist>limit*limit)
                    {
                        Destroy(c.root);c.root=null;ActiveCells--;
                        foreach(var m in c.meshes)Destroy(m);
                        c.meshes.Clear();
                    }
                }
                else if(dist<=c.distance*c.distance)
                {
                    if(initial)Load(c);else queued.Add(c);
                }
            }
            if(queued.Count>1)queued.Sort((a,b)=>b.bounds.SqrDistance(here).CompareTo(a.bounds.SqrDistance(here)));
        }
        void Load(Cell c)
        {
            c.root=new GameObject(c.id);c.root.transform.SetParent(transform,false);ActiveCells++;
            using var r=CoastData.Open(c.id);
            int n=r.ReadInt32();
            var grass=c.flora?new Dictionary<Vector2Int,List<Vector3>>():null;
            for(int j=0;j<n;j++)
            {
                string label=r.Label();
                if(c.flora && !label.Contains("Stones"))
                {
                    CoastFoliage.Gather(grass,r,label);continue;
                }
                var mesh=CoastData.ReadMesh(r,label,palette,out var mats);c.meshes.Add(mesh);
                bool castShadow=GamePreferences.Shadows>0 && !c.flora && c.id.StartsWith("world_") && !label.Contains("Field margin");
                var node=Display(c.root.transform,mesh,mats,castShadow);
                if(label.StartsWith("P2_Breach_")){
                    GetComponent<BreachCircuit>()?.Register(node);
                    GetComponent<CoastFront>()?.Register(node);
                }
            }
            if(grass==null)return;
            var cover=new[]{leaves};
            foreach(var tile in grass.Values)
            {
                var mesh=CoastFoliage.Meadow("Wind grass",tile.ToArray(),null);
                c.meshes.Add(mesh);
                Display(c.root.transform,mesh,cover,false);
            }
        }
        void OnDestroy()
        {
            GamePreferences.Changed-=ApplyQuality;
            if(Instance==this)Instance=null;
            if(leaves)Destroy(leaves);
            if(bark)Destroy(bark);
            foreach(var m in permanent)if(m)Destroy(m);
            if(palette!=null)foreach(var m in palette)if(m)Destroy(m);
            foreach(var c in cells)foreach(var m in c.meshes)if(m)Destroy(m);
        }
    }
}
