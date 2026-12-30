using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

namespace ProjectTest.Mobile.Editor
{
    // One generic skeleton, no Avatar remapping at runtime. New clips only rotate
    // the original joints and translate the pelvis. Bone lengths stay with Idle.
    public static class BakePlayerMotion
    {
        const string Folder="Assets/Resources/Stride";
        const string Controller=Folder+"/Player.controller";
        [Serializable] sealed class Data { public string[] bones; public Take[] takes; }
        [Serializable] sealed class Take { public string name; public float[] values; }

        [MenuItem("Tools/Project Test/Bake player motion")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the motion bake in Edit Mode");
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Resources","Stride");
            var ctrl=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if(!ctrl)ctrl=AnimatorController.CreateAnimatorControllerAtPath(Controller);
            var machine=ctrl.layers[0].stateMachine;
            if(!ctrl.parameters.Any(p=>p.name=="Pace"))
                ctrl.AddParameter("Pace",AnimatorControllerParameterType.Float);
            void Install(AnimationClip clip,string id,bool loop){
                clip.name=id;clip.legacy=false;clip.wrapMode=WrapMode.Default;
                var settings=AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime=loop;
                AnimationUtility.SetAnimationClipSettings(clip,settings);
                string path=Folder+"/"+id+".anim";
                var old=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if(!old)AssetDatabase.CreateAsset(clip,path);
                else {EditorUtility.CopySerialized(clip,old);UnityEngine.Object.DestroyImmediate(clip);clip=old;EditorUtility.SetDirty(clip);}
                var found=machine.states.FirstOrDefault(x=>x.state.name==id).state;
                var state=found?found:machine.AddState(id);
                state.motion=clip;
                if(id=="Idle")machine.defaultState=state;
                state.speedParameter="Pace";
                state.speedParameterActive=id is "Walk" or "Run" or "Sneak";
                EditorUtility.SetDirty(state);
            }
            var template=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/GameMenu/Idle.fbx");
            var rig=UnityEngine.Object.Instantiate(template);
            rig.hideFlags=HideFlags.HideAndDontSave;
            try{
                rig.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var bones=rig.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("mixamorig:")).ToDictionary(t=>t.name.Substring(10));
                var hips=bones["Hips"];
                var data=JsonUtility.FromJson<Data>(File.ReadAllText("Tools/Motion/Stride/moves.json"));
                var joints=data.bones.Select(k=>bones[k]).ToArray();
                var bind=new Dictionary<Transform,Matrix4x4>();
                foreach(var sm in rig.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    var links=sm.bones;
                    var basis=sm.sharedMesh.bindposes;
                    for(int i=0;i<links.Length;i++)if(links[i])
                        bind[links[i]]=sm.transform.localToWorldMatrix*basis[i].inverse;
                }
                // Mesh space in the source FBX is pitched relative to animation space.
                // Recover a common frame from paired joints before applying world deltas.
                Vector3 At(string id)=>bind[bones[id]].GetColumn(3);
                var right=At("RightUpLeg")-At("LeftUpLeg");
                var up=At("Neck")-(At("LeftFoot")+At("RightFoot"))*.5f;
                var correction=Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(right,up),up));
                var rest=joints.Select(t=>correction*bind[t].rotation).ToArray();
                for(int i=0;i<joints.Length;i++)joints[i].rotation=rest[i];
                var leg=hips.position-bones["LeftFoot"].position;
                Debug.Log($"Stride neutral hip to heel {leg:F3}, frame {correction.eulerAngles:F1}");
                if(leg.y<.85f || Mathf.Abs(leg.z)>.22f)throw new InvalidDataException("Invalid bind frame");
                foreach(var id in new[]{"Idle","Walk","Run"}){
                    var origin=AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/GameMenu/"+id+".fbx")
                        .OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).OrderByDescending(c=>c.length).First();
                    var missing=AnimationUtility.GetCurveBindings(origin).Where(b=>b.path!="" && b.type==typeof(Transform) && !rig.transform.Find(b.path)).ToArray();
                    if(missing.Length>0)throw new InvalidDataException(id+" unbound "+missing[0].path);
                    Install(UnityEngine.Object.Instantiate(origin),id,true);
                }
                foreach(var take in data.takes){
                    var (name,first,last,duration,loop)=take.name switch{
                        "Crouch_Fwd_Loop"=>("Sneak",0,60,1.12f,true),
                        "Crouch_Idle_Loop"=>("Crouch",0,88,2.93f,true),
                        "Jump_Start"=>("Leap",3,24,.34f,false),
                        "Jump_Loop"=>("Fall",0,75,1.8f,true),
                        "Jump_Land"=>("Land",0,28,.32f,false),
                        "Death01"=>("Down",0,52,1.06f,false),
                        _=>("Drive",0,50,1.66f,true)};
                    var clip=new AnimationClip{frameRate=30};
                    var curves=new AnimationCurve[joints.Length*4+3];
                    for(int i=0;i<curves.Length;i++)curves[i]=new AnimationCurve();
                    float lo=10,hi=-10;
                    for(int frame=first;frame<=last;frame++){
                        float time=(frame-first)*duration/(last-first);
                        int offset=frame*curves.Length;
                        float Get()=>take.values[offset++];
                        Vector3 p=new(Get(),Get(),Get());
                        // Blender X,Z,-Y -> Unity -X,Z,-Y, reflected quaternion in extract.py.
                        for(int i=0;i<joints.Length;i++){
                            Quaternion delta=new(Get(),Get(),Get(),Get());
                            var t=joints[i];t.rotation=delta*rest[i];
                            var rot=t.localRotation;
                            for(int k=0;k<4;k++)curves[i*4+k].AddKey(time,rot[k]);
                        }
                        p.z+=.05f;p*=1.13f;
                        if(name=="Down")p.y+=.078f;
                        hips.position=p;
                        if(name is "Crouch" or "Sneak" or "Land"){
                            float floor=Mathf.Min(bones["LeftToeBase"].position.y-.025f,bones["RightToeBase"].position.y-.025f,
                                bones["LeftFoot"].position.y-.102f,bones["RightFoot"].position.y-.102f);
                            hips.position-=Vector3.up*floor;
                        }
                        lo=Mathf.Min(lo,hips.position.y);hi=Mathf.Max(hi,hips.position.y);
                        for(int k=0;k<3;k++)curves[joints.Length*4+k].AddKey(time,hips.localPosition[k]);
                    }
                    var bindings=new EditorCurveBinding[curves.Length];
                    for(int i=0;i<curves.Length;i++){
                        bool root=i>=joints.Length*4;
                        var t=root?hips:joints[i/4];
                        string path=AnimationUtility.CalculateTransformPath(t,rig.transform);
                        bindings[i]=EditorCurveBinding.FloatCurve(path,typeof(Transform),(root?"m_LocalPosition.":"m_LocalRotation.")+"xyzw"[i%4]);
                    }
                    AnimationUtility.SetEditorCurves(clip,bindings,curves);
                    clip.EnsureQuaternionContinuity();
                    Install(clip,name,loop);
                    Debug.Log($"Stride bake {name} pelvis {lo:F3}..{hi:F3}");
                }
                EditorUtility.SetDirty(machine);EditorUtility.SetDirty(ctrl);AssetDatabase.SaveAssets();
                Debug.Log("Stride bake complete "+machine.states.Length);
            }finally{UnityEngine.Object.DestroyImmediate(rig);}
        }
    }
}
