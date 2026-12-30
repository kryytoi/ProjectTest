using UnityEngine;
using UnityEngine.UI;
using ProjectTest.Menu;
namespace ProjectTest.Gameplay{
 public sealed class ThreatHud:MonoBehaviour{
    RectTransform arrow;CanvasGroup glow;Vector3 dir;float time=-10;
    public static float Angle(Vector3 from,float yaw)=>Mathf.DeltaAngle(yaw,Mathf.Atan2(from.x,from.z)*Mathf.Rad2Deg);
    public void Warn(Vector3 from){
        if(!arrow){
            arrow=MenuUI.Rect("Damage bearing",transform,Vector2.one*.5f,Vector2.one*.5f);
            arrow.sizeDelta=new Vector2(192,192);
            glow=arrow.gameObject.AddComponent<CanvasGroup>();glow.blocksRaycasts=false;
            for(int i=-1;i<=1;i+=2){
                var edge=MenuUI.Box("Bearing",arrow,new Vector2(.42f+i*.077f,.92f),new Vector2(.58f+i*.077f,.956f),new Color(1,.17f,.11f));
                edge.localRotation=Quaternion.Euler(0,0,-i*22);
            }
        }
        dir=from;time=Time.time;
    }
    void LateUpdate(){
        if(!glow)return;
        float age=Time.time-time;
        glow.alpha=Mathf.Clamp01(age*22)*Mathf.Clamp01((1.1f-age)*1.6f);
        if(age<1.1f && Camera.main)arrow.localRotation=Quaternion.Euler(0,0,-Angle(dir,Camera.main.transform.eulerAngles.y));
    }
 }
 internal sealed class WalkerBar:MonoBehaviour{
    CoastTarget actor; Text text;RectTransform fill,frame;Camera cam;int last;
    void Awake(){actor=GetComponent<CoastTarget>();}
    void LateUpdate(){
        if(!cam)cam=Camera.main;
        var p=actor.Role==CoastRole.Turret?actor.Origin+Vector3.up*1.18f:transform.position+Vector3.up*2.15f;
        bool visible=cam && actor.Reveal && (cam.transform.position-p).sqrMagnitude<28*28 && cam.WorldToViewportPoint(p).z>0 &&
          !Physics.Linecast(cam.transform.position,p,CoastRules.FloorMask,QueryTriggerInteraction.Ignore);
        if(!visible){if(frame)frame.gameObject.SetActive(false);return;}
        if(!frame){
            var canvas=new GameObject("Health",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform,false);canvas.renderMode=RenderMode.WorldSpace;
            frame=(RectTransform)canvas.transform;frame.sizeDelta=new Vector2(136,35);
            MenuUI.Box("Dark",frame,Vector2.zero,Vector2.one,new Color(.04f,.05f,.06f,.87f));
            fill=MenuUI.Box("Remaining",frame,Vector2.zero,new Vector2(1,.16f),new Color(.94f,.32f,.19f));
            text=MenuUI.Label("HP",frame,"",21,new Vector2(0,.15f),Vector2.one,Color.white,TextAnchor.MiddleCenter);
        }
        frame.gameObject.SetActive(true);frame.SetPositionAndRotation(p,cam.transform.rotation);
        frame.localScale=Vector3.one*Mathf.Clamp(Vector3.Distance(p,cam.transform.position)*.00059f,.0028f,.011f);
        int hp=Mathf.CeilToInt(actor.HP);
        if(last!=hp){last=hp;text.text=hp+" / "+actor.MaxHealth;fill.anchorMax=new Vector2(actor.HP/actor.MaxHealth,.16f);}
    }
 }
}
