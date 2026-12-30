using System.IO;
using UnityEngine;
namespace ProjectTest.Menu{
 internal static class FrostArt{
    static readonly Mesh[] cache=new Mesh[20];
    static Material paint;
    public static GameObject Model(int id,Transform parent){
        if(!cache[id]){
            using var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Frost/Frost").bytes,false));
            for(int i=0;i<id;i++){int count=r.ReadInt32();r.BaseStream.Position+=count*16;}
            int n=r.ReadInt32();var v=new Vector3[n];var c=new Color32[n];var indices=new int[n];
            for(int k=0;k<n;k++){v[k]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());indices[k]=k;c[k]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());}
            var mesh=cache[id]=new Mesh{name="Frost "+id};
            if(n>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices=v;mesh.colors32=c;mesh.triangles=indices;mesh.RecalculateNormals();mesh.UploadMeshData(true);
        }
        var go=new GameObject(id==19?"Frost fir":WinterBook.products[id]);go.layer=parent.gameObject.layer;
        go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=cache[id];
        if(!paint)paint=new Material(Resources.Load<Shader>("Frost/Enamel"));
        go.AddComponent<MeshRenderer>().sharedMaterial=paint;
        return go;
    }
    static readonly Texture2D[] prints=new Texture2D[4];
    static readonly Color32[] dyes={new(165,21,41,255),new(30,128,184,255),new(20,83,64,255),new(62,34,93,255)};
    public static Color Dye(int skin)=>dyes[skin-15];
    public static Texture2D Knit(int skin){
        int index=skin-15;if(prints[index])return prints[index];
        var tex=prints[index]=new Texture2D(256,512,TextureFormat.RGBA32,true);
        Color baseColor=Dye(skin);
        Color trim=index==2?new Color(1,.74f,.25f):index==3?new Color(.25f,.96f,.83f):new Color(.99f,.94f,.87f);
        var pixels=new Color32[256*512];
        for(int y=0;y<512;y++)for(int x=0;x<256;x++){
            int u=Mathf.Abs(x%24-12),v=Mathf.Abs(y%24-12);
            bool line=y%114<4||y%114>109;
            bool print=index switch{0=>u+v==7||u+v==8,1=>u<2||v<2||u==v,2=>u+v<8,_=>Mathf.Abs(v-u)<3};
            Color color= line || (y%114<30 && print)?trim:baseColor;
            pixels[y*256+x]=color*(.89f+.11f*((x+y/2)%2));
        }
        string[] letters={"111101111100100","110101110101101","111101101101111","001001001101111","111100110100111","111100100100111","111010010010010","000000000000000","111100111001111"};
        string alphabet="PROJECT S";int cursor=80;
        for(int y=375;y<394;y++)for(int x=77;x<=178;x++)pixels[y*256+x]=baseColor;
        foreach(char ch in "PROJECT TEST"){
            string letter=letters[alphabet.IndexOf(ch)];
            for(int j=0;j<15;j++)if(letter[j]=='1')for(int i=0;i<6;i++)pixels[(377+3*(4-j/3)+i/2)*256+255-(cursor+j%3*2+i%2)]=trim;
            cursor+=8;
        }
        tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
    }
 }
 internal sealed class WinterStage:MonoBehaviour{
    Material flake;
    void OnDestroy(){if(flake)Destroy(flake);}
    void Start(){
        var drift=new GameObject("Winter drifts / menu only");drift.transform.SetParent(transform,false);
        drift.AddComponent<SolsticeSnow>();
        var tree=FrostArt.Model(19,transform);tree.transform.localPosition=new Vector3(.92f,.1f,.77f);
        var lamp=tree.AddComponent<Light>();lamp.type=LightType.Point;lamp.color=new Color(1,.67f,.33f);lamp.range=2.9f;lamp.intensity=2.2f;
        var snow=new GameObject("Menu flurries");snow.transform.SetParent(transform,false);snow.transform.localPosition=new Vector3(0,3,-.25f);
        snow.transform.localRotation=Quaternion.Euler(90,0,0);
        var system=snow.AddComponent<ParticleSystem>();system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=system.main;main.startLifetime=7;main.startColor=new Color(.91f,.95f,1,.85f);main.startSpeed=new ParticleSystem.MinMaxCurve(.56f,1.15f);
        main.startSize=new ParticleSystem.MinMaxCurve(.005f,.023f);main.maxParticles=680;main.prewarm=true;main.useUnscaledTime=true;
        var shape=system.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(9,6,.1f);
        var e=system.emission;e.rateOverTime=94;
        var noise=system.noise;noise.enabled=true;noise.strength=.13f;noise.frequency=.5f;noise.quality=ParticleSystemNoiseQuality.Low;
        flake=new Material(Resources.Load<Shader>("Frost/Flurry"));
        system.GetComponent<ParticleSystemRenderer>().sharedMaterial=flake;
        var life=system.colorOverLifetime;life.enabled=true;
        var fade=new Gradient();
        fade.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.82f,.91f,1),1)},
                     new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.91f,.12f),new GradientAlphaKey(.72f,.67f),new GradientAlphaKey(0,1)});
        life.color=fade;system.Play();
    }
 }
}
