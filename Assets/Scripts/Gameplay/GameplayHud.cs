using System.Collections.Generic;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Glyph = ProjectTest.Gameplay.TouchHud.Glyph;

namespace ProjectTest.Gameplay
{
    public sealed partial class GameplayHud : MonoBehaviour
    {
        private static GameplayHud instance;
        private PlayerInventory inventory;
        private PlayerCombat combat;
        private Canvas canvas;
        private RectTransform safe, hudRoot, modal;
        private MobilePlayerController motor;
        private Image crouchIcon, fireIcon, reloadIcon, interactionIcon;
        private Button sightButton;
        private Image sightIcon, crosshair;
        private GameObject doorSettings;
        private bool reloadingShown;
        private bool hotbarActive, crouchShown;
        private string previousPrompt, previousNode;
        private PlayerCombat.TargetKind previousTarget;
        private int previousHealth = -1;
        private Text weaponLabel, magazineLabel, prompt, toast, treeText;
        private Image weaponIcon, treeFill;
        private RectTransform interaction, treeBar, toastBox;
        private bool admin;
        // The current build has one offline world. Its owner is the only local admin.
        public static bool LocalAdmin => GameSession.OwnsCoast;
        internal static bool CanWarp=>LocalAdmin && instance && instance.IsOpen && instance.admin && CoastRules.Active;
        void Travel(){
            if(!CanWarp)return;
            if(IslandMapOverlay.Instance && IslandMapOverlay.Instance.Travel())Close();
            else ShowToast("Выбери метку на свободном участке суши");
        }
        private float toastUntil, toastStart;
        private CanvasGroup toastFade;
        private readonly Queue<string> messages = new Queue<string>(4);
        private Rect lastSafe;
        private readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        private static readonly Color Panel = new Color(0.055f, 0.071f, 0.078f, 0.94f);
        private static readonly Color Card = new Color(0.085f, 0.105f, 0.115f, 0.96f);
        private static readonly Color TextColor = new Color(0.918f, 0.902f, 0.863f, 1f);

        public bool IsOpen => modal != null;

        public void UseHotbar()
        {
            hotbarActive = true;
            hudRoot.Find("Equipped weapon").gameObject.SetActive(false);
        }

        public void Bind(PlayerInventory bag, PlayerCombat playerCombat)
        {
            instance = this;
            inventory = bag;
            combat = playerCombat;
            canvas = MenuUI.Canvas("Survival HUD", transform, null, 60);
            safe = MenuUI.Rect("Safe area", canvas.transform, Vector2.zero, Vector2.one);
            hudRoot = MenuUI.Rect("Gameplay controls", safe, Vector2.zero, Vector2.one);
            inventory.Changed += OnChanged;

            // Streamlined top-right utility buttons aligned cleanly above the minimap.
            TouchHud.Control("Inventory", hudRoot, Vector2.one, -124, -46, 62, Glyph.Backpack, OpenInventory);
            if(!LanRoom.IsGuest)TouchHud.Control("Admin", hudRoot, Vector2.one, -52, -46, 60, Glyph.Admin, OpenAdmin);
            TouchHud.Control("Menu", hudRoot, Vector2.one, -196, -46, 60, Glyph.Menu, () =>
            {
                var session = FindAnyObjectByType<GameSession>();
                if (session != null) session.ReturnToMenu();
                else UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
            });

            var status = MenuUI.OutlineBox("Equipped weapon", hudRoot, new Vector2(.34f, .035f), new Vector2(.67f, .135f), MenuUI.PanelGlass, MenuUI.Border, 1f);
            weaponIcon = Icon(status, "axe", .02f, .12f, .22f, .90f);
            weaponLabel = Label(status, "Weapon", "", 17, .25f, .43f, .94f, .94f);
            magazineLabel = Label(status, "Ammo", "", 14, .25f, .05f, .96f, .47f, MenuUI.Muted);

            crosshair = TouchHud.Draw(TouchHud.At("Crosshair", hudRoot, Vector2.one * .5f, 0, 0, 24, 24), Glyph.Crosshair);
            crosshair.color = new Color(0.95f, 0.94f, 0.90f, 0.85f);

            var corner = TouchHud.BottomRight;
            var fire = TouchHud.Control("Fire", hudRoot, corner, -92, 133, 136, Glyph.Hand, null, true);
            fireIcon = TouchHud.Face(fire);
            fire.gameObject.AddComponent<CombatTouchButton>().Bind(combat, inventory);

            reloadIcon = TouchHud.Face(TouchHud.Control("Reload", hudRoot, corner, -214, 110, 84, Glyph.Reload, combat.StartReload));
            sightButton = TouchHud.Control("Aim",hudRoot,corner,-287,274,78,Glyph.Crosshair,combat.ToggleAim);
            sightIcon = TouchHud.Face(sightButton);
            motor = bag.GetComponent<MobilePlayerController>();
            if (motor != null)
            {
                TouchHud.Control("Jump", hudRoot, corner, -77, 265, 96, Glyph.Jump, motor.RequestJump);
                var crouch = TouchHud.Control("Crouch", hudRoot, corner, -185, 255, 88, Glyph.Crouch, () =>
                {
                    if (!motor.ToggleCrouch() && motor.IsCrouching && !MobilePlayerController.UIBlocked)
                        ShowToast("Мало места, чтобы встать.");
                });
                crouchIcon = TouchHud.Face(crouch);
            }

            interaction = MenuUI.Rect("Interaction", hudRoot, Vector2.zero, Vector2.one);
            interactionIcon = TouchHud.Face(TouchHud.Control("Interact", interaction, corner, -311, 180, 88, Glyph.Hand, combat.Interact, true));
            doorSettings = TouchHud.Control("Door management", interaction, corner,-398,180,66,Glyph.Wrench,
                () => ConstructionSystem.Instance?.InspectDoor()).gameObject;
            doorSettings.SetActive(false);
            prompt = Fit(Label(interaction, "Target", "", 16, .32f, .31f, .68f, .365f, TextColor, TextAnchor.MiddleCenter), 11);
            prompt.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -1);
            interaction.gameObject.SetActive(false);

