using UnityEngine;
using System.Collections.Generic;
namespace ProjectTest.Gameplay
{
    // Unique quest items are represented by one bit per source crystal. Keeping
    // both counts in player.json avoids duplication across backpack saves.
    public sealed class BreachCircuit:MonoBehaviour
    {
        public static readonly Vector3 Reactor=new(-857,29.73f,76.57f);
        public static readonly Vector3[] Stations={
            new(-730.055f,29.67f,66.70f),new(-782.485f,29.67f,29.505f),
            new(-853.895f,29.67f,-4.8f),new(-913.385f,29.67f,-43.765f)};
        public int Collected=>BitCount(state.crystalMask&15);
        public int Inserted=>state.installedCrystals;
        public bool Open=>Inserted==4;
        static int BitCount(int m){int n=0;while(m>0){n+=m&1;m>>=1;}return n;}
        readonly List<Transform> visuals=new();
        readonly BoxCollider[] sites=new BoxCollider[4];
        Collider gate;
        CoastPlayerState state;
        Transform player;
        CoastSession session;
        public void Bind(CoastSession owner,CoastPlayerState save,Transform actor){
            player=actor;session=owner;state=save;
            state.installedCrystals=Mathf.Clamp(Inserted,0,Collected);
            gate=transform.Find("Collision/P2_Breach_03 Gate COL").GetComponent<Collider>();
            for(int i=0;i<4;i++){
                var o=new GameObject("Crystal pickup "+i);o.transform.SetParent(transform,false);
                o.transform.position=Stations[i]+Vector3.up*.7f;
                var b=sites[i]=o.AddComponent<BoxCollider>();b.isTrigger=true;b.size=new Vector3(1.1f,1.65f,1.1f);
            }
            foreach(var r in GetComponentsInChildren<MeshRenderer>(true))Register(r.transform);
            Refresh();
        }
        internal void Register(Transform t){
            if(!t.name.StartsWith("P2_Breach_"))return;
            if(t.name.Contains("Crystal")||t.name.Contains("Socket")||t.name.Contains("Gate ")){
                visuals.Add(t);Apply(t);
            }
        }
        void Apply(Transform t){
            var n=t.name;
            if(!int.TryParse(n.Substring(10,2),out int id))return;
            if(id>=30 && id<=33)t.gameObject.SetActive((state.crystalMask&(1<<(id-30)))==0);
            if(id>=26 && id<=29)t.gameObject.SetActive(id-26<Inserted);
            if(id==3)t.localPosition=Vector3.up*(Open?8.42f:0);
        }
        public void Refresh(){
            gate.enabled=!Open;
            for(int i=0;i<4;i++)sites[i].enabled=(state.crystalMask&(1<<i))==0;
            visuals.RemoveAll(t=>!t);foreach(var t in visuals)Apply(t);
        }
        int Nearby()=>Nearby(player.position);
        int Nearby(Vector3 position){
            Vector3 eye=position+Vector3.up*1.12f;
            for(int i=0;i<sites.Length;i++){
                var b=sites[i];if(!b.enabled || (b.transform.position-eye).sqrMagnitude>7.84f)continue;
                if(!Physics.Linecast(eye,b.transform.position,CoastRules.FloorMask,QueryTriggerInteraction.Ignore))return i;
            }
            return !Open && (Reactor-position).sqrMagnitude<15.21f?4:-1;
        }
        internal string Prompt(){
            int id=Nearby();
            return id<0?null:id!=4?$"Взять кристалл   {Collected}/4":
                Collected>Inserted?$"Вставить кристалл   {Inserted}/4":$"Найди кристаллы аэродрома   {Collected}/4";
        }
        public bool Use(){
            int id=Nearby();if(id<0)return false;
            if(SharedCoast.Visiting)return SharedCoast.Request(new CoastRequest{op="crystal",index=id});
            return Insert(id);
        }
        internal bool VisitCrystal(int id,Vector3 position){
            if(id<0 || id!=Nearby(position))return false;
            return Insert(id);
        }
        bool Insert(int id){
            if(id<4)state.crystalMask|=1<<id;
            else if(Inserted<Collected)state.installedCrystals++;
            else {GameplayHud.ShowToast("Нужны кристаллы у ангаров аэродрома");return true;}
            Refresh();session.Save();
            GameplayHud.ShowToast(Open?"Отсек открыт  •  Скорпион":id<4?$"Кристаллы  {Collected}/4":$"Реактор  {Inserted}/4");
            return true;
        }
    }
}
