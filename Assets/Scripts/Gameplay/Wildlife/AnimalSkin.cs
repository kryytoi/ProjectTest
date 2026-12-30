using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
namespace ProjectTest.Gameplay
{
    // One immutable skin per species. Imported from Tools/Wildlife/build.py.
    internal sealed class AnimalSkin
    {
        public Mesh mesh;
        public readonly string[] names;
        public readonly int[] parents;
        public readonly Vector3[] positions;

        internal AnimalSkin(WildKind kind){
            var data=Resources.Load<TextAsset>("Wildlife/"+kind);
            if(!data)throw new FileNotFoundException("Wildlife/"+kind);
            using var reader=new BinaryReader(new MemoryStream(data.bytes));
            Vector3 Point()=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            int n=reader.ReadInt32();
            names=new string[n];parents=new int[n];positions=new Vector3[n];
            var binds=new Matrix4x4[n];
            for(int i=0;i<n;i++){
                names[i]=Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadInt32()));
                parents[i]=reader.ReadInt32();positions[i]=Point();
                binds[i]=Matrix4x4.Translate(-positions[i]);
            }
            int count=reader.ReadInt32();
            var points=new Vector3[count];var normals=new Vector3[count];
            var colors=new Color32[count];var weights=new BoneWeight[count];
            for(int i=0;i<count;i++){
                points[i]=Point();normals[i]=Point();
                colors[i]=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),255);
                int a=reader.ReadByte();float t=reader.ReadSingle();int b=reader.ReadByte();
                if(t>.5f){(a,b)=(b,a);t=1-t;}
                if(a==b)t=0;
                weights[i]=new BoneWeight{boneIndex0=a,boneIndex1=b,weight0=1-t,weight1=t};
            }
            int[] triangles=new int[reader.ReadInt32()];
            for(int i=0;i<triangles.Length;i++)triangles[i]=reader.ReadUInt16();
            mesh=new Mesh{name="Coast "+kind,vertices=points,normals=normals,colors32=colors,triangles=triangles,bindposes=binds,boneWeights=weights};
            mesh.RecalculateBounds();
        }

        internal Dictionary<string,Transform> Attach(Transform parent,Material mat){
            var map=new Dictionary<string,Transform>(names.Length);
            var bones=new Transform[names.Length];
            for(int i=0;i<names.Length;i++){
                var t=new GameObject(names[i]).transform;
                t.SetParent(parents[i]<0?parent:bones[parents[i]],false);
                t.localPosition=positions[i]-(parents[i]<0?Vector3.zero:positions[parents[i]]);
                map.Add(names[i],t);bones[i]=t;
            }
            var skin=parent.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.bones=bones;skin.rootBone=bones[0];skin.quality=SkinQuality.Bone2;
            skin.sharedMesh=mesh;skin.sharedMaterial=mat;
            var bounds=mesh.bounds;bounds.center-=positions[0];bounds.Expand(.75f);
            skin.localBounds=bounds;skin.updateWhenOffscreen=false;
            skin.shadowCastingMode=ShadowCastingMode.On;
            return map;
        }
    }
}
