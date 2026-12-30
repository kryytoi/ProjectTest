using UnityEngine;

namespace ProjectTest.Gameplay
{
    public static class SurvivalWorld
    {
        public static void Build(Transform parent, Vector3 spawn, Terrain terrain)
        {
            var root=new GameObject("Лагерь снабжения и комнаты добычи"); root.transform.SetParent(parent,false);
            Vector3 Ground(Vector3 point) { point.y=terrain!=null ? terrain.SampleHeight(point)+terrain.transform.position.y : spawn.y; return point; }
            Vector3 camp=Ground(spawn+new Vector3(0,0,10));
            Material crate=ItemModelFactory.Material("supply crates",new Color(.22f,.28f,.23f));
            CreateCrate(root.transform,camp+new Vector3(-2,0,0),LootRoom.Field,crate);
            CreateCrate(root.transform,Ground(spawn+new Vector3(7,0,16)),LootRoom.Field,crate);
            string[] supplies={"ammo9","ammo556","ammo12","iron_chest","leather_helmet","leather_legs"};
            for(int i=0;i<supplies.Length;i++) WorldPickup.Spawn(supplies[i],i<3 ? 60 : 1,Ground(camp+new Vector3(-3+i*1.3f,0,-2))+Vector3.up*.25f);
            Sign(root.transform,Ground(camp+new Vector3(0,0,3)),"ЛАГЕРЬ СНАБЖЕНИЯ\nПатроны • броня • оружие",new Color(.75f,.81f,.7f));
            Room(root.transform,Ground(spawn+new Vector3(-22,0,18)),LootRoom.Yellow);
            Room(root.transform,Ground(spawn+new Vector3(22,0,24)),LootRoom.Red);
            // Two practice targets make firing and armour protection observable in a local game.
            for(int i=0;i<2;i++)
            {
                Vector3 point=Ground(spawn+new Vector3(7+i*3,0,8));
                var target=new GameObject("Тренировочная мишень"); target.transform.SetParent(root.transform,false); target.transform.position=point;
                var face=ItemModelFactory.Part(target.transform,"Target plate",PrimitiveType.Cube,Vector3.up*1.25f,new Vector3(.65f,1.0f,.14f),ItemModelFactory.Material("target",new Color(.67f,.33f,.2f)));
                var hit=face.gameObject.AddComponent<BoxCollider>(); hit.size=Vector3.one;
                ItemModelFactory.Part(target.transform,"Stand",PrimitiveType.Cube,Vector3.up*.5f,new Vector3(.06f,1,.06f),crate);
                target.AddComponent<PracticeTarget>();
                Sign(root.transform,point+new Vector3(0,0,.18f),"МИШЕНЬ",Color.white,.55f);
            }
        }
        private static void Room(Transform parent,Vector3 point,LootRoom room)
        {
            var root=new GameObject(room==LootRoom.Yellow ? "Жёлтая комната" : "Красная комната"); root.transform.SetParent(parent,false); root.transform.position=point;
            Color color=room==LootRoom.Yellow ? new Color(.65f,.50f,.16f) : new Color(.52f,.16f,.15f);
            Material wall=ItemModelFactory.Material("room "+room,color), metal=ItemModelFactory.Material("room frame",new Color(.18f,.20f,.19f));
            void Panel(string name,Vector3 p,Vector3 scale,Material mat)
            {
                Transform part=ItemModelFactory.Part(root.transform,name,PrimitiveType.Cube,p,scale,mat);
                part.gameObject.AddComponent<BoxCollider>();
            }
            Panel("Floor",new Vector3(0,.06f,0),new Vector3(5,.12f,5),metal);
            Panel("Rear wall",new Vector3(0,1.4f,2.45f),new Vector3(5,2.7f,.14f),wall);
            foreach(float x in new[]{-2.45f,2.45f}) Panel("Side wall",new Vector3(x,1.4f,0),new Vector3(.14f,2.7f,5),wall);
            foreach(float x in new[]{-1.72f,1.72f}) Panel("Entrance wall",new Vector3(x,1.4f,-2.45f),new Vector3(1.55f,2.7f,.14f),wall);
            Panel("Lintel",new Vector3(0,2.5f,-2.45f),new Vector3(2,.5f,.14f),wall);
            Panel("Roof",new Vector3(0,2.85f,0),new Vector3(5.15f,.15f,5.15f),metal);
            CreateCrate(root.transform,point+new Vector3(0,.14f,.6f),room,metal);
            Sign(root.transform,point+new Vector3(0,0,-2.6f),(room==LootRoom.Yellow ? "ЖЁЛТАЯ КОМНАТА" : "КРАСНАЯ КОМНАТА")+"\nФиолетовое оружие • шанс красного",room==LootRoom.Yellow ? new Color(1,.84f,.3f) : new Color(1,.45f,.4f),2.0f);
        }
        private static void CreateCrate(Transform parent,Vector3 point,LootRoom room,Material material)
        {
            var root=new GameObject("Ящик / "+room); root.transform.SetParent(parent,false); root.transform.position=point;
            ItemModelFactory.Part(root.transform,"Crate",PrimitiveType.Cube,new Vector3(0,.38f,0),new Vector3(1.2f,.7f,.72f),material);
            ItemModelFactory.Part(root.transform,"Lid",PrimitiveType.Cube,new Vector3(0,.78f,0),new Vector3(1.24f,.1f,.76f),material);
            foreach(float x in new[]{-.38f,.38f}) ItemModelFactory.Part(root.transform,"Band",PrimitiveType.Cube,new Vector3(x,.4f,0),new Vector3(.035f,.78f,.76f),ItemModelFactory.Material("crate bands",new Color(.62f,.62f,.51f),.7f));
            var collider=root.AddComponent<BoxCollider>(); collider.center=Vector3.up*.4f; collider.size=new Vector3(1.2f,.8f,.75f);
            root.AddComponent<LootContainer>().Room=room;
        }
        private static void Sign(Transform parent,Vector3 point,string text,Color color,float height=2.2f)
        {
            var go=new GameObject(text.Split('\n')[0]); go.transform.SetParent(parent,false); go.transform.position=point+Vector3.up*height;
            go.transform.rotation=Quaternion.identity;
            var label=go.AddComponent<TextMesh>(); label.text=text; label.fontSize=48; label.characterSize=.028f;
            label.anchor=TextAnchor.MiddleCenter; label.alignment=TextAlignment.Center; label.color=color;
        }
    }
    public sealed class PracticeTarget : MonoBehaviour
    {
        public float Health { get; private set; } = 250;
        public void Hit(float damage)
        {
            Health=Mathf.Max(0,Health-damage); GameplayHud.ShowToast("Мишень: −"+Mathf.RoundToInt(damage)+" / осталось "+Mathf.RoundToInt(Health));
            if(Health<=0) { Health=250; GameplayHud.ShowToast("Мишень поражена. Новая цель: 250 HP."); }
        }
    }
}
