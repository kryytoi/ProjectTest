using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    /// <summary>Terrain keeps its instancing. Only trees being hit become animated GameObjects.</summary>
    public sealed class TreeHarvestSystem : MonoBehaviour
    {
        private Terrain terrain;
        private TerrainData original, runtime;
        private TreeInstance[] instances;
        private Vector3[] positions;
        private readonly Dictionary<Vector2Int,List<int>> cells = new Dictionary<Vector2Int,List<int>>();
        private readonly Dictionary<int,HarvestableTree> activated = new Dictionary<int,HarvestableTree>();
        private readonly HashSet<int> removed = new HashSet<int>();
        private const float CellSize=12;
        private static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x/CellSize),Mathf.FloorToInt(p.z/CellSize));
        public void Bind(Terrain value)
        {
            terrain=value; original=terrain.terrainData;
            runtime=Instantiate(original); runtime.name="Island terrain (session)"; terrain.terrainData=runtime;
            TerrainCollider collider=terrain.GetComponent<TerrainCollider>(); if(collider!=null) collider.terrainData=runtime;
            instances=runtime.treeInstances; positions=new Vector3[instances.Length];
            for(int i=0;i<instances.Length;i++)
            {
                positions[i]=terrain.transform.position+Vector3.Scale(instances[i].position,runtime.size);
                var key=Cell(positions[i]); if(!cells.TryGetValue(key,out var list)) cells[key]=list=new List<int>(); list.Add(i);
            }
        }
        public bool Find(Vector3 origin, Vector3 forward, float range, out int index, out Vector3 position)
        {
            index=-1; position=default; if(terrain==null) return false;
            var cell=Cell(origin); float best=range*range;
            forward.y=0; forward.Normalize();
            for(int z=-1;z<=1;z++) for(int x=-1;x<=1;x++)
            {
                if(!cells.TryGetValue(cell+new Vector2Int(x,z),out var list)) continue;
                foreach(int i in list)
                {
                    if(activated.TryGetValue(i,out var active) && (active==null || active.Fallen)) continue;
                    Vector3 delta=positions[i]-origin;
                    if(Mathf.Abs(delta.y)>3) continue;
                    delta.y=0; float sqr=delta.sqrMagnitude;
                    if(sqr>best || (sqr>.04f && Vector3.Dot(delta.normalized,forward)<.25f)) continue;
                    // A wall or rock between the player and the trunk blocks chopping.
                    bool blocked=false;
                    foreach(var hit in Physics.RaycastAll(origin+Vector3.up,delta.normalized,Mathf.Max(0,Mathf.Sqrt(sqr)-.6f),~0,QueryTriggerInteraction.Ignore))
                    {
                        if(hit.collider is CharacterController || hit.collider.GetComponentInParent<HarvestableTree>()!=null) continue;
                        blocked=true; break;
                    }
                    if(blocked) continue;
                    best=sqr; index=i; position=positions[i];
                }
            }
            return index>=0;
        }
        public HarvestableTree Activate(int index)
        {
            if(activated.TryGetValue(index,out var current)) return current;
            TreeInstance instance=instances[index];
            var prefab=runtime.treePrototypes[instance.prototypeIndex].prefab;
            var go=Instantiate(prefab,positions[index],Quaternion.Euler(0,instance.rotation*Mathf.Rad2Deg,0),transform);
            go.transform.localScale=new Vector3(instance.widthScale,instance.heightScale,instance.widthScale);
            current=go.AddComponent<HarvestableTree>(); activated[index]=current; removed.Add(index);
            var remaining=new List<TreeInstance>(instances.Length-removed.Count);
            for(int i=0;i<instances.Length;i++) if(!removed.Contains(i)) remaining.Add(instances[i]);
            runtime.SetTreeInstances(remaining.ToArray(),false); terrain.Flush();
            return current;
        }
        public float Fraction(int index) => activated.TryGetValue(index,out var current) && current!=null ? current.Fraction : 1;
        private void OnDestroy()
        {
            if(terrain!=null && original!=null)
            {
                terrain.terrainData=original;
                var collider=terrain.GetComponent<TerrainCollider>(); if(collider!=null) collider.terrainData=original;
            }
            if(runtime!=null) Destroy(runtime);
        }
    }
}
