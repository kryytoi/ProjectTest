using System;
using System.Collections.Generic;
using ProjectTest.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectTest.Gameplay
{
    public sealed partial class GameplayHud
    {
        private sealed class SlotView
        {
            public Image Card, Art, Rarity, Border;
            public Text Number, Name, Count, Mark;
        }

        private const int PageSize = 24;
        private SlotView[] bagSlots, containerSlots;
        private SlotView[] bagCache, containerCache;
        private List<InventoryEntry> contents;
        private int capacity, page;
        private Action commit, onClose;
        private Predicate<string> accept;
        private Func<bool> valid;
        private string selected;
        private bool selectedInContainer, moveMode;
        private RectTransform actions, dragLabel;
        private Text bagTitle, containerTitle, description, equipment, dragText;
        private readonly Dictionary<ArmorSlot, (Image icon, Text title, Text rating, Image row)> armorRows = new();
        private int? activeDrag;
        private float nextCheck;
        private int containerHash;

        public static void OpenContainer(string title, List<InventoryEntry> contents, int capacity,
            Action changed, Predicate<string> canDeposit = null, Func<bool> isValid = null, Action closed = null)
        {
            if (instance == null || (isValid != null && !isValid()) || !InventorySlots.Prepare(contents, capacity))
            {
                ShowToast("Хранилище недоступно.");
                closed?.Invoke();
                return;
            }
            instance.BeginModal(title, false);
            instance.contents = contents;
            instance.capacity = capacity;
            instance.commit = changed;
            instance.accept = canDeposit;
            instance.valid = isValid;
            instance.onClose = closed;
            instance.BuildInventory();
        }

        public static void CloseContainer()
        {
            if (instance != null && instance.contents != null) instance.Close();
        }

        public void OpenInventory()
        {
            BeginModal("ИНВЕНТАРЬ", false);
            BuildInventory();
        }

        private void ReleaseContainer()
        {
            var removed = onClose;
            onClose = commit = null;
            accept = null;
            valid = null;
            contents = null;
            selected = null;
            activeDrag = null;
            moveMode = selectedInContainer = false;
            page = capacity = 0;
            bagSlots = containerSlots = null;
            actions = dragLabel = null;
            armorRows.Clear();
            equipment = containerTitle = dragText = description = bagTitle = null;
            removed?.Invoke();
        }

        private bool IsValid()
        {
            if (!IsOpen || admin) return false;
            if (valid == null || valid()) return true;
            Close();
            ShowToast("Хранилище недоступно.");
            return false;
        }

        private int ContentsHash()
        {
            int hash = 17;
            if (contents != null)
                foreach (var item in contents)
                    hash = unchecked((hash * 31 + item.quantity) * 31 + item.slot + (item.uid?.GetHashCode() ?? 0));
            return hash;
        }
        private void CheckContainer()
        {
            if (contents == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .25f;
            if (!IsValid() || containerHash == ContentsHash()) return;
            if (!InventorySlots.Prepare(contents, capacity)) { Close(); return; }
            RenderInventory();
        }

        private static Text Fit(Text label, int minimum)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minimum;
            label.resizeTextMaxSize = label.fontSize;
            return label;
        }

        private void BuildInventory()
        {
            bool trading = contents != null;
            float edge = trading ? .49f : .658f;
            bagTitle = Fit(Label(modal,"Capacity","",18,.028f,.778f,edge,.846f,MenuUI.Accent),12);
            bagSlots = AcquireGrid(false, new Vector2(.024f,.235f), new Vector2(edge,.773f));
            if (trading)
            {
                containerTitle = Fit(Label(modal,"Storage size","",18,.514f,.778f,.833f,.846f,MenuUI.Accent),12);
                if (capacity > PageSize)
                {
                    Button(modal,"Previous","<",.842f,.785f,.901f,.846f, () => ChangePage(-1));
                    Button(modal,"Next",">",.909f,.785f,.972f,.846f, () => ChangePage(1));
                }
                containerSlots = AcquireGrid(true, new Vector2(.51f,.235f), new Vector2(.976f,.773f));
            }
            else
            {
                Button(modal,"Craft","КРАФТ",.665f,.864f,.846f,.967f,OpenCrafting,true);
                var panel = Box("Equipment and details", modal, .677f,.24f,.972f,.823f,Panel);
                Fit(Label(panel,"Equipment title","ЭКИПИРОВКА",19,.06f,.84f,.95f,.97f,FieldAccent),12).fontStyle=FontStyle.Bold;
                equipment = Fit(Label(panel,"Equipment","",16,.06f,.753f,.95f,.848f),11);
                void Slot(ArmorSlot slot, float top)
                {
                    var row = Box(slot.ToString(),panel,.045f,top-.137f,.955f,top,Card);
                    var icon = Icon(row,"axe",.005f,.03f,.17f,.97f);
                    var title = Fit(Label(row,"Piece","",16,.18f,.01f,.81f,.99f),10);
                    var rating = Fit(Label(row,"Protection","",16,.81f,0,.985f,1,MenuUI.Accent,TextAnchor.MiddleRight),11);
                    var image = row.GetComponent<Image>();
                    armorRows[slot] = (icon,title,rating,image);
                    image.raycastTarget = true;
                    var button = row.gameObject.AddComponent<Button>();
                    button.targetGraphic = image;
                    button.navigation = new Navigation { mode = Navigation.Mode.None };
                    button.onClick.AddListener(() => {
                        var entry = inventory.Piece(slot);
                        if (entry == null) return;
                        selected = entry.uid;
                        selectedInContainer = moveMode = false;
                        RenderInventory();
                    });
                }
                Slot(ArmorSlot.Helmet,.742f);
                Slot(ArmorSlot.Chestplate,.592f);
                Slot(ArmorSlot.LegArmor,.442f);
                description = Fit(Label(panel,"Description","",16,.055f,.024f,.95f,.288f,MenuUI.Muted),11);
            }
            actions = MenuUI.Rect("Actions",modal,new Vector2(.027f,.073f),new Vector2(.973f,.218f));
            dragLabel = Box("Dragged item",modal,0,0,0,0,MenuUI.Ink);
            dragLabel.anchorMin = dragLabel.anchorMax = Vector2.one * .5f;
            dragLabel.sizeDelta = new Vector2(188,53);
            dragText = Fit(Label(dragLabel,"Name","",16,.05f,0,.95f,1,MenuUI.Accent,TextAnchor.MiddleCenter),11);
            dragLabel.gameObject.SetActive(false);
            if (trading && contents.Count > 0) { selectedInContainer = true; selected = contents[0].uid; }
            else selected = inventory.Equipped?.uid ?? (inventory.Entries.Count > 0 ? inventory.Entries[0].uid : null);
            RenderInventory();
        }

        private void ChangePage(int delta)
        {
            if (!IsValid()) return;
            page = Mathf.Clamp(page+delta,0,(capacity-1)/PageSize);
            RenderInventory();
        }

        // Reopening a crate reuses its two grids, including drag handlers and cached icon references.
        private void CacheGrid(SlotView[] slots)
        {
            if (slots==null) return;
            var grid=slots[0].Card.transform.parent;
            grid.gameObject.SetActive(false);
            grid.SetParent(safe, false);
        }

        private SlotView[] AcquireGrid(bool storage, Vector2 lower, Vector2 upper)
        {
            var cached = storage ? containerCache : bagCache;
            if (cached!=null)
            {
                var grid=(RectTransform)cached[0].Card.transform.parent;
                grid.SetParent(modal, false);
                grid.anchorMin=lower;
                grid.anchorMax=upper;
                grid.offsetMin=grid.offsetMax=Vector2.zero;
                grid.gameObject.SetActive(true);
                return cached;
            }
            var parent=MenuUI.Rect(storage ? "Container grid" : "Backpack grid",modal,lower,upper);
            var slots = new SlotView[PageSize];
            for (int i=0; i<slots.Length; i++)
            {
                int index = i;
                float x=(i%6)/6f, y=1-(i/6+1)*.25f;
                var card=MenuUI.OutlineBox("Slot "+(i+1),parent,new Vector2(x+.004f,y+.009f),new Vector2(x+1f/6-.004f,y+.241f),Card,MenuUI.Border);
                var target=Box("Select",card,0,0,1,1,Color.clear).GetComponent<Image>();
                target.raycastTarget=true;
                var select=target.gameObject.AddComponent<Button>();
                select.targetGraphic=target;
                select.navigation=new Navigation { mode=Navigation.Mode.None };
                select.onClick.AddListener(() => SelectSlot(storage, index));
                var drag=select.gameObject.AddComponent<InventorySlotDrag>();
                drag.Begin = e => BeginDrag(storage, index, e);
                drag.Drag = Drag;
                drag.End = EndDrag;
                drag.Drop = e =>
                {
                    if (activeDrag != e.pointerId) return;
                    EndDrag(e);
                    MoveTo(storage, SlotNumber(storage, index));
                };
                slots[i] = new SlotView
                {
                    Card = card.GetComponent<Image>(),
                    Border = card.Find("Border").GetComponent<Image>(),
                    Art = Icon(card,"axe",.085f,.256f,.915f,.928f),
                    Rarity = Box("Rarity line",card,.021f,.13f,.042f,.87f,MenuUI.Accent).GetComponent<Image>(),
                    Number = Label(card,"Number","",12,.055f,.74f,.35f,.986f,MenuUI.Muted),
                    Count = Fit(Label(card,"Count","",15,.35f,.728f,.94f,.986f,TextColor,TextAnchor.MiddleRight),10),
                    Name = Fit(Label(card,"Name","",15,.04f,.005f,.96f,.257f,TextColor,TextAnchor.MiddleCenter),10),
                    Mark = Fit(Label(card,"Symbol","",21,.04f,.316f,.96f,.744f,MenuUI.Accent,TextAnchor.MiddleCenter),11)
                };
            }
            if (storage) containerCache=slots;
            else bagCache=slots;
            return slots;
        }

        private int SlotNumber(bool storage, int index) => storage ? index + page*PageSize : index;
        private InventoryEntry EntryAt(bool storage, int slot) =>
            storage ? InventorySlots.At(contents,slot) : inventory.At(slot);
        private InventoryEntry SelectedItem()
        {
            if (selected == null) return null;
            if (!selectedInContainer) return inventory.Find(selected);
            if (contents != null) foreach (var item in contents) if (item.uid == selected) return item;
            return null;
        }
        private void BeginDrag(bool storage, int index, PointerEventData e)
        {
            if (SharedCoast.Busy || activeDrag.HasValue || !IsValid()) return;
            var item=EntryAt(storage,SlotNumber(storage,index));
            if (item==null) return;
            activeDrag=e.pointerId;
            selected=item.uid;
            selectedInContainer=storage;
            moveMode=false;
            RenderInventory();
            dragLabel.gameObject.SetActive(true);
            dragText.text=item.Definition.Name+" ×"+item.quantity;
            Drag(e);
        }
        private void Drag(PointerEventData e)
        {
            if (activeDrag!=e.pointerId) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(modal,e.position,e.pressEventCamera,out var position))
                dragLabel.anchoredPosition=position+Vector2.up*38;
        }
        private void EndDrag(PointerEventData e)
        {
            if (activeDrag!=e.pointerId) return;
            activeDrag=null;
            dragLabel.gameObject.SetActive(false);
        }

        private void SelectSlot(bool storage, int index)
        {
            if (SharedCoast.Busy || activeDrag.HasValue || !IsValid()) return;
            int slot=SlotNumber(storage,index);
            var target=EntryAt(storage,slot);
            var item=SelectedItem();
            if (item!=null && target!=item && moveMode)
            {
                MoveTo(storage,slot);
                return;
            }
            selected=target?.uid;
            selectedInContainer=storage;
            moveMode=false;
            RenderInventory();
        }

        private void MoveTo(bool storage, int slot, int quantity=int.MaxValue)
        {
            if (!IsValid()) return;
            var item=SelectedItem();
            if (item==null || (storage==selectedInContainer && item.slot==slot)) return;
            bool cross=storage!=selectedInContainer;
            if (cross && storage && accept!=null && !accept(item.itemId))
            {
                ShowToast("Этот предмет нельзя положить в хранилище.");
                return;
            }
            if (SharedCoast.Visiting && (cross || storage)){
                SharedCoast.MoveInChest(contents,selectedInContainer,storage,item,slot,quantity);
                return;
            }
            bool moved = cross
                ? inventory.Transfer(contents,capacity,selectedInContainer,item.slot,slot,quantity,accept)
                : storage
                    ? InventorySlots.Move(contents,item.slot,contents,capacity,slot,quantity)
                    : inventory.Move(item.slot,slot,quantity);
            if (!moved) { ShowToast("Нет места или перенос запрещён."); return; }
            if (cross || storage) commit?.Invoke();
            if (!IsOpen) return;
            moveMode=false;
            if (slot>=0)
            {
                selectedInContainer=storage;
                selected=EntryAt(storage,slot)?.uid;
            }
            RenderInventory();
        }
        private void SplitSelected()
        {
            if (!IsValid()) return;
            var item=SelectedItem();
            if (item==null || item.quantity<2) return;
            int empty=-1;
            if (selectedInContainer) empty=InventorySlots.FirstFree(contents,capacity);
            else for (int i=0;i<PlayerInventory.Capacity;i++) if (inventory.At(i)==null) { empty=i; break; }
            if (empty<0) { ShowToast("Для разделения нужна свободная ячейка."); return; }
            if (selectedInContainer) page=empty/PageSize;
            MoveTo(selectedInContainer,empty,item.quantity/2);
        }

        private void DrawSlots(SlotView[] cells, bool storage)
        {
            for (int i=0;i<cells.Length;i++)
            {
                var cell=cells[i];
                int slot=SlotNumber(storage,i);
                bool visible=!storage || slot<capacity;
                cell.Card.gameObject.SetActive(visible);
                if (!visible) continue;
                var entry=EntryAt(storage,slot);
                var def=entry?.Definition;
                bool focused=entry!=null && selected==entry.uid && selectedInContainer==storage;
                bool equipped=!storage && inventory.IsEquipped(entry);
                cell.Card.color=focused ? new Color(.13f,.245f,.225f) : equipped ? new Color(.10f,.175f,.17f) :
                    entry==null ? new Color(.09f,.112f,.12f,.42f) : Color.Lerp(Card,def.Color,.055f);
                cell.Border.color=focused ? FieldAccent : equipped ? new Color(.39f,.68f,.62f,.66f) : MenuUI.Border;
                cell.Number.text=entry==null ? (slot+1).ToString() : "";
                cell.Number.color=new Color(.7f,.76f,.78f,.44f);
                cell.Art.sprite=def==null ? null : SpriteFor(entry.itemId);
                cell.Art.color=cell.Art.sprite!=null ? Color.white : Color.clear;
                cell.Name.text=def?.Name ?? "";
                cell.Count.text=def==null ? "" : def.Stackable ? "×"+entry.quantity :
                    def.Kind==ItemKind.Weapon ? entry.loaded+"/"+def.MagazineSize : equipped ? "В РУКАХ" : "";
                if (equipped && def.Kind==ItemKind.Armor) cell.Count.text="НАДЕТО";
                cell.Mark.text=def==null ? (moveMode ? "+" : "") : cell.Art.sprite!=null ? "" : Symbol(entry.itemId,def.Name);
                cell.Mark.color=def?.Color ?? MenuUI.Muted;
                cell.Rarity.color=focused ? FieldAccent : def?.Color ?? Color.clear;
            }
        }

        private static string Symbol(string id, string name)
        {
            switch (id)
            {
                case "pickaxe": return "КИРКА";
                case "iron_ore": return "Fe •";
                case "steel_ore": return "СТ •";
                case "iron": return "Fe";
                case "steel": return "СТ";
                case "coal": return "C";
                case "ember": return "Э";
                case "bandage": case "medkit": return "+";
                case "c4": return "C4";
                case "cobalt": return "Co";
                default: return string.IsNullOrEmpty(name) ? id : name.Substring(0,Mathf.Min(3,name.Length)).ToUpperInvariant();
            }
        }

        private void RenderInventory()
        {
            if (bagSlots==null || actions==null) return;
            containerHash=ContentsHash();
            bagTitle.text="РЮКЗАК    "+inventory.Entries.Count+" / "+PlayerInventory.Capacity;
            bagTitle.color=inventory.Entries.Count==PlayerInventory.Capacity ? Shortage : FieldAccent;
            DrawSlots(bagSlots,false);
            if (contents!=null)
            {
                containerTitle.text="ХРАНИЛИЩЕ    "+contents.Count+" / "+capacity+
                    (capacity>PageSize ? "     •     "+(page+1)+" / "+((capacity+PageSize-1)/PageSize) : "");
                DrawSlots(containerSlots,true);
            }
            var item=SelectedItem();
            if (equipment!=null)
            {
                equipment.text="В руках    "+(inventory.Equipped?.Definition.Name??"—");
                foreach (var pair in armorRows)
                {
                    var row=pair.Value;
                    var worn=inventory.Piece(pair.Key);
                    var piece=worn?.Definition;
                    row.icon.sprite=piece ? SpriteFor(piece.Id) : null;
                    row.icon.color=row.icon.sprite ? Color.white : Color.clear;
                    row.title.text=piece ? $"T{piece.ArmorTier}  {piece.Name}" :
                        pair.Key==ArmorSlot.Helmet ? "Шлем" : pair.Key==ArmorSlot.Chestplate ? "Нагрудник" : "Штаны";
                    row.title.color=piece ? TextColor : MenuUI.Muted;
                    row.rating.text=piece ? Mathf.RoundToInt(piece.Protection*100)+"%" : "—";
                    row.row.color=worn!=null && worn==item ? Color.Lerp(Card,MenuUI.Accent,.25f) : Card;
                }
                description.text=item==null ? "Выбери предмет в рюкзаке." : item.Definition.Description;
            }
            for (int i=actions.childCount-1; i>=0; i--)
            {
                var previous=actions.GetChild(i).gameObject;
                previous.SetActive(false);
                Destroy(previous);
            }
            if (item==null)
            {
                moveMode=false;
                Label(actions,"Help","Выбери предмет или перетащи его в другую ячейку.",17,0,.1f,1,.9f,MenuUI.Muted);
                return;
            }
            var def=item.Definition;
            Fit(Label(actions,"Selected",def.Name+"  ×"+item.quantity,20,0,.05f,.212f,.93f,def.Color),12);
            Fit(Label(actions,"Hint",moveMode ? "Коснись ячейки назначения для переноса, объединения или обмена." :
                "Перетаскивай предметы между ячейками или нажми «Переместить».",14,.219f,.695f,.997f,1,MenuUI.Muted),11);
            float x=.218f;
            void ActionButton(string name, string text, UnityEngine.Events.UnityAction click, bool primary=false)
            {
                Button(actions,name,text,x,.025f,x+.145f,.64f,click,primary);
                x+=.157f;
            }
            if (contents!=null && (selectedInContainer || accept==null || accept(item.itemId)))
                ActionButton("Transfer",selectedInContainer ? "ЗАБРАТЬ" : "ПОЛОЖИТЬ",()=>MoveTo(!selectedInContainer,-1),true);
            ActionButton("Move",moveMode ? "ОТМЕНА" : "ПЕРЕМЕСТИТЬ",()=>{ moveMode=!moveMode; RenderInventory(); });
            if (def.Stackable && item.quantity>1)
                ActionButton("Split","РАЗДЕЛИТЬ ½",SplitSelected);
            if (selectedInContainer)
            {
                if (def.Stackable && item.quantity>1) ActionButton("Take one","ВЗЯТЬ 1",()=>MoveTo(false,-1,1));
                return;
            }
            if (def.CanHold || def.Kind==ItemKind.Armor || def.Kind==ItemKind.Consumable)
            {
                string caption=inventory.IsEquipped(item) ? "СНЯТЬ" :
                    def.Kind==ItemKind.Consumable ? "ИСПОЛЬЗОВАТЬ" : def.Kind==ItemKind.Armor ? "НАДЕТЬ" : "В РУКИ";
                ActionButton("Equip",caption,() =>
                {
                    if (!IsValid() || item!=SelectedItem()) return;
                    if (inventory.IsEquipped(item)) inventory.Unequip(def.Armor);
                    else if (!inventory.Use(item.uid)) ShowToast("Сейчас использовать нельзя.");
                },contents==null);
            }
            ActionButton("Drop","ВЫБРОСИТЬ",()=>Drop(item));
        }

        private void Drop(InventoryEntry item)
        {
            if (!IsValid() || item!=SelectedItem() || selectedInContainer) return;
            var camera=Camera.main;
            var forward=camera!=null ? camera.transform.forward : inventory.transform.forward;
            forward.y=0;
            forward.Normalize();
            var origin=inventory.transform.position+Vector3.up*.55f;
            var point=origin+forward*.9f;
            if (Physics.Raycast(origin,forward,out var wall,.95f,~0,QueryTriggerInteraction.Ignore))
                point=origin+forward*Mathf.Max(0,wall.distance-.2f);
            if (Physics.Raycast(point,Vector3.down,out var ground,1.8f,~0,QueryTriggerInteraction.Ignore))
                point=ground.point+Vector3.up*.19f;
            if(SharedCoast.Visiting){SharedCoast.Request(new CoastRequest{op="drop",uid=item.uid,point=point});return;}
            var pickup=WorldPickup.Spawn(item.itemId,item.quantity,point,item.loaded);
            if (pickup==null) return;
            if (!inventory.RemoveEntry(item.uid)) { Destroy(pickup.gameObject); return; }
            ShowToast("Выброшено: "+item.Definition.Name);
        }
    }
}
