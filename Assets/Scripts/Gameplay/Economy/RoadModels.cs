using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    // Six closed meshes baked by Tools/Economy/garage.py; the paint and metal
    // use exactly the same vertex format and shader as the existing furniture.
    internal static class RoadModels
    {
        static readonly Dictionary<string,Mesh> meshes=new();
        static Material material;
        static Sprite bench;
        internal static Sprite BenchIcon{
            get {
                if(!bench){
                    var tex=Resources.Load<Texture2D>("Survival/Icons/workbench");
                    bench=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f);
                }
                return bench;
            }
        }
        static GameObject Build(string key,Transform parent){
            if(!material){
                meshes.Clear();
                var asset=Resources.Load<TextAsset>("Economy/Garage");
                using(var r=new BinaryReader(new MemoryStream(asset.bytes,false))){
                    int n=r.ReadInt32();
                    for(int i=0;i<n;++i){string name=r.Label();meshes.Add(name,CoastInteriors.Read(r,name));}
                }
                Resources.UnloadAsset(asset);
                material=new Material(Resources.Load<Shader>("Interiors/Surface")){enableInstancing=true};
            }
            return CoastInteriors.Place(parent,meshes[key],material,Vector3.zero).gameObject;
        }
        internal static GameObject OilCan(Transform parent)=>Build("Oil",parent);
        internal static GameObject Wreck(Transform parent)=>Build("Wreck",parent);
        internal static GameObject Bench()=>Build("Bench",null);
        internal static GameObject Drum(int kind,Transform parent)=>Build("Drum"+kind,parent);
        internal static void Clear(){
            foreach(var m in meshes.Values)if(m)Object.Destroy(m);
            meshes.Clear();
            if(material)Object.Destroy(material);
            if(bench)Object.Destroy(bench);
        }
    }
}
