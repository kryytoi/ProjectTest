using ProjectTest.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectTest.Gameplay
{
    public sealed partial class GameplayHud
    {
        private static readonly Color FieldAccent = new Color32(144,226,206,255);
        private static readonly Color Shortage = new Color32(247,151,120,255);

        private static readonly string[] Pages = { "Снаряжение", "Броня Т1–2", "Броня Т3–4","Поход", "Оружие I", "Оружие II" };
        private static Blueprint[] Recipes => Workshop.All;
        private static readonly int[] StartAt = {0,6,12,18,24,30};
        private Text workshopStatus;
        private float clickAfter;
        public void OpenWorkshop()
        {
            chosen=StartAt[4];
            OpenCrafting();
        }

        private sealed class RecipeCard
        {
            public Button select;
            public Image icon, border;
            public Text title, stock;
        }
        private sealed class DetailView
        {
            public Text title, description, status;
            public Text[] costs=new Text[2], totals=new Text[2];
            public Image[] icons=new Image[2];
            public Button submit;
        }
        private bool crafting;
        private int chosen;
        private RecipeCard[] craftCards;
        private Button[] craftTabs;
        private DetailView craftDetail;

        private void OpenCrafting()
        {
            if(activeDrag.HasValue || contents!=null)return;
            string previous=selected;
            BeginModal(Workshop.Near(inventory)?"ГЛАВНЫЙ ВЕРСТАК":"КРАФТ",false);
            clickAfter=0;
            if(modal.Find("Title") is RectTransform heading)heading.anchorMax=new Vector2(.28f,.96f);
            workshopStatus=Fit(Label(modal,"Research level","",16,.292f,.866f,.51f,.967f,FieldAccent,TextAnchor.MiddleCenter),10);
            Button(modal,"Build plans","СТРОЙКА",.518f,.864f,.655f,.967f,()=>{
                if(ConstructionSystem.Instance)ConstructionSystem.Instance.ToggleMenu();
            });
            modal.name="Craft panel";
            crafting=true;
            Button(modal,"Backpack","В РЮКЗАК",.665f,.864f,.846f,.967f,()=>{
                OpenInventory();
                if(previous!=null && inventory.Find(previous)!=null){selected=previous; RenderInventory();}
            });
            craftTabs=new Button[Pages.Length];
            for(int i=0;i<Pages.Length;i++)
            {
                int tab=i;
                float x=.026f+i*.103f;
                craftTabs[i]=Button(modal,"Recipe page "+i,Pages[i],x,.736f,x+.098f,.824f,()=>{
                    chosen=StartAt[tab]; RenderRecipes();
                });
            }
            craftCards=new RecipeCard[6];
            for(int i=0;i<6;i++)
            {
                int index=i;
                float x=.026f+i%3*.205f, y=.412f-i/3*.322f;
                var select=Button(modal,"Recipe","",x,y,x+.194f,y+.299f,()=>{
                    chosen=StartAt[RecipePage()]+index; RenderRecipes();
                });
                var cell=select.transform;
                craftCards[i]=new RecipeCard{
                    select=select, icon=Icon(cell,"axe",.1f,.39f,.9f,.94f),
                    border=cell.Find("Border").GetComponent<Image>(),
                    title=Fit(Label(cell,"Item","",18,.04f,.20f,.96f,.39f,TextColor,TextAnchor.MiddleCenter),11),
                    stock=Fit(Label(cell,"Stock","",14,.04f,.025f,.96f,.19f,FieldAccent,TextAnchor.MiddleCenter),10)
                };
            }
            var side=MenuUI.OutlineBox("Recipe detail",modal,new Vector2(.656f,.09f),new Vector2(.972f,.824f),Panel);
            var d=craftDetail=new DetailView();
            d.title=Fit(Label(side,"Output","",24,.06f,.845f,.94f,.964f),14);
            d.title.fontStyle=FontStyle.Bold;
            d.description=Fit(Label(side,"Purpose","",16,.06f,.67f,.94f,.84f,MenuUI.Muted),11);
            Fit(Label(side,"Requirements","МАТЕРИАЛЫ",14,.06f,.57f,.94f,.66f,FieldAccent),10);
            for(int i=0;i<2;i++){
                float y=.428f-i*.137f;
                var row=Box("Ingredient "+i,side,.05f,y,.95f,y+.122f,Card);
                d.icons[i]=Icon(row,"wood",.012f,.08f,.155f,.92f);
                d.costs[i]=Fit(Label(row,"Resource","",16,.176f,0,.68f,1),10);
                d.totals[i]=Fit(Label(row,"Have / need","",17,.69f,0,.963f,1,FieldAccent,TextAnchor.MiddleRight),10);
            }
            d.status=Fit(Label(side,"Availability","",15,.056f,.187f,.95f,.278f),10);
            d.submit=Button(side,"Craft one","СОЗДАТЬ",.05f,.045f,.95f,.17f,CraftOne,true);
            RenderRecipes();
        }

        private int RecipePage(){
            for(int j=StartAt.Length-1;j>=0;j--)if(chosen>=StartAt[j])return j;
            return 0;
        }
        private void RenderRecipes()
        {
            if(!crafting || craftDetail==null)return;
            int tab=RecipePage();
            int limit=tab+1<StartAt.Length?StartAt[tab+1]:Recipes.Length;
            int level=inventory.WorkshopLevel;
            int scrap=inventory.Count("scrap");
            bool near=Workshop.Near(inventory);
            workshopStatus.text=$"Ур. {level} / 3    •    Скрап  {scrap}";

            for(int i=0;i<craftTabs.Length;i++){
                craftTabs[i].image.color=i==tab?FieldAccent:Card;
                craftTabs[i].GetComponentInChildren<Text>().color=i==tab?Panel:TextColor;
            }
            for(int i=0;i<craftCards.Length;i++)
            {
                var card=craftCards[i];
                card.select.gameObject.SetActive(StartAt[tab]+i<limit);
                if(StartAt[tab]+i>=limit)continue;
                var r=Recipes[StartAt[tab]+i];
                var def=ItemCatalog.Get(r.id);
                int available=inventory.Count(r.first)/r.amount;
                if(r.extra>0)available=Mathf.Min(available,inventory.Count(r.second)/r.extra);
                card.select.name="Recipe "+r.id;
                card.select.image.color=chosen-StartAt[tab]==i?new Color(.115f,.214f,.20f):Card;
                card.border.color=chosen-StartAt[tab]==i?FieldAccent:MenuUI.Border;
                card.title.text=def.ArmorTier>0?$"Т{def.ArmorTier}  {def.Name}":def.Name;
                card.icon.sprite=SpriteFor(r.id);
                card.icon.enabled=card.icon.sprite!=null;
                if(!inventory.Knows(r)){
                    card.stock.color=level>=r.level?Shortage:MenuUI.Muted;
                    card.stock.text=$"Ур. {r.level}  •  {r.price} скрапа";
                    continue;
                }
                card.stock.text=available>0?"Материалов на "+available:"Нет материалов";
                card.stock.color=available>0?FieldAccent:MenuUI.Muted;
            }
            var recipe=Recipes[chosen];
            var item=ItemCatalog.Get(recipe.id);
            var d=craftDetail;
            d.title.text=item.Name+(recipe.count>1?"  × "+recipe.count:"");
            d.description.text=item.Description;
            for(int i=0;i<2;i++){
                int cost=i==0?recipe.amount:recipe.extra;
                d.icons[i].transform.parent.gameObject.SetActive(cost>0);
                if(cost==0)continue;
                string id=i==0?recipe.first:recipe.second;
                int have=inventory.Count(id);
                d.icons[i].sprite=SpriteFor(id);
                d.icons[i].enabled=d.icons[i].sprite!=null;
                d.icons[i].color=Color.white;
                d.costs[i].text=ItemCatalog.Get(id).Name;
                d.totals[i].text=have+" / "+cost;
                d.totals[i].color=have>=cost?FieldAccent:Shortage;
            }
            var caption=d.submit.GetComponentInChildren<Text>();
            if(!inventory.Knows(recipe)){
                bool unlocked=level>=recipe.level;
                d.submit.interactable=near && unlocked && scrap>=recipe.price;
                d.submit.image.color=Card;
                caption.text="ИЗУЧИТЬ  •  "+recipe.price+" скрапа";
                caption.color=FieldAccent;
                d.status.text=!unlocked?"Сначала изучи чертёж ур. "+(recipe.level-1):!near?"Нужен главный верстак  •  Стройка":scrap<recipe.price?"Не хватает скрапа":"Чертёж доступен";
                d.status.color=d.submit.interactable?FieldAccent:Shortage;
                d.description.text="Ур. "+recipe.level+"   "+item.Description;
                return;
            }
            caption.text="СОЗДАТЬ";
            caption.color=Panel;
            d.submit.image.color=FieldAccent;
            bool enough=recipe.Cost.Available(inventory);
            bool ready=enough && inventory.CanMake(recipe);
            d.submit.interactable=ready;
            d.status.text=ready?"В рюкзаке  ×"+inventory.Count(recipe.id):enough?"Освободи ячейку в рюкзаке":"Не хватает материалов";
            d.status.color=ready?FieldAccent:Shortage;
        }

        private void CraftOne()
        {
            if(!crafting || !IsValid() || Time.unscaledTime<clickAfter)return;
            var r=Recipes[chosen];
            bool studying=!inventory.Knows(r);
            if(studying?inventory.Study(chosen):inventory.Make(chosen)){
                clickAfter=Time.unscaledTime+(studying?.5f:.14f);
                ShowToast((studying?"Чертёж изучен • ":"Создано • ")+ItemCatalog.Get(r.id).Name);
            }
            RenderRecipes();
        }
    }
}