            // Clean translucent resource durability bar.
            treeBar = MenuUI.OutlineBox("Tree durability", hudRoot, new Vector2(.40f, .37f), new Vector2(.60f, .425f), MenuUI.PanelGlass, MenuUI.Border, 1f);
            Box("Track", treeBar, .035f, .14f, .965f, .30f, new Color(1f, 1f, 1f, 0.14f));
            treeFill = Box("Health", treeBar, .035f, .14f, .965f, .30f, MenuUI.Accent).GetComponent<Image>();
            treeText = Label(treeBar, "Tree health", "ДЕРЕВО", 12, .04f, .34f, .96f, .95f, TextColor, TextAnchor.MiddleCenter);

            // Unobtrusive notification toast with translucent dark glass pill.
            toastBox = MenuUI.OutlineBox("Toast pill", safe, new Vector2(.30f, .76f), new Vector2(.70f, .815f), MenuUI.PanelGlass, MenuUI.Border, 1f);
            toastBox.gameObject.SetActive(false);
            toastFade = toastBox.gameObject.AddComponent<CanvasGroup>();
            toastFade.blocksRaycasts = false;
            toastFade.interactable = false;
            toast = Fit(Label(toastBox, "Notifications", "", 15, .04f, .05f, .96f, .95f, TextColor, TextAnchor.MiddleCenter), 11);
            toast.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -1);
            OnChanged();
        }

        private RectTransform Box(string name, Transform parent, float x0, float y0, float x1, float y1, Color color)
            => MenuUI.Box(name, parent, new Vector2(x0, y0), new Vector2(x1, y1), color);

        private Text Label(Transform parent, string name, string text, int size, float x0, float y0, float x1, float y1, Color? color = null, TextAnchor alignment = TextAnchor.MiddleLeft)
            => MenuUI.Label(name, parent, text, size, new Vector2(x0, y0), new Vector2(x1, y1), color ?? TextColor, alignment);

        private Button Button(Transform parent, string name, string text, float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction clicked, bool primary = false)
        {
            var button = MenuUI.Button(name, parent, text, new Vector2(x0, y0), new Vector2(x1, y1), clicked, primary);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = button.GetComponentInChildren<Text>();
            label.fontSize = 15;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 15;
            return button;
        }

        private Image Icon(Transform parent, string id, float x0, float y0, float x1, float y1)
        {
            var rect = MenuUI.Rect("Icon / " + id, parent, new Vector2(x0, y0), new Vector2(x1, y1));
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.sprite = SpriteFor(id);
            image.color = image.sprite != null ? Color.white : Color.clear;
            return image;
        }

        private Sprite SpriteFor(string id)
        {
            if(id=="scrap")id="parts";
            if (!icons.TryGetValue(id, out var sprite))
            {
                Texture2D texture = id == "axe" ? null : Resources.Load<Texture2D>("Survival/Icons/" + id);
                sprite = texture != null ? Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f) : CoastIcons.Find(id);
                icons[id] = sprite;
            }
            return sprite;
        }

        public static void ShowToast(string message)
        {
            if (instance == null || instance.toast == null) return;
            instance.Notify(message);
        }

        private void Notify(string message)
        {
            if (string.IsNullOrEmpty(message)) {
                messages.Clear();
                toast.text = "";
                toastBox.gameObject.SetActive(false);
                return;
            }
            float now = Time.unscaledTime;
            if (toast.text == message && now < toastUntil - .25f) {
                if (messages.Count == 0) toastUntil = Mathf.Max(toastUntil, now + 1.1f);
                return;
            }
            if (toastBox.gameObject.activeSelf) {
                if (messages.Contains(message)) return;
                if (messages.Count == 4) messages.Dequeue();
                messages.Enqueue(message);
                toastUntil = Mathf.Min(toastUntil, Mathf.Max(toastStart + 1.35f, now + .24f));
                return;
            }
            toast.text = message;
            toastStart = now;
            toastUntil = now + (messages.Count > 0 ? 1.35f : 2.8f);
            toastFade.alpha = 0;
            toastBox.SetAsLastSibling();
            toastBox.gameObject.SetActive(true);
        }

        private void UpdateToast()
        {
            if (!toastBox.gameObject.activeSelf) return;
            float now = Time.unscaledTime;
            float enter = Mathf.SmoothStep(0,1,(now-toastStart)/.16f);
            float leave = Mathf.SmoothStep(0,1,(toastUntil-now)/.24f);
            toastFade.alpha = enter * leave;
            toastBox.anchoredPosition = Vector2.up * (8f*(enter-1f)+5f*(1f-leave));
            if (now < toastUntil) return;
            toast.text = "";
            toastBox.gameObject.SetActive(false);
            if (messages.Count > 0) Notify(messages.Dequeue());
        }

        private void OnChanged()
        {
            if (inventory == null) return;
            var equipped = inventory.Equipped;
            fireIcon.sprite = TouchHud.Symbol(TouchHud.Attack(equipped));
            sightButton.gameObject.SetActive(equipped?.Definition.Kind == ItemKind.Weapon);
            RefreshReload(equipped);
            weaponLabel.text = equipped?.Definition.Name ?? "В руках ничего нет";
            weaponLabel.color = equipped?.Definition.Color ?? TextColor;
            weaponIcon.sprite = equipped != null ? SpriteFor(equipped.itemId) : null;
            weaponIcon.color = weaponIcon.sprite != null ? Color.white : Color.clear;
            if (IsOpen && !admin)
            {
                if (crafting) RenderRecipes();
                else RenderInventory();
            }
        }

        private void RefreshReload(InventoryEntry item)
        {
            reloadingShown = combat.Reloading;
            reloadIcon.color = reloadingShown ? MenuUI.Accent : item?.Definition.Kind == ItemKind.Weapon ?
                Color.white : new Color(1, 1, 1, .48f);
        }

        private void Update()
        {
            if (inventory == null) return;
            var area = Screen.safeArea;
            if (area != lastSafe && Screen.width > 0 && Screen.height > 0)
            {
                lastSafe = area;
                safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
                safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            }
            if (Keyboard.current != null)
            {
                var keys = Keyboard.current;
                if (keys.f1Key.wasPressedThisFrame) { if (IsOpen && admin) Close(); else OpenAdmin(); }
                else if (keys.tabKey.wasPressedThisFrame || keys.iKey.wasPressedThisFrame) { if (IsOpen && !admin) Close(); else OpenInventory(); }
                if (keys.escapeKey.wasPressedThisFrame && IsOpen) { MobilePlayerController.UIEscapeConsumedFrame = Time.frameCount; Close(); }
            }
            UpdateToast();
            sightIcon.color = combat.Aiming ? MenuUI.Accent : Color.white;
            sightButton.interactable = !combat.Reloading;
            crosshair.enabled = !combat.Aiming;
            // Keep the aim mark over the camera, independent of asymmetric display cutouts.
            if (crosshair.enabled && Screen.width > 0 && Screen.height > 0)
            {
                var pixel = combat.AimPixel;
                Vector2 anchor = new Vector2((pixel.x-area.xMin)/Mathf.Max(1f,area.width),
                    (pixel.y-area.yMin)/Mathf.Max(1f,area.height));
                var reticle = crosshair.rectTransform;
                if (reticle.anchorMin != anchor) reticle.anchorMin = reticle.anchorMax = anchor;
            }
            if (IsOpen) { CheckContainer(); return; }
            if (motor != null && motor.IsCrouching != crouchShown)
            {
                crouchShown = motor.IsCrouching;
                crouchIcon.sprite = TouchHud.Symbol(crouchShown ? Glyph.Stand : Glyph.Crouch);
                crouchIcon.color = crouchShown ? MenuUI.Accent : Color.white;
            }
            if (combat.Reloading != reloadingShown) RefreshReload(inventory.Equipped);
            bool placing = ConstructionSystem.Instance != null && ConstructionSystem.Instance.IsPlacing;
            string message = placing ? null : combat.InteractionPrompt;
            bool managingDoor = message != null && ConstructionSystem.Instance && ConstructionSystem.Instance.DoorTarget &&
                message == ConstructionSystem.Instance.WorldPrompt;
            if (doorSettings.activeSelf != managingDoor) doorSettings.SetActive(managingDoor);
            if (previousPrompt != message || previousTarget != combat.InteractionKind || interaction.gameObject.activeSelf != (message != null))
            {
                previousPrompt = message;
                previousTarget = combat.InteractionKind;
                interaction.gameObject.SetActive(message != null);
                if (message != null)
                {
                    var symbol = previousTarget switch
                    {
                        PlayerCombat.TargetKind.Container => Glyph.Crate,
                        PlayerCombat.TargetKind.Structure => Glyph.Wrench,
                        PlayerCombat.TargetKind.Resource => TouchHud.Attack(inventory.Equipped),
                        _ => Glyph.Hand
                    };
                    interactionIcon.sprite = TouchHud.Symbol(symbol);
                    prompt.text = previousTarget == PlayerCombat.TargetKind.Resource ? "" : message;
                }
            }
            float fraction = placing ? -1 : combat.TreeHealth;
            if (treeBar.gameObject.activeSelf != (fraction >= 0)) treeBar.gameObject.SetActive(fraction >= 0);
            if (fraction >= 0 && (previousHealth != Mathf.RoundToInt(fraction * 100) || previousNode != combat.NodeLabel))
            {
                previousHealth = Mathf.RoundToInt(fraction * 100);
                previousNode = combat.NodeLabel;
                var rect = treeFill.rectTransform;
                rect.anchorMax = new Vector2(.035f + .93f * fraction, .30f);
                treeText.text = (previousNode ?? "Дерево") + "  " + previousHealth + "%";
                Fit(treeText, 10);
            }
            if (hotbarActive) return;
            var entry = inventory.Equipped;
            magazineLabel.text = combat.Reloading ? "Перезарядка  " + combat.ReloadRemaining.ToString("0.0") + " с" :
                entry?.Definition.Kind == ItemKind.Weapon ? entry.loaded + " / " + entry.Definition.MagazineSize + "   •   " + ItemCatalog.AmmoName(entry.Definition.Ammo) + "   •   запас " + inventory.Count(ItemCatalog.AmmoId(entry.Definition.Ammo)) : entry?.Definition.Description ?? "";
        }

        private void BeginModal(string title, bool adminMode)
        {
            if (IslandMapOverlay.Instance != null) IslandMapOverlay.Instance.Close();
            if (ConstructionSystem.Instance != null) { ConstructionSystem.Instance.CloseMenu(); ConstructionSystem.Instance.CancelPlacement(); }
            Close();
            canvas.sortingOrder = 300;
            admin = adminMode;
            MobilePlayerController.UIBlocked = true;
            combat.TriggerHeld = false;
            hudRoot.gameObject.SetActive(false);
            Notify(null);
            if (toastBox != null)
            {
                toastBox.gameObject.SetActive(false);
                toastBox.anchorMin = new Vector2(.24f, .015f);
                toastBox.anchorMax = new Vector2(.76f, .065f);
            }
            modal = Box(adminMode ? "Admin panel" : "Inventory panel", safe, 0, 0, 1, 1, new Color(.03f, .042f, .048f, 0.97f));
            modal.GetComponent<Image>().raycastTarget = true;
            Text modalTitle = Fit(Label(modal, "Title", title, 28, .035f, .865f, .79f, .96f), 14);
            modalTitle.fontStyle = FontStyle.Bold;
            TouchHud.Control("Close", modal, Vector2.one, -52, -46, 58, Glyph.Cancel, Close);
            Box("Divider", modal, .035f, .852f, .965f, .855f, MenuUI.Border);
            if (toastBox != null) toastBox.SetAsLastSibling();
        }

        public void Close()
        {
            crafting = false;
            craftCards = null;
            craftTabs = null;
            craftDetail = null;
            if (modal != null)
            {
                CacheGrid(bagSlots);
                CacheGrid(containerSlots);
                modal.gameObject.SetActive(false);
                Destroy(modal.gameObject);
            }
            modal = null;
            if (canvas != null) canvas.sortingOrder = 60;
            ReleaseContainer();
            MobilePlayerController.UIBlocked = ConstructionSystem.IsBlockingUI;
            if (combat != null) combat.TriggerHeld = false;
            if (hudRoot != null) hudRoot.gameObject.SetActive(true);
            if (toastBox != null)
            {
                toastBox.anchorMin = new Vector2(.30f, .76f);
                toastBox.anchorMax = new Vector2(.70f, .815f);
            }
        }

        public void OpenAdmin()
        {
            if(CoastRules.Active && !LocalAdmin)return;
            BeginModal("АДМИН-ПАНЕЛЬ / ВЫДАЧА ПРЕДМЕТОВ", true);
            Label(modal, "Admin hint", "Оружие выдаётся с пустым магазином. Патроны можно выдать справа и зарядить клавишей R.", 14, .04f, .79f, .94f, .84f, MenuUI.Muted);
            var weaponGrid = MenuUI.Rect("Weapon catalogue", modal, new Vector2(.035f, .17f), new Vector2(.72f, .765f));
            int i = 0;
            foreach (var item in ItemCatalog.All)
            {
                if (item.Kind != ItemKind.Weapon) continue;
                int column = i % 4, row = i / 4; i++;
                float x = column / 4f, y = 1 - (row + 1) / 3f;
                var card = MenuUI.OutlineBox(item.Name, weaponGrid, new Vector2(x + .006f, y + .015f), new Vector2(x + .25f - .006f, y + 1 / 3f - .015f), Card, MenuUI.Border, 1f);
                Icon(card, item.Id, .04f, .36f, .96f, .89f);
                Box("Rarity line", card, .05f, .32f, .95f, .348f, item.Color);
                Label(card, "Name", item.Name, 18, .06f, .13f, .65f, .32f, item.Color);
                Label(card, "Calibre", ItemCatalog.AmmoName(item.Ammo), 12, .6f, .13f, .95f, .32f, MenuUI.Muted, TextAnchor.MiddleRight);
                Button(card, "Grant " + item.Id, "ВЫДАТЬ", .05f, .02f, .95f, .14f, () => Grant(item.Id, 1));
            }
            var supplies = MenuUI.OutlineBox("Admin supplies", modal, new Vector2(.745f, .17f), new Vector2(.965f, .765f), Panel, MenuUI.Border, 1f);
            Label(supplies, "Supplies title", "СНАБЖЕНИЕ", 16, .07f, .88f, .95f, .98f);
            Button(supplies, "Admin armor", "БРОНЯ   T1 – T4", .06f, .05f, .94f, .21f, OpenArmor, true);
            string[] ids = { "ammo9", "ammo556", "ammo12", "wood", "axe" };
            for (int j = 0; j < ids.Length; j++)
            {
                string id = ids[j]; int quantity = j < 3 ? 120 : id == "wood" ? 100 : 1;
                float y = .79f - j * .105f;
                var row = Box(id, supplies, .06f, y, .94f, y + .092f, Card);
                Icon(row, id, .01f, .06f, .24f, .94f);
                Button(row, "Grant " + id, ItemCatalog.Get(id).Name + "  +" + quantity, .27f, .05f, .99f, .95f, () => Grant(id, quantity));
            }
            Button(modal, "Admin items", "РЕСУРСЫ, ИНСТРУМЕНТЫ И ЗАРЯДЫ", .035f, .07f, .44f, .153f, OpenSupplies, true);
            if(CanWarp)Button(modal,"Teleport","ТЕЛЕПОРТИРОВАТЬСЯ К МЕТКЕ",.47f,.07f,.95f,.153f,Travel,true);
        }

        private void OpenArmor()
        {
            if(CoastRules.Active && !LocalAdmin)return;
            BeginModal("АДМИН-ПАНЕЛЬ / БРОНЯ", true);
            foreach (var item in ItemCatalog.All)
            {
                if (item.Kind != ItemKind.Armor) continue;
                int row = item.Armor == ArmorSlot.Helmet ? 0 : item.Armor == ArmorSlot.Chestplate ? 1 : 2;
                float x = .033f + (item.ArmorTier-1)*.235f, y = .64f - row*.223f;
                var card = Box(item.Id,modal,x,y,x+.224f,y+.204f,Card);
                Icon(card,item.Id,.02f,.44f,.48f,.99f);
                Label(card,"Rating",$"T{item.ArmorTier}   {Mathf.RoundToInt(item.Protection*100)}%",17,.49f,.46f,.96f,.98f,MenuUI.Accent);
                Button(card,"Grant "+item.Id,item.Name,.02f,.03f,.98f,.43f,()=>Grant(item.Id,1));
            }
            Button(modal,"Admin weapons","НАЗАД",.035f,.07f,.27f,.152f,OpenAdmin,true);
        }

        private void OpenSupplies()
        {
            if(CoastRules.Active && !LocalAdmin)return;
            BeginModal("АДМИН-ПАНЕЛЬ / СНАБЖЕНИЕ", true);
            int i = 0;
            foreach (var item in ItemCatalog.All)
            {
                if (item.Kind == ItemKind.Weapon || item.Kind == ItemKind.Armor || item.Kind == ItemKind.Ammo) continue;
                int count = item.Kind == ItemKind.Resource ? 100 : Mathf.Min(5, item.MaxStack);
                float x = .035f + (i % 4) * .235f, y = .68f - (i / 4) * .161f;
                Button(modal, "Grant " + item.Id, item.Name + "  +" + count, x, y, x + .22f, y + .132f, () => Grant(item.Id, count));
                i++;
            }
            Button(modal, "Admin weapons", "ОРУЖИЕ, БРОНЯ И ПАТРОНЫ", .035f, .07f, .44f, .152f, OpenAdmin, true);
        }

        private void Grant(string id, int quantity)
        {
            ShowToast(inventory.TryAdd(id, quantity) ? "Выдано: " + ItemCatalog.Get(id).Name + " ×" + quantity : "Рюкзак полон. Освободи ячейку в инвентаре.");
            if (toastBox != null) toastBox.SetAsLastSibling();
        }

        private void OnDestroy()
        {
            if (inventory != null) inventory.Changed -= OnChanged;
            ReleaseContainer();
            if (instance == this) instance = null;
            MobilePlayerController.UIBlocked = ConstructionSystem.IsBlockingUI;
            foreach (var sprite in icons.Values) if (sprite != null) Destroy(sprite);
        }
    }

    public sealed class CombatTouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private PlayerCombat combat;
        private PlayerInventory inventory;
        public void Bind(PlayerCombat value, PlayerInventory bag) { combat = value; inventory = bag; }
        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || MobilePlayerController.UIBlocked) return;
            combat.Attack();
            combat.TriggerHeld = inventory.Equipped?.Definition.Automatic == true || inventory.Equipped?.Definition.Kind == ItemKind.Tool;
        }
        public void OnPointerUp(PointerEventData e) => combat.TriggerHeld = false;
        public void OnPointerExit(PointerEventData e) => combat.TriggerHeld = false;
        private void OnDisable() { if (combat != null) combat.TriggerHeld = false; }
    }
}
