using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectTest.Gameplay
{
    public sealed partial class ConstructionSystem
    {
        private readonly RaycastHit[] rays = new RaycastHit[40];
        private readonly Collider[] overlaps = new Collider[48];
        private PlacedBuildPiece anchor;
        private BaseMaintenance previewBase;
        private Material previewColor;
        private float nextPreview;
        private string costText, lastHint;
        private const float BuildReach = 12f;

        private GameObject CreateInstance(BuildOption item)
        {
            if (item.Id == "workbench" || item.Id == "cupboard" || item.Id == "furnace")
            {
                var model = item.Id == "workbench" ? RoadModels.Bench() : CoastRules.Model(item.Id);
                if (!model) return null;
                var root = new GameObject(item.Title);
                model.transform.SetParent(root.transform, false);
                foreach (var old in model.GetComponentsInChildren<Collider>()) old.enabled = false;
                var collider = root.AddComponent<BoxCollider>();
                collider.center = Vector3.up * item.Size.y * .5f; collider.size = item.Size;
                root.AddComponent<PlacedBuildPiece>();
                return root;
            }
            if (item.Prefab == null) return null;
            if (item.Id == "door")
            {
                // Reuse the authored pivot, visuals and collision of the existing hinged leaf.
                var door = new GameObject(item.Title);
                var assembly = item.Prefab.GetComponent<BuildDoor>();
                var hinge = Instantiate(assembly.Hinges[0], door.transform, false);
                var script = door.AddComponent<BuildDoor>();
                script.Hinges = new[] { hinge }; script.Angles = assembly.Angles;
                door.AddComponent<PlacedBuildPiece>();
                return door;
            }
            var instance = Instantiate(item.Prefab);
            if (item.Id == "foundation") FoundationSupports.Attach(instance);
            if (item.Id == "door_wall")
            {
                var old = instance.GetComponent<BuildDoor>();
                foreach (var hinge in old.Hinges) hinge.gameObject.SetActive(false);
                old.enabled = false;
            }
            return instance;
        }

        private bool Nearest(Ray ray, float reach, out RaycastHit hit)
        {
            int count = Physics.RaycastNonAlloc(ray, rays, reach, ~0, QueryTriggerInteraction.Ignore);
            hit = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = rays[i];
                if (candidate.distance > reach || candidate.collider.transform.IsChildOf(inventory.transform)) continue;
                hit = candidate; reach = hit.distance;
            }
            return hit.collider != null;
        }

        public void RotatePreview()
        {
            if (!IsPlacing) return;
            rotation = Mathf.Repeat(rotation + 90, 360); UpdatePreview();
        }
        private void UpdatePreview()
        {
            nextPreview = Time.unscaledTime + .06f;
            if (!ghost || !view) return;
            PreviewValid = ResolveTarget() && CanPlace();
            var color = PreviewValid ? validMaterial : invalidMaterial;
            if (color != previewColor)
            {
                previewColor = color;
                foreach (var renderer in ghostRenderers)
                {
                    var materials = renderer.sharedMaterials;
                    Array.Fill(materials, color);
                    renderer.sharedMaterials = materials;
                }
            }
            string hint = PreviewValid ? costText : invalidReason;
            if (hint != lastHint) { lastHint = hint; placementText.text = option.Title + "   •   " + hint; }
        }

        private bool ResolveTarget()
        {
            anchor = null; previewBase = null;
            invalidReason = "Наведи на поверхность";
            var ray = view.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            Vector3 player = inventory.transform.position;
            bool found = Nearest(ray, 24, out var hit);
            if (!found || Vector3.Distance(hit.point, player) > BuildReach + 1)
            {
                Vector3 point = player + Vector3.ProjectOnPlane(ray.direction, Vector3.up).normalized * 5;
                ghost.transform.position = point;
                if (!option.GroundPiece || !Nearest(new Ray(point + Vector3.up * 3, Vector3.down), 6, out hit)) return false;
            }
            Vector3 position = hit.point;
            Quaternion yaw = Quaternion.Euler(0, initialYaw + rotation, 0);
            ghost.transform.SetPositionAndRotation(position, yaw);
            var target = hit.collider.GetComponentInParent<PlacedBuildPiece>();
            if (target != null && target.State == null) return false;

            if (option.GroundPiece)
            {
                bool foundation = option.Id == "foundation";
                if (target && (target.Id != option.Id && !(target.Id == "gate" && option.Id == "fence") &&
                    !(target.Id == "fence" && option.Id == "gate"))) return Blocked("Нужна земля");
                if (target && !foundation && option.Id != "gate" && option.Id != "fence") return Blocked("Нужна земля");
                if (!target && hit.normal.y < .8f) return Blocked("Слишком крутой склон");
                if (target)
                {
                    Vector3 local = target.transform.InverseTransformPoint(position);
                    Vector3 side = !foundation || Mathf.Abs(local.x) > Mathf.Abs(local.z)
                        ? Vector3.right * Mathf.Sign(local.x) : Vector3.forward * Mathf.Sign(local.z);
                    position = target.transform.TransformPoint(side * (foundation ? 3f : 6f));
                    yaw = target.transform.rotation * Quaternion.Euler(0, rotation, 0);
                    anchor = target;
                }
                else if (foundation)
                {
                    // Snap to a shared 3 m grid even when the reticle lands just beyond an edge.
                    position.x = Mathf.Round(position.x / 3) * 3; position.z = Mathf.Round(position.z / 3) * 3;
                    foreach (var piece in placed.Values)
                    {
                        if (piece.Id != "foundation" || !Neighbours(piece.State.position, position)) continue;
                        if (anchor && anchor.State.baseId != piece.State.baseId) return Blocked("Между двумя базами");
                        anchor = piece; position.y = piece.State.position.y;
                    }
                }
                ghost.transform.SetPositionAndRotation(position, yaw);
                if (!CheckGround(ref position, yaw)) return false;
            }
            else if (option.Id == "door")
            {
                if (!target || (target.Id != "door_wall" && target.Id != "arch"))
                {
                    // Looking through an empty opening may hit a floor behind the frame.
                    target = DoorFrame(ray);
                    if (!target) return Blocked("Наведи на дверной проём");
                }
                foreach (var p in placed.Values)
                    if (p.Id == "door" && p.State.supports.Contains(target.State.uid)) return Blocked("Дверь уже установлена");
                position = target.transform.position;
                yaw = target.transform.rotation * Quaternion.Euler(0, Mathf.Repeat(rotation, 180) * 2, 0);
                anchor = target;
            }
            else
            {
                if (!target) return Blocked("Сначала поставь фундамент");
                var transform = target.transform;
                if (option.Furnishing || option.Id == "ramp_floor" || option.Id == "column")
                {
                    if (!target.Option.Slab || hit.normal.y < .65f) return Blocked("Нужен пол или фундамент");
                    Vector3 local = transform.InverseTransformPoint(position);
                    if (option.Id == "ramp_floor") local = Vector3.zero;
                    float half = Mathf.Max(option.Size.x, option.Size.z) / 2;
                    float limit = Mathf.Max(0, 1.5f - half - .12f);
                    local.x = Mathf.Clamp(local.x, -limit, limit); local.z = Mathf.Clamp(local.z, -limit, limit);
                    local.y = target.Size.y;
                    position = transform.TransformPoint(local);
                    yaw = transform.rotation * Quaternion.Euler(0, rotation, 0);
                    if (option.Id == "cupboard" && !string.IsNullOrEmpty(bases[target.State.baseId].cupboardId))
                        return Blocked("На базе уже есть шкаф");
                }
                else if (option.Wall)
                {
                    if (!target.Option.Slab) return Blocked("Наведи на край пола");
                    Vector3 local = transform.InverseTransformPoint(position);
                    bool side = Mathf.Abs(local.x) > Mathf.Abs(local.z);
                    Vector3 offset = (side ? Vector3.right * Mathf.Sign(local.x) : Vector3.forward * Mathf.Sign(local.z)) * 1.5f;
                    position = transform.TransformPoint(offset + Vector3.up * target.Size.y);
                    yaw = transform.rotation * Quaternion.Euler(0, (side ? 90 : 0) + Mathf.Floor(rotation / 90) * 180, 0);
                }
                else if (option.Slab)
                {
                    if (target.Wall && !target.Option.GroundPiece && target.Size.y >= 2.95f)
                    {
                        float side = Mathf.Sign(transform.InverseTransformPoint(player).z);
                        if (Mathf.Repeat(rotation, 180) >= 90) side *= -1;
                        position = transform.position + Vector3.up * target.Size.y;
                        if (target.Id != "column") position += transform.forward * (side * 1.5f);
                        yaw = transform.rotation * Quaternion.Euler(0, rotation, 0);
                    }
                    else if (target.Option.Slab && target.Id != "foundation")
                    {
                        Vector3 local = transform.InverseTransformPoint(position);
                        Vector3 dir = Mathf.Abs(local.x) > Mathf.Abs(local.z) ? Vector3.right * Mathf.Sign(local.x) : Vector3.forward * Mathf.Sign(local.z);
                        position = transform.TransformPoint(dir * 3);
                    }
                    else return Blocked("Наведи на стену или верхний этаж");
                }
                else return Blocked("Нет опоры");
                anchor = target;
            }
            if (anchor) previewBase = bases[anchor.State.baseId];
            ghost.transform.SetPositionAndRotation(position, yaw);
            return true;
        }

        private PlacedBuildPiece DoorFrame(Ray ray)
        {
            PlacedBuildPiece nearest = null;
            float distance = BuildReach + 6;
            foreach (var frame in placed.Values)
            {
                if (frame.Id != "door_wall" && frame.Id != "arch") continue;
                var plane = new Plane(frame.transform.forward, frame.transform.position);
                if (!plane.Raycast(ray, out float d) || d > distance) continue;
                var point = frame.transform.InverseTransformPoint(ray.GetPoint(d));
                if (Mathf.Abs(point.x) > .52f || point.y < 0 || point.y > 2.3f) continue;
                distance = d; nearest = frame;
            }
            return nearest;
        }

        private static bool Neighbours(Vector3 a, Vector3 b)
        {
            Vector3 delta = a - b;
            return Mathf.Abs(delta.y) < .85f && Mathf.Abs(delta.x * delta.x + delta.z * delta.z - 9) < .03f;
        }

        private bool CheckGround(ref Vector3 position, Quaternion yaw)
        {
            var grades=Vector4.zero;
            float high = float.MinValue, low = float.MaxValue;
            for (int i = 0; i <= 4; i++)
            {
                var offset = i == 4 ? Vector3.zero : FoundationSupports.Corner(option.Size,i);
                Vector3 probe = position + yaw * offset;
                if (!CoastRules.CanBuild(probe)) return Blocked("Нельзя строить в этой зоне");
                if (!Nearest(new Ray(probe + Vector3.up * 1.5f, Vector3.down), 3f, out var sample) ||
                    sample.normal.y < .7f || sample.collider.GetComponentInParent<PlacedBuildPiece>())
                    return Blocked("Неровная или занятая земля");
                high = Mathf.Max(high, sample.point.y); low = Mathf.Min(low, sample.point.y);
                if(i<4)grades[i]=sample.point.y;
            }
            if (!anchor) position.y = high + .01f;
            if (position.y - low > .65f || position.y < high - .06f) return Blocked("Перепад высоты");
            if(option.Id=="foundation")
                ghost.GetComponentInChildren<FoundationSupports>()?.Fit(option.Size,position.y,grades);
            return true;
        }

        private bool Blocked(string why) { invalidReason = why; return false; }

        private bool CanPlace()=>CheckPlacement(ghost,ghostColliders,option,previewBase,anchor,inventory,inventory.transform.position);
        private bool CheckPlacement(GameObject ghost,Collider[] ghostColliders,BuildOption option,
            BaseMaintenance previewBase,PlacedBuildPiece anchor,PlayerInventory inventory,Vector3 builder)
        {
            Vector3 position = ghost.transform.position;
            if ((position - builder).sqrMagnitude > BuildReach * BuildReach) return Blocked("Слишком далеко");
            if (!CoastRules.CanBuild(position)) return Blocked("Нельзя строить в этой зоне");
            if (previewBase != null && previewBase.Expired(CoastRules.Now)) return Blocked("База разрушена");
            foreach (var collider in ghostColliders)
            {
                Bounds local;
                if (collider is BoxCollider box) local = new Bounds(box.center, box.size);
                else if (collider is MeshCollider mesh && mesh.sharedMesh != null) local = mesh.sharedMesh.bounds;
                else continue;
                Vector3 center = collider.transform.TransformPoint(local.center);
                Vector3 scale = collider.transform.lossyScale;
                Vector3 half = Vector3.Scale(local.extents, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                half = Vector3.Max(half - Vector3.one * .022f, Vector3.one * .005f);
                if (option.Wall && half.x > .25f) half.x -= .16f; // Corner joint clearance.
                int count = Physics.OverlapBoxNonAlloc(center, half, overlaps, collider.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                if (count == overlaps.Length) return Blocked("Место занято");
                for (int i = 0; i < count; i++)
                {
                    var hit = overlaps[i];
                    if (hit is TerrainCollider && option.GroundPiece) continue;
                    var other = hit.GetComponentInParent<PlacedBuildPiece>();
                    if (other && anchor && other == anchor && option.Id == "door") continue;
                    if (other && other.Wall && option.Id == "ramp_floor" &&
                        Mathf.Abs(Vector3.Dot(other.transform.position - position, other.transform.forward)) >= 1.45f) continue;
                    if (other && other.State != null && other.State.baseId != previewBase?.id) return Blocked("Слишком близко к другой базе");
                    return Blocked("Пересечение с препятствием");
                }
            }
            if (!option.Cost.Available(inventory)) return Blocked("Нужно " + costText);
            return true;
        }

        public bool TryPlace()
        {
            if (!IsPlacing || IsBlockingUI || hud.IsOpen) return false;
            UpdatePreview();
            if (!PreviewValid) { GameplayHud.ShowToast(invalidReason); return false; }
            if(SharedCoast.Visiting)return SharedCoast.Request(new CoastRequest{op="place",item=option.Id,
                point=ghost.transform.position,yaw=ghost.transform.eulerAngles.y,id=anchor?anchor.State.uid:null});
            var item = CreateInstance(option);
            if (!item || !option.Cost.Pay(inventory)) { if (item) Destroy(item); return false; }
            AddStructure(item, option, ghost.transform.position, ghost.transform.eulerAngles.y, previewBase, anchor);
            Physics.SyncTransforms(); SaveWorld();
            GameplayHud.ShowToast("Установлено • " + option.Title);
            UpdatePreview(); return true;
        }
    }
}
