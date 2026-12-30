using System;
using System.Collections.Generic;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Glyph = ProjectTest.Gameplay.TouchHud.Glyph;

namespace ProjectTest.Gameplay
{
    [DefaultExecutionOrder(-200)]
    public sealed partial class ConstructionSystem : MonoBehaviour
    {
        [Serializable] private sealed class HotbarSave { public string[] slots = new string[SlotCount]; }
        private const int SlotCount = 6;
        static string Profile => LanRoom.IsGuest ? "ProjectTest.Coast.Visit" : CoastRules.TestMode ? "ProjectTest.CoastTest" :
            CoastRules.Active ? "ProjectTest.Coast" : "ProjectTest.Sample";
        public static string HotbarKey => Profile + ".Hotbar.v2";
        public static string BuildSaveKey => Profile + ".Construction.v2";
        private string worldKey, quickKey;
        public static ConstructionSystem Instance { get; private set; }
        public static bool MapOverlayOpen { get; set; }
        public static bool IsBlockingUI => MapOverlayOpen || (Instance != null && Instance.MenuOpen);
        public bool MenuOpen { get; private set; }
        public bool IsPlacing => ghost != null;
        public bool PreviewValid { get; private set; }
        public int ActiveSlot { get; private set; }
        public Vector3 PreviewPosition => ghost != null ? ghost.transform.position : Vector3.zero;
        public IReadOnlyList<string> Slots => slots;
        public ConstructionCatalog Catalog { get; private set; }
        private PlayerInventory inventory;
        private GameplayHud hud;
        private PlayerCombat combat;
        private Camera view;
        private RectTransform hotbar, buildButton, statusBadge;
        private string[] slots = new string[SlotCount];
        private bool changingSlot;
        private Canvas canvas;
        private RectTransform safe, menu, cards, placementBar;
        private Text status, placementText, buildingHint;
        private Button[] slotButtons = new Button[SlotCount];
        private Image[] slotIcons = new Image[SlotCount];
        private readonly Text[] slotCounts = new Text[SlotCount];
        private readonly Image[] slotMarks = new Image[SlotCount];
        private readonly Outline[] slotBorders = new Outline[SlotCount];
        private readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        private Transform placedRoot;
        private BuildOption option;
        private GameObject ghost;
        private Renderer[] ghostRenderers;
        private Collider[] ghostColliders;
        private Material validMaterial, invalidMaterial;
        private float rotation, initialYaw;
        private string invalidReason;
        private int category;
        private Rect lastSafe;
        private static readonly Color Panel = new Color(0.055f, 0.071f, 0.078f, 0.94f);
        private static readonly Color Card = new Color(0.075f, 0.095f, 0.105f, 0.80f);
        private static readonly Color ActiveSlotColor = new Color(0.16f, 0.14f, 0.10f, 0.92f);

        public void Bind(PlayerInventory bag, GameplayHud gameplayHud, PlayerCombat playerCombat)
        {
            Instance = this;
            MapOverlayOpen = false;
            worldKey = BuildSaveKey;
            quickKey = HotbarKey;
            inventory = bag;
            hud = gameplayHud;
            combat = playerCombat;
            view = Camera.main;
            var source = Resources.Load<ConstructionCatalog>("Construction/ConstructionCatalog");
            if (source == null || source.Find("floor") == null || source.Find("door_wall") == null)
            {
                Debug.LogError("Construction catalogue is missing or incomplete.");
                enabled = false;
                return;
            }
            Catalog = source.ForSurvival();
            try { slots = JsonUtility.FromJson<HotbarSave>(PlayerPrefs.GetString(HotbarKey, "{}"))?.slots ?? new string[SlotCount]; }
            catch (Exception) { slots = new string[SlotCount]; }
            if (slots.Length != SlotCount) Array.Resize(ref slots, SlotCount);
            placedRoot = new GameObject("Player structures").transform;
            placedRoot.SetParent(transform, false);
            validMaterial = GhostMaterial("Build preview valid", new Color(.12f, .95f, .35f, .40f));
            invalidMaterial = GhostMaterial("Build preview blocked", new Color(.98f, .14f, .12f, .42f));
            BuildUI();
            hud.UseHotbar();
            inventory.Changed += InventoryChanged;
            InventoryChanged();
            LoadStructures();
        }

