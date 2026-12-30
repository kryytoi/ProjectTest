using System.Collections.Generic;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectTest.Gameplay
{
    [DefaultExecutionOrder(-250)]
    public sealed class IslandMapOverlay : MonoBehaviour
    {
        public static IslandMapOverlay Instance { get; private set; }
        public bool Expanded { get; private set; }
        public IslandMapData Data { get; private set; }
        public Vector2 PlayerUV { get; private set; }
        public float PlayerYaw { get; private set; }
        private Transform player;
        private MobilePlayerController motor;
        private GameplayHud hud;
        private RectTransform safe, mini, full, miniViewport, fullViewport;
        private RawImage miniImage;
        private RectTransform miniArrow, fullArrow;
        private RectTransform miniPin, fullPin;
        private Vector2 pinUV;
        private string pinKey;
        public bool HasWaypoint { get; private set; }
        public Vector2 WaypointDelta => Vector2.Scale(pinUV - PlayerUV, Data.Size);
        private Text coordinates, miniCoords;
        private readonly List<RectTransform> miniMarkers = new List<RectTransform>();
        private Rect lastSafe;
        CoastResources ores;
        float refreshOre;
        readonly List<CoastResources.Node> minerals=new();
        readonly List<Image> rocks=new();
        readonly List<RectTransform> secondary=new();
        readonly List<Vector2> otherUV=new();
        public bool Travel(){
            if(!HasWaypoint || !CoastWorld.Instance || !GameplayHud.CanWarp)return false;
            var xz=Data.Origin+Vector2.Scale(Data.Size,Data.NorthIsNegativeZ?Vector2.one-pinUV:pinUV);
            var p=new Vector3(xz.x,560,xz.y);
            if(!Physics.Raycast(p,Vector3.down,out var h,670,1<<CoastRules.LandLayer) || h.point.y<.3f ||
              Physics.CheckCapsule(h.point+Vector3.up*.39f,h.point+Vector3.up*1.52f,.31f,~(1<<CoastRules.LandLayer),QueryTriggerInteraction.Ignore))return false;
            CoastWorld.Instance.Teleport(h.point);return true;
        }
        void Minerals(Rect crop){
            if(!CoastRules.Active || Expanded)return;
            if(!ores)ores=FindAnyObjectByType<CoastResources>();
            if(!ores)return;
            if(Time.unscaledTime>=refreshOre){
                refreshOre=Time.unscaledTime+.55f;ores.Minerals(player.position,minerals);
                for(int i=0;i<Mathf.Min(28,minerals.Count);i++){
                    if(i>=rocks.Count){
                        var t=MenuUI.Rect("Ore",miniViewport,Vector2.zero,Vector2.zero);t.sizeDelta=new Vector2(16,16);
                        t.SetAsFirstSibling();
                        var pic=t.gameObject.AddComponent<Image>();pic.raycastTarget=false;pic.preserveAspect=true;rocks.Add(pic);
                    }
                    rocks[i].sprite=CoastIcons.Find(minerals[i].item);
                }
            }
            for(int i=0;i<rocks.Count;i++){
                var r=rocks[i].rectTransform;
                var uv=i<minerals.Count?Data.WorldToUV(minerals[i].point):Vector2.negativeInfinity;
                bool on=crop.Contains(uv)&&rocks[i].sprite;
                if(r.gameObject.activeSelf!=on)r.gameObject.SetActive(on);
                if(on)r.anchorMin=r.anchorMax=Rect.PointToNormalized(crop,uv);
            }
        }
        void OtherMarks(bool save){
            string key=pinKey+".others";
            if(!save){
                for(int i=0;i<7;i++){
                    int v=PlayerPrefs.GetInt(key+i,-1);
                    if(v>=0)otherUV.Add(new Vector2(v&32767,v>>15)/32767f);
                }
            }
            for(int i=0;i<7;i++){
                if(i<otherUV.Count){
                    if(i==secondary.Count)secondary.Add(Pin(fullViewport,15));
                    var uv=otherUV[i];secondary[i].gameObject.SetActive(true);secondary[i].anchorMin=secondary[i].anchorMax=uv;
                    if(save)PlayerPrefs.SetInt(key+i,Mathf.RoundToInt(uv.x*32767)|(Mathf.RoundToInt(uv.y*32767)<<15));
                }else{if(i<secondary.Count)secondary[i].gameObject.SetActive(false);if(save)PlayerPrefs.DeleteKey(key+i);}
            }
        }

        public void Bind(Transform trackedPlayer, GameplayHud gameplayHud)
        {
            Instance = this;
            player = trackedPlayer;
            motor = player.GetComponent<MobilePlayerController>();
            hud = gameplayHud;
            Data = Resources.Load<IslandMapData>("IslandMap/IslandMapData");
            if (Data == null || Data.MapTexture == null)
            {
                Debug.LogError("Island map data/texture is missing.");
                enabled = false;
                return;
            }
            if (CoastRules.Active) Data = CoastData.Map(Data);

            var canvas = MenuUI.Canvas("Island map HUD", transform, null, 80);
            safe = MenuUI.Rect("Safe area", canvas.transform, Vector2.zero, Vector2.one);

            // Sleek semi-transparent square minimap with thin tactical border.
            mini = MenuUI.OutlineBox("Minimap", safe, Vector2.one, Vector2.one, new Color(0.043f, 0.063f, 0.071f, 0.76f), MenuUI.Border, 1.2f);
            mini.pivot = Vector2.one;
            mini.sizeDelta = new Vector2(184, 184);
            mini.anchoredPosition = new Vector2(-20, -90);

            miniViewport = MenuUI.Rect("Viewport", mini, new Vector2(.025f, .025f), new Vector2(.975f, .975f));
            miniImage = miniViewport.gameObject.AddComponent<RawImage>();
            miniImage.texture = Data.MapTexture;
            var miniButton = miniViewport.gameObject.AddComponent<Button>();
            miniButton.targetGraphic = miniImage;
            miniButton.navigation = new Navigation { mode = Navigation.Mode.None };
            miniButton.onClick.AddListener(Toggle);

            // Crisp North indicator pill.
            var northPill = MenuUI.Box("North badge", miniViewport, new Vector2(.42f, .88f), new Vector2(.58f, .99f), new Color(0.04f, 0.06f, 0.07f, 0.78f));
            Text northLbl = Label(northPill, "North", "N", 11, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
            northLbl.color = MenuUI.Accent;
            northLbl.fontStyle = FontStyle.Bold;

            // Compact coordinate tag bottom-left.
            var coordPill = MenuUI.Box("Coord badge", miniViewport, new Vector2(.02f, .02f), new Vector2(.68f, .14f), new Color(0.04f, 0.06f, 0.07f, 0.74f));
            miniCoords = Label(coordPill, "MiniCoords", "", 10, new Vector2(.06f, 0f), new Vector2(.94f, 1f), TextAnchor.MiddleLeft);
            miniCoords.color = MenuUI.TextColor;

            foreach (var marker in Data.Markers) miniMarkers.Add(Dot(miniViewport, marker, false));
            miniPin = Pin(miniViewport, 12);
            miniArrow = Arrow(miniViewport, "Player", 19);

            var expand = TouchHud.At("Expand map", miniViewport, TouchHud.BottomRight, -18, 18, 32, 32);
            var expandBg = TouchHud.Draw(expand, TouchHud.Glyph.Disc);
            expandBg.color = new Color(0.85f, 0.90f, 0.90f, 0.78f);
            TouchHud.Draw(MenuUI.Rect("Glyph", expand, Vector2.one * .18f, Vector2.one * .82f), TouchHud.Glyph.Expand);

            // Fullscreen tactical map.
            full = MenuUI.Box("Fullscreen map", safe, Vector2.zero, Vector2.one, new Color(0.025f, 0.038f, 0.044f, 0.97f));
            full.GetComponent<Image>().raycastTarget = true;
            Text fullTitle = Label(full, "Title", "КАРТА ПОБЕРЕЖЬЯ", 26, new Vector2(.05f, .90f), new Vector2(.75f, .98f));
            fullTitle.fontStyle = FontStyle.Bold;
            Label(full, "Hint", "Удерживайте точку, чтобы поставить метку. Удерживайте метку, чтобы снять её.", 13, new Vector2(.05f, .855f), new Vector2(.90f, .90f)).color = MenuUI.Muted;
            TouchHud.Control("Close", full, Vector2.one, -52, -46, 58, TouchHud.Glyph.Cancel, Close);
            MenuUI.Box("Divider", full, new Vector2(.04f, .845f), new Vector2(.96f, .848f), MenuUI.Border);

            var frame = MenuUI.Rect("Map frame", full, new Vector2(.04f, .10f), new Vector2(.96f, .835f));
            fullViewport = MenuUI.Rect("Viewport", frame, Vector2.zero, Vector2.one);
            var aspect = fullViewport.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio = Data.Size.x / Data.Size.y;
            var fullImage = fullViewport.gameObject.AddComponent<RawImage>();
            fullImage.texture = Data.MapTexture;
            fullViewport.gameObject.AddComponent<MapPress>().Bind(this);

            foreach (var marker in Data.Markers) Dot(fullViewport, marker, true);
            fullArrow = Arrow(fullViewport, "Player", 24);
            fullPin = Pin(fullViewport, 18);
            pinKey = CoastRules.TestMode ? "ProjectTest.Review.Waypoint" : GamePreferences.Prefix + Data.MapTexture.name + ".Waypoint";
            OtherMarks(false);
            if (PlayerPrefs.HasKey(pinKey)) {
                int packed = PlayerPrefs.GetInt(pinKey);
                pinUV = new Vector2(packed & 32767, (packed >> 15) & 32767) / 32767f;
                // Stored pins always use world-normalized X,Z, including old saves.
                if (Data.NorthIsNegativeZ) pinUV=Vector2.one-pinUV;
                HasWaypoint = true;
            }
            Text fullNorth = Label(fullViewport, "North", "N ↑", 16, new Vector2(.47f, .955f), new Vector2(.53f, 1), TextAnchor.MiddleCenter);
            fullNorth.color = MenuUI.Accent;
            fullNorth.fontStyle = FontStyle.Bold;

            coordinates = Label(full, "Coordinates", "", 13, new Vector2(.05f, .025f), new Vector2(.75f, .085f));
            coordinates.color = MenuUI.Muted;
            Label(full, "Legend", "● ОРИЕНТИР     ▲ ИГРОК", 13, new Vector2(.72f, .025f), new Vector2(.95f, .085f), TextAnchor.MiddleRight).color = MenuUI.Muted;

            full.gameObject.SetActive(false);
            LateUpdate();
        }

        private Text Label(Transform parent, string name, string text, int font, Vector2 min, Vector2 max, TextAnchor alignment = TextAnchor.MiddleLeft)
            => MenuUI.Label(name, parent, text, font, min, max, MenuUI.TextColor, alignment);

        private RectTransform Arrow(Transform parent, string name, float size)
        {
            var rect = MenuUI.Rect(name, parent, Vector2.one * .5f, Vector2.one * .5f);
            rect.sizeDelta = Vector2.one * size;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Data.PlayerArrow;
            image.raycastTarget = false;
            return rect;
        }

        private RectTransform Dot(Transform parent, IslandMapMarker marker, bool title)
        {
            Vector2 uv = Data.WorldToUV(marker.Position);
            var rect = MenuUI.Rect(marker.Id, parent, uv, uv);
            rect.sizeDelta = Vector2.one * (title ? 12 : 8);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Data.MarkerDot;
            image.color = marker.Color;
            image.raycastTarget = false;
            if (title)
            {
                var tag = MenuUI.OutlineBox("Label", rect, Vector2.one * .5f, Vector2.one * .5f, MenuUI.Ink, MenuUI.Border, 1f);
                tag.pivot = new Vector2(.5f, 1);
                tag.anchoredPosition = new Vector2(0, -10);
                tag.sizeDelta = new Vector2(146, 22);
                Label(tag, "Title", marker.Title, 11, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
            }
            return rect;
        }

        private RectTransform Pin(Transform parent, float size)
        {
            var r = MenuUI.Rect("Waypoint",parent,Vector2.zero,Vector2.zero);
            r.sizeDelta = Vector2.one * size;
            r.localRotation = Quaternion.Euler(0,0,45);
            var icon = r.gameObject.AddComponent<Image>();
            icon.color = new Color32(255,130,92,255);
            icon.raycastTarget = false;
            r.gameObject.AddComponent<Outline>().effectColor = new Color(0,0,0,.9f);
            var center = MenuUI.Box("Center",r,Vector2.one*.30f,Vector2.one*.70f,MenuUI.Ink);
            center.GetComponent<Image>().raycastTarget = false;
            return r;
        }

        internal void Mark(Vector2 local)
        {
            var rect = fullViewport.rect;
            if (!Expanded || !rect.Contains(local)) return;
            Vector2 uv = Rect.PointToNormalized(rect,local);
            HasWaypoint = !HasWaypoint || Vector2.Scale(uv-pinUV, rect.size).magnitude > 19f;
            if(HasWaypoint){
                int pick=otherUV.FindIndex(p=>Vector2.Scale(uv-p,rect.size).magnitude<=19f);
                if(pick>=0){uv=otherUV[pick];otherUV.RemoveAt(pick);}
                if(PlayerPrefs.HasKey(pinKey))otherUV.Add(pinUV);
                if(otherUV.Count>7)otherUV.RemoveAt(0);
            }
            OtherMarks(true);
            pinUV = uv;
            if (HasWaypoint)
            {
                Vector2 stored=Data.NorthIsNegativeZ ? Vector2.one-uv : uv;
                PlayerPrefs.SetInt(pinKey, Mathf.RoundToInt(stored.x*32767) | (Mathf.RoundToInt(stored.y*32767)<<15));
            }
            else PlayerPrefs.DeleteKey(pinKey);
            PlayerPrefs.Save();
        }

        public void Toggle() { if (Expanded) Close(); else Open(); }

        public void Open()
        {
            if (Data == null) return;
            if (ConstructionSystem.Instance != null) { ConstructionSystem.Instance.CloseMenu(); ConstructionSystem.Instance.CancelPlacement(); }
            hud.Close();
            Expanded = true;
            ConstructionSystem.MapOverlayOpen = true;
            MobilePlayerController.UIBlocked = true;
            full.gameObject.SetActive(true);
            mini.gameObject.SetActive(false);
        }

        public void Close()
        {
            Expanded = false;
            ConstructionSystem.MapOverlayOpen = false;
            if (full != null) full.gameObject.SetActive(false);
            if (mini != null) mini.gameObject.SetActive(true);
            MobilePlayerController.UIBlocked = (hud != null && hud.IsOpen) || (ConstructionSystem.Instance != null && ConstructionSystem.Instance.MenuOpen);
        }

        private void Update()
        {
            if (Data == null) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.mKey.wasPressedThisFrame) Toggle();
            else if (Expanded && keyboard.escapeKey.wasPressedThisFrame)
            {
                MobilePlayerController.UIEscapeConsumedFrame = Time.frameCount;
                Close();
            }
        }

        private void LateUpdate()
        {
            if (Data == null || player == null) return;
            if (Screen.safeArea != lastSafe && Screen.width > 0 && Screen.height > 0)
            {
                lastSafe = Screen.safeArea;
                safe.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
                safe.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
            }

            PlayerUV = Data.WorldToUV(player.position);
            PlayerYaw = Data.Bearing(motor != null ? motor.FacingYaw : player.eulerAngles.y);

            // A fixed 320m square crop keeps map scale equal in both world axes.
            Vector2 span = new Vector2(320 / Data.Size.x, 320 / Data.Size.y);
            Vector2 centre = new Vector2(Mathf.Clamp(PlayerUV.x, span.x * .5f, 1 - span.x * .5f), Mathf.Clamp(PlayerUV.y, span.y * .5f, 1 - span.y * .5f));
            var crop = new Rect(centre - span * .5f, span);
            miniImage.uvRect = crop;
            Minerals(crop);
            fullPin.gameObject.SetActive(HasWaypoint);
            miniPin.gameObject.SetActive(HasWaypoint);
            if (HasWaypoint)
            {
                fullPin.anchorMin = fullPin.anchorMax = pinUV;
                // Keep the off-screen direction when the target is beyond the crop.
                Vector2 offset = new Vector2((pinUV.x-centre.x)/span.x,(pinUV.y-centre.y)/span.y);
                float extent = Mathf.Max(Mathf.Abs(offset.x),Mathf.Abs(offset.y));
                if (extent > .45f) offset *= .45f / extent;
                miniPin.anchorMin = miniPin.anchorMax = Vector2.one*.5f + offset;
            }

            PositionArrow(miniArrow, new Vector2((PlayerUV.x - crop.x) / crop.width, (PlayerUV.y - crop.y) / crop.height));
            PositionArrow(fullArrow, PlayerUV);

            for (int i = 0; i < miniMarkers.Count; i++)
            {
                Vector2 uv = Data.WorldToUV(Data.Markers[i].Position);
                bool visible = crop.Contains(uv);
                miniMarkers[i].gameObject.SetActive(visible);
                if (visible) miniMarkers[i].anchorMin = miniMarkers[i].anchorMax = new Vector2((uv.x - crop.x) / crop.width, (uv.y - crop.y) / crop.height);
            }

            if (miniCoords != null && !Expanded)
                miniCoords.text = player.position.x.ToString("0") + " · " + player.position.z.ToString("0");
            if (coordinates != null && Expanded)
                coordinates.text = $"X {player.position.x:0}   Z {player.position.z:0}" +
                    (HasWaypoint ? $"     ·     До метки {WaypointDelta.magnitude:0} м" : $"     ·     {Data.Size.x:0} × {Data.Size.y:0} м");

            mini.gameObject.SetActive(!Expanded && !hud.IsOpen && !(ConstructionSystem.Instance != null && ConstructionSystem.Instance.MenuOpen));
        }

        private void PositionArrow(RectTransform arrow, Vector2 uv)
        {
            arrow.anchorMin = arrow.anchorMax = uv;
            arrow.localRotation = Quaternion.Euler(0, 0, -PlayerYaw);
        }

        private void OnDestroy()
        {
            if (Instance == this) { Instance = null; ConstructionSystem.MapOverlayOpen = false; }
        }
    }
}
