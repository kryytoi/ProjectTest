using UnityEngine;

namespace ProjectTest.Gameplay
{
    public sealed class WorldPickup : MonoBehaviour
    {
        public string ItemId;
        public int Quantity = 1;
        public int Loaded;
        private bool collected;
        private CoastDrop saved;
        internal string NetworkId=>saved?.uid;
        internal void Retire(){collected=true;gameObject.SetActive(false);Destroy(gameObject);}
        public string Prompt => ItemCatalog.Get(ItemId).Name + (Quantity>1 ? " ×"+Quantity : "");
        public static WorldPickup Spawn(string id, int quantity, Vector3 position, int loaded=0, CoastDrop existing=null)
        {
            if (quantity <= 0 || ItemCatalog.Get(id) == null) return null;
            var root=new GameObject("Добыча / "+ItemCatalog.Get(id).Name);
            root.transform.position=position; var pickup=root.AddComponent<WorldPickup>();
            pickup.ItemId=id; pickup.Quantity=quantity; pickup.Loaded=loaded;
            pickup.saved=existing??new CoastDrop{id=id,quantity=quantity,loaded=loaded,point=position};
            if(string.IsNullOrEmpty(pickup.saved.uid))pickup.saved.uid=System.Guid.NewGuid().ToString("N");
            if(existing==null && CoastSession.Active)CoastSession.Active.Track(pickup.saved,true);
            GameObject model=ItemModelFactory.Build(id,root.transform);
            model.transform.localPosition = Vector3.up * .08f;
            if(ItemCatalog.Get(id).Kind==ItemKind.Ammo) model.transform.localScale=Vector3.one*2.2f;
            var collider=root.AddComponent<SphereCollider>(); collider.radius=.55f; collider.isTrigger=true;
            var glow=new GameObject("Rarity beacon").AddComponent<LineRenderer>(); glow.transform.SetParent(root.transform,false);
            glow.positionCount=2; glow.useWorldSpace=false; glow.SetPosition(0,Vector3.zero); glow.SetPosition(1,Vector3.up*.6f);
            glow.startWidth=.018f; glow.endWidth=.002f;
            glow.sharedMaterial=ItemModelFactory.Material("beacon "+ItemCatalog.Get(id).Rarity,ItemCatalog.Get(id).Color);
            return pickup;
        }
        public bool Take(PlayerInventory inventory)
        {
            if (collected || inventory == null) return false;
            if(SharedCoast.Visiting)return SharedCoast.Request(new CoastRequest{op="take",id=NetworkId});
            collected = true;
            if(!inventory.TryAdd(ItemId,Quantity,Loaded))
            {
                collected = false;
                GameplayHud.ShowToast("Рюкзак полон. Освободи ячейку.");
                return false;
            }
            gameObject.SetActive(false);
            if(CoastSession.Active)CoastSession.Active.Track(saved,false);
            if(inventory.gameObject.activeInHierarchy)GameplayHud.ShowToast("+"+Quantity+" "+ItemCatalog.Get(ItemId).Name);
            Destroy(gameObject); return true;
        }
    }
}
