using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    // Assets/Resources/Interiors/Field.bytes is exported by Tools/FieldStation/sculpt.py.
    internal static class FieldKit
    {
        static readonly Dictionary<string,Mesh> meshes=new();
        static Material finish;
        internal static void Release(){
            foreach(var mesh in meshes.Values)if(mesh)Object.Destroy(mesh);
            meshes.Clear();if(finish)Object.Destroy(finish);
        }
        public static Transform Make(string name,Transform root,Vector3 point=default){
            if(!finish){
                meshes.Clear();
                var source=Resources.Load<TextAsset>("Interiors/Field");
                using var r=new BinaryReader(new MemoryStream(source.bytes,false));
                int count=r.ReadInt32();
                for(int i=0;i<count;i++){var key=r.Label();meshes.Add(key,CoastInteriors.Read(r,key));}
                Resources.UnloadAsset(source);
                finish=new Material(Resources.Load<Shader>("Interiors/Surface")){enableInstancing=true};
            }
            return CoastInteriors.Place(root,meshes[name],finish,point);
        }
        public static Transform[] Drone(Transform parent){
            var hull=Make("Kite",parent);var blades=new Transform[4];int i=0;
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                blades[i++]=Make("Propeller",hull,new Vector3(x*.41f,.13f,z*.37f));
            return blades;
        }
        public static Transform Convoy(Transform parent){
            var truck=Make("Relay truck",parent);
            foreach(float z in new[]{-1.85f,-.86f,1.69f})foreach(int s in new[]{-1,1})
                Make("All terrain tyre",truck,new Vector3(s*1.02f,.455f,z));
            return truck;
        }
        public static Transform Hangar(Transform root,Vector3 centre,Quaternion orientation,CoastTarget[] sentries){
            var bay=Make("B04 maintenance",root);bay.SetPositionAndRotation(centre,orientation);
            void Solid(Vector3 point,Vector3 size){
                var b=bay.gameObject.AddComponent<BoxCollider>();b.center=point;b.size=size;
            }
            Solid(new(11,3.86f,-9),new(3.6f,.27f,3.35f));
            Solid(new(-11,3.86f,6),new(3.6f,.27f,3.35f));
            foreach(int s in new[]{-1,1}){
                foreach(int k in new[]{-1,1})foreach(int j in new[]{-1,1})
                    Solid(new(11*s+k*1.61f,1.94f,(s>0?-9:6)+j*1.47f),new(.18f,3.87f,.18f));
                foreach(float z in new[]{-10f,8f}){
                    var lamp=new GameObject("Maintenance light");
                    lamp.transform.SetParent(bay,false);lamp.transform.localPosition=new Vector3(s*6,9.9f,z);
                    var l=lamp.AddComponent<Light>();l.type=LightType.Point;l.range=16;l.intensity=4.5f;l.color=new Color(1,.9f,.76f);
                    l.shadows=LightShadows.None;
                }
            }
            return bay;
        }
        static void Wear(Transform bone,string label){
            var actor=bone.GetComponentInParent<CoastTarget>().transform;
            var item=Make(label,actor);
            item.position=bone.position;item.SetParent(bone,true);
        }
        public static Transform Uniform(CoastRole role,Transform head,Transform spine,Transform weapon){
            switch(role){
                case CoastRole.Medic:
                    Wear(head,"Infirmary");Wear(spine,"Trauma pouch");break;
                case CoastRole.Worker:
                    Wear(head,"Harbour shell");break;
                case CoastRole.Runner:
                    Wear(head,"Runner wrap");break;
                case CoastRole.Sniper:case CoastRole.Sharpshooter:
                    Wear(spine,"Ghillie");break;
                case CoastRole.Heavy:
                    Wear(spine,"Belt pack");
                    if(weapon){
                        var tip=weapon.Find("Muzzle");
                        if(tip){var barrel=Make("Ventilated rotary assembly",weapon,tip.localPosition-Vector3.forward*.22f);
                            tip.localPosition+=Vector3.forward*.24f;return barrel;}
                    }
                    break;
                case CoastRole.Loki:
                    Wear(head,"Loki filter");
                    if(weapon)ItemModelFactory.Part(weapon,"RX drum",PrimitiveType.Cylinder,new(0,-.134f,.075f),new(.146f,.064f,.146f),ItemModelFactory.Material("RX graphite",new Color32(34,39,42,255)),new(0,0,90));
                    break;
            }
            return null;
        }
    }
}