        private static Material GhostMaterial(string name, Color color)
        {
            // Lit is already referenced by the Coast material palette in mobile builds.
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Blend", 0);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        private void BuildUI()
        {
            canvas = MenuUI.Canvas("Construction and hotbar", transform, null, 70);
            safe = MenuUI.Rect("Safe area", canvas.transform, Vector2.zero, Vector2.one);

            // Modern translucent bottom-center 6-slot hotbar.
            var bar = hotbar = MenuUI.OutlineBox("Hotbar", safe, Vector2.zero, Vector2.zero, MenuUI.PanelGlass, MenuUI.Border, 1f);
            bar.anchorMin = bar.anchorMax = new Vector2(.5f, 0);
            bar.pivot = new Vector2(.5f, 0);
            bar.sizeDelta = new Vector2(420, 76);
            bar.anchoredPosition = new Vector2(-38, 14);

            for (int i = 0; i < SlotCount; i++)
            {
                int index = i;
                var cell = MenuUI.OutlineBox("Slot " + (i + 1), bar,
                    new Vector2(i / (float)SlotCount + .007f, .07f),
                    new Vector2((i + 1) / (float)SlotCount - .007f, .93f), Card, MenuUI.Border, 1f);
                var background = cell.GetComponent<Image>();
                background.raycastTarget = true;
                slotBorders[i] = cell.GetComponent<Outline>();

                var button = slotButtons[i] = cell.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => SelectSlot(index));

                slotIcons[i] = MenuUI.Rect("Item icon", cell, Vector2.one * .09f, Vector2.one * .91f).gameObject.AddComponent<Image>();
                slotIcons[i].preserveAspect = true;
                slotIcons[i].raycastTarget = false;

                slotMarks[i] = MenuUI.Box("Selected", cell, Vector2.zero, new Vector2(1, .065f), MenuUI.Accent).GetComponent<Image>();

                slotCounts[i] = Label(cell, "Count", "", 13, .04f, .08f, .92f, .42f, TextAnchor.LowerRight);
                slotCounts[i].fontStyle = FontStyle.Bold;
                slotCounts[i].gameObject.AddComponent<Shadow>();
            }

            var bottom = new Vector2(.5f, 0);
            buildButton = (RectTransform)TouchHud.Control("Build toggle", safe, bottom, 218, 52, 74, Glyph.Hammer, ToggleMenu).transform;

            // Clean translucent weapon/item ammo badge above hotbar.
            statusBadge = MenuUI.OutlineBox("Hotbar badge", safe, bottom, bottom, MenuUI.PanelGlass, MenuUI.Border, 1f);
            statusBadge.pivot = new Vector2(.5f, 0);
            statusBadge.sizeDelta = new Vector2(260, 24);
            statusBadge.anchoredPosition = new Vector2(-38, 96);
            status = Label(statusBadge, "Hotbar status", "", 13, .04f, 0f, .96f, 1f, TextAnchor.MiddleCenter);
            status.fontStyle = FontStyle.Bold;

            placementBar = TouchHud.At("Placement instructions", safe, bottom, 0, 182, 440, 116);
            var note = MenuUI.OutlineBox("Details", placementBar, new Vector2(0, .71f), Vector2.one, MenuUI.PanelGlass, MenuUI.Border, 1f);
            placementText = Label(note, "Instructions", "", 15, .02f, 0, .98f, 1, TextAnchor.MiddleCenter);
            placementText.resizeTextForBestFit = true;
            placementText.resizeTextMinSize = 11;
            placementText.resizeTextMaxSize = 15;

            TouchHud.Face(TouchHud.Control("Place", placementBar, bottom, 88, 39, 76, Glyph.Place, () => TryPlace(), true)).color = new Color32(162, 244, 184, 255);
            TouchHud.Control("Rotate", placementBar, bottom, 0, 39, 68, Glyph.Rotate, RotatePreview);
            TouchHud.Face(TouchHud.Control("Cancel", placementBar, bottom, -88, 39, 68, Glyph.Cancel, CancelPlacement)).color = new Color32(255, 169, 146, 255);
            placementBar.gameObject.SetActive(false);

            menu = MenuUI.OutlineBox("Build menu", safe, new Vector2(.15f, .17f), new Vector2(.85f, .87f), Panel, MenuUI.Border, 1.5f);
            menu.GetComponent<Image>().raycastTarget = true;
            Text buildTitle = Label(menu, "Title", "СТРОИТЕЛЬСТВО", 26, .035f, .86f, .75f, .98f);
            buildTitle.fontStyle = FontStyle.Bold;
            TouchHud.Control("Close", menu, Vector2.one, -45, -40, 56, Glyph.Cancel, CloseMenu);
            buildingHint = Label(menu, "Hint", "", 14, .04f, .79f, .88f, .86f);
            buildingHint.resizeTextForBestFit = true;
            buildingHint.resizeTextMinSize = 10;
            buildingHint.resizeTextMaxSize = 14;
            buildingHint.color = MenuUI.Muted;
            cards = MenuUI.Rect("Elements", menu, new Vector2(.025f, .22f), new Vector2(.975f, .79f));
            string[] tabs = { "Стены", "Основа и пол", "Снаружи", "Обстановка" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                UIAction("Category " + i, menu, tabs[i], .025f + i * .24f, .06f, .255f + i * .24f, .17f,
                    () => ShowCategory(index));
            }
            ShowCategory(1);
            menu.gameObject.SetActive(false);
        }

