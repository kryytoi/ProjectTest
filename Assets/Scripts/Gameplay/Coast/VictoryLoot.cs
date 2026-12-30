using System;
using System.Collections.Generic;
using ProjectTest.Menu;
using UnityEngine;
namespace ProjectTest.Gameplay {
 [Serializable] public sealed class VictoryCache {
    public string uid;
    public Vector3 point;
    public bool kane;
    public List<InventoryEntry> contents=new();
    public string Title=>kane?"Кейн • зелёный ящик":"Скорпион • красный ящик";
 }
 public sealed class VictoryLoot:MonoBehaviour {
    CoastPlayerState state;
    CoastSession session;
    readonly List<Material> mats=new();
    public void Bind(CoastPlayerState s,CoastSession root){
        state=s;session=root;state.prizes??=new();
        foreach(var c in state.prizes)if(c?.contents!=null && c.contents.Count>0)Show(c);
        KanePort.Defeated+=Kane;
    }
    void Kane(Vector3 p)=>Drop(p,true);
    public void Drop(Vector3 p,bool kane){
        var c=new VictoryCache{point=p,kane=kane};
        void Put(string id,int n=1){if(!InventorySlots.TryAdd(c.contents,12,id,n))throw new InvalidOperationException(id);}
        Put("ember",kane?20:50);
        foreach(var part in new[]{"_helmet","_chest","_legs"})Put((kane?"steel":"assault")+part);
        Put(kane?"saiga12":"barret");Put(kane?"aug":"arx");
        Put("ammo556",90);Put("ammo12",12);Put("medkit",2);
        state.prizes.Add(c);Show(c);SharedCoast.DirtyDrops();WinterBook.Progress(2);session.Save();GameplayHud.ShowToast(c.Title);
    }
    public static void Open(LootContainer crate){
        var c=crate.reward;
        if(SharedCoast.Visiting){SharedCoast.Request(new CoastRequest{op="open",id="v"+c.uid});return;}
        var owner=crate.GetComponentInParent<VictoryLoot>();
        if(!owner || !owner.state.prizes.Contains(c) || c.contents.Count==0)return;
        var player=UnityEngine.Object.FindAnyObjectByType<PlayerInventory>();
        bool Valid()=>crate && player && (player.transform.position-crate.transform.position).sqrMagnitude<12 && owner && owner.state.prizes.Contains(c);
        void Commit(){
            if(c.contents.Count==0 && owner.state.prizes.Remove(c)){
                crate.gameObject.SetActive(false);Destroy(crate.gameObject);
            }
            owner.session.Save();SharedCoast.DirtyDrops();
        }
        GameplayHud.OpenContainer(c.Title,c.contents,12,Commit,_=>false,Valid);
    }
    internal void Sync(List<VictoryCache> caches)
    {
        foreach(var c in caches)
            if(!state.prizes.Exists(old=>old.uid==c.uid))Show(c);
        foreach(var crate in GetComponentsInChildren<LootContainer>()){
            var old=crate.reward;
            var fresh=caches.Find(e=>e.uid==old.uid);
            if(fresh==null){crate.gameObject.SetActive(false);Destroy(crate.gameObject);}
            else crate.reward=fresh;
        }
        state.prizes=caches;
    }
    internal LinkChest NetworkChest(string uid)
    {
        var c=state.prizes.Find(x=>x.uid==uid);
        if(c==null || c.contents.Count==0)return null;
        return new LinkChest{id="v"+uid,title=c.Title,point=c.point,contents=c.contents,capacity=12,mode=2,commit=()=>{
            if(c.contents.Count==0){
                state.prizes.Remove(c);
                foreach(var crate in GetComponentsInChildren<LootContainer>())if(crate.reward==c){
                    crate.gameObject.SetActive(false);Destroy(crate.gameObject);
                }
            }
            SharedCoast.DirtyDrops();session.Save();
        }};
    }
    void Show(VictoryCache c){
        if(string.IsNullOrEmpty(c.uid))c.uid=Guid.NewGuid().ToString("N");
        var go=new GameObject(c.Title);
        go.transform.SetParent(transform,false);
        go.transform.position=c.point+Vector3.up*.29f;
        go.AddComponent<LootContainer>().reward=c;
        go.AddComponent<BoxCollider>().size=new Vector3(.94f,.57f,.62f);
        if(mats.Count==0){
            mats.Add(MenuGeometry.Material("Enamel",new Color(.72f,.06f,.055f),.27f));
            mats.Add(MenuGeometry.Material("Rescue",new Color(.06f,.58f,.26f),.23f));
            mats.Add(MenuGeometry.Material("Gunmetal",new Color(.11f,.13f,.16f),.68f));
            mats.Add(MenuGeometry.Material("Latch",new Color(.87f,.73f,.48f),.64f));
        }
        int tone=c.kane?1:0;
        void Part(string n,float x,float y,float z,float w,float h,float d,int m){
            MenuGeometry.Part(go.transform,n,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(w,h,d),mats[m]);
        }
        Part("Shell",0,-.07f,0,.92f,.4f,.58f,tone);Part("Seal",0,.14f,0,.92f,.035f,.58f,2);
        Part("Lid",0,.22f,0,.94f,.13f,.59f,tone);
        foreach(int s in new[]{-1,1}){
            Part("Band",s*.32f,0,0,.062f,.58f,.62f,2);
            Part("Grip",s*.477f,.04f,0,.039f,.069f,.26f,2);
            foreach(int k in new[]{-1,1})Part("Clasp",s*.32f,.11f,k*.321f,.073f,.14f,.02f,3);
        }
        for(int i=-2;i<=2;i++)Part("Rib",i*.102f,.29f,0,.044f,.017f,.48f,tone);
    }
    void OnDestroy(){KanePort.Defeated-=Kane;foreach(var m in mats)Destroy(m);}
 }
}
