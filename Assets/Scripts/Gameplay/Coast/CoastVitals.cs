using System;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectTest.Gameplay
{
    [Serializable]
    public sealed class CoastDrop : ISerializationCallbackReceiver
    {
        public Vector3 point;
        public string id,uid;
        public int quantity, loaded;
        public void OnAfterDeserialize() => id = ItemCatalog.CanonicalId(id);
        public void OnBeforeSerialize() { }
    }

    [Serializable]
    public sealed class CoastPlayerState
    {
        public Vector3 position = CoastWorld.Spawn;
        public float health = 100, food = 100, guardianHealth = 15000;
        public bool scorpionVersion, healed;
        public long guardianReturn;
        public float[] sentryHp;
        public bool upgradedGuns;
        public KaneState port=new KaneState();
        public System.Collections.Generic.List<VictoryCache> prizes=new();
        public int crystalMask,installedCrystals;
        public System.Collections.Generic.List<CoastDrop> drops = new System.Collections.Generic.List<CoastDrop>();
    }

    public sealed class CoastVitals : MonoBehaviour
    {
        static CoastVitals current;
        bool dying;
        ThreatHud threats;
        System.Collections.IEnumerator Respawn(){
            var combat=bag.GetComponent<PlayerCombat>();
            RoadEconomy.ExitVehicle();
            bag.GetComponent<HorseRider>()?.Leave(true);
            combat.BeginDeath();
            yield return new WaitForSeconds(1.15f);
            CoastWorld.Instance.Teleport(CoastWorld.Spawn);
            combat.FinishRespawn();
            dying=false;
            GameplayHud.ShowToast("Ты вернулся в Мирской. Рюкзак сохранён");
        }
        static readonly string[] Cardinals = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        PlayerInventory bag;
        Text healthValue, foodValue, enemy;
        Image healthFill, foodFill;
        RectTransform area, vitalsCard, compassRoot;
        Text compassHeading, compassStrip;
        Text waypoint;
        int lastRange=-1, lastBearing=-1;
        Rect lastSafe;
        float refresh;
        float lastHudScale = -1f;
        int lastHeading = -1;

        public CoastPlayerState State { get; private set; }

        public void Bind(PlayerInventory inventory, CoastPlayerState state)
        {
            current = this;
            bag = inventory;
            State = state;
            var canvas = MenuUI.Canvas("Coast status", transform, null, 58);
            threats=canvas.gameObject.AddComponent<ThreatHud>();
            area = MenuUI.Rect("Safe area", canvas.transform, Vector2.zero, Vector2.one);
            FitSafeArea();

            // Sleek compact top-left translucent vitals card.
            vitalsCard = TouchHud.At("Vitals", area, TouchHud.TopLeft, 20, -18, 304, 42);
            vitalsCard.pivot = TouchHud.TopLeft;
            var panel = vitalsCard.gameObject.AddComponent<Image>();
            panel.raycastTarget = false;
            panel.color = MenuUI.PanelGlass;
            var outline = vitalsCard.gameObject.AddComponent<Outline>();
            outline.effectColor = MenuUI.Border;
            outline.effectDistance = new Vector2(1f, -1f);

            healthValue = Meter(vitalsCard, "Health", 0f, TouchHud.Glyph.Heart, new Color(0.92f, 0.47f, 0.41f, 0.96f), out healthFill);
            MenuUI.Box("Divider", vitalsCard, new Vector2(0.498f, 0.22f), new Vector2(0.502f, 0.78f), new Color(0.35f, 0.40f, 0.38f, 0.45f));
            foodValue = Meter(vitalsCard, "Food", 0.5f, TouchHud.Glyph.Food, new Color(0.84f, 0.67f, 0.36f, 0.96f), out foodFill);

            // Minimal top-center Compass strip (toggled by GamePreferences.Compass).
            compassRoot = TouchHud.At("Compass", area, new Vector2(0.5f, 1f), 0, -18, 252, 28);
            compassRoot.pivot = new Vector2(0.5f, 1f);
            var compassBg = compassRoot.gameObject.AddComponent<Image>();
            compassBg.raycastTarget = false;
            compassBg.color = MenuUI.PanelGlass;
            var compassOutline = compassRoot.gameObject.AddComponent<Outline>();
            compassOutline.effectColor = MenuUI.Border;
            compassOutline.effectDistance = new Vector2(1f, -1f);

            MenuUI.Box("Center tick", compassRoot, new Vector2(0.496f, 0.80f), new Vector2(0.504f, 1f), MenuUI.Accent);
            compassStrip = MenuUI.Label("Strip", compassRoot, "NW  ·  N  ·  NE", 12,
                new Vector2(0.04f, 0.04f), new Vector2(0.76f, 0.92f), MenuUI.TextColor, TextAnchor.MiddleCenter);
            compassHeading = MenuUI.Label("Heading", compassRoot, "000°", 12,
                new Vector2(0.76f, 0.04f), new Vector2(0.96f, 0.92f), MenuUI.Accent, TextAnchor.MiddleRight);
            compassHeading.fontStyle = FontStyle.Bold;
            var route = MenuUI.Box("Route",compassRoot,new Vector2(.23f,-.91f),new Vector2(.77f,-.06f),MenuUI.PanelGlass);
            waypoint = MenuUI.Label("Waypoint",route,"",13,Vector2.zero,Vector2.one,new Color32(255,166,129,255),TextAnchor.MiddleCenter);
            route.gameObject.SetActive(false);
            compassRoot.gameObject.SetActive(GamePreferences.Compass);

            enemy = MenuUI.Label("Boss", area, "", 17, new Vector2(.32f, .81f), new Vector2(.73f, .875f), new Color(1, .53f, .21f), TextAnchor.MiddleCenter);
            enemy.gameObject.AddComponent<Shadow>();
            enemy.resizeTextForBestFit = true;
            enemy.resizeTextMaxSize = 17;

            ApplyHudScale();
            refresh = 0;
        }

        void ApplyHudScale()
        {
            float scale = Mathf.Clamp(GamePreferences.Hud, 0.70f, 1.10f);
            if (Mathf.Approximately(scale, lastHudScale)) return;
            lastHudScale = scale;
            if (vitalsCard != null) vitalsCard.localScale = Vector3.one * scale;
            if (compassRoot != null) compassRoot.localScale = Vector3.one * scale;
        }

        void FitSafeArea()
        {
            var safe = Screen.safeArea;
            if (lastSafe == safe || Screen.width <= 0 || Screen.height <= 0) return;
            lastSafe = safe;
            area.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            area.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        }

        static Text Meter(Transform parent, string name, float x, TouchHud.Glyph icon, Color color, out Image fill)
        {
            var row = MenuUI.Rect(name, parent, new Vector2(x, 0), new Vector2(x + .5f, 1));
            TouchHud.Draw(MenuUI.Rect("Symbol", row, new Vector2(.055f, .20f), new Vector2(.22f, .80f)), icon).color = color;
            var track = MenuUI.Box("Track", row, new Vector2(.25f, .42f), new Vector2(.72f, .58f), new Color(1f, 1f, 1f, 0.16f));
            fill = MenuUI.Box("Level", track, Vector2.zero, Vector2.one, color).GetComponent<Image>();
            var val = MenuUI.Label("Value", row, "", 15, new Vector2(.73f, 0), new Vector2(.95f, 1), MenuUI.TextColor, TextAnchor.MiddleCenter);
            val.fontStyle = FontStyle.Bold;
            return val;
        }

        static void SetMeter(Text label, Image fill, float value)
        {
            float ratio = Mathf.Clamp01(value / 100f);
            if (label.text.Length > 0 && Mathf.Approximately(fill.rectTransform.anchorMax.x, ratio)) return;
            fill.rectTransform.anchorMax = new Vector2(ratio, 1);
            label.text = Mathf.CeilToInt(value).ToString();
        }

        void UpdateCompass()
        {
            if (compassRoot == null) return;
            bool show = GamePreferences.Compass && !MobilePlayerController.UIBlocked;
            if (compassRoot.gameObject.activeSelf != show)
                compassRoot.gameObject.SetActive(show);
            if (!show) return;

            Camera cam = Camera.main;
            if (cam == null) return;
            var map=IslandMapOverlay.Instance;
            float yaw = map && map.Data ? map.Data.Bearing(cam.transform.eulerAngles.y) : cam.transform.eulerAngles.y;
            bool marked=map && map.HasWaypoint;
            var panel=waypoint.transform.parent.gameObject;
            if(panel.activeSelf!=marked)panel.SetActive(marked);
            if(marked){
                Vector2 d=map.WaypointDelta;
                int range=Mathf.RoundToInt(d.magnitude);
                int bearing=Mathf.RoundToInt(Mathf.DeltaAngle(yaw,Mathf.Atan2(d.x,d.y)*Mathf.Rad2Deg)/5f);
                if(lastRange!=range || lastBearing!=bearing){
                    string arrow=bearing < -1 ? "◀" : bearing > 1 ? "▶" : "▲";
                    waypoint.text=range<4 ? "Вы на месте" : $"{arrow}  {range} м";
                    lastRange=range;lastBearing=bearing;
                }
            }
            int deg = Mathf.RoundToInt(yaw) % 360;
            if (deg == lastHeading) return;
            lastHeading = deg;

            int idx = Mathf.RoundToInt(yaw / 45f) % 8;
            string left = Cardinals[(idx + 7) % 8];
            string center = Cardinals[idx];
            string right = Cardinals[(idx + 1) % 8];
            compassStrip.text = left + "   ·   " + center + "   ·   " + right;
            compassHeading.text = deg.ToString("000") + "°";
        }

        RectTransform segmentRow;
        readonly RectTransform[] levels=new RectTransform[15];
        public void BossLabel(string label)
        {
            if(enemy && enemy.text!=label)enemy.text=label;
            if(segmentRow && label.Length==0)segmentRow.gameObject.SetActive(false);
        }
        public void BossHealth(string title,int hp,int bars,int shield=0)
        {
            if(!enemy)return;
            BossLabel(title+"   "+hp+" / "+bars*1000+(shield>0?"   ЩИТ "+shield:""));
            if(!segmentRow)segmentRow=MenuUI.Rect("Boss health",area,new Vector2(.356f,.797f),new Vector2(.694f,.81f));
            segmentRow.gameObject.SetActive(true);
            for(int i=0;i<levels.Length;i++){
                if(i>=bars){if(levels[i])levels[i].parent.gameObject.SetActive(false);continue;}
                if(!levels[i]){
                    var cell=MenuUI.Box("Segment",segmentRow,Vector2.zero,Vector2.one,new Color(.05f,.04f,.04f,.82f));
                    cell.GetComponent<Image>().raycastTarget=false;
                    levels[i]=MenuUI.Box("Charge",cell,Vector2.zero,Vector2.one,new Color(.95f,.29f,.19f));
                    levels[i].GetComponent<Image>().raycastTarget=false;
                }
                var track=(RectTransform)levels[i].parent;
                track.gameObject.SetActive(true);
                track.anchorMin=new Vector2((i+.026f)/bars,0);
                track.anchorMax=new Vector2((i+.974f)/bars,1);
                levels[i].anchorMax=new Vector2(Mathf.Clamp01(hp*.001f-i),1);
            }
        }

        public static bool Use(string id)
        {
            if (!current) return false;
            var s = current.State;
            if (id == "food" && s.food < 100) s.food = Mathf.Min(100, s.food + 42);
            else if ((id == "medkit" || id == "bandage") && !current.dying && s.health > 0 && s.health < 100)
            {
                float before = s.health;
                s.health = Mathf.Min(100, before + (id == "medkit" ? 60 : 25));
                GameplayHud.ShowToast(ItemCatalog.Get(id).Name + "   +" + Mathf.CeilToInt(s.health - before) + " здоровья");
            }
            else { GameplayHud.ShowToast("Показатель уже заполнен"); return false; }
            current.refresh = 0;
            return true;
        }

        public void Damage(float value, ArmorSlot zone = ArmorSlot.None,Vector3? source=null)
        {
            if(dying || value<=0)return;
            if(source.HasValue)threats.Warn(source.Value-bag.transform.position);
            ImpactSounds.Hit(bag.transform.position);
            if (zone != ArmorSlot.None) value *= 1f - bag.ProtectionFor(zone);
            State.health -= value;
            if (State.health <= 0)
            {
                State.health = 100;
                State.food = 85;
                GameplayHud.CloseContainer();
                if (ConstructionSystem.Instance) ConstructionSystem.Instance.CloseMenu();
                dying=true;
                StartCoroutine(Respawn());
            }
            refresh = 0;
        }

        void Update()
        {
            if (!bag || Time.timeScale <= 0) return;
            State.food = Mathf.Max(0, State.food - Time.deltaTime / 36f);
            if (State.food <= 0) Damage(Time.deltaTime * .8f);
            UpdateCompass();
            if (Time.time >= refresh)
            {
                FitSafeArea();
                ApplyHudScale();
                refresh = Time.time + .5f;
                SetMeter(healthValue, healthFill, State.health);
                SetMeter(foodValue, foodFill, State.food);
            }
        }

        void OnDestroy() { if (current == this) current = null; }
    }
}

