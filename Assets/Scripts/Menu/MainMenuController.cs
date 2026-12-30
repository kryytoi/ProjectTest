using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static ProjectTest.Menu.MenuUI;

namespace ProjectTest.Menu
{
    [DisallowMultipleComponent]
    public sealed partial class MainMenuController : MonoBehaviour
    {
        [SerializeField] private string gameplayScene = "Coast";
        public static Action<GameObject, Vector3, Vector3> BuildBackdrop { internal get; set; }
        private readonly Slab[] slabs = new Slab[5];
        private MenuStage stage;
        private Camera uiCamera;
        private RectTransform safe, rig, stack, panel, progress;
        private Rect lastSafe;
        private Vector2 screenSize, parallax;
        private int selection;
        private float openedAt;
        private Texture2D scrim;
        public Camera MenuCamera => stage.View;
        public Camera AvatarCamera => stage.View;
        public Canvas MenuCanvas { get; private set; }
        public GameObject Avatar => stage.Survivor;
        public string CurrentPage { get; private set; }

        private void Awake()
        {
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GamePreferences.Apply();
            EnsureEventSystem();
            var root = new GameObject("Night watch");
            root.transform.SetParent(transform,false);
            stage = root.AddComponent<MenuStage>();
            stage.Build();
            BuildInterface();
            ShowHome();
            if(!string.IsNullOrEmpty(LanRoom.Notice))ShowLocal();
        }

