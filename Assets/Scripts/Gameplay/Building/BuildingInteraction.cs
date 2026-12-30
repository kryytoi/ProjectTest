using System;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectTest.Gameplay
{
    public sealed partial class ConstructionSystem
    {
        private PlacedBuildPiece targetPiece, inspected;
        private float nextTargetScan;
        internal bool DoorTarget => targetPiece && targetPiece.Door && !string.IsNullOrEmpty(WorldPrompt);
        internal void InspectDoor()
        {
            if (MobilePlayerController.UIBlocked || IsPlacing || Time.timeScale <= 0) return;
            ScanTarget();
            if (!DoorTarget || !Reachable(targetPiece)) return;
            inspected = targetPiece;
            OpenInspector();
        }
        private RectTransform inspector;
        private Text condition, maintenance, furnaceStatus, feedback;
        private Button upgradeButton, ironButton, steelButton, collectButton;
        public string WorldPrompt { get; private set; }

        private void ScanTarget()
        {
            nextTargetScan = Time.unscaledTime + .1f;
            targetPiece = null; WorldPrompt = null;
            if (!view || placed.Count == 0) return;
            var ray = view.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            Vector3 eye = inventory.transform.position + Vector3.up * 1.3f;
            if (Nearest(ray, 14f, out var hit))
            {
                var piece = hit.collider.GetComponentInParent<PlacedBuildPiece>();
                if (piece && piece.State != null && Vector3.Distance(hit.point, eye) < 3.8f &&
                    Visible(piece, eye, hit.point)) targetPiece = piece;
            }
            // A swung leaf is no longer under the crosshair. Test the original opening
            // as well, even when the camera ray continued through it to a floor.
            if (!targetPiece || !targetPiece.Door && !targetPiece.Option.Furnishing)
            {
                float bestDoor = 3.25f;
                foreach (var door in placed.Values)
                {
                    if (!door || !door.Door || (door.transform.position-eye).sqrMagnitude > 35f) continue;
                    var basis = door.transform;
                    var local = basis.InverseTransformPoint(eye);
                    float span = door.Id == "gate" ? 2.45f : .45f;
                    Vector3 grip = basis.TransformPoint(new Vector3(Mathf.Clamp(local.x,-span,span),1.15f,0));
                    Vector3 offset = grip - eye;
                    var plane = new Plane(basis.forward,basis.position);
                    bool through = false;
                    if (plane.Raycast(ray, out float distance) && distance < 13f)
                    {
                        Vector3 focus = basis.InverseTransformPoint(ray.GetPoint(distance));
                        through = Mathf.Abs(focus.x)<span+.14f && focus.y>=0 && focus.y<=2.4f;
                    }
                    float d = offset.magnitude;
                    if (!through && (d>2.35f || Vector3.Dot(ray.direction,offset)<.55f*d)) continue;
                    if (d>=bestDoor || !Visible(door,eye,grip)) continue;
                    targetPiece=door;
                    bestDoor=d;
                }
            }
            if (!targetPiece)
            {
                // Small chests and doors swung out of the reticle are still reachable on touch.
                int count = Physics.OverlapSphereNonAlloc(eye, 2.8f, overlaps, ~0, QueryTriggerInteraction.Ignore);
                float best = 2.8f;
                for (int i = 0; i < count; i++)
                {
                    var piece = overlaps[i].GetComponentInParent<PlacedBuildPiece>();
                    if (!piece || piece.State == null || (!piece.Door && !piece.Option.Furnishing)) continue;
                    Vector3 point = overlaps[i].bounds.center;
                    float distance = Vector3.Distance(point, eye);
                    if (Vector3.Dot(ray.direction, point - eye) < -.3f || distance >= best || !Visible(piece, eye, point)) continue;
                    targetPiece = piece; best = distance;
                }
            }
            if (!targetPiece) return;
            var state = targetPiece.State;
            WorldPrompt = targetPiece.Door
                ? (targetPiece.Door.Open ? "Закрыть  ·  " : "Открыть  ·  ") + targetPiece.Option.Title
                : targetPiece.Option.Title + "   " + state.hp + " / " + state.MaxHp;
        }

        private bool Visible(PlacedBuildPiece piece, Vector3 eye, Vector3 point)
        {
            Vector3 d = point - eye;
            return !Nearest(new Ray(eye, d.normalized), d.magnitude, out var obstacle) ||
                obstacle.collider.GetComponentInParent<PlacedBuildPiece>() == piece;
        }
        private bool Reachable(PlacedBuildPiece piece) =>
            piece != null && piece.State != null && placed.ContainsKey(piece.State.uid) && inventory &&
            (piece.transform.position - inventory.transform.position).sqrMagnitude <= 6.5f * 6.5f &&
            !bases[piece.State.baseId].Expired(CoastRules.Now);

        public bool AtWorkbench(PlayerInventory bag)
        {
            if (!bag || inventory != bag) return false;
            Vector3 eye = bag.transform.position + Vector3.up * 1.3f;
            foreach (var piece in placed.Values)
            {
                if (!piece || piece.Id != "workbench" || !Reachable(piece)) continue;
                Vector3 center = piece.transform.position + Vector3.up;
                if ((eye-center).sqrMagnitude <= 12.25f && Visible(piece, eye, center)) return true;
            }
            return false;
        }

        public bool TryInteract()
        {
            if (MobilePlayerController.UIBlocked || IsPlacing || Time.timeScale <= 0) return false;
            ScanTarget();
            if (!Reachable(targetPiece)) return false;
            if (targetPiece.Door && inventory.Equipped?.Definition.Kind != ItemKind.Explosive)
            {
                SetDoor(targetPiece, !targetPiece.Door.Open);
                return true;
            }
            inspected = targetPiece;
            OpenInspector();
            return true;
        }

        private void OpenInspector()
        {
            MenuOpen = true; MobilePlayerController.UIBlocked = true; combat.TriggerHeld = false;
            inspector = MenuUI.Box("Structure", safe, new Vector2(.19f, .16f), new Vector2(.81f, .84f), Panel);
            inspector.GetComponent<Image>().raycastTarget = true;
            Label(inspector, "Name", inspected.Option.Title, 29, .05f, .83f, .8f, .98f);
            TouchHud.Control("Close", inspector, Vector2.one, -45, -41, 58, TouchHud.Glyph.Cancel, CloseMenu);
            condition = Label(inspector, "Condition", "", 19, .05f, .74f, .95f, .84f);
            maintenance = Label(inspector, "Maintenance", "", 17, .05f, .65f, .95f, .74f);
            maintenance.color = MenuUI.Accent;
            if (inspected.Id == "cupboard" || inspected.Id == "craft_crate")
            {
                UIAction("Storage", inspector, inspected.Id == "cupboard" ? "ЗАПАС ЭМБЕРОВ" : "ОТКРЫТЬ ЯЩИК",
                    .05f, .45f, .55f, .61f, OpenStorage);
                string text = inspected.Id == "cupboard"
                    ? "1 эмбер на " + BaseMaintenance.TimeLeft(CoastRules.Config.emberSeconds) + "\nПервый расходуется сразу."
                    : "12 ячеек для хранения";
                Label(inspector, "Storage hint", text, 15, .58f, .45f, .96f, .61f);
            }
            else if (inspected.Id == "workbench")
            {
                UIAction("Research", inspector, "ИЗУЧИТЬ ЧЕРТЕЖИ", .05f,.44f,.51f,.61f, () => {
                    if (!AtWorkbench(inventory)) { feedback.text="Подойди ближе к верстаку"; return; }
                    CloseMenu(); hud.OpenWorkshop();
                });
                Label(inspector,"Research stock","Скрап  × "+inventory.Count("scrap")+"\nУровень "+inventory.WorkshopLevel+" / 3",16,.55f,.43f,.95f,.62f);
            }
            else if (inspected.Id == "furnace")
            {
                furnaceStatus = Label(inspector, "Furnace", "", 15, .05f, .54f, .95f, .65f);
                ironButton = UIAction("Smelt iron", inspector, "ЖЕЛЕЗО", .05f, .40f, .33f, .54f, () => StartSmelting("iron"));
                steelButton = UIAction("Smelt steel", inspector, "СТАЛЬ", .35f, .40f, .63f, .54f, () => StartSmelting("steel"));
                collectButton = UIAction("Collect", inspector, "ЗАБРАТЬ", .65f, .40f, .95f, .54f, CollectMetal);
            }
            else if (inspected.Door)
            {
                UIAction("Door", inspector, inspected.Door.Open ? "ЗАКРЫТЬ СТВОРКУ" : "ОТКРЫТЬ СТВОРКУ",
                    .05f, .44f, .56f, .61f, ToggleDoor);
            }
            else Label(inspector, "Support", "После потери всех опор элемент обрушится.", 16, .05f, .45f, .96f, .61f);
            if (!inspected.Option.Furnishing)
                upgradeButton = UIAction("Upgrade", inspector, "", .05f, .18f, .56f, .355f, Upgrade);
            else Label(inspector, "Appliance", "Предмет обстановки", 16, .05f, .18f, .56f, .355f);
            int damage = BuildingRules.Damage(inspected.State.grade, inventory.Equipped?.itemId);
            if (damage > 0)
            {
                var charge = UIAction("Use charge", inspector, "ПОДОРВАТЬ • " + inventory.Equipped.Definition.Name,
                    .59f, .18f, .95f, .355f, Detonate);
                charge.GetComponent<Image>().color = new Color(.52f, .18f, .105f);
            }
            else Label(inspector, "Raid", "Для подрыва возьми заряд в руки.", 15, .59f, .18f, .95f, .355f);
            feedback = Label(inspector, "Result", "", 16, .05f, .03f, .96f, .15f);
            feedback.color = MenuUI.Accent;
            RefreshInspector();
        }

        private void RefreshInspector()
        {
            if (!Reachable(inspected)) { CloseMenu(); return; }
            var state = inspected.State;
            condition.text = BuildingRules.Grades[state.grade] + "   •   Прочность " + state.hp + " / " + state.MaxHp;
            maintenance.text = BaseStatus(bases[state.baseId]);
            if (upgradeButton)
            {
                upgradeButton.interactable = state.grade < BuildingRules.Grades.Length - 1;
                upgradeButton.GetComponentInChildren<Text>().text = !upgradeButton.interactable ? "МАКСИМУМ" :
                    "УЛУЧШИТЬ • " + BuildingRules.Grades[state.grade + 1] + "   " + BuildingRules.UpgradeCost(state.grade);
            }
            if (furnaceStatus)
            {
                long seconds = state.readyAt - CoastRules.Now;
                ironButton.interactable = steelButton.interactable = state.batch == 0;
                collectButton.interactable = state.batch > 0 && seconds <= 0;
                furnaceStatus.text = state.batch == 0 ? "1 уголь + до 5 ед. руды на одну плавку" :
                    ItemCatalog.Get(state.product).Name + " ×" + state.batch + "   •   " +
                    (seconds <= 0 ? "Готово" : BaseMaintenance.TimeLeft(seconds));
            }
        }

        private void CloseInspector()
        {
            if (inspector) { inspector.gameObject.SetActive(false); Destroy(inspector.gameObject); }
            inspector = null; inspected = null; furnaceStatus = null; upgradeButton = null;
        }

        private void ToggleDoor()
        {
            if (!Reachable(inspected) || !inspected.Door) return;
            SetDoor(inspected,!inspected.Door.Open);
            CloseMenu();
        }
        private void SetDoor(PlacedBuildPiece piece, bool open)
        {
            if(SharedCoast.Visiting){
                SharedCoast.Request(new CoastRequest{op="door",id=piece.State.uid,flag=open});
                return;
            }
            piece.Door.SetOpen(open);
            piece.State.open = open;
            SaveWorld();
            nextTargetScan = 0;
        }

        private void OpenStorage()
        {
            if (!Reachable(inspected)) return;
            var piece = inspected;
            var house = bases[piece.State.baseId];
            bool fuel = piece.Id == "cupboard";
            CloseMenu();
            if(SharedCoast.Visiting){SharedCoast.Request(new CoastRequest{op="open",id="b"+piece.State.uid});return;}
            GameplayHud.OpenContainer(piece.Option.Title, piece.State.contents, fuel ? 6 : 12, () =>
            {
                if (!Reachable(piece)) return;
                if (fuel) house.Advance(CoastRules.Now, piece.State, CoastRules.Config.emberSeconds, CoastRules.Config.graceSeconds);
                SaveWorld();
            }, id => !fuel || id == "ember", () => Reachable(piece),
                () => { if (fuel && Reachable(piece)) GameplayHud.ShowToast(BaseStatus(house)); });
        }

        private void Upgrade()
        {
            if (!Reachable(inspected) || inspected.Option.Furnishing) return;
            var state = inspected.State;
            if (state.grade >= BuildingRules.Grades.Length - 1) return;
            if(SharedCoast.Visiting){SharedCoast.Request(new CoastRequest{op="upgrade",id=state.uid,level=state.grade});return;}
            var cost = BuildingRules.UpgradeCost(state.grade);
            if (!cost.Pay(inventory)) { feedback.text = "Нужно " + cost; return; }
            state.grade++; state.hp = state.MaxHp;
            inspected.RefreshCondition(); feedback.text = "Прочность восстановлена.";
            RefreshInspector(); SaveWorld();
        }

        private void Detonate()
        {
            if (!Reachable(inspected)) return;
            var piece = inspected;
            var state = piece.State;
            string item = inventory.Equipped?.itemId;
            int damage = BuildingRules.Damage(state.grade, item);
            if(SharedCoast.Visiting){
                if(SharedCoast.Request(new CoastRequest{op="raid",id=state.uid,item=item}))CloseMenu();
                return;
            }
            if (damage <= 0 || !inventory.Consume(item, 1)) return;
            Vector3 point = state.position + Vector3.up * piece.Size.y * .5f;
            CloseMenu();
            GameplayEffects.Flash(point); GameplayEffects.Chips(point, Vector3.up);
            state.hp = Math.Max(0, state.hp - damage);
            if (state.hp == 0)
            {
                GameplayHud.ShowToast("Разрушено • " + piece.Option.Title);
                Collapse(state);
            }
            else { piece.RefreshCondition(); GameplayHud.ShowToast("Прочность " + state.hp + " / " + state.MaxHp); }
            SaveWorld();
        }

        private void StartSmelting(string metal)
        {
            if (!Reachable(inspected) || inspected.Id != "furnace" || inspected.State.batch > 0) return;
            if(SharedCoast.Visiting){SharedCoast.Request(new CoastRequest{op="smelt",id=inspected.State.uid,item=metal});return;}
            string ore = metal + "_ore";
            int count = Math.Min(5, inventory.Count(ore));
            if (count < 1 || !new BuildCost(ore, count, "coal", 1).Pay(inventory))
            { feedback.text = "Нужны уголь и " + ItemCatalog.Get(ore).Name.ToLowerInvariant(); return; }
            var state = inspected.State;
            state.product = metal; state.batch = count; state.readyAt = CoastRules.Now + count * 2;
            feedback.text = "После плавки забери металл из печи.";
            SaveWorld(); RefreshInspector();
        }
        private void CollectMetal()
        {
            if (!Reachable(inspected) || inspected.Id != "furnace") return;
            var state = inspected.State;
            if (state.batch <= 0 || CoastRules.Now < state.readyAt) return;
            if(SharedCoast.Visiting){SharedCoast.Request(new CoastRequest{op="collect",id=state.uid});return;}
            if (!inventory.TryAdd(state.product, state.batch)) { feedback.text = "Освободи место в рюкзаке."; return; }
            feedback.text = "В рюкзаке • " + ItemCatalog.Get(state.product).Name + " ×" + state.batch;
            state.product = null; state.batch = 0; state.readyAt = 0;
            SaveWorld(); RefreshInspector();
        }
    }
}