        private Text Label(Transform parent, string name, string value, int size, float x0, float y0, float x1, float y1, TextAnchor alignment = TextAnchor.MiddleLeft)
            => MenuUI.Label(name, parent, value, size, new Vector2(x0, y0), new Vector2(x1, y1), MenuUI.TextColor, alignment);

        private Button UIAction(string name, Transform parent, string title, float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction action)
        {
            var button = MenuUI.Button(name, parent, title, new Vector2(x0, y0), new Vector2(x1, y1), action);
            var label = button.GetComponentInChildren<Text>();
            label.fontSize = 15;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 15;
            return button;
        }

        public void ShowCategory(int value)
        {
            category = Mathf.Clamp(value, 0, 3);
            for (int i = cards.childCount - 1; i >= 0; i--)
            {
                cards.GetChild(i).gameObject.SetActive(false);
                Destroy(cards.GetChild(i).gameObject);
            }
            buildingHint.text = "Начни с фундамента. Для стены выбери край пола, для двери — проём.";
            int index = 0;
            foreach (var item in Catalog.Options)
            {
                if (item.Category != category) continue;
                var selected = item;
                int column = index % 5, row = index / 5;
                index++;
                var button = UIAction(item.Id, cards, "", column * .2f + .009f, .51f - row * .5f,
                    (column + 1) * .2f - .009f, .99f - row * .5f, () => SelectOption(selected.Id));
                button.GetComponent<Image>().color = Card;
                if (!item.Icon) item.Icon = CoastIcons.Find(item.Id);
                if (item.Icon != null)
                {
                    var icon = MenuUI.Rect("Preview", button.transform, new Vector2(.08f, .43f), new Vector2(.92f, .97f)).gameObject.AddComponent<Image>();
                    icon.sprite = item.Icon;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                }
                var title = Label(button.transform, "Title", item.Title, 15, .025f, .22f, .975f, item.Icon ? .48f : .91f, TextAnchor.MiddleCenter);
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 10;
                title.resizeTextMaxSize = item.Icon ? 15 : 21;
                Label(button.transform, "Cost", item.Cost.ToString(), 13, .02f, .015f, .98f, .23f, TextAnchor.MiddleCenter).color = MenuUI.Accent;
            }
            foreach (Transform tab in menu)
                if (tab.name.StartsWith("Category "))
                {
                    bool active = tab.name == "Category " + category;
                    tab.GetComponent<Image>().color = active ? MenuUI.Accent : Card;
                    var lbl = tab.GetComponentInChildren<Text>();
                    if (lbl != null) lbl.color = active ? new Color(0.05f, 0.06f, 0.065f, 1f) : MenuUI.TextColor;
                }
        }

        public void ToggleMenu()
        {
            if (MenuOpen) { CloseMenu(); return; }
            if (MapOverlayOpen || RoadEconomy.Driving) return;
            CancelPlacement();
            hud.Close();
            ShowCategory(category);
            MenuOpen = true;
            menu.gameObject.SetActive(true);
            MobilePlayerController.UIBlocked = true;
            combat.TriggerHeld = false;
        }

