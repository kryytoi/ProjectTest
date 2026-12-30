using UnityEngine;
namespace ProjectTest.Gameplay
{
    public sealed class CoastSession : MonoBehaviour
    {
        PlayerInventory bag;
        CoastPlayerState state;
        CoastResources resources;
        CoastLootSystem loot;
        ConstructionSystem builds;
        float nextSave;
        internal static CoastSession Active {get; private set;}
        internal void Track(CoastDrop drop,bool add)
        {
            if(add)state.drops.Add(drop);
            else state.drops.Remove(drop);
            SharedCoast.DirtyDrops();
        }
        public void LoadGround(PlayerInventory inventory)
        {
            state=CoastRules.Read<CoastPlayerState>("player.json");
            var world=gameObject.AddComponent<CoastWorld>();
            state.port??=new KaneState();
            gameObject.AddComponent<KanePort>().Prepare(state);
            world.Bind(inventory.transform,state.position);
            resources=GetComponent<CoastResources>();
            state.position=inventory.transform.position;
        }
        public void Bind(PlayerInventory inventory,PlayerCombat combat,ConstructionSystem construction)
        {
            Active=this;
            state.drops??=new System.Collections.Generic.List<CoastDrop>();
            foreach(var drop in state.drops)
                if(drop!=null)WorldPickup.Spawn(drop.id,drop.quantity,drop.point,drop.loaded,drop);
            loot=gameObject.AddComponent<CoastLootSystem>();
            if(!SharedCoast.Visiting)loot.Bind(inventory);
            combat.Connect(resources,loot);
            var vitals=gameObject.AddComponent<CoastVitals>();vitals.Bind(inventory,state);
            var encounter=new GameObject("Scorpion encounter");encounter.transform.SetParent(transform,false);
            var boss=encounter.AddComponent<CoastGuardian>();boss.Bind(inventory,vitals);
            var circuit=gameObject.AddComponent<BreachCircuit>();
            circuit.Bind(this,state,inventory.transform);combat.circuit=circuit;
            inventory.gameObject.AddComponent<PlayerFoley>();
            CoastWildlife.Voice=CoastAudio.Call;CoastWildlife.Hoof=CoastAudio.Hoof;
            gameObject.AddComponent<CoastWildlife>().Bind(inventory.transform,vitals);
            combat.rider=inventory.gameObject.AddComponent<HorseRider>();
            gameObject.AddComponent<CoastInteriors>().Bind(inventory.transform);
            gameObject.AddComponent<CoastFront>().Bind(inventory,vitals,boss);
            bag=inventory;builds=construction;
            if(!SharedCoast.Visiting)inventory.gameObject.AddComponent<RoadEconomy>().Bind(inventory);
            gameObject.AddComponent<VictoryLoot>().Bind(state,this);
            GetComponent<KanePort>().Bind(inventory,vitals);
            if(!ProjectTest.Menu.LanRoom.IsGuest)inventory.gameObject.AddComponent<WinterDelivery>().Bind(inventory);
            if(ProjectTest.Menu.LanRoom.Active)gameObject.AddComponent<SharedCoast>().Bind(inventory,state,construction,resources,loot,vitals,combat);
            nextSave=Time.unscaledTime+20;
            GameplayHud.ShowToast("Мирской   •   Топор для дерева, кирка для руды");
        }
        void Update()
        {
            if(!bag)return;
            if(bag.transform.position.y < -5f) CoastWorld.Instance.Teleport(CoastWorld.Spawn);
            state.position=bag.transform.position;
            if(Time.unscaledTime>=nextSave)Save();
        }
        public void Save()
        {
            if(ProjectTest.Menu.LanRoom.IsGuest){nextSave=Time.unscaledTime+20;return;}
            if(state==null || !resources || !loot)return;
            if(bag){state.position=RoadEconomy.SafePosition(bag);bag.Save();}
            if(bag && bag.TryGetComponent<HorseRider>(out var rider) && rider.Riding && rider.Landing(out var p))state.position=p;
            GetComponent<CoastWildlife>()?.Save();
            resources.SaveWorld();
            loot.SaveWorld();
            if(builds)builds.SaveWorld();
            CoastRules.Write("player.json",state);
            PlayerPrefs.Save();
            nextSave=Time.unscaledTime+20;
        }
        void OnDestroy()=>FieldKit.Release();
        void OnApplicationPause(bool paused){if(paused)Save();}
        void OnApplicationQuit()=>Save();
        void OnDisable()
        {
            if(Active==this) Active=null;
            if(bag)Save();else if(state!=null && resources) CoastRules.Write("player.json",state);
        }
    }
}

