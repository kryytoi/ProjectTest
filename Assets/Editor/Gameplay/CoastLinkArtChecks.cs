using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using ProjectTest.Menu;
using ProjectTest.Mobile;
namespace ProjectTest.Gameplay.Editor
{
    public static partial class CoastPlayChecks
    {
        static IEnumerator ReviewRoads()
        {
            var road=Get<RoadEconomy>();var world=Get<CoastWorld>();
            var origin=road.transform.position;
            var summary=road.SurveyReview(out var bad);Check(bad==0,summary);
            var player=road.GetComponent<MobilePlayerController>();
            var health=Get<CoastVitals>();
            var previous=Time.captureDeltaTime;
            Time.captureDeltaTime=0;
            foreach(string k in new[]{"Freighter","Cistern","Watch","Shed","Breaker","Estate","Barrier"}){
                health.State.health=100;
                var entry=road.InspectSite(k,true);
                if(!entry.renderer){Check(false,k+" failed to spawn");continue;}
                bool ready=entry.renderer.enabled && entry.renderer.sharedMaterial.shader.isSupported &&
                   entry.renderer.GetComponents<Collider>().Length>0 && road.InspectLod(k);
                Check(ready,"road prop "+k+" at "+entry.point+" / collider, visible, supported shader and cheaper LOD");
                int warm=Time.frameCount+12;while(Time.frameCount<warm)yield return null;
                Vector3 p=entry.point;Quaternion q=entry.rotation;
                float r=k=="Watch"?9.8f:k=="Shed"?7.4f:k=="Breaker"?4.25f:k=="Barrier"?5.1f:k=="Estate"?5.6f:8.7f;
                Vector3 look=p+Vector3.up*entry.half.y*.9f;
                Vector3 eye=look+q*(new Vector3(k=="Watch"?.54f:.82f,k=="Watch"?.03f:.27f,.72f).normalized*r);
                Photo("salvage-"+k,eye,look,k=="Watch"?51:45);
                if(k=="Freighter"){
                    var main=Camera.main;
                    var stock=main.transform.position;
                    var spin=main.transform.rotation;
                    bool show=true;
                    void FixView(UnityEngine.Rendering.ScriptableRenderContext _,Camera camera){
                        if(camera!=main)return;
                        camera.transform.position=eye;camera.transform.LookAt(look);
                        entry.renderer.enabled=show;
                    }
                    UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=FixView;
                    try{
                    foreach(bool enable in new[]{false,true}){
                        show=enable;
                        var readings=new System.Collections.Generic.List<float>();
                        int draws=0, tris=0, shadows=0,frames=0;
                        var mats=entry.renderer;
                        int finish=Time.frameCount+39;
                        int last=Time.frameCount;
                        while(Time.frameCount<finish){
                            mats.enabled=enable;
                            main.transform.position=eye;main.transform.LookAt(look);
                            if(last!=Time.frameCount && finish-Time.frameCount<31){
                                readings.Add(Time.unscaledDeltaTime*1000);draws+=UnityStats.drawCalls;tris+=UnityStats.triangles;
                                shadows+=UnityStats.shadowCasters;frames++;
                            }
                            last=Time.frameCount;
                            yield return null;
                        }
                        if(frames>0){
                            readings.Sort();
                            Note("Editor / "+SystemInfo.graphicsDeviceName+" / "+Screen.width+"x"+Screen.height+" / preset "+GamePreferences.Quality+
                                " / near truck "+(enable?"drawn":"hidden")+" / "+frames+" frames median "+
                                readings[frames/2].ToString("F1")+" ms, p90 "+readings[(int)(frames*.9f)].ToString("F1")+
                                " ms / avg draws "+draws/frames+" / triangles "+tris/frames+" / casters "+shadows/frames);
                        }
                    }
                    }finally{
                        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=FixView;
                        entry.renderer.enabled=true;
                        main.transform.SetPositionAndRotation(stock,spin);
                    }
                }
            }
            Time.captureDeltaTime=previous;
            health.State.health=100;
            world.Teleport(origin);
        }
        static IEnumerator ReviewFit(MobilePlayerController motor,string name)
        {
            var world=Get<CoastWorld>();
            var origin=motor.transform.position;
            bool crouched=motor.IsCrouching;
            if(crouched)motor.ToggleCrouch();
            var step=Time.captureDeltaTime;Time.captureDeltaTime=1f/30;
            var joy=Get<MobileJoystick>();var pad=(RectTransform)joy.transform;
            var parts=motor.VisualRoot.GetComponentsInChildren<MeshFilter>().Where(x=>x.name.StartsWith(name+"_")).ToArray();
            var liners=motor.VisualRoot.GetComponentsInChildren<SkinnedMeshRenderer>().Where(x=>x.name.EndsWith(" lining")).ToArray();
            Check(parts.Length==13 && liners.Length==2 && liners.All(x=>x.bones.Length==x.sharedMesh.bindposeCount && x.bones.Length>15),
                name+" 13 original armor segments and 2 skinned liners, actual "+parts.Length+" + "+liners.Length);
            foreach(string state in new[]{"Idle","Walk","Run","Crouch","Sneak"}){
                bool down=state=="Crouch" || state=="Sneak";
                if(down!=motor.IsCrouching)motor.ToggleCrouch();
                joy.ResetInput();
                if(state!="Idle" && state!="Crouch"){
                    var dir=Quaternion.Euler(0,-Camera.main.transform.eulerAngles.y,0)*Vector3.forward;
                    var point=RectTransformUtility.WorldToScreenPoint(null,pad.TransformPoint(pad.rect.center+
                        new Vector2(dir.x,dir.z)*pad.rect.height*(state=="Walk"?.164f:.83f)));
                    joy.OnPointerDown(new PointerEventData(EventSystem.current){position=point,pointerId=96,button=PointerEventData.InputButton.Left});
                }
                bool valid=true;int samples=0;int last=Time.frameCount;
                float t=Time.time+.61f;
                while(Time.time<t){
                    if(last!=Time.frameCount){
                        last=Time.frameCount;
                        if(motor.MotionState==state)samples++;
                        foreach(var p in parts){
                            if(!p||!p.sharedMesh || !p.name.EndsWith("_"+p.transform.parent.name.Split(':').Last())||
                               Vector3.Distance(p.transform.position,p.transform.parent.position)>.023f ||
                               !float.IsFinite(p.transform.position.sqrMagnitude))valid=false;
                        }
                    }
                    yield return null;
                }
                Check(valid && samples>=2,name+" "+state+" / "+samples+" frames with bone anchors and geometry / "+motor.MotionState);
                ReviewSuit(motor,"armour-"+name+"-"+state,state=="Idle"?0:1);
                joy.ResetInput();
                if(motor.IsCrouching)motor.ToggleCrouch();
                world.Teleport(origin);
                float settle=Time.time+.27f;while(Time.time<settle)yield return null;
            }
            if(crouched!=motor.IsCrouching)motor.ToggleCrouch();
            Time.captureDeltaTime=step;
        }
    }
}