        public void CloseMenu()
        {
            CloseInspector();
            MenuOpen = false;
            if (menu != null) menu.gameObject.SetActive(false);
            MobilePlayerController.UIBlocked = MapOverlayOpen || (hud != null && hud.IsOpen);
        }

        public void CancelPlacement()
        {
            if (ghost != null) { ghost.SetActive(false); Destroy(ghost); }
            ghost = null;
            option = null;
            PreviewValid = false;
            if (placementBar != null) placementBar.gameObject.SetActive(false);
        }

        public void SelectOption(string id)
        {
            CancelPlacement();
            option = Catalog.Find(id);
            if (option == null) return;
            ghost = CreateInstance(option);
            if (ghost == null) { GameplayHud.ShowToast("Модель недоступна"); return; }
            ghost.name = "Placement ghost / " + id;
            previewColor = null;
            ghostColliders = ghost.GetComponentsInChildren<Collider>();
            foreach (var collider in ghostColliders) collider.enabled = false;
            foreach (var script in ghost.GetComponentsInChildren<MonoBehaviour>()) script.enabled = false;
            ghostRenderers = ghost.GetComponentsInChildren<Renderer>();
            foreach (var renderer in ghostRenderers) { renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; }
            costText = option.Cost.ToString();
            lastHint = null;
            rotation = 0;
            initialYaw = Mathf.Round(view.transform.eulerAngles.y / 90) * 90;
            CloseMenu();
            placementBar.gameObject.SetActive(true);
            UpdatePreview();
        }

        public void SelectSlot(int index)
        {
            if (RoadEconomy.Driving || inventory == null || index < 0 || index >= SlotCount || MenuOpen || MapOverlayOpen || hud.IsOpen) return;
            ActiveSlot = index;
            changingSlot = true;
            var entry = inventory.Find(slots[index]);
            if (entry != null) inventory.Use(entry.uid); else inventory.Unequip(ArmorSlot.None);
            changingSlot = false;
            DrawHotbar();
        }

        private static bool QuickItem(InventoryEntry e) =>
            e != null && (e.Definition.Kind == ItemKind.Tool || e.Definition.Kind == ItemKind.Weapon ||
                e.Definition.Kind == ItemKind.Explosive || e.Definition.Kind == ItemKind.Consumable);

        private string savedSlots;

