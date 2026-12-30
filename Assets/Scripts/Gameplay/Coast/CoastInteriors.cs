using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    // One library of instanced meshes shared by every furnished floor plan.
    public sealed class CoastInteriors:MonoBehaviour
    {
        readonly List<(GameObject room,Vector3 point)> rooms=new();
        readonly List<Mesh> meshes=new();
        Transform player;
        Material finish;
        float update;
        public int VisibleCount {get;private set;}
        public int FurnishedCount=>rooms.Count;
        public void Bind(Transform tracked){
            player=tracked;
            var plan=JsonUtility.FromJson<CoastLootLayout>(Resources.Load<TextAsset>("CoastLoot/CoastLoot").text);
            var floors=new Dictionary<string,CoastFloorPlan>();
            foreach(var floor in plan.buildings)floors[floor.id]=floor;
            var asset=Resources.Load<TextAsset>("Interiors/Joinery");
            using var r=new BinaryReader(new MemoryStream(asset.bytes,false));
            finish=CoastHardware.Surface;
            var parts=new Dictionary<string,(Mesh mesh,Bounds[] hull)>();
            int n=r.ReadInt32();
            for(int j=0;j<n;j++){
                var name=r.Label();var mesh=Read(r,name);
                meshes.Add(mesh);
                var blocks=new Bounds[r.ReadInt32()];
                for(int k=0;k<blocks.Length;k++)blocks[k]=new Bounds(r.Vec(),r.Vec());
                parts[name]=(mesh,blocks);
            }
            n=r.ReadInt32();
            for(int j=0;j<n;j++){
                var id=r.Label();var count=r.ReadInt32();
                floors.TryGetValue(id,out var floor);
                GameObject room=null;
                if(floor!=null){
                    room=new GameObject("Interior "+id);room.SetActive(false);
                    room.transform.SetParent(transform,false);
                    room.transform.SetPositionAndRotation(floor.ToWorld(0,0),Quaternion.Euler(0,floor.yaw,0));
                    rooms.Add((room,room.transform.position));
                }
                for(int k=0;k<count;k++){
                    var item=parts[r.Label()];var pos=r.Vec();var yaw=r.ReadSingle();
                    if(!room)continue;
                    var g=Place(room.transform,item.mesh,finish,pos);
                    g.localRotation=Quaternion.Euler(0,yaw,0);
                    foreach(var b in item.hull){
                        var box=g.gameObject.AddComponent<BoxCollider>();box.center=b.center;box.size=b.size;
                    }
                }
            }
            Resources.UnloadAsset(asset);
            DressSites(plan);
            Refresh();
        }
        public int OutsideCount {get;private set;}
        // Survey the service sides, away from the entrance and road. Placement
        // is deterministic on both peers, including when a cell is unloaded.
        void DressSites(CoastLootLayout plan)
        {
            var occupied=new List<Vector3>();
            var props=new Dictionary<string,Transform>();
            foreach(var pair in rooms)props[pair.room.name.Substring(9)]=pair.room.transform;
            int index=0;
            foreach(var b in plan.buildings){
                index++;
                if(!props.TryGetValue(b.id,out var room))continue;
                bool fuel=b.id.Contains("RoadFuel");
                if(fuel && b.door!=0)continue;
                bool runway=b.id.Contains("Airfield");
                bool mine=b.id.StartsWith("FM") || b.id.Contains("Mines");
                bool factory=b.id.StartsWith("NF");
                bool lab=b.id.Contains("EVO") || b.id.Contains("Argon");
                bool police=b.id.Contains("Police"),port=b.id.Contains("Kane");
                int limit=runway?5:factory || lab || mine || port?4:fuel || police?3:2;
                string Equipment(int n){
                    if(runway)return n==0?"Service mast":n==2?"Cable reel":n==4?"Caged tank":"Runway beacon";
                    if(police)return n==0?"Sandbag cover":n==1?"Checkpoint":"Service mast";
                    if(port)return n==0?"Dock cleats":n==1?"Cable reel":n==2?"Service mast":"Caged tank";
                    if(mine)return n==0?"Ore skip":n==1?"Cable reel":n==2?"Service mast":"Manifold";
                    if(factory)return n==0?"Service mast":n==1?"Manifold":n==2?"Cable reel":"Caged tank";
                    if(fuel || lab)return n==0?"Caged tank":n==1?"Manifold":n==2?"Cable reel":"Service mast";
                    return (index+n)%3==0?"Winter woodstack":(index+n)%3==1?"Garden bench":"Rain collectors";
                }
                int placed=0;
                for(int j=0;j<12 && placed<limit;j++){
                    int side=((index+j)%2==0?1:-1);
                    float offset=(j/2-2.5f)*.29f*b.depth;
                    var p=b.ToWorld(side*(b.width*.5f+2.3f+j%3*.56f),offset);
                    if(CoastWorld.Instance.OnRoad(p) || KanePort.Restricted(p) ||
                       !CoastWildlife.Surface(p,out var hit) || hit.normal.y<.977f || Mathf.Abs(hit.point.y-b.y)>2.8f)continue;
                    p=hit.point;
                    if((p-CoastWorld.Spawn).sqrMagnitude<100 || occupied.Exists(v=>(v-p).sqrMagnitude<6))continue;
                    var rot=Quaternion.Euler(0,b.yaw+side*90,0);
                    var name=Equipment(placed);
                    float height=name=="Service mast"?3.63f:1.9f;
                    if(Physics.CheckBox(p+Vector3.up*(height*.5f+.09f),new Vector3(1.32f,height*.5f,.85f),rot,1<<CoastRules.ShellLayer,QueryTriggerInteraction.Ignore))continue;
                    bool supported=true;
                    for(int edge=-1;edge<=1;edge+=2){
                        var sidePoint=p+rot*Vector3.right*(.89f*edge);
                        if(CoastWorld.Instance.OnRoad(sidePoint) || !CoastWildlife.Surface(sidePoint,out var next) ||
                           Mathf.Abs(Vector3.Dot(hit.normal,next.point-p))>.14f){supported=false;break;}
                    }
                    if(!supported)continue;
                    bool clear=true;
                    foreach(var floor in plan.buildings){
                        var q=Quaternion.Euler(0,-floor.yaw,0)*(p-floor.ToWorld(0,0));
                        if(Mathf.Abs(q.x)<floor.width*.5f+1.55f && Mathf.Abs(q.z)<floor.depth*.5f+1.55f){clear=false;break;}
                    }
                    if(!clear)continue;
                    var prop=CoastHardware.Make(name,room,Vector3.zero,true);
                    prop.SetPositionAndRotation(p-hit.normal*.023f,Quaternion.FromToRotation(Vector3.up,hit.normal)*rot);
                    occupied.Add(p);OutsideCount++;placed++;
                }
            }
        }
        internal static Mesh Read(BinaryReader r,string name){
            int count=r.ReadInt32();var xyz=new Vector3[count];var uv=new Vector2[count];var col=new Color32[count];
            for(int i=0;i<count;i++){
                xyz[i]=r.Vec();uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
                col[i]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
            }
            var mesh=new Mesh{name=name};
            if(count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices=xyz;mesh.uv=uv;mesh.colors32=col;mesh.triangles=r.Indices();mesh.RecalculateNormals();
            mesh.UploadMeshData(true);return mesh;
        }
        internal static Transform Place(Transform root,Mesh mesh,Material mat,Vector3 local){
            var g=new GameObject(mesh.name){layer=CoastRules.ShellLayer};
            g.transform.SetParent(root,false);g.transform.localPosition=local;
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial=mat;return g.transform;
        }
        public void Refresh(){
            VisibleCount=0;
            foreach(var r in rooms){
                bool active=(r.point-SharedCoast.Nearer(r.point,player).position).sqrMagnitude<(r.room.activeSelf?82*82:70*70);
                if(active)VisibleCount++;
                if(active!=r.room.activeSelf)r.room.SetActive(active);
            }
            update=Time.unscaledTime+.35f;
        }
        void Update(){if(player && Time.unscaledTime>=update)Refresh();}
        void OnDestroy(){foreach(var mesh in meshes)Destroy(mesh);}
    }
}
