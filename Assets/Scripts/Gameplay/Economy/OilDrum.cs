using UnityEngine;

namespace ProjectTest.Gameplay
{
    public sealed class OilDrum:MonoBehaviour
    {
        RoadEconomy owner;
        int kind, index;
        public float HP{get;private set;}
        internal float Maximum=>kind==1?35:25;
        internal string Item=>kind==2?"oil":"scrap";
        internal static int Quantity(int type)=>type==2?Random.Range(5,21):type==1?50:10;
        internal void Place(RoadEconomy economy,int id,int type){
            owner=economy;index=id;kind=type;
            HP=owner.Durability(index,Maximum);
            var col=gameObject.AddComponent<CapsuleCollider>();
            col.height=.955f;col.radius=.322f;col.center=Vector3.up*.4775f;
            gameObject.layer=0;
        }
        internal void SyncHitPoints(float hp){
            HP=hp;
            if(HP<=0)gameObject.SetActive(false);
        }
        public void Hit(float amount){
            if(!owner || !isActiveAndEnabled || HP<=0 || !float.IsFinite(amount) || amount<=0)return;
            if(SharedCoast.Visiting){SharedCoast.EnemyHit("drum",index,transform.position+Vector3.up*.5f);return;}
            HP=Mathf.Max(0,HP-amount);
            GameplayEffects.Chips(transform.position+Vector3.up*.74f,Vector3.up,true);
            owner.Damage(index,HP);
            if(HP>0){
                GameplayHud.ShowToast("Бочка   "+Mathf.CeilToInt(HP)+" / "+Maximum);
                return;
            }
            // Disable collision before awarding the contents; later pellets cannot roll again.
            gameObject.SetActive(false);
            owner.Collect(Item,Quantity(kind),transform.position);
        }
    }
}
