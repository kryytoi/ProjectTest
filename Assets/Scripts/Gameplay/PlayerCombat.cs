using System.Collections;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ProjectTest.Gameplay
{
    public sealed class PlayerCombat : MonoBehaviour
    {
        internal BreachCircuit circuit;
        internal HorseRider rider;
        bool Mounted=>RoadEconomy.Driving || (rider && rider.Riding);
        public void BeginDeath(){
            StopAllCoroutines();
            reload=null;reloadEnd=0;TriggerHeld=false;
            if(Aiming)sight.Lower();
            InteractionPrompt=null;targetNode=null;
            view.DeathPose(true);
            motor.BeginDeath();
        }
        public void FinishRespawn(){
            motor.FinishRespawn();
            view.DeathPose(false);
            nextAttack=scanAt=0;
        }
        bool horseAction;
        private PlayerInventory inventory;
        private PlayerEquipmentView view;
        private MobilePlayerController motor;
        private TreeHarvestSystem trees;
        private Camera camera;
        private float nextAttack, reloadEnd;
        private Coroutine reload;
        public bool TriggerHeld;
        internal Vector2 AimPixel => camera ? camera.pixelRect.center : new Vector2(Screen.width*.5f,Screen.height*.5f);
        internal Ray AimRay
        {
            get
            {
                // Invert the projection in camera space before adding world coordinates.
                // A short ADS near plane loses precision when subtracting two points 1 km from zero.
                var local = camera.projectionMatrix.inverse.MultiplyPoint(new Vector3(0,0,-1));
                var direction = camera.cameraToWorldMatrix.MultiplyVector(local).normalized;
                return new Ray(camera.transform.position+direction*camera.nearClipPlane,direction);
            }
        }
        WeaponSight sight;
        public bool Aiming => sight && sight.Active;
        public void ToggleAim()
        {
            if (Aiming) { sight.Lower(); return; }
            if (motor.IsDying || Mounted || !sight || Reloading || MobilePlayerController.UIBlocked || Time.timeScale<=0 ||
                inventory.Equipped?.Definition.Kind!=ItemKind.Weapon ||
                ConstructionSystem.Instance && ConstructionSystem.Instance.IsPlacing) return;
            sight.Raise(inventory.Equipped);
        }
        public bool Reloading => reload!=null;
        public float ReloadRemaining => Reloading ? Mathf.Max(0,reloadEnd-Time.time) : 0;
        public string InteractionPrompt { get; private set; }
        internal enum TargetKind { Pickup, Container, Structure, Resource }
        internal TargetKind InteractionKind { get; private set; }
        private WorldPickup nearbyPickup;
        private LootContainer nearbyCrate;
        private int treeIndex=-1;
        private Vector3 treePosition;
        private readonly Collider[] candidates=new Collider[48];
        private readonly RaycastHit[] rayHits=new RaycastHit[48];
        private CoastResources resources;
        private CoastResources.Node targetNode;
        private CoastLootSystem loot;
        private float scanAt;
        public string NodeLabel => targetNode==null || targetNode.item=="wood" ? "ДЕРЕВО" : ItemCatalog.Get(targetNode.item).Name;
        public float TreeHealth => targetNode!=null && targetNode.view ? resources.Health(targetNode)/(float)targetNode.maxHp :
            treeIndex>=0 ? trees.Fraction(treeIndex) : -1;
        public void Connect(CoastResources nodes,CoastLootSystem boxes) {resources=nodes;loot=boxes;}
        public void Bind(PlayerInventory bag,PlayerEquipmentView equipment,TreeHarvestSystem treeSystem)
        {
            inventory=bag; view=equipment; trees=treeSystem; camera=Camera.main;
            motor=GetComponent<MobilePlayerController>();
            sight=gameObject.AddComponent<WeaponSight>();
            sight.Bind(camera,view);
        }
        private void Update()
        {
            if(inventory==null || camera==null) return;
            motor.Driving=RoadEconomy.Driving;
            if(motor.IsDying){TriggerHeld=false;return;}
            if (Aiming && (inventory.Equipped != sight.Item || Reloading || MobilePlayerController.UIBlocked ||
                Time.timeScale<=0 || ConstructionSystem.Instance && ConstructionSystem.Instance.IsPlacing)) sight.Lower();
            if(MobilePlayerController.UIBlocked || Time.timeScale<=0) { TriggerHeld=false; return; }
            if (Mouse.current!=null && Mouse.current.rightButton.wasPressedThisFrame &&
                (!EventSystem.current || !EventSystem.current.IsPointerOverGameObject())) ToggleAim();
            if (Aiming) motor.TrackView(.12f);
            if(Time.time>=scanAt){scanAt=Time.time+.1f; FindInteraction();}
            var keyboard=Keyboard.current;
            if(keyboard!=null)
            {
                if(keyboard.eKey.wasPressedThisFrame) Interact();
                if(keyboard.rKey.wasPressedThisFrame) StartReload();
                if(ConstructionSystem.Instance==null)
                {
                    if(keyboard.digit1Key.wasPressedThisFrame) EquipFirst(ItemKind.Tool);
                    if(keyboard.digit2Key.wasPressedThisFrame) EquipFirst(ItemKind.Weapon);
                }
            }
            bool mouse=false;
            if(Mouse.current!=null && (EventSystem.current==null || !EventSystem.current.IsPointerOverGameObject()))
                mouse=inventory.Equipped?.Definition.Automatic==true ? Mouse.current.leftButton.isPressed : Mouse.current.leftButton.wasPressedThisFrame;
            if(mouse || TriggerHeld) Attack();
        }
        private void EquipFirst(ItemKind kind)
        {
            foreach(var entry in inventory.Entries) if(entry.Definition.Kind==kind) { inventory.Equip(entry.uid); break; }
        }
        private void FindInteraction()
        {
            horseAction=false;
            InteractionPrompt=null; nearbyPickup=null; nearbyCrate=null; treeIndex=-1;
            if(!Mounted && ConstructionSystem.Instance && ConstructionSystem.Instance.DoorTarget){
                InteractionPrompt=ConstructionSystem.Instance.WorldPrompt;InteractionKind=TargetKind.Structure;targetNode=null;return;
            }
            if(RoadEconomy.Prompt() is string road && (RoadEconomy.Driving || (!Reloading && Time.time>=nextAttack && !Aiming))){
                InteractionPrompt=road;InteractionKind=TargetKind.Structure;targetNode=null;return;
            }
            if(!Mounted && KanePort.Prompt(transform.position) is string port && !string.IsNullOrEmpty(port)){
                InteractionPrompt=port;InteractionKind=TargetKind.Structure;targetNode=null;return;
            }
            if(rider && rider.Prompt() is string ride && (Mounted || (!Reloading && Time.time>=nextAttack && !Aiming))){
                InteractionPrompt=ride;InteractionKind=TargetKind.Pickup;
                horseAction=true;targetNode=null;return;
            }
            float best=2.6f*2.6f;
            int count=Physics.OverlapSphereNonAlloc(transform.position+Vector3.up*.6f,2.6f,candidates,~0,QueryTriggerInteraction.Collide);
            for(int i=0;i<count;i++)
            {
                var collider=candidates[i];
                var pickup=collider.GetComponent<WorldPickup>(); var crate=collider.GetComponent<LootContainer>();
                if(pickup==null && (crate==null || crate.Opened)) continue;
                float sqr=(collider.transform.position-transform.position).sqrMagnitude;
                if(sqr>best) continue;
                Vector3 eye=transform.position+Vector3.up*1.3f, target=collider.bounds.center;
                var hit=FirstHit(eye,(target-eye).normalized,Vector3.Distance(eye,target));
                if(hit.HasValue && hit.Value.collider!=collider) continue;
                best=sqr; nearbyPickup=pickup; nearbyCrate=crate;
            }
            if(resources)targetNode=resources.Aim(camera.transform.forward,inventory.Equipped?.itemId);
            if(trees!=null && inventory.Equipped?.Definition.Kind==ItemKind.Tool)
                trees.Find(transform.position,camera.transform.forward,3.2f,out treeIndex,out treePosition);
            if(circuit && circuit.Prompt() is string quest){
                InteractionPrompt=quest; InteractionKind=TargetKind.Pickup;
            }
            else if(nearbyPickup!=null)
            {
                InteractionPrompt=nearbyPickup.Prompt;
                InteractionKind=TargetKind.Pickup;
            }
            else if(nearbyCrate!=null || loot?.WorldPrompt!=null)
            {
                InteractionPrompt=nearbyCrate!=null ? nearbyCrate.Prompt : loot.WorldPrompt;
                InteractionKind=TargetKind.Container;
            }
            else if(ConstructionSystem.Instance?.WorldPrompt!=null)
            {
                InteractionPrompt=ConstructionSystem.Instance.WorldPrompt;
                InteractionKind=TargetKind.Structure;
            }
            else if(targetNode!=null || treeIndex>=0)
            {
                InteractionPrompt=NodeLabel;
                InteractionKind=TargetKind.Resource;
            }
        }
        public void Interact()
        {
            if(motor.IsDying || MobilePlayerController.UIBlocked) return;
            FindInteraction();
            if(!Mounted && ConstructionSystem.Instance && ConstructionSystem.Instance.DoorTarget &&
                ConstructionSystem.Instance.TryInteract())return;
            if(RoadEconomy.Use())return;
            if(!Mounted && KanePort.Pull(transform.position))return;
            if(horseAction && rider.Use())return;
            if(circuit && circuit.Use())return;
            if(nearbyPickup!=null) nearbyPickup.Take(inventory);
            else if(nearbyCrate!=null) nearbyCrate.Open();
            else if(loot && loot.TryInteract())return;
            else if(ConstructionSystem.Instance && ConstructionSystem.Instance.TryInteract())return;
            else if(targetNode!=null || treeIndex>=0)Attack();
        }
        public void Attack()
        {
            if(SharedCoast.Busy || motor.IsDying || Mounted || MobilePlayerController.UIBlocked || (ConstructionSystem.Instance!=null && ConstructionSystem.Instance.IsPlacing) || Time.time<nextAttack || Reloading) return;
            var entry=inventory.Equipped; if(entry==null) { GameplayHud.ShowToast("Возьми топор или оружие в инвентаре."); return; }
            ItemDefinition item=entry.Definition;
            if(item.Kind==ItemKind.Tool)
            {
                motor.TrackView(.64f);
                nextAttack=Time.time+item.FireInterval;
                bool mining=entry.itemId=="pickaxe";
                view.Swing(mining);GetComponent<PlayerFoley>()?.Swing();SharedCoast.Action(mining?2:1,entry.itemId);
                StartCoroutine(Chop(entry.uid,mining)); return;
            }
            if(item.Kind==ItemKind.Explosive)
            {
                nextAttack=Time.time+.35f;
                if(!ConstructionSystem.Instance || !ConstructionSystem.Instance.TryInteract())
                    GameplayHud.ShowToast("Подойди к постройке и выбери «Подорвать»");
                return;
            }
            if(item.Kind!=ItemKind.Weapon) return;
            if(entry.loaded<=0) { nextAttack=Time.time+.3f; StartReload(); return; }
            motor.TrackView(.6f);
            entry.loaded--; inventory.Notify(); nextAttack=Time.time+item.FireInterval;
            Vector3 muzzle=view.PrepareShot();
            view.Recoil();GetComponent<PlayerFoley>()?.Shot(item.Ammo);
            GameplayEffects.Flash(muzzle);
            CoastWildlife.Instance?.Noise(muzzle,46);
            // Camera chooses the aim point; a second ray from the muzzle respects nearby cover.
            for(int i=0;i<item.Pellets;i++)
            {
                Vector2 spread = item.Pellets>1 ? Random.insideUnitCircle*.045f : Vector2.zero;
                var hit = TraceShot(muzzle,item.Range,spread,out var endpoint);
                Vector3 direction=(endpoint-muzzle).normalized;
                GameplayEffects.Tracer(muzzle,endpoint);
                if(i==0)SharedCoast.Action(3,entry.itemId,muzzle,endpoint);
                if(hit.HasValue)
                {
                    var target=hit.Value.collider.GetComponentInParent<PracticeTarget>(); if(target!=null) target.Hit(item.Damage);
                    var boss=hit.Value.collider.GetComponentInParent<CoastGuardian>(); if(boss)boss.Hit(item.Damage);
                    hit.Value.collider.GetComponentInParent<CoastTarget>()?.Hit(item.Damage);
                    hit.Value.collider.GetComponentInParent<WildAnimal>()?.Hit(item.Damage);
                    hit.Value.collider.GetComponentInParent<PortTarget>()?.Hit(item.Damage);
                    hit.Value.collider.GetComponentInParent<OilDrum>()?.Hit(item.Damage);
                    var tree=hit.Value.collider.GetComponentInParent<HarvestableTree>(); if(tree!=null) tree.Hit(item.Damage*.12f,direction,inventory);
                }
            }
        }
        // Use the very same projected pixel for hit selection and the reticle.
        // Muzzle parallax affects the tracer and nearby cover, never the chosen pixel.
        public RaycastHit? TraceShot(Vector3 muzzle, float range, Vector2 spread, out Vector3 endpoint)
        {
            Ray ray=AimRay;
            Vector3 axis=(ray.direction+camera.transform.right*spread.x+camera.transform.up*spread.y).normalized;
            float depth=Mathf.Max(0,Vector3.Dot(muzzle-ray.origin,axis));
            var sightHit=FirstHit(ray.origin,axis,range+depth);
            Vector3 target=sightHit?.point ?? ray.origin+axis*(range+depth);
            Vector3 path=target-muzzle;
            if (Vector3.Dot(path,axis)<=0)
            {
                // A wall between the shoulder camera and the barrel must never fire backwards.
                endpoint=muzzle;
                return null;
            }
            float distance=path.magnitude;
            var obstruction=FirstHit(muzzle,path/distance,Mathf.Min(range,distance+.025f));
            var result=obstruction ?? (distance<=range ? sightHit : null);
            endpoint=result?.point ?? muzzle+path.normalized*range;
            return result;
        }
        private RaycastHit? FirstHit(Vector3 origin,Vector3 direction,float range)
        {
            float distance=range; RaycastHit? nearest=null;
            int count=Physics.RaycastNonAlloc(origin,direction,rayHits,range,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var hit=rayHits[i];
                if(hit.collider.transform.IsChildOf(transform) || hit.distance>=distance || (SharedCoast.Current && hit.collider.GetComponentInParent<LinkSurvivor>())) continue;
                distance=hit.distance; nearest=hit;
            }
            return nearest;
        }
        private IEnumerator Chop(string uid,bool mining)
        {
            yield return new WaitForSeconds(PlayerEquipmentView.ImpactTime(mining));
            if(MobilePlayerController.UIBlocked || inventory.Equipped?.uid!=uid) yield break;
            var hit=FirstHit(camera.transform.position,camera.transform.forward,9);
            if(hit.HasValue && (hit.Value.point-transform.position).sqrMagnitude<10 && hit.Value.collider.GetComponentInParent<CoastTarget>() is CoastTarget enemy){
                enemy.Hit(inventory.Equipped.Definition.Damage);GetComponent<PlayerFoley>()?.Impact(mining);yield break;
            }
            if(hit.HasValue && (hit.Value.point-transform.position).sqrMagnitude<10){
                var drum=hit.Value.collider.GetComponentInParent<OilDrum>();
                var port=hit.Value.collider.GetComponentInParent<PortTarget>();
                if(drum || port){
                    if(drum)drum.Hit(inventory.Equipped.Definition.Damage);
                    if(port)port.Hit(inventory.Equipped.Definition.Damage);
                    GetComponent<PlayerFoley>()?.Impact(true);yield break;
                }
            }
            if(hit.HasValue && (hit.Value.point-transform.position).sqrMagnitude<10 && hit.Value.collider.GetComponentInParent<WildAnimal>() is WildAnimal animal){
                animal.Hit(inventory.Equipped.Definition.Damage);yield break;
            }
            if(resources)
            {
                if(resources.Hit(resources.Aim(camera.transform.forward,inventory.Equipped.itemId),inventory))GetComponent<PlayerFoley>()?.Impact(mining);
                yield break;
            }
            if(trees!=null && trees.Find(transform.position,camera.transform.forward,3.2f,out int index,out Vector3 position))
            {
                Vector3 direction=position-transform.position; direction.y=0;
                trees.Activate(index).Hit(25,direction,inventory);GetComponent<PlayerFoley>()?.Impact(false);
            }
        }
        public void StartReload()
        {
            var entry=inventory.Equipped;
            if(SharedCoast.Busy || motor.IsDying || Mounted || MobilePlayerController.UIBlocked || (ConstructionSystem.Instance!=null && ConstructionSystem.Instance.IsPlacing) || Reloading || entry==null || entry.Definition.Kind!=ItemKind.Weapon) return;
            if(entry.loaded>=entry.Definition.MagazineSize) return;
            if(inventory.Count(ItemCatalog.AmmoId(entry.Definition.Ammo))==0) { GameplayHud.ShowToast("Нет патронов "+ItemCatalog.AmmoName(entry.Definition.Ammo)); return; }
            if(Aiming)sight.Lower();
            reloadEnd=Time.time+entry.Definition.ReloadSeconds; view.BeginReload(entry.Definition.ReloadSeconds);
            SharedCoast.Action(4,entry.itemId,duration:entry.Definition.ReloadSeconds);
            reload=StartCoroutine(Reload(entry));
        }
        private IEnumerator Reload(InventoryEntry entry)
        {
            while(Time.time<reloadEnd || SharedCoast.Busy)
            {
                if(inventory.Equipped!=entry) { reload=null; view.Reloading=false; yield break; }
                yield return null;
            }
            if(inventory.Equipped!=entry) { reload=null; view.Reloading=false; yield break; }
            string ammo=ItemCatalog.AmmoId(entry.Definition.Ammo);
            int take=Mathf.Min(entry.Definition.MagazineSize-entry.loaded,inventory.Count(ammo));
            // Deduct and fill together before notifying inventory listeners.
            if(take>0) { entry.loaded+=take; inventory.Consume(ammo,take); }
            reload=null; view.Reloading=false;
        }
    }
}
