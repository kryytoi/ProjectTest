using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectTest.Menu
{
    // One skin and two moving attachments. All panels, textile folds and fittings
    // are baked in the same calibrated bind space as Idle, Walk and Run.
    public sealed class ScorpionSkin : MonoBehaviour
    {
        Material finish;
        Texture2D textile;
        readonly List<Mesh> meshes=new();
        public Transform Rotor {get;private set;}
        public Transform Emitter {get;private set;}
        public SkinnedMeshRenderer Suit {get;private set;}

        public void Fit(MaleTextureClothing source)=>Fit(source,false);
        public static Texture2D PortGrain()=>TrailMesh.Grain();
        public void FitKane(MaleTextureClothing source)=>Fit(source,true);
        void Fit(MaleTextureClothing source,bool kane)
        {
            var rig=TrailRig.From(source.BodyRenderers);
            if(rig==null)throw new InvalidDataException("Suit requires the readable Idle rig");
            var shader=Resources.Load<Shader>("Scorpion/Finish");
            finish=new Material(shader){name=kane?"Kane | storm coat and breathing apparatus":"Scorpion | graphite, canvas and ion glass"};
            textile=TrailMesh.Grain();
            finish.SetTexture("_BaseMap",textile);
            var mesh=Load(kane?"Kane":"Operative",rig);
            var skin=new GameObject(kane?"Kane | split storm coat":"Scorpion | field suit").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(transform,false);
            skin.rootBone=transform;
            skin.bones=rig.Bones;
            skin.sharedMesh=mesh;
            skin.sharedMaterial=finish;
            skin.quality=SkinQuality.Bone2;
            skin.localBounds=new Bounds(Vector3.up*.93f,new Vector3(3,2.6f,3.2f));
            Suit=skin;
            if(!kane){
                Rotor=Fitting("Rotor");
                Emitter=Fitting("Emitter");
            }
            foreach(Renderer renderer in source.GetComponentsInChildren<Renderer>(true)) renderer.enabled=false;
        }

        Transform Fitting(string id)
        {
            var t=new GameObject(id).transform;
            t.SetParent(transform,false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=Load(id,null);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=finish;
            return t;
        }

        Mesh Load(string name,TrailRig rig)
        {
            var data=Resources.Load<TextAsset>((name=="Kane"?"Port/":"Scorpion/")+name);
            using var input=new MemoryStream(data.bytes,false);
            using var stream=new GZipStream(input,CompressionMode.Decompress);
            using var r=new BinaryReader(new BufferedStream(stream,65536));
            int n=r.ReadInt32(),count=r.ReadInt32();
            var bone=new int[r.ReadInt32()];
            for(int i=0;i<bone.Length;i++){
                string joint=r.ReadString();
                if(rig==null)continue;
                bone[i]=Array.FindIndex(rig.Bones,t=>t && t.name=="mixamorig:"+joint);
                if(bone[i]<0)throw new InvalidDataException(joint);
            }
            var p=new Vector3[n];
            var normals=new Vector3[n];
            var colors=new Color32[n];
            var uv=new Vector2[n];
            var weights=rig==null?null:new BoneWeight[n];
            for(int i=0;i<n;i++){
                var point=p[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                normals[i]=new Vector3(r.ReadInt16(),r.ReadInt16(),r.ReadInt16())/32767f;
                colors[i]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
                // Bind-space weave does not swim across the fabric as joints rotate.
                uv[i]=new Vector2(point.x+.66f*point.z,point.y-.47f*point.z)*4.5f;
                int a=bone[r.ReadByte()],b=bone[r.ReadByte()];
                float w=r.ReadByte()/255f;
                if(weights!=null)weights[i]=w<=.5f
                    ?new BoneWeight {boneIndex0=a,boneIndex1=b,weight0=1-w,weight1=w}
                    :new BoneWeight {boneIndex0=b,boneIndex1=a,weight0=w,weight1=1-w};
            }
            var indices=new int[count];
            for(int i=0;i<count;i++)indices[i]=r.ReadInt32();
            var mesh=new Mesh {name=name,indexFormat=n>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.vertices=p;mesh.normals=normals;mesh.colors32=colors;mesh.uv=uv;
            if(rig!=null){mesh.bindposes=rig.Binds;mesh.boneWeights=weights;}
            mesh.triangles=indices;
            meshes.Add(mesh);
            return mesh;
        }

        void OnDestroy(){
            foreach(var mesh in meshes)if(mesh)Destroy(mesh);
            if(finish)Destroy(finish);
            if(textile)Destroy(textile);
        }
    }
}
