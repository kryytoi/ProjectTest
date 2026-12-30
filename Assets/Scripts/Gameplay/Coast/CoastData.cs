using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
namespace ProjectTest.Gameplay
{
    // Geometry is baked once from the source FBX. No runtime FBX importer or Terrain dependency.
    internal static class CoastData
    {
        public static BinaryReader Open(string id)
        {
            var data=Resources.Load<TextAsset>("Coast/"+id);
            if(!data)throw new FileNotFoundException("Coast geometry missing",id);
            var buffer=data.bytes;
            Resources.UnloadAsset(data);
            return new BinaryReader(new BufferedStream(new GZipStream(new MemoryStream(buffer,false),CompressionMode.Decompress),65536));
        }
        public static Vector3 Vec(this BinaryReader input) => new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
        public static string Label(this BinaryReader input) => System.Text.Encoding.UTF8.GetString(input.ReadBytes(input.ReadInt32()));
        public static int[] Indices(this BinaryReader input)
        {
            var ix=new int[input.ReadInt32()];
            var bytes=input.ReadBytes(ix.Length*4);
            Buffer.BlockCopy(bytes,0,ix,0,bytes.Length);
            return ix;
        }
        // Split only overly long runway triangles. Midpoints lie on the source plane.
        static int[] SafeCollider(Vector3[] xyz,int[] faces,out Vector3[] positions)
        {
            var points=new System.Collections.Generic.List<Vector3>(xyz);
            var indices=new System.Collections.Generic.List<int>(faces.Length);
            void Emit(int a,int b,int c)
            {
                var ab=(points[a]-points[b]).sqrMagnitude;
                var ac=(points[a]-points[c]).sqrMagnitude;
                var bc=(points[b]-points[c]).sqrMagnitude;
                if(ab<=240100 && ac<=240100 && bc<=240100)
                {indices.Add(a);indices.Add(b);indices.Add(c);return;}
                if(ac>=ab && ac>=bc)(a,b,c)=(c,a,b);
                else if(bc>=ab)(a,b,c)=(b,c,a);
                int mid=points.Count;points.Add((points[a]+points[b])*.5f);
                Emit(a,mid,c);Emit(mid,b,c);
            }
            for(int j=0;j<faces.Length;j+=3)Emit(faces[j],faces[j+1],faces[j+2]);
            positions=points.ToArray();
            return indices.ToArray();
        }
        public static Mesh ReadMesh(BinaryReader r,string name,Material[] palette,out Material[] materials,bool keepCpu=false,Material tufts=null)
        {
            int n=r.ReadInt32();
            var mesh=new Mesh{name=name,indexFormat=n>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16};
            var xyz=new Vector3[n];
            if(palette==null)
            {
                for(int j=0;j<n;j++) xyz[j]=r.Vec();
                var ix=r.Indices();
                if(name.Contains("Runway"))ix=SafeCollider(xyz,ix,out xyz);
                mesh.vertices=xyz;mesh.triangles=ix;materials=null;
                return mesh;
            }
            var uv=new Vector2[n];
            for(int j=0;j<n;j++) {xyz[j]=r.Vec();uv[j]=new Vector2(r.ReadSingle(),r.ReadSingle());}
            var count=r.ReadInt32();mesh.subMeshCount=count;materials=new Material[count];
            if(tufts && count==1 && !name.Contains("Stones"))
            {
                r.ReadInt32();materials[0]=tufts;
                UnityEngine.Object.Destroy(mesh);
                return CoastFoliage.Meadow(name,xyz,r.Indices());
            }
            mesh.vertices=xyz;mesh.uv=uv;
            for(int j=0;j<count;j++)
            {
                materials[j]=palette[r.ReadInt32()];
                mesh.SetTriangles(r.Indices(),j,false);
            }
            mesh.RecalculateBounds();mesh.RecalculateNormals();
            if(!keepCpu)mesh.UploadMeshData(true);
            return mesh;
        }
        static void TuneSurface(Material m,string name)
        {
            var n=name.ToLowerInvariant();
            if(n.Contains("sea") || n.Contains("water"))
            {
                m.SetFloat("_Smoothness",.78f);m.SetFloat("_Metallic",.05f);
            }
            else if(n.Contains("metal") || n.Contains("iron") || n.Contains("steel") || n.Contains("tin") || n.Contains("barrel") || n.Contains("car") || n.Contains("fence"))
            {
                m.SetFloat("_Smoothness",.36f);m.SetFloat("_Metallic",.24f);
            }
            else if(n.Contains("road") || n.Contains("asphalt") || n.Contains("runway") || n.Contains("concrete") || n.Contains("tarmac"))
            {
                m.SetFloat("_Smoothness",.22f);m.SetFloat("_Metallic",0f);
            }
            else if(n.Contains("rock") || n.Contains("stone") || n.Contains("basalt") || n.Contains("greywacke") || n.Contains("lichen") || n.Contains("outcrop") || n.Contains("cliff"))
            {
                m.SetFloat("_Smoothness",.18f);m.SetFloat("_Metallic",0f);
            }
            else if(n.Contains("fir") || n.Contains("pine") || n.Contains("bark") || n.Contains("wood") || n.Contains("timber") || n.Contains("snag") || n.Contains("leaf") || n.Contains("bough") || n.Contains("crown"))
            {
                m.SetFloat("_Smoothness",.11f);m.SetFloat("_Metallic",0f);
            }
            else
            {
                m.SetFloat("_Smoothness",.15f);m.SetFloat("_Metallic",0f);
            }
        }
        static int WorldSurfaceMode(string name)
        {
            if (name == "C8_Meadow" || name.StartsWith("C8_Detail_")) return 0;
            if (name == "C8_ChalkLane") return 1;
            if (name == "PT | Track ballast" || name == "PT | Grass and grit verge" ||
                name == "PT | Crushed gravel" || name == "PT | Mineral earth" || name == "NF_Soil") return 2;
            if (name == "C8_Pad" || name.StartsWith("C8_Tarmac")) return 3;
            return -1;
        }
        static Color Weathered(string name,Vector3 rgb){
            // Preserve sign contrast and route markers even with post FX disabled.
            switch(name){
                case "NF_Violet":return new Color32(64,74,78,255);
                case "NF_Lilac":return new Color32(124,133,126,255);
                case "NF_Live":return new Color32(121,151,117,255);
                case "NF_Safety":case "NF_Light":case "NF_WS03Pilot":return new Color32(177,130,68,255);
                case "NF_RailRed":case "NF_Beacon":return new Color32(137,68,48,255);
                case "NF_BlueLens":case "NF_Shield":return new Color32(78,100,103,255);
            }
            float l=Vector3.Dot(rgb,new Vector3(.2126f,.7152f,.0722f));
            var v=Vector3.Lerp(rgb,new Vector3(l,l,l),.35f);
            return new Color(v.x*.92f,v.y*.9f,v.z*.86f).gamma;
        }
        public static Material[] Palette()
        {
            using var r=Open("Palette");var a=new Material[r.ReadInt32()];
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            var sodShader=Resources.Load<Shader>("Coast/Sod");
            for(int j=0;j<a.Length;j++)
            {
                var name=r.Label();var tx=r.Label();var rgb=r.Vec();
                int surfaceMode=WorldSurfaceMode(name);
                if(surfaceMode>=0 && sodShader!=null)
                {
                    var sod=new Material(sodShader){name=name,enableInstancing=true};
                    sod.SetFloat("_SurfaceMode",surfaceMode);
                    if(tx.Length>0)
                    {
                        sod.SetTexture("_BaseMap",Resources.Load<Texture2D>("Coast/Surface/"+tx));
                        sod.SetColor("_TintColor",Color.white);
                    }
                    else
                    {
                        sod.SetTexture("_BaseMap",Texture2D.whiteTexture);
                        sod.SetColor("_TintColor",Weathered(name,rgb));
                    }
                    CoastFoliage.Surface(sod);a[j]=sod;continue;
                }
                var m=new Material(shader){name=name,enableInstancing=true};
                TuneSurface(m,name);
                m.SetFloat("_Cull",0);
                if(tx.Length>0){m.SetTexture("_BaseMap",Resources.Load<Texture2D>("Coast/Surface/"+tx));m.SetColor("_BaseColor",new Color(.925f,.91f,.875f));}
                else m.SetColor("_BaseColor",Weathered(name,rgb));
                if(name.Contains("Fir crown") || name.Contains("Fir bough"))
                {m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.42f);m.EnableKeyword("_ALPHATEST_ON");m.renderQueue=2450;}
                a[j]=m;
            }
            return a;
        }
        public static IslandMapData Map(IslandMapData original)
        {
            var data=UnityEngine.Object.Instantiate(original);
            data.Origin=new Vector2(-2009,-1442);data.Size=new Vector2(4032,2856);
            data.NorthIsNegativeZ=true;
            data.MapTexture=Resources.Load<Texture2D>("Coast/CoastChart");
            using var r=Open("Markers");
            data.Markers=new IslandMapMarker[r.ReadInt32()+1];
            data.Markers[data.Markers.Length-1]=new IslandMapMarker{Id="kane",Title="К-17 • Рычаг",Position=KanePort.Entrance,Color=TouchHud.Ice};
            for(int j=0;j<data.Markers.Length-1;j++)
            {
                var n=r.Label();data.Markers[j]=new IslandMapMarker{Id=n,Title=n,Position=r.Vec(),Color=TouchHud.Ice};
            }
            return data;
        }
    }
}
