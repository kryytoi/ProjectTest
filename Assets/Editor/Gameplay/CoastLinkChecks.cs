using System.Collections;
using System.Linq;
using ProjectTest.Mobile;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ProjectTest.Gameplay.Editor
{
    public static partial class CoastPlayChecks
    {
        static void ReviewSuit(MobilePlayerController motor,string name,int angle)
        {
            var gaze=Quaternion.Euler(0,motor.FacingYaw,0);
            Vector3 hip=motor.VisualRoot.GetComponentsInChildren<Transform>().First(b=>b.name.EndsWith(":Hips")).position;
            var focus=hip+Vector3.up*(angle==0?.02f:.13f);
            Photo(name,focus+gaze*(angle==0?new Vector3(.94f,.31f,2.52f):new Vector3(-1.51f,.11f,1.66f)),focus,45);
            if(angle==0)Photo(name+"-back",focus+gaze*new Vector3(-1.18f,.31f,-2.36f),focus,45);
        }
        static void VerifySight(PlayerInventory bag,string label)
        {
            Camera camera=Camera.main;
            var combat=bag.GetComponent<PlayerCombat>();
            var gear=bag.GetComponent<PlayerEquipmentView>();
            var initial=camera.transform.position;
            Vector3 muzzle=gear.PrepareShot();
            // The test lane is above obstacles. Preserve the actual offset between barrel and camera.
            var lane=Vector3.up*1000;
            camera.transform.position+=lane;
            muzzle+=lane;
            var plate=new GameObject("Range plate").AddComponent<BoxCollider>();
            plate.size=new Vector3(3.2f,3.2f,.05f);
            foreach(float d in new[]{3f,13f,48f})
            {
                var ray=camera.ViewportPointToRay(new Vector3(.5f,.5f,0));
                var center=ray.GetPoint(Mathf.Max(0,Vector3.Dot(muzzle-ray.origin,ray.direction))+d);
                plate.transform.SetPositionAndRotation(center,camera.transform.rotation);
                Physics.SyncTransforms();
                var hit=combat.TraceShot(muzzle,70,Vector2.zero,out var point);
                Vector2 pixel=camera.WorldToScreenPoint(point);
                float error=(camera.pixelRect.center-pixel).magnitude;
                Check(hit.HasValue && hit.Value.collider==plate && error<.5f,label+" at "+d+"m off centre "+error.ToString("F3")+" px");
            }
            var cover=new GameObject("Low cover").AddComponent<BoxCollider>();
            cover.transform.position=muzzle+camera.transform.forward*.45f;
            cover.size=Vector3.one*.32f;
            Physics.SyncTransforms();
            var wall=combat.TraceShot(muzzle,70,Vector2.zero,out _);
            Check(wall.HasValue && wall.Value.collider==cover,label+" respects close cover");
            camera.transform.position=initial;
            Object.Destroy(plate.gameObject);Object.Destroy(cover.gameObject);
        }
        static IEnumerator ReviewCore(PlayerInventory bag,ConstructionSystem build)
        {
            var state=Get<CoastVitals>().State;
            var hp=state.health;
            bag.TryAdd("bandage",2);bag.TryAdd("medkit",1);
            string id=bag.Entries.First(x=>x.itemId=="bandage").uid;
            string med=bag.Entries.First(x=>x.itemId=="medkit").uid;
            state.health=100;
            Check(!bag.Use(id) && bag.Count("bandage")==2,"full health preserves dressing");
            state.health=10;
            Check(bag.Use(id) && state.health==35 && bag.Count("bandage")==1 && Resources.Load<Texture2D>("Survival/Icons/bandage"),"bandage +25 and own icon");
            Check(bag.Use(med) && state.health==95 && bag.Use(id) && state.health==100 && bag.Count("bandage")==0,"kit +60, bandage clamp, final unit consumed");
            state.health=hp;
            var front=Get<CoastFront>();
            foreach(var role in new[]{CoastRole.Worker,CoastRole.Medic,CoastRole.Veteran,CoastRole.Runner,CoastRole.Guard,CoastRole.Sniper,CoastRole.Sharpshooter,CoastRole.Heavy,CoastRole.Loki,CoastRole.Drone}){
                var field=front.ReviewEnemy(role,new Vector3(-833,28,35));
                var town=front.ReviewEnemy(role,new Vector3(1183,26,791));
                Check((role==CoastRole.Drone?field.MaxHealth==town.MaxHealth:field.MaxHealth==town.MaxHealth*.75f)
                    && field.ReviewDamage==town.ReviewDamage,role+" airfield "+field.HP+" vs "+town.HP+" damage "+town.ReviewDamage);
                Object.Destroy(field.gameObject);Object.Destroy(town.gameObject);
            }
            yield return null;
            var cam=Camera.main.transform;
            var basePos=bag.transform.position;
            var wall=build.ReviewPiece("wall",basePos+new Vector3(0,5,4));
            var original=wall.GetComponentInChildren<MeshFilter>().sharedMesh;
            for(int grade=1;grade<=4;grade++){
                Grade(wall,grade);
                var mesh=wall.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f=>f.name=="Grade/"+grade+"/wall");
                Check(mesh && mesh.sharedMesh!=original && mesh.sharedMesh.vertexCount>100,"separate wall mesh for tier "+grade);
                if(mesh)original=mesh.sharedMesh;
                Photo("Outlands-wall-"+grade,wall.transform.position+new Vector3(-1.04f,1.66f,-3.85f),wall.transform.position+Vector3.up*1.36f,49);
            }
            build.ReviewClear(wall);
            yield return null;
            foreach(string kind in new[]{"door_wall","arch","gate"}){
                if(build.Catalog.Find(kind)==null){Check(false,"catalog missing "+kind);continue;}
                Vector3 p=basePos+Vector3.forward*1.65f+Vector3.up*.03f;
                var frame=build.ReviewPiece(kind,p);
                var door=kind=="gate"?frame:build.ReviewPiece("door",p,0,frame);
                if(frame!=door)Grade(frame,2);
                Grade(door,kind=="gate"?4:kind=="arch"?1:3);
                Check(door.Door.Hinges.All(h=>h.GetComponentsInChildren<MeshRenderer>().Any(r=>r.enabled && r.name.EndsWith("_leaf"))),kind+" moving leaves have graded meshes");
                Photo("Outlands-"+kind,p+new Vector3(1.45f,kind=="gate"?2.45f:1.55f,kind=="gate"?5.9f:3.85f),
                    p+Vector3.up*(kind=="gate"?2.1f:1.46f),50);
                bool Blocks()=>Physics.CapsuleCastAll(p+Vector3.up*.36f-Vector3.forward,p+Vector3.up*1.46f-Vector3.forward,.306f,Vector3.forward,2f)
                    .Any(h=>h.collider.GetComponentInParent<PlacedBuildPiece>()==door || h.collider.GetComponentInParent<PlacedBuildPiece>()==frame);
                bool Tap(){
                    cam.position=bag.transform.position+Vector3.up*1.27f;
                    cam.LookAt(p+Vector3.up*1.12f);
                    Physics.SyncTransforms();
                    return build.TryInteract();
                }
                Check(door.Door && !door.Door.Open && Blocks(),kind+" closed capsule contact");
                bool tapped=Tap();
                float end=Time.time+.69f;while(Time.time<end)yield return null;
                Physics.SyncTransforms();
                var saved=JsonUtility.FromJson<BuildingSave>(PlayerPrefs.GetString(ConstructionSystem.BuildSaveKey,"{}"));
                Check(tapped && door.State.open && door.Door.Open && !door.Door.Moving && !Blocks() &&
                    saved.pieces.Any(s=>s.uid==door.State.uid && s.open),kind+" touch opens, saved and free capsule path");
                Photo("link-"+kind,p+new Vector3(-1.2f,1.36f,-3.6f),p+Vector3.up*1.17f,50);
                bool second=Tap();
                end=Time.time+.68f;while(Time.time<end)yield return null;
                Physics.SyncTransforms();
                Check(second && !door.Door.Open && !door.State.open && Blocks(),kind+" tap empty opening to close");
                if(build.MenuOpen)build.CloseMenu();
                if(door!=frame)build.ReviewClear(door);
                build.ReviewClear(frame);
                yield return null;
            }
            GameplayHud.ShowToast("");
        }
    }
}
