using UnityEngine;
using ProjectTest.Menu;
namespace ProjectTest.Gameplay{
 public sealed class WinterDelivery:MonoBehaviour{
    PlayerInventory bag;float next;
    public void Bind(PlayerInventory inventory){bag=inventory;next=Time.time+.5f;}
    void Update(){
        if(!bag || Time.time<next)return;
        next=Time.time+4;
        var d=WinterBook.Current;
        for(int i=0;i<4;i++)if(d.mail[i]>0){
            if(bag.TryWinterPrize(d.mail[4]+1,WinterBook.cargo[i],i==3?30:1)){
                d.mail[4]++;d.mail[i]--;d.Save();
                GameplayHud.ShowToast("Новогодний выстрел • "+WinterBook.prizes[i+6]);
            }else next=Time.time+12;
            return;
        }
        enabled=false;
    }
 }
}