        private void BuildInterface()
        {
            var eye = new GameObject("Menu perspective", typeof(Camera));
            eye.transform.SetParent(transform,false);
            uiCamera = eye.GetComponent<Camera>();
            uiCamera.cullingMask = 1 << 5;
            uiCamera.nearClipPlane = 1;
            uiCamera.farClipPlane = 3200;
            var overlay = uiCamera.GetUniversalAdditionalCameraData();
            overlay.renderType = CameraRenderType.Overlay;
            overlay.renderShadows = false;
            MenuCamera.GetUniversalAdditionalCameraData().cameraStack.Add(uiCamera);
            var canvasRect = MenuUI.Rect("Main Menu UI",transform,Vector2.zero,Vector2.one);
            canvasRect.gameObject.layer = 5;
            MenuCanvas = canvasRect.gameObject.AddComponent<Canvas>();
            MenuCanvas.renderMode = RenderMode.WorldSpace;
            MenuCanvas.worldCamera = uiCamera;
            MenuCanvas.sortingOrder = 20;
            canvasRect.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            canvasRect.gameObject.AddComponent<GraphicRaycaster>();
            var veil = MenuUI.Rect("Falloff", canvasRect,Vector2.zero,Vector2.one).gameObject.AddComponent<RawImage>();
            scrim = new Texture2D(64,32,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            for(int y=0;y<32;y++) for(int x=0;x<64;x++)
            {
                float u=x/63f, v=y/31f;
                float left = Mathf.SmoothStep(.56f,0,(u-.03f+v*.08f)/.61f);
                float edge = Mathf.SmoothStep(.28f,0,v/.22f)+Mathf.SmoothStep(.14f,0,(1-v)/.24f);
                scrim.SetPixel(x,y,new Color(.045f,.052f,.068f,left+edge*(1-left)));
            }
            scrim.Apply(false,true);
            veil.texture = scrim;
            veil.raycastTarget = false;
            safe = MenuUI.Rect("Safe Area",canvasRect,Vector2.zero,Vector2.one);
            var drag = MenuUI.Rect("Rotate chair",safe,new Vector2(.52f,0),Vector2.one);
            drag.gameObject.AddComponent<Image>().color = Color.clear;
            drag.gameObject.AddComponent<AvatarOrbitDrag>().Target = stage.Swivel;
            rig = MenuUI.Rect("Menu rig",safe,new Vector2(.062f,.5f),new Vector2(.062f,.5f));
            rig.pivot = new Vector2(0,.5f);
            rig.sizeDelta = new Vector2(440,374);
            rig.localRotation = Quaternion.Euler(0,-21,0);
            Layout();
            var mark = Resources.Load<Texture2D>("Menu/ProjectTestMark");
            for(int i=3;i>=0;i--)
            {
                var title = Place(i==0?"PROJECT TEST":"Title depth",rig,-1.9f*i,1.4f*i,320,55,-15+i*2).gameObject.AddComponent<RawImage>();
                title.texture = mark;
                title.color = i==0 ? new Color32(211,208,196,255) : new Color32(22,25,28,235);
                title.raycastTarget = false;
            }
            stack = Place("Navigation",rig,0,93,343,292);
            Texture paint = Resources.Load<Texture2D>("Menu/SlabInk");
            void Add(int index, string name, string text)
            {
                var row = Place(name,stack,0,index*58.16f,342,48.64f);
                row.gameObject.AddComponent<Image>().color = Color.clear;
                row.gameObject.AddComponent<Slab>().Init(text,paint,this,index);
            }
            Add(0,"Play","ИГРАТЬ");
            Add(1,"Skin","СНАРЯЖЕНИЕ");
            Add(2,"Settings","НАСТРОЙКИ");
            Add(3,"Exit","ВЫХОД");
            Add(4,"Solstice","НОВОГОДНИЙ ВЫСТРЕЛ");
            Label("Build",safe,"Сборка " + Application.version,13,new Vector2(.062f,.042f),new Vector2(.44f,.075f),new Color(.92f,.94f,.965f,.68f));
        }

        private void Layout()
        {
            Rect area = Screen.safeArea;
            var viewport = new Vector2(Screen.width, Screen.height);
            if (area == lastSafe && screenSize == viewport) return;
            lastSafe = area;
            screenSize = viewport;
            float scale = Mathf.Min(area.width / 1280f, area.height / 690f);
            Vector2 size = viewport / scale;
            float distance = size.x * .95f;
            // An off-centre eye reproduces the CSS vanishing point for both rendering and pointer rays.
            uiCamera.projectionMatrix = Matrix4x4.Frustum(-.06f*size.x/distance,.94f*size.x/distance,-.76f*size.y/distance,.24f*size.y/distance,1,3200);
            var rect = (RectTransform)MenuCanvas.transform;
            rect.sizeDelta = size;
            rect.localPosition = new Vector3(.44f*size.x,-.26f*size.y,distance);
            safe.anchorMin = area.min / viewport;
            safe.anchorMax = area.max / viewport;
        }

        private void OnEnable()
        {
            // Runtime UnityEvent listeners and the navigation array don't survive a domain reload.
            var actions = new UnityAction[] { ShowServers, ShowSkin, ShowSettings, ShowExit, ShowWinter };
            for (int i = 0; i < actions.Length; i++)
            {
                var row = slabs[i] = stack.GetChild(i).GetComponent<Slab>();
                row.Button.onClick.RemoveListener(PlayClick);
                row.Button.onClick.RemoveListener(actions[i]);
                row.Button.onClick.AddListener(PlayClick);
                row.Button.onClick.AddListener(actions[i]);
            }
            screenSize = Vector2.zero;
            Layout();
            if (panel && !progress) ShowHome();
        }

        internal void Select(int index)
        {
            if(selection == index) return;
            slabs[selection].Selected = false;
            selection = index;
            slabs[index].Selected = true;
            PlayClick();
        }

        public void ShowWinter(){
            ClearPanel();stack.gameObject.SetActive(false);CurrentPage="Winter";
            panel=Rect("Winter",safe,new Vector2(.055f,.079f),new Vector2(.945f,.935f));
            panel.gameObject.AddComponent<WinterPanel>().Open(this);
        }
        private void ClearPanel()
        {
            CloseLobby();
            if(!panel) return;
            panel.gameObject.SetActive(false);
            Destroy(panel.gameObject);
            panel = null;
            progress = null;
        }

        public void ShowHome()
        {
            ClearPanel();
            PlayerPrefs.Save();
            CurrentPage = "Home";
            stack.gameObject.SetActive(true);
            FadeIn(stack.gameObject);
        }

        private static Text Caption(Transform root,string text,float x,float y,float w,float h,int size,Color color,bool bold=false, TextAnchor align=TextAnchor.MiddleLeft)
        {
            var slot = Place(text,root,x,y,w,h);
            var label = Label("Label",slot,text,size,Vector2.zero,Vector2.one,color,align);
            if(bold) label.fontStyle = FontStyle.Bold;
            return label;
        }

        private static Button ActionButton(Transform root,string name,string title,float x,float y,float w,float h,UnityAction action,bool primary=false,bool danger=false)
        {
            var rect = Place(name,root,x,y,w,h);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = danger ? Danger : primary ? SlabLight : new Color(.27f,.29f,.31f,.63f);
            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = image;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = btn.colors;
            colors.normalColor = primary ? new Color(.97f,.97f,.97f) : new Color(.79f,.79f,.79f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(.62f,.64f,.63f);
            colors.fadeDuration = .09f;
            btn.colors = colors;
            btn.onClick.AddListener(()=>{PlayClick(); action();});
            var label = Label("Label",rect,title,primary ? 17 : 15,Vector2.zero,Vector2.one,primary && !danger ? TextDark : TextColor,TextAnchor.MiddleCenter);
            label.fontStyle = primary ? FontStyle.Bold : FontStyle.Normal;
            return btn;
        }

        private RectTransform Page(string name, string title, float height, float width=384, UnityAction back=null)
        {
            ClearPanel();
            CurrentPage = name;
            stack.gameObject.SetActive(false);
            openedAt = Time.unscaledTime;
            panel = Place(name,rig,0,93,width,height,-20);
            Color side = name=="Exit" ? DangerDeep : new Color32(85,86,78,255);
            Extrude(panel,20,side);
            var face = Box("Surface",panel,Vector2.zero,Vector2.one,PanelDark,false);
            Box("Edge",face,Vector2.zero,new Vector2(4/width,1),name=="Exit" ? Danger : new Color32(170,169,155,255),false);
            var inner = Place("Content",face,26,18,width-52,height-36);
            Caption(inner,title,0,0,width-126,38,23,AccentBright,true);
            ActionButton(inner,"Back","Назад",width-124,1,72,34,back ?? ShowHome);
            Rule(inner,48);
            FadeIn(panel.gameObject,.18f);
            return inner;
        }

        private static void Rule(RectTransform parent, float y)
        {
            var line = Place("Rule",parent,0,y,parent.rect.width,1).gameObject.AddComponent<Image>();
            line.color = new Color(1,1,1,.11f);
            line.raycastTarget = false;
        }

        public void ShowServers()
        {
            var p = Page("Servers","Играть",367);
            void Mode(int index,string name,string title,string description,UnityAction action)
            {
                var button=ActionButton(p,name,"",0,62+index*85,332,74,action);
                var face=button.transform;
                button.image.color=index==1?new Color(.14f,.34f,.33f):CardBg;
                Caption(face,title,16,8,296,27,19,TextColor,true);
                Caption(face,description,16,37,300,28,14,Muted);
            }
            Mode(0,"Enter server","Одиночная игра","Продолжить своё выживание",()=>{LanRoom.Leave();Launch();});
            Mode(1,"Local mode","Локально","Вдвоём по Wi-Fi  ·  Без интернета",ShowLocal);
            Mode(2,"Online mode","Онлайн","Публичный сервер пока недоступен",ShowOnline);
        }

        private void Launch()
        {
            ClearPanel();
            CurrentPage = "Loading";
            panel = Box("Loading",MenuCanvas.transform,Vector2.zero,Vector2.one,new Color(.03f,.04f,.05f,.96f),false);
            panel.GetComponent<Image>().raycastTarget = true;
            Label("Session",panel,LanRoom.Active?"Локально   /   "+LanRoom.Current.Name:"Одиночная игра",34,new Vector2(0,.51f),new Vector2(1,.63f),TextColor,TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
            Label("Status",panel,"Загрузка Мирского…",16,new Vector2(0,.45f),new Vector2(1,.51f),Muted,TextAnchor.MiddleCenter);
            var track = Box("Track",panel,new Vector2(.36f,.407f),new Vector2(.64f,.414f),CardBg,false);
            progress = Box("Progress",track,Vector2.zero,Vector2.up,SlabLight,false);
            GameSession.EnterGame(gameplayScene);
        }

        public void ShowSkin()
        {
            var p = Page("Skin","Снаряжение",388);
            var outfit = Avatar.GetComponent<PlayerOutfit>();
            void Gear(int index,string title,string key)
            {
                float y = 55+index*49;
                Caption(p,title,0,y,108,48,15,Muted);
                var value = Caption(p,PlayerOutfit.VariantName(key),149,y,146,48,16,TextColor,false,TextAnchor.MiddleCenter);
                void Step(int direction) { outfit.StepVariant(key,direction); value.text = PlayerOutfit.VariantName(key); }
                ActionButton(p,"Prev "+key,"‹",111,y+6,38,36,()=>Step(-1));
                ActionButton(p,"Next "+key,"›",294,y+6,38,36,()=>Step(1));
                Rule(p,y+48);
            }
            Gear(0,"Верх","Shirt");
            Gear(1,"Низ","Pants");
            Gear(2,"Оптика","Glasses");
            Gear(3,"Обувь","Shoes");
            Gear(4,"Рюкзак","Backpack");
            ActionButton(p,"Apply","Применить",0,310,332,42,ShowHome,true);
        }

        private static void Range(RectTransform p,string title,int index,float low,float high,float current,UnityAction<float> change,string unit,bool percent=false)
        {
            float y=56+index*49, width=p.rect.width;
            Caption(p,title,0,y,width*.53f,48,15,TextColor);
            string Format(float n) => Mathf.RoundToInt(n*(percent?100:1))+unit;
            var value=Caption(p,Format(current),width-50,y,50,48,14,SlabLight,false,TextAnchor.MiddleRight);
            var host=Place(title+" control",p,width*.53f,y+6,width*.47f-54,36);
            MenuUI.Slider(title,host,Vector2.zero,Vector2.one,low,high,current,v=>{change(v);value.text=Format(v);},!percent);
            Rule(p,y+48);
        }

        private static void Choice(RectTransform p,string title,int index,string[] options,int choice,UnityAction<int> change)
        {
            float y=56+index*49, width=p.rect.width;
            Caption(p,title,0,y,width*.4f,48,15,TextColor);
            float x=width*.4f, cell=(width-x)/options.Length;
            var buttons=new Button[options.Length];
            void Mark(int selected)
            {
                for(int j=0;j<buttons.Length;j++)
                {
                    buttons[j].image.color = selected==j ? SlabLight : CardBg;
                    buttons[j].GetComponentInChildren<Text>().color = selected==j ? TextDark : TextColor;
                }
            }
            for(int i=0;i<options.Length;i++)
            {
                int n=i;
                buttons[i]=ActionButton(p,title+" "+i,options[i],x+cell*i,y+7,cell-2,34,()=>{Mark(n);change(n);});
                buttons[i].GetComponentInChildren<Text>().fontSize=13;
            }
            Mark(choice);
            Rule(p,y+48);
        }

        public void ShowSettings()
        {
            var p=Page("Settings","Настройки",387);
            Range(p,"3D-параллакс",0,0,100,GamePreferences.Parallax,v=>PlayerPrefs.SetInt(GamePreferences.Prefix+"Parallax",(int)v),"%");
            Range(p,"Поле зрения",1,70,110,GamePreferences.FieldOfView,v=>PlayerPrefs.SetInt(GamePreferences.Prefix+"Fov",(int)v),"°");
            Choice(p,"Графика",2,new[]{"Низ.","Сред.","Выс.","Ультра"},GamePreferences.Quality,GamePreferences.SetQuality);
            Caption(p,"Звук меню",0,203,156,48,15,TextColor);
            void Sound() { PlayerPrefs.SetInt(GamePreferences.Prefix+"MenuSound",GamePreferences.MenuSound?0:1); ShowSettings(); }
            ActionButton(p,"Sound",GamePreferences.MenuSound?"Включён":"Выключен",214,210,118,34,Sound,GamePreferences.MenuSound);
            Rule(p,251);
            ActionButton(p,"Advanced","Дополнительные настройки",0,262,332,36,()=>Advanced(0));
            ActionButton(p,"Save","Сохранить",0,309,332,42,ShowHome,true);
        }

        private void Advanced(int tab)
        {
            var p=Page("Advanced","Настройки",462,604,ShowSettings);
            string[] titles={"Графика","Звук","Управление","Интерфейс","Общие"};
            for(int i=0;i<titles.Length;i++)
            {
                int n=i;
                ActionButton(p,"Tab "+titles[i],titles[i],i*111,59,108,37,()=>Advanced(n),i==tab).GetComponentInChildren<Text>().fontSize=14;
            }
            var body=Place("Options",p,0,45,552,324);
            void Switch(string label,int row,string key,bool value) => Choice(body,label,row,new[]{"Выкл","Вкл"},value?1:0,i=>GamePreferences.SetOption(key,i));
            switch(tab)
            {
                case 0:
                    Range(body,"Разрешение рендеринга",0,.6f,1,GamePreferences.Scale,v=>GamePreferences.SetAmount("Scale",v),"%",true);
                    Choice(body,"Ограничение FPS",1,new[]{"30","60"},GamePreferences.FrameRate<=30?0:1,i=>GamePreferences.SetFrameRate(i==0?30:60));
                    Choice(body,"Тени",2,new[]{"Выкл","Низкие","Высокие"},GamePreferences.Shadows,i=>GamePreferences.SetOption("Shadows",i));
                    Range(body,"Дальность прорисовки",3,170,370,GamePreferences.Distance,v=>GamePreferences.SetOption("Distance",(int)v)," м");
                    Choice(body,"Сглаживание",4,new[]{"Выкл","2x","4x"},GamePreferences.AA,i=>GamePreferences.SetOption("AA",i));
                    Switch("Постобработка",5,"Post",GamePreferences.Post);
                    break;
                case 1:
                    Range(body,"Общая громкость",0,0,1,GamePreferences.Volume,GamePreferences.SetVolume,"%",true);
                    void Channel(string caption,string level,int row){
                        string key=GamePreferences.Prefix+level;
                        Range(body,caption,row,0,1,PlayerPrefs.GetFloat(key,1),v=>PlayerPrefs.SetFloat(key,v),"%",true);
                    }
                    Channel("Действия", "EffectsLevel",1);
                    Channel("Окружение","NatureLevel",2);
                    Channel("Животные и враги","CreatureLevel",3);
                    break;
                case 2: Range(body,"Чувствительность камеры",0,60,360,GamePreferences.Sensitivity,GamePreferences.SetSensitivity,""); break;
                case 3:
                    Range(body,"Масштаб HUD",0,.70f,1.10f,GamePreferences.Hud,v=>GamePreferences.SetAmount("Hud",v),"%",true);
                    Switch("Компас",1,"Compass",GamePreferences.Compass);
                    break;
                case 4: Switch("Не выключать экран",0,"Awake",GamePreferences.KeepAwake); break;
            }
            ActionButton(p,"Reset defaults","Сбросить по умолчанию",0,396,273,42,()=>{GamePreferences.ResetDefaults();Advanced(tab);});
            ActionButton(p,"Save","Сохранить",284,396,268,42,ShowHome,true);
        }

        public void ShowExit()
        {
            var p=Page("Exit","Выход",201);
            Caption(p,"Завершить сеанс и закрыть Project Test?",0,54,332,58,16,TextColor);
            ActionButton(p,"Confirm exit","Выйти",0,123,198,42,Quit,true,true);
            ActionButton(p,"Cancel exit","Остаться",208,123,124,42,ShowHome);
        }

        private static void Quit()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }

        private void Update()
        {
            Layout();
            if(progress) { progress.anchorMax = new Vector2(GameSession.LoadProgress,1); return; }
            var pointer=UnityEngine.InputSystem.Pointer.current;
            Vector2 input=Vector2.zero;
            if(pointer!=null && (!(pointer is Touchscreen) || pointer.press.isPressed))
            {
                Vector2 pos=pointer.position.ReadValue();
                if(lastSafe.Contains(pos)) input=(pos/screenSize*2-Vector2.one)*(GamePreferences.Parallax*.01f);
            }
            float damp=1-Mathf.Exp(-14*Time.unscaledDeltaTime);
            parallax=Vector2.Lerp(parallax,input,damp);
            bool gear=CurrentPage=="Skin";
            rig.localRotation=Quaternion.Lerp(rig.localRotation,Quaternion.Euler(-parallax.y*3.2f,(gear?-15:-21)-parallax.x*5.2f,0),damp);
            rig.anchoredPosition=Vector2.Lerp(rig.anchoredPosition,new Vector2(0,CurrentPage=="Advanced"?68:0),damp);
            stage.Frame(gear,parallax,GamePreferences.FieldOfView);
            if(CurrentPage=="Local"){TickLobby();if(CurrentPage!="Local")return;}
            if(panel && CurrentPage!="Winter" && CurrentPage!="Local")
            {
                float t=1-Mathf.Clamp01((Time.unscaledTime-openedAt)/.26f);
                panel.anchoredPosition3D=new Vector3(31*t*t*t,-93,52*t*t*t-20);
            }
            var keys=Keyboard.current;
            if(keys==null) return;
            if(keys.escapeKey.wasPressedThisFrame)
            {
                if(CurrentPage=="Home") ShowExit();
                else if(CurrentPage=="Advanced") ShowSettings();
                else if(CurrentPage=="Local" || CurrentPage=="Online") ShowServers();
                else ShowHome();
                return;
            }
            if(CurrentPage!="Home")return;
            if(keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) Select((selection+1)%5);
            if(keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) Select((selection+4)%5);
            if(keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) slabs[selection].Button.onClick.Invoke();
        }

        private void OnApplicationPause(bool paused) { if(paused) PlayerPrefs.Save(); }
        private void OnDestroy() { CloseLobby(); PlayerPrefs.Save(); Destroy(scrim); }
    }
}
