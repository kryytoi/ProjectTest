using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using static ProjectTest.Menu.MenuUI;
namespace ProjectTest.Menu {
 public sealed class WinterPanel:MonoBehaviour{
    MainMenuController owner;
    WinterBook book;
    RectTransform pane;
    int tab,selected,offset;
    float start;
    public bool Spinning{get;private set;}
    int reward;
    Text wallet,notice;
    Image[] slots=new Image[10];
    static readonly Color InkBlue=new Color32(12,26,36,249),Sea=new Color32(23,51,60,243),Mint=new Color32(133,223,203,255),Red=new Color32(176,58,66,255);
    static string Amount(int n)=>n+" снежинок";
    Text Write(string value,float l,float b,float r,float t,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft){
        var label=Label("Winter copy",pane,value,size,new(l,b),new(r,t),color,align);
        label.resizeTextForBestFit=true;label.resizeTextMinSize=10;label.resizeTextMaxSize=size;return label;
    }
    Button Tap(string id,string label,float x,float y,float w,float h,UnityAction call,bool active=false){
        var b=Button(id,pane,label,new(x,y),new(x+w,y+h),()=>{if(!Spinning && isActiveAndEnabled)call();});
        b.image.color=active?Red:Sea;
        var text=b.GetComponentInChildren<Text>();text.alignment=TextAnchor.MiddleCenter;text.fontStyle=FontStyle.Bold;
        return b;
    }
    void Icon(int i,Transform box,float l,float b,float r,float t){
        var window=Rect("Art",box,new(l,b),new(r,t));
        var pic=Rect("Preview",window,Vector2.zero,Vector2.one).gameObject.AddComponent<RawImage>();
        if(i==23){
            // Cell 10 of the four-column gameplay atlas is the first aid kit.
            pic.texture=Resources.Load<Texture2D>("Coast/GearAtlas");
            pic.uvRect=new Rect(.5f,.25f,.25f,.25f);
        }else pic.texture=Resources.Load<Texture2D>(i>=21?"Survival/Icons/"+WinterBook.cargo[i-21]:"Frost/"+i);
        pic.raycastTarget=false;
        var fit=pic.gameObject.AddComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fit.aspectRatio=1;
    }
    public void Open(MainMenuController menu){owner=menu;book=WinterBook.Current;Draw(0);}
    void Draw(int next){
        if(pane){pane.gameObject.SetActive(false);Destroy(pane.gameObject);}
        pane=Box("Зимняя станция",transform,Vector2.zero,Vector2.one,InkBlue);pane.GetComponent<Image>().raycastTarget=true;
        tab=next;last=-1;
        Box("Ice",pane,new(0,.989f),Vector2.one,Mint,false);
        Icon(6,pane,.025f,.84f,.095f,.975f);
        Write("НОВОГОДНИЙ ВЫСТРЕЛ",.104f,.844f,.54f,.98f,33,Color.white).fontStyle=FontStyle.Bold;
        wallet=Write(Amount(book.snow),.55f,.855f,.805f,.968f,21,Mint,TextAnchor.MiddleRight);
        Tap("Winter close","НАЗАД",.832f,.866f,.137f,.084f,owner.ShowHome);
        for(int i=0;i<3;i++){int j=i;Tap("Tab"+i,new[]{"ЗАДАНИЯ","МАГАЗИН","РУЛЕТКА"}[i],.033f+i*.316f,.728f,.302f,.094f,()=>Draw(j),i==tab);}
        if(tab==0)Tasks();else if(tab==1)Shop();else Wheel();
    }
    void Tasks(){
        Write("Играй на побережье, забирай снежинки и открывай зимнее снаряжение.",.045f,.586f,.965f,.702f,20,Color.white);
        for(int i=0;i<3;i++){
            int q=i;int need=WinterBook.quotas[i];float y=.425f-i*.17f;
            Box("Goal",pane,new(.04f,y),new(.964f,y+.148f),Sea);
            Write(WinterBook.tasks[i],.065f,y+.043f,.46f,y+.136f,19,Color.white);
            Write(book.goals[i]+" / "+need,.478f,y+.04f,.56f,y+.14f,18,Mint);
            Box("Limit",pane,new(.067f,y+.029f),new(.545f,y+.038f),InkBlue);
            Box("Progress",pane,new(.067f,y+.029f),new(.067f+.478f*Mathf.Clamp01((float)book.goals[i]/need),y+.038f),Mint);
            Write("+"+Amount(WinterBook.pay[i]),.59f,y+.026f,.778f,y+.124f,17,Mint);
            bool ready=book.goals[i]>=need;
            Tap("Claim"+i,ready?"ЗАБРАТЬ":"В ПРОЦЕССЕ",.79f,y+.026f,.152f,.095f,()=>{if(book.Claim(q))Draw(0);},ready).interactable=ready;
        }
        Write("Задания повторяются. Призы для рюкзака выдаются при входе в игру, как только в нём будет место.",.05f,.012f,.97f,.075f,15,StatusIce);
    }
    static string Grade(int id)=>WinterBook.Cost(id)>=45?"РЕДКИЙ":WinterBook.Cost(id)>=25?"НЕОБЫЧНЫЙ":"ОБЫЧНЫЙ";
    void Shop(){
        for(int k=0;k<8 && offset+k<19;k++){
            int i=offset+k;float x=.034f+.144f*(k%4),y=.409f-.267f*(k/4);
            var card=Tap("Item"+i,"",x,y,.135f,.247f,()=>{selected=i;Draw(1);},selected==i);
            Icon(i,card.transform,.03f,.23f,.97f,.985f);
            Write(book.Worn(i)?"Надето":book.Has(i)?"Куплено":WinterBook.Cost(i)+"  •  "+(i<15?"Декор":"Костюм"),x,y,x+.135f,y+.058f,14,Color.white,TextAnchor.MiddleCenter);
        }
        Tap("Earlier","◀",.036f,.031f,.113f,.083f,()=>{offset-=8;selected=offset;Draw(1);}).interactable=offset>0;
        Write("КАТАЛОГ    "+(offset/8+1)+" / 3",.16f,.028f,.463f,.116f,16,Mint,TextAnchor.MiddleCenter);
        Tap("Later","▶",.483f,.031f,.113f,.083f,()=>{offset+=8;selected=offset;Draw(1);}).interactable=offset<16;
        int n=selected;
        Icon(n,pane,.633f,.368f,.94f,.686f);
        Write(Grade(n),.631f,.331f,.962f,.38f,13,Mint);
        Write(WinterBook.products[n],.631f,.246f,.962f,.332f,24,Color.white).fontStyle=FontStyle.Bold;
        Write(WinterBook.detail[n],.631f,.141f,.963f,.25f,16,StatusIce);
        bool has=book.Has(n);
        Tap("Winter buy",has?(book.Worn(n)?"СНЯТЬ":"НАДЕТЬ"):"КУПИТЬ   •   "+Amount(WinterBook.Cost(n)),.631f,.031f,.331f,.094f,()=>{
            if(has){book.Wear(n);owner.Avatar.GetComponentInChildren<PlayerOutfit>(true)?.Refresh();}
            else book.Buy(n);
            Draw(1);
        },true).interactable=has||book.snow>=WinterBook.Cost(n);
    }
    Color Tint(int i)=>WinterBook.chance[i]<=6?new Color(.31f,.18f,.43f):i<=1?new Color(.12f,.29f,.42f):Sea;
    void Wheel(){
        for(int i=0;i<10;i++){
            int column=i<5?i:9-i;
            float x=.036f+column*.188f,y=i<5?.495f:.277f;
            slots[i]=Box("Odds"+i,pane,new(x,y),new(x+.176f,y+.19f),Tint(i)).GetComponent<Image>();
            Icon(i<5?WinterBook.cosmetic[i]:i==5?6:i+15,slots[i].transform,.29f,.39f,.71f,.968f);
            Box("Rarity",slots[i].transform,new(.06f,.02f),new(.94f,.054f),i>=2 && i<=4?new Color(.84f,.55f,1):i==0||i==1?new Color(.38f,.76f,1):Mint,false);
            Write(WinterBook.chance[i]+"%",x+.008f,y+.108f,x+.065f,y+.18f,16,Mint);
            Write(WinterBook.prizes[i],x+.006f,y+.01f,x+.17f,y+.082f,17,Color.white,TextAnchor.MiddleCenter);
        }
        notice=Write("Повторная косметика даёт 5 снежинок.",.044f,.137f,.61f,.247f,20,Color.white);
        Write("Только за снежинки. Игровые предметы будут в рюкзаке.",.044f,.045f,.605f,.14f,15,StatusIce);
        Tap("Spin","ВРАЩАТЬ   •   10 СНЕЖИНОК",.635f,.076f,.331f,.14f,Spin,true).interactable=book.snow>=10;
    }
    void Spin(){
        if(Spinning || book.snow<10)return;
        int mask=book.owned;
        reward=book.Spin();if(reward<0)return;
        Spinning=true;start=Time.unscaledTime;
        repeat=reward<5 && mask==book.owned;
        wallet.text="•  •  •";notice.text="Выбор приза…";
    }
    bool repeat;
    int last=-1;
    void Update(){
        if(!Spinning)return;
        float t=Mathf.Clamp01((Time.unscaledTime-start)/3.2f);
        int step=Mathf.FloorToInt((30+reward+.93f)*(1-Mathf.Pow(1-t,2.4f)))%10;
        if(last!=step){
            for(int i=0;i<10;i++){
                slots[i].color=i==step?Red:Tint(i);
                slots[i].rectTransform.localScale=i==step?new Vector3(1.026f,1.07f,1):Vector3.one;
            }
            last=step;
            if(t>.55f)PlayClick();
        }
        if(t>=1){
            Spinning=false;notice.text=repeat?"Повтор • +5 снежинок":"Приз • "+WinterBook.prizes[reward];
            wallet.text=Amount(book.snow);
            pane.Find("Spin").GetComponent<Button>().interactable=book.snow>=10;
        }
    }
 }
}
