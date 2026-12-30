using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static ProjectTest.Menu.MenuUI;

namespace ProjectTest.Menu
{
    public sealed partial class MainMenuController
    {
        RoomBrowser browser;
        LanRoom pending;
        readonly List<RoomBrowser.Room> discovered = new();
        readonly Button[] rows = new Button[3];
        readonly string[] endpoints = new string[3];
        Text localStatus,localCount;
        Button moreRooms;
        RectTransform searchNotice;
        InputField localName,secret,localAddress;
        float nextPoll;
        int offset;

        void ShowOnline()
        {
            var p=Page("Online","Онлайн",260,410,ShowServers);
            Caption(p,"Публичный сервер пока не подключён. Для совместной игры подключись к Wi-Fi друга.",0,61,356,83,17,TextColor);
            ActionButton(p,"Nearby instead","Локально",0,160,358,48,ShowLocal,true);
        }
        void CloseLobby()
        {
            if(rig && CurrentPage=="Local")rig.gameObject.SetActive(true);
            browser?.Dispose();browser=null;
            pending?.Dispose();pending=null;
            discovered.Clear();offset=0;
        }
        static InputField Field(Transform root,string name,string hint,float x,float y,float right,float top,int limit,bool password=false)
        {
            var box=OutlineBox(name,root,new Vector2(x,y),new Vector2(right,top),
                new Color(.035f,.055f,.066f,.88f),Border,1);
            var input=box.gameObject.AddComponent<InputField>();
            input.targetGraphic=box.GetComponent<Image>();
            input.targetGraphic.raycastTarget=true;
            var text=Label("Value",box,"",19,new Vector2(.04f,0),new Vector2(.96f,1),TextColor);
            var placeholder=Label("Hint",box,hint,17,new Vector2(.04f,0),new Vector2(.96f,1),Muted);
            placeholder.resizeTextForBestFit=true;placeholder.resizeTextMinSize=11;placeholder.resizeTextMaxSize=17;
            text.horizontalOverflow=HorizontalWrapMode.Overflow;
            text.supportRichText=false;
            input.textComponent=text;input.placeholder=placeholder;
            input.lineType=InputField.LineType.SingleLine;
            input.characterLimit=limit;
            input.contentType=password?InputField.ContentType.Password:InputField.ContentType.Standard;
            input.customCaretColor=true;input.caretColor=Accent;
            input.selectionColor=new Color(.29f,.83f,.72f,.42f);
            input.shouldHideMobileInput=false;
            return input;
        }
        public void ShowLocal()
        {
            ClearPanel();stack.gameObject.SetActive(false);CurrentPage="Local";
            rig.gameObject.SetActive(false);
            panel=OutlineBox("Local",safe,new Vector2(.095f,.095f),new Vector2(.905f,.91f),
                new Color(.042f,.064f,.075f,.974f),Border,1);
            panel.GetComponent<Image>().raycastTarget=true;
            Text L(string text,float x,float y,float r,float t,int size,Color color,bool bold=false){
                var l=Label(text,panel,text,size,new Vector2(x,y),new Vector2(r,t),color);
                l.resizeTextForBestFit=true;l.resizeTextMinSize=11;l.resizeTextMaxSize=size;
                if(bold)l.fontStyle=FontStyle.Bold;
                return l;
            }
            L("Локальная игра",.04f,.833f,.46f,.957f,30,TextColor,true);
            L("WI-FI    /    2 ИГРОКА",.49f,.85f,.79f,.944f,15,Accent,true);
            Button("Back",panel,"Назад",new Vector2(.832f,.853f),new Vector2(.966f,.951f),ShowServers);
            Box("Rule",panel,new Vector2(.04f,.815f),new Vector2(.96f,.818f),Border,false);
            Box("Divider",panel,new Vector2(.468f,.165f),new Vector2(.469f,.777f),Border,false);
            L("СВОЯ КОМНАТА",.04f,.692f,.422f,.791f,16,Muted,true);
            localName=Field(panel,"Room name","Название комнаты",.04f,.559f,.425f,.683f,24);
            localName.text=PlayerPrefs.GetString(GamePreferences.Prefix+"LastRoomName",PlayerPrefs.GetString("PT.LastRoomName","Мирской"));
            L("Твой мир и постройки сохранятся на этом устройстве.",.04f,.41f,.427f,.54f,16,Muted);
            secret=Field(panel,"Room password","Пароль для входа или создания",.04f,.273f,.426f,.391f,40,true);
            Button("Create room",panel,"Создать комнату",new Vector2(.04f,.123f),new Vector2(.426f,.245f),CreateLocal,true);
            localCount=L("ИЩУ КОМНАТЫ…",.508f,.692f,.828f,.788f,16,Muted,true);
            moreRooms=Button("More rooms",panel,"Ещё",new Vector2(.848f,.694f),new Vector2(.96f,.783f),()=>{
                offset=offset+3>=discovered.Count?0:offset+3;nextPoll=0;
            });
            moreRooms.gameObject.SetActive(false);
            searchNotice=Rect("Looking for nearby hosts",panel,new Vector2(.51f,.29f),new Vector2(.955f,.652f));
            var intro=Label("Join explanation",searchNotice,"Здесь появятся комнаты из твоей сети Wi-Fi",18,
                new Vector2(.01f,.43f),new Vector2(.99f,.82f),TextColor);
            intro.resizeTextForBestFit=true;intro.resizeTextMinSize=11;intro.resizeTextMaxSize=20;
            var help=Label("Direct explanation",searchNotice,"Можно подключиться вручную. IP указан в игре у создателя комнаты.",15,
                new Vector2(.01f,.06f),new Vector2(.99f,.39f),Muted);
            help.resizeTextForBestFit=true;help.resizeTextMinSize=11;help.resizeTextMaxSize=16;
            for(int i=0;i<rows.Length;i++){
                int k=i;float y=.555f-i*.136f;
                rows[i]=Button("Room "+i,panel,"",new Vector2(.508f,y),new Vector2(.96f,y+.118f),()=>JoinLocal(endpoints[k]));
                rows[i].gameObject.SetActive(false);
            }
            localAddress=Field(panel,"Host IP","IPv4 хозяина",.508f,.123f,.756f,.245f,15);
            localAddress.keyboardType=TouchScreenKeyboardType.NumbersAndPunctuation;
            localAddress.onValidateInput=(s,i,c)=>char.IsDigit(c)||c=='.'?c:'\0';
            Button("Direct join",panel,"Войти по IP",new Vector2(.77f,.123f),new Vector2(.96f,.245f),()=>JoinLocal(localAddress.text.Trim()));
            localStatus=L(LanRoom.Notice??"Подключись к одной сети Wi-Fi с напарником. Пароль для открытой комнаты не нужен.",.04f,.012f,.962f,.106f,16,Accent);
            LanRoom.Notice=null;
            foreach(var button in panel.GetComponentsInChildren<Button>(true)){
                var label=button.GetComponentInChildren<Text>(true);
                if(!label)continue;
                label.alignment=TextAnchor.MiddleCenter;
                label.resizeTextForBestFit=true;label.resizeTextMinSize=10;label.resizeTextMaxSize=button.name=="Create room"?20:17;
            }
            browser=new RoomBrowser();nextPoll=0;
            FadeIn(panel.gameObject,.15f);
        }
        void CreateLocal()
        {
            if(pending!=null)return;
            var room=new LanRoom(true,localName.text,secret.text);
            if(!room.StartHost()){localStatus.text=room.Error;room.Dispose();return;}
            PlayerPrefs.SetString(GamePreferences.Prefix+"LastRoomName",room.Name);
            LanRoom.Use(room);
            Launch();
        }
        void JoinLocal(string address)
        {
            if(pending!=null)return;
            var advert=discovered.Find(r=>r.Address==address);
            pending=new LanRoom(false,"",advert!=null && !advert.Locked?"":secret.text);
            localStatus.text="Подключаюсь к "+address+"…";
            pending.Join(address);
        }
        void TickLobby()
        {
            if(pending!=null && !pending.Joining){
                if(pending.Connected){
                    LanRoom.Use(pending);pending=null;
                    Launch();return;
                }
                localStatus.text=pending.Error??"Связь прервалась";
                pending.Dispose();pending=null;
            }
            if(browser==null || Time.unscaledTime<nextPoll)return;
            nextPoll=Time.unscaledTime+.55f;
            browser.List(discovered);
            if(offset>=discovered.Count)offset=0;
            if(moreRooms.gameObject.activeSelf!=(discovered.Count>rows.Length))moreRooms.gameObject.SetActive(discovered.Count>rows.Length);
            if(searchNotice.gameObject.activeSelf!=(discovered.Count==0))searchNotice.gameObject.SetActive(discovered.Count==0);
            localCount.text=discovered.Count==0?"ПОИСК В СЕТИ…":"КОМНАТЫ РЯДОМ    "+discovered.Count;
            if(browser.Error!=null)localStatus.text=browser.Error;
            for(int i=0;i<rows.Length;i++){
                var button=rows[i];
                bool shown=i+offset<discovered.Count;
                if(button.gameObject.activeSelf!=shown)button.gameObject.SetActive(shown);
                if(!shown)continue;
                var ad=discovered[i+offset];
                endpoints[i]=ad.Address;
                button.interactable=!ad.Full && pending==null;
                button.GetComponentInChildren<Text>().text=ad.Name+"    ·    "+(ad.Full?"2 / 2":ad.Locked?"Пароль    1 / 2":"Открыта    1 / 2");
            }
        }
    }
}
