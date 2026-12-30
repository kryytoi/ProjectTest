using System.Collections.Generic;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    // One instance per encounter. Legacy clips drive gait, the upper-body layer owns the attack.
    [DefaultExecutionOrder(320)]
    public sealed class ScorpionMotion : MonoBehaviour
    {
        readonly Dictionary<string,Transform> rig=new();
        readonly List<Material> mats=new();
        PlayerEquipmentView.Arm left,right;
        PoseBuffer pose;
        Animation gait;
        Transform drill,laser,emitter;

        GameObject shield;
        float wound=-10,shot=-10,thrust=-10,charge=-10,death=-10;
        float healBlend,aimBlend;
        public bool Healing, Aiming;
        public Vector3 Target;
        public Vector3 Muzzle=>laser.position;
        public void Hurt()=>wound=Time.time;
        public void Shoot()=>shot=Time.time;
        public void Drill()=>thrust=Time.time;
        public void Charge()=>charge=Time.time;
        public void Fall(){death=Time.time;Healing=Aiming=false;Stride(0);}
        public void Rise(){death=-10;transform.localRotation=Quaternion.identity;transform.localPosition=Vector3.zero;}
        public void Stride(float speed)=>PlayerIdleAnimation.ApplyStride(gait,speed,3f,false);
        Material Finish(string label,Color c,float metal=0,bool glow=false){
            var m=MenuGeometry.Material(label,c,metal);mats.Add(m);
            if(glow){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c.linear*1.35f);}
            return m;
        }
        public void Build(){
            var model=PlayerIdleAnimation.TryBuild(transform);
            gait=model.GetComponent<Animation>();gait.cullingType=AnimationCullingType.AlwaysAnimate;
            gait.Sample();
            var clothing=model.GetComponent<MaleTextureClothing>();
            foreach(var t in model.GetComponentsInChildren<Transform>())
                if(t.name.Contains("mixamorig:"))rig[t.name.Split(':')[1]]=t;
            pose=new PoseBuffer(model.transform);
            left=new PlayerEquipmentView.Arm(rig,false);
            right=new PlayerEquipmentView.Arm(rig,true);
            var outfit=gameObject.AddComponent<ScorpionSkin>();
            outfit.Fit(clothing);
            drill=outfit.Rotor;
            emitter=outfit.Emitter;
            laser=new GameObject("Laser aperture").transform;
            laser.SetParent(emitter,false);
            laser.localPosition=new Vector3(0,.078f,.020f);
            var membrane=new Material(Resources.Load<Shader>("Interiors/BreachShield"));
            mats.Add(membrane);
            shield=MenuGeometry.Part(transform,"Healing field",PrimitiveType.Sphere,new(0,1,0),new(1.65f,2.25f,1.65f),membrane);
            shield.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            shield.SetActive(false);
        }
        public bool Protected;
        void Update()=>pose?.Restore();
        void OnDisable()=>pose?.Restore();
        void LateUpdate(){
            if(!gait)return;
            pose.Capture();
            float t=Time.time;
            float Falloff(float start,float length)=>1-Mathf.SmoothStep(0,1,(t-start)/length);
            float Pulse(float start,float length)=>Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-start)/length));
            float dead=death<0?0:1-Falloff(death,.87f);
            float hit=Pulse(wound,.32f),kick=Falloff(shot,.22f),stab=Pulse(thrust,.64f),reload=Pulse(charge,1.32f);
            healBlend=Mathf.MoveTowards(healBlend,Healing?1:0,Time.deltaTime*4);
            aimBlend=Mathf.MoveTowards(aimBlend,Aiming?1:0,Time.deltaTime*6);
            float heal=healBlend,aim=aimBlend*(1-heal)*(1-dead);
            shield.SetActive(Protected && Healing);
            transform.localRotation=Quaternion.Euler(-87*dead,0,8*dead);
            transform.localPosition=Vector3.up*(.19f*dead);
            void Bend(string joint,float x,float y,float z){
                var b=rig[joint];var q=transform.rotation;
                b.rotation=q*Quaternion.Euler(x,y,z)*Quaternion.Inverse(q)*b.rotation;
            }
            Bend("Spine",heal*15+dead*14-hit*10,stab*16-aim*10,hit*7);
            Bend("Spine2",heal*(8+3*Mathf.Sin(t*4))-kick*6+stab*8,stab*12,-hit*9);
            Bend("Neck",reload*19+heal*21+dead*24,-stab*15,0);
            Vector3 chest=rig["Spine2"].position;
            Vector3 toward=(Target-chest).normalized;
            Vector3 Dir(float x,float y,float z)=>transform.TransformDirection(new Vector3(x,y,z));
            var rw=chest+Vector3.Lerp(Dir(.3f,-.37f,.245f),Dir(.16f,.035f,0)+toward*(.52f-.095f*kick),aim);
            rw=Vector3.Lerp(rw,chest+Dir(-.095f,-.026f+.033f*Mathf.Sin(t*5),.214f),Mathf.Max(heal,reload));
            right.SolveIK(rw,Dir(.8f,-.65f,-.18f),1-dead);
            Vector3 fore=(right.Hand.position-right.Forearm.position).normalized;
            var handFrame=Quaternion.LookRotation(fore,transform.up);
            // Pivot the sight about the saddle on the cuff, never about the fingers.
            var pivot=new Vector3(0,.064f,-.063f);
            var swivel=Quaternion.RotateTowards(handFrame,Quaternion.LookRotation(toward.sqrMagnitude>.001f?toward:fore,transform.up),32f*aim);
            emitter.SetPositionAndRotation(right.Hand.position+handFrame*pivot-swivel*pivot,swivel);
            right.OrientHand(fore,handFrame*Vector3.left,1-dead);
            float idle=Mathf.Sin(t*1.85f)*(1-aim)*(1-heal)*(1-stab);
            var lw=chest+Dir(-.31f+.12f*stab,-.305f+.33f*stab+.16f*heal+.013f*idle,.26f+.32f*stab);
            left.SolveIK(lw,Dir(-.73f,-.67f,-.24f),1-dead);
            var axis=(left.Hand.position-left.Forearm.position).normalized;
            var mount=Quaternion.LookRotation(axis,transform.up);
            drill.SetPositionAndRotation(left.Hand.position,mount*Quaternion.AngleAxis(t*57f-720f*Falloff(thrust,.64f),Vector3.forward));
        }
        void OnDestroy(){foreach(var m in mats)if(m)Destroy(m);}
    }
}

