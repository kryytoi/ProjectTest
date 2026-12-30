using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    public sealed partial class ConstructionSystem
    {
        private readonly Dictionary<string, PlacedBuildPiece> placed = new Dictionary<string, PlacedBuildPiece>();
        private readonly Dictionary<string, BaseMaintenance> bases = new Dictionary<string, BaseMaintenance>();
        private BuildingSave world = new BuildingSave();
        private long lastCheck = -1;
        private bool loaded;
        public IReadOnlyList<BuildingPieceState> Structures => world.pieces;
        public IReadOnlyList<BaseMaintenance> Bases => world.bases;

        private void RegisterBase(BaseMaintenance house)
        {
            bases.Add(house.id, house);
            world.bases.Add(house);
        }

        private PlacedBuildPiece BindPiece(GameObject obj, BuildOption item, BuildingPieceState state)
        {
            obj.transform.SetParent(placedRoot, false);
            obj.transform.SetPositionAndRotation(state.position, Quaternion.Euler(0, state.yaw, 0));
            if(item.Id=="foundation")
                obj.GetComponentInChildren<FoundationSupports>()?.Restore(item.Size);
            var piece = obj.GetComponent<PlacedBuildPiece>();
            piece.Bind(item, state);
            placed.Add(state.uid, piece);
            world.pieces.Add(state);
            if (item.Id == "cupboard") bases[state.baseId].cupboardId = state.uid;
            return piece;
        }

        private void AddStructure(GameObject obj, BuildOption item, Vector3 position, float yaw,
            BaseMaintenance house, PlacedBuildPiece parent)
        {
            if (house == null)
            {
                house = BaseMaintenance.Start(CoastRules.Now, CoastRules.Config.graceSeconds);
                RegisterBase(house);
            }
            int grade = item.Id == "furnace" ? 2 : item.Furnishing ? 1 : 0;
            var state = new BuildingPieceState {
                uid = Guid.NewGuid().ToString("N"), id = item.Id, position = position, yaw = yaw,
                baseId = house.id, hp = BuildingRules.Health(grade), grade = grade, grounded = item.GroundPiece
            };
            if (parent) state.supports.Add(parent.State.uid);
            var piece = BindPiece(obj, item, state);
            foreach (var other in placed.Values)
            {
                if (piece == other || other.State.baseId != state.baseId) continue;
                LinkSupport(piece, other);
                LinkSupport(other, piece);
            }
        }

        // Register additional edges introduced later, for example a second wall under a roof.
        private static void LinkSupport(PlacedBuildPiece child, PlacedBuildPiece parent)
        {
            var state = child.State;
            if (state.supports.Contains(parent.State.uid)) return;
            Vector3 local = parent.transform.InverseTransformPoint(state.position);
            float x = Mathf.Abs(local.x), z = Mathf.Abs(local.z);
            bool edge = Mathf.Abs(x - 1.5f) < .02f && z < .02f || Mathf.Abs(z - 1.5f) < .02f && x < .02f;
            bool neighbour = child.Option.Slab && parent.Option.Slab && child.State.grounded == parent.State.grounded &&
                Mathf.Abs(local.y) < .02f && Neighbours(state.position, parent.State.position);
            bool onFloor = !state.grounded && child.Wall && child.Id != "column" && parent.Option.Slab &&
                Mathf.Abs(local.y - parent.Size.y) < .02f && edge;
            bool onWall = child.Option.Slab && !state.grounded && parent.Wall && !parent.State.grounded &&
                Mathf.Abs(local.y - parent.Size.y) < .02f &&
                (parent.Id == "column" ? x < .02f && z < .02f : x < .02f && Mathf.Abs(z - 1.5f) < .02f);
            if (neighbour || onFloor || onWall) state.supports.Add(parent.State.uid);
        }

        private BuildingPieceState Cupboard(BaseMaintenance house)
        {
            if (string.IsNullOrEmpty(house.cupboardId)) return null;
            return placed.TryGetValue(house.cupboardId, out var item) ? item.State : null;
        }
        private string BaseStatus(BaseMaintenance house) =>
            house.Status(CoastRules.Now, Cupboard(house)?.Embers ?? 0, CoastRules.Config.emberSeconds);

        private void TickSettlement()
        {
            long now = CoastRules.Now;
            if (!loaded || now == lastCheck) return;
            if(ProjectTest.Menu.LanRoom.IsGuest){lastCheck=now;if(inspected)RefreshInspector();return;}
            lastCheck = now;
            bool changed = false;
            var config = CoastRules.Config;
            for (int i = world.bases.Count - 1; i >= 0; i--)
            {
                var house = world.bases[i];
                if (house.Advance(now, Cupboard(house), config.emberSeconds, config.graceSeconds))
                {
                    changed = true;
                    if (house.paidUntil == 0) GameplayHud.ShowToast("Кончились эмберы. " + BaseStatus(house));
                }
                if (!house.Expired(now)) continue;
                for (int j = world.pieces.Count - 1; j >= 0; j--)
                    if (world.pieces[j].baseId == house.id) RemovePiece(world.pieces[j], false);
                world.bases.RemoveAt(i); bases.Remove(house.id);
                GameplayHud.ShowToast("База разрушена. Истёк срок содержания.");
                changed = true;
            }
            if (changed) SaveWorld();
            if (inspected != null) RefreshInspector();
        }

        private void RemovePiece(BuildingPieceState state, bool raid)
        {
            if (!placed.TryGetValue(state.uid, out var piece)) return;
            if (piece == inspected) CloseMenu();
            if (piece == targetPiece) { targetPiece = null; WorldPrompt = null; }
            if (raid)
            {
                if (state.id == "cupboard")
                {
                    var house = bases[state.baseId];
                    house.LoseCupboard(CoastRules.Now, CoastRules.Config.raidSeconds);
                    GameplayHud.ShowToast("Эмбер-шкаф уничтожен. " + BaseStatus(house));
                }
                foreach (var entry in state.contents)
                    WorldPickup.Spawn(entry.itemId, entry.quantity, state.position + Vector3.up * .45f, entry.loaded);
                if (state.batch > 0 && state.readyAt <= CoastRules.Now)
                    WorldPickup.Spawn(state.product, state.batch, state.position + Vector3.up * .45f);
            }
            placed.Remove(state.uid); world.pieces.Remove(state);
            piece.gameObject.SetActive(false); Destroy(piece.gameObject);
        }

        private void Collapse(BuildingPieceState hit)
        {
            var house = bases[hit.baseId];
            RemovePiece(hit, true);
            var supported = BuildingRules.Supported(world.pieces);
            for (int i = world.pieces.Count - 1; i >= 0; i--)
                if (!supported.Contains(world.pieces[i].uid)) RemovePiece(world.pieces[i], true);
            foreach (var p in world.pieces) p.supports.RemoveAll(id => !placed.ContainsKey(id));
            SplitDisconnected(house);
        }

        private void SplitDisconnected(BaseMaintenance house)
        {
            var links = new Dictionary<string, List<string>>();
            foreach (var piece in world.pieces)
                if (piece.baseId == house.id) links.Add(piece.uid, new List<string>());
            if (links.Count == 0) { bases.Remove(house.id); world.bases.Remove(house); return; }
            foreach (var pair in links)
                foreach (var parent in placed[pair.Key].State.supports)
                    if (links.TryGetValue(parent, out var reverse))
                    {
                        pair.Value.Add(parent);
                        reverse.Add(pair.Key);
                    }
            var visited = new HashSet<string>();
            var queue = new Queue<string>();
            // Only the component with the original cupboard keeps its paid time.
            void Visit(string first, BaseMaintenance keeper)
            {
                queue.Enqueue(first); visited.Add(first);
                while (queue.Count > 0)
                {
                    string id = queue.Dequeue();
                    placed[id].State.baseId = keeper.id;
                    foreach (var next in links[id]) if (visited.Add(next)) queue.Enqueue(next);
                }
            }
            if (!string.IsNullOrEmpty(house.cupboardId) && links.ContainsKey(house.cupboardId))
                Visit(house.cupboardId, house);
            foreach (string key in links.Keys)
            {
                if (visited.Contains(key)) continue;
                if (visited.Count == 0) { Visit(key, house); continue; }
                var split = BaseMaintenance.Start(CoastRules.Now, CoastRules.Config.graceSeconds);
                if (house.deadline > 0) { split.deadline = house.deadline; split.raided = house.raided; }
                RegisterBase(split);
                Visit(key, split);
            }
        }

        public void SaveWorld()
        {
            if (!loaded || ProjectTest.Menu.LanRoom.IsGuest) return;
            SharedCoast.DirtyBuildings();
            PlayerPrefs.SetString(worldKey, JsonUtility.ToJson(world));
            PlayerPrefs.Save();
        }

        private void LoadStructures()
        {
            if (!ProjectTest.Menu.LanRoom.IsGuest && PlayerPrefs.HasKey(BuildSaveKey))
            {
                var json = PlayerPrefs.GetString(BuildSaveKey);
                try
                {
                    var saved = JsonUtility.FromJson<BuildingSave>(json);
                    if (saved == null || saved.version != 2 || saved.bases == null || saved.pieces == null)
                        throw new ArgumentException("Неверная версия");
                    foreach (var house in saved.bases)
                    {
                        if (house == null || string.IsNullOrEmpty(house.id) || bases.ContainsKey(house.id)) continue;
                        house.cupboardId = null;
                        RegisterBase(house);
                    }
                    foreach (var state in saved.pieces)
                    {
                        if (state == null || string.IsNullOrEmpty(state.uid) || placed.ContainsKey(state.uid) ||
                            string.IsNullOrEmpty(state.baseId) || !bases.ContainsKey(state.baseId) ||
                            state.grade < 0 || state.grade >= BuildingRules.Grades.Length || state.hp <= 0 ||
                            !float.IsFinite(state.position.sqrMagnitude) || !float.IsFinite(state.yaw)) continue;
                        var item = Catalog.Find(state.id);
                        if (item == null) continue;
                        if (state.supports == null) state.supports = new List<string>();
                        if (state.contents == null) state.contents = new List<InventoryEntry>();
                        state.contents.RemoveAll(e => e == null || e.Definition == null || e.quantity <= 0);
                        InventorySlots.Prepare(state.contents, 12);
                        var instance = CreateInstance(item);
                        if (!instance) throw new ArgumentException("Нет модели " + state.id);
                        BindPiece(instance, item, state);
                    }
                }
                catch (Exception ex)
                {
                    PlayerPrefs.SetString(BuildSaveKey + ".backup", json);
                    Debug.LogWarning("Ошибка чтения построек Coast. Создана резервная копия. " + ex.Message);
                }
            }
            loaded = true;
            TickSettlement();
        }
    }
}
