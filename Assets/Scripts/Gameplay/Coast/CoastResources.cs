using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ProjectTest.Menu;
namespace ProjectTest.Gameplay
{
    // One fixed grid and one ordered queue for all placed resources, including unloaded zones.
    public sealed class CoastResources : MonoBehaviour
    {
        sealed class Prototype {public string label;public Mesh mesh,distant;public Material[] materials,farMaterials;public bool tree,rock;}
        public sealed class Node
        {
            public int id,kind,maxHp;
            public float scale;
            public Vector3 point;
            public Quaternion rotation;
            public string item;
            public GameObject view;
            internal string group;
        }
        [Serializable] public sealed class Depletion {public int id,hp;public long respawn;}
        [Serializable] public sealed class Changes {public List<Depletion> records=new List<Depletion>();}
        readonly Dictionary<int,Depletion> states=new Dictionary<int,Depletion>();
        readonly SortedSet<(long at,int id)> timers=new SortedSet<(long,int)>();
        readonly Dictionary<Vector2Int,List<Node>> grid=new Dictionary<Vector2Int,List<Node>>();
        readonly Dictionary<string,Stack<GameObject>> pools=new Dictionary<string,Stack<GameObject>>();
        readonly List<Node> active=new List<Node>();
        readonly Collider[] blocked=new Collider[64];
        readonly RaycastHit[] rays=new RaycastHit[24];
        Node[] nodes;
        int originalCount;
        Prototype[] types;
        Transform player;
        Vector3 last;
        float next;
        bool dirty;
        const float CellSize=64;
        public void Minerals(Vector3 p,List<Node> result){
            result.Clear();var center=Key(p);
            for(int i=-3;i<=3;i++)for(int j=-3;j<=3;j++)
                if(grid.TryGetValue(center+new Vector2Int(i,j),out var local))foreach(var n in local)
                    if(n.item!=null && n.item!="wood" && Health(n)>0 && (n.point-p).sqrMagnitude<150*150)result.Add(n);
            result.Sort((l,r)=>(l.point-p).sqrMagnitude.CompareTo((r.point-p).sqrMagnitude));
        }
        internal bool TouchesResource(Vector3 point,Quaternion inverse,Vector3 half)
        {
            var cell=Key(point);
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){
                if(!grid.TryGetValue(cell+new Vector2Int(i,j),out var local))continue;
                foreach(var n in local){
                    if(n.item==null || (n.point-point).sqrMagnitude>100)continue;
                    float extra=n.item=="wood"?.69f:1.13f;
                    Vector3 d=inverse*(n.point-point);
                    if(Mathf.Abs(d.x)<half.x+extra && Mathf.Abs(d.z)<half.z+extra)return true;
                }
            }
            return false;
        }
        public int Visible => active.Count;
        public int Count => nodes?.Length ?? 0;
        public Node Get(int i)=>i>=0 && i<Count?nodes[i]:null;
        public int Health(Node n)=>states.TryGetValue(n.id,out var state)?state.hp:n.maxHp;
        static Vector2Int Key(Vector3 p)=>new Vector2Int(Mathf.FloorToInt(p.x/CellSize),Mathf.FloorToInt(p.z/CellSize));
        static string Mineral(int id)
        {
            switch((uint)id*2654435761u%10)
            {
                case 0:case 1:return "iron_ore";
                case 2:return "steel_ore";
                case 3:case 4:return "coal";
                default:return "stone";
            }
        }
        public void Bind(Transform tracked,Material[] palette,List<Mesh> keep,Material leaves,Material bark)
        {
            player=tracked;
            using(var r=CoastData.Open("Prototypes"))
            {
                types=new Prototype[r.ReadInt32()];
                for(int j=0;j<types.Length;j++)
                {
                    var n=r.Label();
                    var t=types[j]=new Prototype{label=n};
                    t.mesh=CoastData.ReadMesh(r,n,palette,out t.materials,true);keep.Add(t.mesh);
                    // The Coast FBX includes a separate crown impostor on its four conifers.
                    // Share a bark + crown LOD among all instances of that species.
                    if(t.materials.Length==5 && t.materials[4].name.Contains("Fir crown"))
                    {
                        var far=t.distant=new Mesh{name=n+" distant"};
                        far.vertices=t.mesh.vertices;far.uv=t.mesh.uv;far.normals=t.mesh.normals;far.subMeshCount=2;
                        far.SetTriangles(t.mesh.GetTriangles(0),0);
                        far.SetTriangles(t.mesh.GetTriangles(4),1);
                        far.UploadMeshData(true);keep.Add(far);
                        t.farMaterials=new[]{t.materials[0],t.materials[4]};
                        t.mesh.subMeshCount=4;
                        System.Array.Resize(ref t.materials,4);
                    }
                    if(CoastFoliage.Broadleaf(n))
                    {
                        var bounds=t.mesh.bounds;
                        keep.Remove(t.mesh);Destroy(t.mesh);
                        t.mesh=CoastFoliage.Tree(n,bounds,false);keep.Add(t.mesh);
                        t.distant=CoastFoliage.Tree(n,bounds,true);keep.Add(t.distant);
                        t.materials=new[]{bark,leaves};
                    }
                    else t.mesh.UploadMeshData(true);
                    t.tree=n.StartsWith("Fir_")||n=="Pine_Open"||n=="Snag_Silver"||n=="C8_Alder"||n=="C8_Apple"||n=="C8_Birch"||n=="C8_Willow";
                    t.rock=n=="Basalt_Block"||n=="Greywacke_Slab"||n=="Lichen_Boulder"||n=="C8_Outcrop";
                }
            }
            using(var r=CoastData.Open("Placements"))
            {
                // Keep the original placement IDs intact, including depleted resources in old saves.
                var grove=Resources.Load<TextAsset>("Interiors/Grove");
                using var extra=new System.IO.BinaryReader(new System.IO.MemoryStream(grove.bytes,false));
                Resources.UnloadAsset(grove);
                int original=r.ReadInt32();
                originalCount=original;
                if(extra.ReadInt32()!=original)throw new System.IO.InvalidDataException("Rebuild the Coast grove after changing the base placements.");
                nodes=new Node[original+extra.ReadInt32()];
                for(int j=0;j<nodes.Length;j++)
                {
                    var data=j<original?r:extra;
                    var n=new Node{id=data.ReadInt32(),kind=data.ReadInt32(),point=data.Vec(),rotation=Quaternion.LookRotation(data.Vec(),data.Vec()),scale=data.ReadSingle()};
                    var t=types[n.kind];
                    n.item=t.tree?"wood":t.rock?Mineral(n.id):null;
                    n.maxHp=n.item=="steel_ore"?150:n.item=="iron_ore"?125:n.item=="coal"?75:100;
                    n.group=t.rock?n.item:t.label;
                    nodes[n.id]=n;var cell=Key(n.point);
                    if(!grid.TryGetValue(cell,out var list))grid[cell]=list=new List<Node>();
                    list.Add(n);
                }
            }
            var saved=CoastRules.Read<Changes>("resources.json");
            foreach(var s in saved.records)
            {
                if(Get(s.id)==null || states.ContainsKey(s.id))continue;
                states.Add(s.id,s);
                if(s.respawn>0)timers.Add((s.respawn,s.id));
            }
        }
        public void SaveWorld()
        {
            if(!dirty)return;
            CoastRules.Write("resources.json",new Changes{records=new List<Depletion>(states.Values)});
            dirty=false;
        }
        void Update()
        {
            if(!player || Time.unscaledTime<next)return;
            next=Time.unscaledTime+.36f;
            Refresh(false);
        }
        float StreamRadius()
        {
            int q=GamePreferences.Quality;
            float scale=q==0?.65f:q==1?.85f:q==2?1f:1.2f;
            return Mathf.Clamp(CoastRules.Config.vegetationDistance*scale,60f,GamePreferences.Distance);
        }
        bool TreeCastsShadow(Node n)
        {
            if(GamePreferences.Shadows==0 || GamePreferences.Quality==0)return false;
            if(!player)return true;
            float maxShadow=GamePreferences.Quality==1?52f:GamePreferences.Quality==2?72f:92f;
            return (n.point-player.position).sqrMagnitude<=maxShadow*maxShadow;
        }
        public void ApplyQuality()
        {
            foreach(var n in active)
            {
                if(!n.view || !types[n.kind].tree)continue;
                var mr=n.view.GetComponent<MeshRenderer>();
                if(mr)mr.shadowCastingMode=TreeCastsShadow(n)?ShadowCastingMode.On:ShadowCastingMode.Off;
            }
            Refresh(true);
        }
        public void Refresh(bool force)
        {
            if(!player)return;
            long now=CoastRules.Now;
            while(timers.Count>0 && timers.Min.at<=now)
            {
                var job=timers.Min;timers.Remove(job);
                var n=nodes[job.id];
                if(Occupied(n) || SharedCoast.Other && (SharedCoast.Other.position-n.point).sqrMagnitude<2.25f)
                {
                    states[n.id].respawn=now+5;timers.Add((now+5,n.id));
                }
                else {states.Remove(n.id);force=true;}
                SharedCoast.PublishNode(states.TryGetValue(n.id,out var entry)?entry:new Depletion{id=n.id,hp=n.maxHp});
                dirty=true;
            }
            var p=player.position;
            if(!force && (last-p).sqrMagnitude<16)return;
            last=p;
            float radius=StreamRadius();
            for(int j=active.Count-1;j>=0;j--)
            {
                var n=active[j];
                if((n.point-p).sqrMagnitude>(radius+14)*(radius+14))
                { Release(n);active.RemoveAt(j); }
                else if(n.view && types[n.kind].tree)
                {
                    var mr=n.view.GetComponent<MeshRenderer>();
                    if(mr)mr.shadowCastingMode=TreeCastsShadow(n)?ShadowCastingMode.On:ShadowCastingMode.Off;
                }
            }
            var center=Key(p);int size=Mathf.CeilToInt(radius/CellSize);
            for(int x=-size;x<=size;x++)for(int y=-size;y<=size;y++)
            {
                if(!grid.TryGetValue(center+new Vector2Int(x,y),out var list))continue;
                foreach(var n in list)
                {
                    if(n.view || (p-n.point).sqrMagnitude>radius*radius || Health(n)<=0)continue;
                    if(n.id>=originalCount && Occupied(n))continue;
                    Show(n);active.Add(n);
                }
            }
        }
        bool Occupied(Node n)
        {
            var half=n.item=="wood"?new Vector3(.55f,3,.55f):new Vector3(1,.95f,1);
            int k=Physics.OverlapBoxNonAlloc(n.point+Vector3.up*half.y,half,blocked,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
            if(k==blocked.Length)return true;
            for(int j=0;j<k;j++)
            {
                var c=blocked[j];if(c.gameObject.layer==CoastRules.ShellLayer || c.GetComponentInParent<PlacedBuildPiece>() || c.transform==player)return true;
            }
            return false;
        }
        void Show(Node n)
        {
            var t=types[n.kind];
            if(!pools.TryGetValue(n.group,out var pool))pools[n.group]=pool=new Stack<GameObject>();
            GameObject go=pool.Count>0?pool.Pop():null;
            if(!go)
            {
                go=t.rock?CoastRules.Model(n.item):null;
                if(!go)
                {
                    go=new GameObject(n.group);
                    go.AddComponent<MeshFilter>().sharedMesh=t.mesh;
                    var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterials=t.materials;
                    mr.shadowCastingMode=t.tree && TreeCastsShadow(n)?ShadowCastingMode.On:ShadowCastingMode.Off;
                    if(t.distant)
                    {
                        var child=new GameObject("Crown");child.transform.SetParent(go.transform,false);
                        child.AddComponent<MeshFilter>().sharedMesh=t.distant;
                        var far=child.AddComponent<MeshRenderer>();
                        far.sharedMaterials=t.farMaterials??t.materials;
                        far.shadowCastingMode=ShadowCastingMode.Off;
                        var group=go.AddComponent<LODGroup>();
                        group.SetLODs(new[]{new LOD(.17f,new Renderer[]{mr}),new LOD(.008f,new Renderer[]{far})});
                        group.RecalculateBounds();
                    }
                }
                go.transform.SetParent(transform,false);
                if(t.tree)
                {
                    var c=go.AddComponent<CapsuleCollider>();c.height=3.4f;c.radius=.21f;c.center=Vector3.up*1.65f;
                }
                if(t.rock)
                {
                    var c=go.AddComponent<SphereCollider>();c.radius=.72f;c.center=Vector3.up*.45f;
                }
            }
            else if(t.tree)
            {
                var mr=go.GetComponent<MeshRenderer>();
                if(mr)mr.shadowCastingMode=TreeCastsShadow(n)?ShadowCastingMode.On:ShadowCastingMode.Off;
            }
            n.view=go;
            go.transform.SetPositionAndRotation(n.point-(t.rock?Vector3.up*.085f:Vector3.zero),n.rotation);
            go.transform.localScale=Vector3.one*(t.rock?Mathf.Clamp(n.scale,.8f,1.9f):n.scale);
            go.SetActive(true);
        }
        void Release(Node n)
        {
            if(!n.view)return;
            var pool=pools[n.group];n.view.SetActive(false);
            if(pool.Count>=48)Destroy(n.view);else pool.Push(n.view);
            n.view=null;
        }
        public Node Aim(Vector3 forward,string tool)
        {
            if(tool!="axe" && tool!="pickaxe")return null;
            var p=player.position;forward.y=0;forward.Normalize();
            Node result=null;float best=99;
            foreach(var n in active)
            {
                if(n.item==null || (n.item=="wood")!=(tool=="axe"))continue;
                var d=n.point-p;
                float dist=d.sqrMagnitude;
                if(dist>11.56f)continue;
                d.y=0;float dot=Vector3.Dot(d.normalized,forward);
                float score=dist+6*(1-dot);
                if(dot<.48f || score>=best)continue;
                var line=n.point+Vector3.up*.87f-(p+Vector3.up*1.18f);
                int hits=Physics.RaycastNonAlloc(p+Vector3.up*1.18f,line.normalized,rays,line.magnitude,~0,QueryTriggerInteraction.Ignore);
                bool wall=false;
                for(int a=0;a<hits;a++)
                {
                    var c=rays[a].collider;
                    if(c.transform.IsChildOf(player)||c.transform.IsChildOf(n.view.transform))continue;
                    wall=true;break;
                }
                if(wall)continue;
                best=score;result=n;
            }
            return result;
        }
        public bool Hit(Node n,PlayerInventory inventory)
        {
            if(n==null || !n.view || n.item==null || Health(n)<=0 || (n.point-player.position).sqrMagnitude>11.56f)return false;
            if(inventory.Equipped?.itemId!=(n.item=="wood"?"axe":"pickaxe"))return false;
            if(SharedCoast.Visiting)return SharedCoast.Request(new CoastRequest{op="chop",index=n.id});
            return Harvest(n,player.position,inventory,null);
        }
        internal Changes NetworkSnapshot()=>new Changes{records=new List<Depletion>(states.Values)};
        internal void ApplySnapshot(Changes data)
        {
            states.Clear();timers.Clear();
            foreach(var s in data.records)ApplyNode(s,false);
            Refresh(true);
        }
        internal void ApplyNode(Depletion s,bool effects=true)
        {
            var n=Get(s.id);
            if(n==null)return;
            if(s.hp>=n.maxHp){states.Remove(n.id);Refresh(true);return;}
            if(effects && n.view && Health(n)>s.hp)
            {
                if(n.item=="wood" && s.hp>0)StartCoroutine(Impact(n));
                GameplayEffects.Chips(n.point+Vector3.up*(n.item=="wood"?1.2f:.7f),Vector3.up,n.item!="wood");
            }
            states[n.id]=s;
            if(s.hp<=0){active.Remove(n);Release(n);}
        }
        internal bool HarvestRemote(int index,Vector3 position,PlayerInventory inventory,LinkReceipt reply)
        {
            var n=Get(index);
            if(n==null || n.item==null || Health(n)<=0 || (n.point-position).sqrMagnitude>13.7f ||
                inventory.Equipped?.itemId!=(n.item=="wood"?"axe":"pickaxe"))return false;
            return Harvest(n,position,inventory,reply);
        }
        bool Harvest(Node n,Vector3 position,PlayerInventory inventory,LinkReceipt reply)
        {
            bool final=Health(n)<=25;
            int amount=(n.item=="wood"?8:n.item=="stone"?6:4)+(final?5:0);
            if(!inventory.TryAdd(n.item,amount)){
                if(reply!=null)reply.message="Нет места в рюкзаке";else GameplayHud.ShowToast("Нет места в рюкзаке");
                return false;
            }
            if(!states.TryGetValue(n.id,out var state))states[n.id]=state=new Depletion{id=n.id,hp=n.maxHp};
            state.hp=Math.Max(0,state.hp-25);dirty=true;
            if(final){if(reply!=null)reply.progress=0;else ProjectTest.Menu.WinterBook.Progress(0);}
            string reward="+"+amount+" "+ItemCatalog.Get(n.item).Name;
            if(final)
            {
                if(n.item!="wood" && UnityEngine.Random.value<CoastRules.Config.oreEmberChance)
                {
                    if(!inventory.TryAdd("ember",1))WorldPickup.Spawn("ember",1,n.point+Vector3.up*.45f);
                    reward+="  +1 эмбер";
                }
                state.respawn=CoastRules.Now+Math.Max(1,CoastRules.Config.Respawn(n.item));
                timers.Add((state.respawn,n.id));
                active.Remove(n);Release(n);SaveWorld();
            }
            else if(n.view && n.item=="wood")StartCoroutine(Impact(n));
            SharedCoast.PublishNode(state);
            var outward=Vector3.ProjectOnPlane(position-n.point,Vector3.up).normalized;
            bool wood=n.item=="wood";
            var strike=n.point+Vector3.up*(wood?1.24f:.8f)+outward*(wood?.19f:.72f);
            GameplayEffects.Chips(strike,outward,!wood);
            if(reply!=null)reply.message=reward;else GameplayHud.ShowToast(reward);
            return true;
        }
        IEnumerator Impact(Node n)
        {
            var go=n.view;var until=Time.time+.22f;
            while(go && n.view==go && Time.time<until)
            {
                var x=(until-Time.time)/.22f;
                go.transform.rotation=n.rotation*Quaternion.Euler(0,0,x*Mathf.Sin(12*x)*.72f);
                yield return null;
            }
            if(go && n.view==go)go.transform.rotation=n.rotation;
        }
        void OnDestroy()=>SaveWorld();
    }
}
