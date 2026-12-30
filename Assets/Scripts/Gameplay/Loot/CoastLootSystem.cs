using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    [Serializable]
    public sealed class CoastBoxState
    {
        public string id;
        public long refillAt;
        public List<InventoryEntry> contents = new List<InventoryEntry>();

        public bool Waiting(long now) => contents.Count == 0 && refillAt > now;
        public void Changed(long now, int delay)
        {
            if (contents.Count > 0) refillAt = 0;
            else if (refillAt <= now) refillAt = now + Math.Max(1, delay);
        }
    }

    // Store only touched boxes. No timers run per crate: UTC deadlines are checked on demand.
    public sealed partial class CoastLootSystem : MonoBehaviour
    {
        public const int Capacity = 24;
        private const float Reach = 3.25f;
        private const float StreamIn = 68f, StreamOut = 81f;

        [Serializable]
        internal sealed class Save
        {
            public int version = 1;
            public List<CoastBoxState> boxes = new List<CoastBoxState>();
        }

        private sealed class Box
        {
            public CoastBoxPoint point;
            public CoastTableData table;
            public Vector3 anchor, position;
            public Quaternion rotation;
            public GameObject prefab, instance;
            public BoxCollider shape;
            public float retry;
            public bool Active => point.embedded || instance != null;
        }

        private static CoastBuildExclusion[] restricted;
        private readonly Dictionary<string, CoastBoxState> states = new Dictionary<string, CoastBoxState>();
        private readonly Dictionary<GameObject, Stack<GameObject>> pool = new Dictionary<GameObject, Stack<GameObject>>();
        private readonly List<Box> boxes = new List<Box>();
        private readonly List<Box> close = new List<Box>();
        private string savePath;
        private Transform player, root;
        private float streamAt, scanAt;
        private Box nearest;
        private bool dirty;
        public string WorldPrompt { get; private set; }

        public static bool IsRestricted(Vector3 pos)
        {
            if (restricted != null)
                foreach (var zone in restricted) if (zone.Contains(pos)) return true;
            return false;
        }

        // Only the owner reads an override from disk. Guests use it for this session only.
        internal string RoomLayout {get;private set;}
        const int LayoutLimit=4*1024*1024;
        const int PackedLimit=600*1024;
        internal static string PackLayout(string json)
        {
            var bytes=System.Text.Encoding.UTF8.GetBytes(json);
            if(bytes.Length>LayoutLimit)throw new InvalidDataException("CoastLoot.json > 4 MiB");
            using var output=new MemoryStream();
            using(var zip=new System.IO.Compression.GZipStream(output,System.IO.Compression.CompressionLevel.Fastest,true))
                zip.Write(bytes,0,bytes.Length);
            if(output.Length>PackedLimit)throw new InvalidDataException("CoastLoot.gz > 600 KiB");
            return Convert.ToBase64String(output.GetBuffer(),0,(int)output.Length);
        }
        internal static string ExpandLayout(string packed)
        {
            byte[] bytes=Convert.FromBase64String(packed);
            if(bytes.Length>PackedLimit)throw new InvalidDataException("Layout size");
            using var input=new MemoryStream(bytes);
            using var zip=new System.IO.Compression.GZipStream(input,System.IO.Compression.CompressionMode.Decompress);
            using var output=new MemoryStream();
            var chunk=new byte[16384];
            int count;
            while((count=zip.Read(chunk,0,chunk.Length))>0){
                if(output.Length+count>LayoutLimit)throw new InvalidDataException("Layout size");
                output.Write(chunk,0,count);
            }
            return new System.Text.UTF8Encoding(false,true).GetString(output.GetBuffer(),0,(int)output.Length);
        }
        public void Bind(PlayerInventory inventory)=>Bind(inventory,null);
        internal void Bind(PlayerInventory inventory,string ownerLayout)
        {
            if (player != null) return;
            var catalog = Resources.Load<CoastLootCatalog>("CoastLoot/Catalog");
            var packaged = Resources.Load<TextAsset>("CoastLoot/CoastLoot");
            if (catalog == null || packaged == null)
                throw new InvalidDataException("Запустите Tools / Project Test / Coast Loot / Sync JSON and prefabs.");
            var models = new Dictionary<string, GameObject>();
            foreach (var prefab in catalog.prefabs) models.Add(prefab.name.Substring("Loot_".Length), prefab);
            var layout = JsonUtility.FromJson<CoastLootLayout>(packaged.text);
            if (catalog.sourceHash == Hash128.Compute(packaged.text).ToString()) catalog.ApplyTables(layout);
            else layout.Validate();
            savePath = Path.Combine(CoastRules.SaveFolder, "loot-state.json");
            string custom = Path.Combine(CoastRules.SaveFolder, "CoastLoot.json");
            CoastLootLayout ReadLayout(string json)
            {
                var replacement = JsonUtility.FromJson<CoastLootLayout>(json);
                replacement.Validate();
                foreach (var id in replacement.models)
                    if (!models.ContainsKey(id)) throw new InvalidDataException("Нет модели " + id);
                return replacement;
            }
            if (ProjectTest.Menu.LanRoom.IsGuest)
            {
                if (!string.IsNullOrEmpty(ownerLayout))
                {
                    layout = ReadLayout(ExpandLayout(ownerLayout));
                    RoomLayout = ownerLayout;
                }
            }
            else if (File.Exists(custom))
            {
                try
                {
                    string json = File.ReadAllText(custom);
                    var replacement = ReadLayout(json);
                    if (ProjectTest.Menu.LanRoom.Active) RoomLayout = PackLayout(json);
                    layout = replacement;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Coast Loot · ошибка локального JSON. " + e.Message);
                    if (ProjectTest.Menu.LanRoom.Active)
                        GameplayHud.ShowToast("Не удалось загрузить CoastLoot.json. Используется стандартная добыча.");
                }
            }
            var floors = new Dictionary<string, CoastFloorPlan>();
            var tables = new Dictionary<string, CoastTableData>(StringComparer.OrdinalIgnoreCase);
            foreach (var floor in layout.buildings) floors.Add(floor.id, floor);
            foreach (var t in layout.tables) tables.Add(t.id, t);
            restricted = layout.restricted;
            foreach (var zone in restricted) zone.Cache();
            foreach (var p in layout.containers)
            {
                var b = floors[p.building];
                var prefab = models[p.model];
                Vector3 world = b.ToWorld(p.x, p.z);
                boxes.Add(new Box
                {
                    point = p, table = tables[p.table], anchor = world, position = world,
                    prefab = prefab, shape = prefab.GetComponent<BoxCollider>(),
                    rotation = Quaternion.Euler(0, b.yaw + p.yaw, 0)
                });
            }
            if(!ProjectTest.Menu.LanRoom.IsGuest)Load();
            player = inventory.transform;
            root = new GameObject("Coast • Loot").transform;
            Physics.SyncTransforms();
            Update();
        }

        private void Update()
        {
            if (player == null) return;
            float now = Time.unscaledTime;
            if (now >= streamAt)
            {
                streamAt = now + .45f;
                Stream(player.position, now);
            }
            if (now >= scanAt)
            {
                scanAt = now + .12f;
                Scan();
            }
        }

        private void Stream(Vector3 pos, float time)
        {
            close.Clear();
            foreach (var b in boxes)
            {
                float d = (b.anchor - pos).sqrMagnitude;
                if (d > StreamOut * StreamOut)
                {
                    if (b.instance != null) Recycle(b);
                    continue;
                }
                if (!b.Active && d < StreamIn * StreamIn && time >= b.retry)
                {
                    if (FindFloor(b, out var hit))
                    {
                        b.position = hit + Vector3.up * .01f;
                        if (pool.TryGetValue(b.prefab, out var free) && free.Count > 0)
                        {
                            b.instance = free.Pop();
                            b.instance.transform.SetPositionAndRotation(b.position, b.rotation);
                            b.instance.SetActive(true);
                        }
                        else b.instance = Instantiate(b.prefab, b.position, b.rotation, root);
                        b.instance.name = b.point.id;
                    }
                    else b.retry = time + 2;
                }
                if (b.Active && d < 16 * 16) close.Add(b);
            }
        }

        // A ray from the sky would place loot on the roof. Test just above the recorded floor,
        // then reject occupied volumes instead of moving a crate onto a wall or blocking a door.
        private static bool FindFloor(Box b, out Vector3 floor)
        {
            floor = b.anchor;
            if (!Physics.Raycast(b.anchor + Vector3.up*1.25f, Vector3.down, out var hit, 2.5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.normal.y < .74f || Mathf.Abs(hit.point.y - b.anchor.y) > .65f) return false;
            floor = hit.point;
            Vector3 center = floor + b.rotation * b.shape.center + Vector3.up * .055f;
            return !Physics.CheckBox(center, b.shape.size*.49f, b.rotation,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void Recycle(Box b)
        {
            if (!pool.TryGetValue(b.prefab, out var free))
                pool.Add(b.prefab, free = new Stack<GameObject>());
            b.instance.SetActive(false);
            if (free.Count < 2) free.Push(b.instance);
            else Destroy(b.instance);
            b.instance = null;
        }

        private bool Visible(Box box)
        {
            if (player == null || !box.Active || (box.position - player.position).sqrMagnitude > Reach*Reach)
                return false;
            Vector3 eye = player.position + Vector3.up * 1.32f;
            Vector3 target = box.position + (box.point.embedded ? Vector3.up * .44f : box.rotation * box.shape.center);
            if (!Physics.Linecast(eye, target, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return true;
            if (box.instance != null) return hit.collider.transform.IsChildOf(box.instance.transform);
            // The roadside boxes are existing parts of the FBX. Their colliders can share a sector.
            return (hit.point - target).sqrMagnitude < .72f*.72f;
        }

        private void Scan()
        {
            nearest = null;
            WorldPrompt = null;
            float best = Reach * Reach;
            foreach (var box in close)
            {
                float d = (box.position - player.position).sqrMagnitude;
                if (d >= best || !Visible(box)) continue;
                nearest = box;
                best = d;
            }
            if (nearest == null) return;
            long now = CoastRules.Now;
            WorldPrompt = states.TryGetValue(nearest.point.id, out var state) && state.Waiting(now)
                ? "Пусто · " + (state.refillAt - now) + " с"
                : nearest.table.title;
        }

        public bool TryInteract()
        {
            if (player == null) return false;
            Scan();
            var b = nearest;
            if (b == null) return false;
            if (SharedCoast.Visiting)return SharedCoast.Request(new CoastRequest{op="open",id="l"+b.point.id});
            if (!states.TryGetValue(b.point.id, out var state))
            {
                state = new CoastBoxState { id = b.point.id };
                states.Add(state.id, state);
            }
            if (state.Waiting(CoastRules.Now))
            {
                GameplayHud.ShowToast(WorldPrompt);
                return true;
            }
            void Changed()
            {
                state.Changed(CoastRules.Now, CoastRules.Config.lootSeconds);
                dirty = true;
                SaveWorld();
            }
            if (state.contents.Count == 0)
            {
                b.table.Roll(state.contents, Capacity);
                Changed();
            }
            GameplayHud.OpenContainer(b.table.title, state.contents, Capacity, Changed, null, () => Visible(b));
            return true;
        }

        internal Save NetworkSnapshot()=>new Save { boxes = new List<CoastBoxState>(states.Values) };
        internal void ApplySnapshot(Save save){
            states.Clear();
            foreach(var s in save.boxes)states[s.id]=s;
            scanAt=0;
        }
        internal LinkChest NetworkChest(string id,Vector3 position,bool open){
            var box=boxes.Find(b=>b.point.id==id);
            if(box==null || (box.position-position).sqrMagnitude>16)return null;
            if(!states.TryGetValue(id,out var state)){
                if(!open)return null;
                states.Add(id,state=new CoastBoxState{id=id});
            }
            void Commit(){
                state.Changed(CoastRules.Now,CoastRules.Config.lootSeconds);
                dirty=true;SaveWorld();
            }
            if(open && !state.Waiting(CoastRules.Now) && state.contents.Count==0){
                box.table.Roll(state.contents,Capacity);
                Commit();
            }
            if(!InventorySlots.Prepare(state.contents,Capacity))return null;
            return new LinkChest{id="l"+id,title=box.table.title,point=box.position,capacity=Capacity,contents=state.contents,commit=Commit};
        }

        private void Load()
        {
            foreach (string file in new[] { savePath, savePath + ".bak" })
            {
                if (!File.Exists(file)) continue;
                try
                {
                    var save = JsonUtility.FromJson<Save>(File.ReadAllText(file));
                    if (save == null || save.version != 1 || save.boxes == null)
                        throw new InvalidDataException("Ошибка сохранения ящиков");
                    foreach (var b in save.boxes)
                        if (b != null && !string.IsNullOrEmpty(b.id) && InventorySlots.Prepare(b.contents, Capacity))
                            states[b.id] = b;
                    return;
                }
                catch (Exception e) { Debug.LogWarning("Coast Loot · " + file + " · " + e.Message); }
            }
        }

        public void SaveWorld()
        {
            if (ProjectTest.Menu.LanRoom.IsGuest || !dirty || string.IsNullOrEmpty(savePath)) return;
            SharedCoast.DirtyLoot();
            try
            {
                var snapshot = new Save { boxes = new List<CoastBoxState>(states.Values) };
                string tmp = savePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(snapshot), new UTF8Encoding(false));
                if (File.Exists(savePath)) File.Replace(tmp, savePath, savePath + ".bak");
                else File.Move(tmp, savePath);
                dirty = false;
            }
            catch (Exception e) { Debug.LogError("Не удалось сохранить ящики. " + e.Message); }
        }

        private void OnDestroy()
        {
            SaveWorld();
            if (root != null) Destroy(root.gameObject);
            restricted = null;
        }
    }
}