        private void InventoryChanged()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var entry = inventory.Find(slots[i]);
                if (!QuickItem(entry)) slots[i] = null;
            }
            var equipped = inventory.Equipped;
            if (!changingSlot && equipped != null)
            {
                int found = Array.IndexOf(slots, equipped.uid);
                if (found < 0)
                {
                    found = Array.FindIndex(slots, s => string.IsNullOrEmpty(s));
                    if (found < 0) found = ActiveSlot;
                    slots[found] = equipped.uid;
                }
                ActiveSlot = found;
            }
            foreach (var entry in inventory.Entries)
            {
                if (!QuickItem(entry) || Array.IndexOf(slots, entry.uid) >= 0) continue;
                int empty = Array.FindIndex(slots, s => string.IsNullOrEmpty(s));
                if (empty < 0) break;
                slots[empty] = entry.uid;
            }
            var hotbarSave = JsonUtility.ToJson(new HotbarSave { slots = slots });
            if (savedSlots != hotbarSave) PlayerPrefs.SetString(quickKey, savedSlots = hotbarSave);
            DrawHotbar();
        }

        private void DrawHotbar()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                var entry = inventory.Find(slots[i]);
                bool active = i == ActiveSlot;
                slotButtons[i].GetComponent<Image>().color = active ? ActiveSlotColor : Card;
                if (slotBorders[i] != null) slotBorders[i].effectColor = active ? MenuUI.Accent : MenuUI.Border;
                slotMarks[i].enabled = active;
                slotCounts[i].text = entry != null && entry.quantity > 1 ? entry.quantity.ToString() : "";
                Sprite icon = null;
                if (entry != null && !icons.TryGetValue(entry.itemId, out icon))
                {
                    var texture = entry.itemId == "axe" ? null : Resources.Load<Texture2D>("Survival/Icons/" + entry.itemId);
                    icon = texture != null ? Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f) : CoastIcons.Find(entry.itemId=="scrap"?"parts":entry.itemId);
                    icons[entry.itemId] = icon;
                }
                slotIcons[i].sprite = entry != null && !icon ? TouchHud.Symbol(Glyph.Hand) : icon;
                slotIcons[i].enabled = entry != null;
            }
            var current = inventory.Equipped;
            if (current?.Definition.Kind == ItemKind.Weapon)
            {
                int reserve = inventory.Count(ItemCatalog.AmmoId(current.Definition.Ammo));
                status.text = current.Definition.Name + "   " + current.loaded + " / " + current.Definition.MagazineSize + "  (" + reserve + ")";
            }
            else
            {
                status.text = current?.Definition.Name ?? "Свободные руки";
            }
        }

        private void Update()
        {
            if (inventory == null || Catalog == null) return;
            MobilePlayerController.UIBlocked = MenuOpen || MapOverlayOpen || hud.IsOpen;
            if (Screen.safeArea != lastSafe && Screen.width > 0 && Screen.height > 0)
            {
                lastSafe = Screen.safeArea;
                safe.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
                safe.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
            }
            TickSettlement();
            bool visible = !hud.IsOpen && !MapOverlayOpen && !MenuOpen;
            if (hotbar.gameObject.activeSelf != visible)
            {
                hotbar.gameObject.SetActive(visible);
                buildButton.gameObject.SetActive(visible);
                statusBadge.gameObject.SetActive(visible);
            }
            if (IsPlacing && placementBar.gameObject.activeSelf != visible) placementBar.gameObject.SetActive(visible);
            if (Time.timeScale <= 0) return;
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.escapeKey.wasPressedThisFrame && (MenuOpen || IsPlacing || MapOverlayOpen || hud.IsOpen))
                {
                    MobilePlayerController.UIEscapeConsumedFrame = Time.frameCount;
                    if (MenuOpen) CloseMenu(); else if (IsPlacing) CancelPlacement();
                }
                if (keys.bKey.wasPressedThisFrame) ToggleMenu();
                if (!MobilePlayerController.UIBlocked)
                {
                    if (keys.digit1Key.wasPressedThisFrame) SelectSlot(0);
                    if (keys.digit2Key.wasPressedThisFrame) SelectSlot(1);
                    if (keys.digit3Key.wasPressedThisFrame) SelectSlot(2);
                    if (keys.digit4Key.wasPressedThisFrame) SelectSlot(3);
                    if (keys.digit5Key.wasPressedThisFrame) SelectSlot(4);
                    if (keys.digit6Key.wasPressedThisFrame) SelectSlot(5);
                    if (IsPlacing && keys.rKey.wasPressedThisFrame) RotatePreview();
                }
            }
            if (!MobilePlayerController.UIBlocked && Mouse.current != null && !PointerOverUI())
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > .01f) SelectSlot((ActiveSlot + (scroll > 0 ? SlotCount - 1 : 1)) % SlotCount);
            }
            if (IsPlacing)
            {
                ghost.SetActive(!MobilePlayerController.UIBlocked);
                if (!MobilePlayerController.UIBlocked)
                {
                    if (Time.unscaledTime >= nextPreview) UpdatePreview();
                    if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !PointerOverUI()) TryPlace();
                }
            }
            if (!IsPlacing && !MobilePlayerController.UIBlocked && Time.unscaledTime >= nextTargetScan) ScanTarget();
            if (IsPlacing || MobilePlayerController.UIBlocked) WorldPrompt = null;
        }

        private static bool PointerOverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        private void OnApplicationPause(bool paused) { if (paused) SaveWorld(); }

        private void OnDestroy()
        {
            SaveWorld();
            if (inventory != null) inventory.Changed -= InventoryChanged;
            if (Catalog != null) Destroy(Catalog);
            CancelPlacement();
            foreach (var icon in icons.Values) if (icon != null) Destroy(icon);
            if (validMaterial != null) Destroy(validMaterial);
            if (invalidMaterial != null) Destroy(invalidMaterial);
            if (Instance == this) { Instance = null; MapOverlayOpen = false; MobilePlayerController.UIBlocked = false; }
        }
    }
}
