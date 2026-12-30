using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using ProjectTest.Menu;
namespace ProjectTest.Gameplay
{
    // All coordinates and resource IDs stay in the original Coast coordinate system.
    internal static class CoastFoliage
    {
        public static float GrassDistance => GamePreferences.Quality == 0 ? 38f
            : GamePreferences.Quality == 1 ? 56f
            : GamePreferences.Quality == 2 ? 76f : 98f;

        public static void ApplyQuality(Material leaves)
        {
            if (leaves) leaves.SetFloat("_GrassFade", GrassDistance);
        }

        public static Material CreateLeaves()
        {
            var mat=new Material(Resources.Load<Shader>("Coast/Understory")){name="Meadow clumps",enableInstancing=true};
            mat.SetTexture("_BaseMap",Resources.Load<Texture2D>("CoastLink/SaltMeadow"));
            ApplyQuality(mat);
            return mat;
        }
        public static Material CreateBark()
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Coast bark",enableInstancing=true};
            m.SetTexture("_BaseMap",Resources.Load<Texture2D>("Coast/Surface/Larch"));
            m.SetColor("_BaseColor",new Color(.51f,.46f,.42f));
            m.SetFloat("_Smoothness",.12f);
            return m;
        }
        public static void Surface(Material m)
        {
            m.SetTexture("_Habitat",Resources.Load<Texture2D>("CoastLink/Weathering"));
            m.SetTexture("_Leaf",Resources.Load<Texture2D>("Coast/Surface/leafy_grass_diff"));
            m.SetTexture("_NormalGL",Resources.Load<Texture2D>("Coast/Surface/leafy_grass_nor_gl"));
            m.SetTexture("_Earth",Resources.Load<Texture2D>("Coast/Surface/grass_ground_diff"));
        }
        // Stream grass root positions from a flora mesh into spatial 24m tiles.
        public static void Gather(Dictionary<Vector2Int,List<Vector3>> tiles,BinaryReader r,string label)
        {
            int n=r.ReadInt32();
            var xyz=new Vector3[n];
            for(int j=0;j<n;j++)
            {
                xyz[j]=r.Vec();
                r.ReadSingle();r.ReadSingle();
            }
            int subMeshes=r.ReadInt32();
            bool low=GamePreferences.Quality==0;
            for(int s=0;s<subMeshes;s++)
            {
                r.ReadInt32();
                var ix=r.Indices();
                for(int j=0;j+2<ix.Length;j+=3)
                {
                    if(low && (j%9==0))continue;
                    var a=xyz[ix[j]];var b=xyz[ix[j+1]];var c=xyz[ix[j+2]];
                    if(b.y>a.y)(b,a)=(a,b);
                    if(c.y>a.y)(c,a)=(a,c);
                    var root=(b+c)*.5f-Vector3.up*.034f;
                    var key=new Vector2Int(Mathf.FloorToInt(root.x/24f),Mathf.FloorToInt(root.z/24f));
                    if(!tiles.TryGetValue(key,out var list))tiles[key]=list=new List<Vector3>(128);
                    list.Add(root);
                }
            }
        }
        // Replace the broad triangular blades in each original patch (or gathered roots) with tuft cutouts.
        public static Mesh Meadow(string name,Vector3[] points,int[] indices)
        {
            bool fromRoots=indices==null;
            int count=fromRoots ? (points!=null ? points.Length : 0) : (indices.Length/3);
            var p=new Vector3[count*4];var tex=new Vector2[count*4];
            var colors=new Color32[count*4];var faces=new int[count*6];
            bool shortGrass=name.Contains("Short");
            for(int j=0;j<count;j++)
            {
                Vector3 root;
                float rawHeight;
                if(fromRoots)
                {
                    root=points[j];
                    rawHeight=shortGrass?.46f:.66f;
                }
                else
                {
                    var a=points[indices[j*3]];var b=points[indices[j*3+1]];var c=points[indices[j*3+2]];
                    if(b.y>a.y)(b,a)=(a,b);
                    if(c.y>a.y)(c,a)=(a,c);
                    root=(b+c)*.5f-Vector3.up*.034f;
                    rawHeight=(a.y-root.y)*1.43f+.2f;
                }
                // Use the original world root so thinning out the field on Low keeps the remaining tufts stable.
                float seed=root.x*4.0171f+root.z*6.3427f;
                float r=Mathf.Repeat(seed*.75487766f,1);
                float toss=Mathf.Repeat(root.z*9.728f-root.x*1.193f,1);
                float patch=Mathf.PerlinNoise(root.x*.09f,root.z*.09f);
                float micro=Mathf.PerlinNoise(root.x*.69f,root.z*.69f);
                float spread=(toss<.25f?1.13f:.52f)*r;
                root.x+=Mathf.Sin(seed)*spread;root.z+=Mathf.Cos(seed)*spread;
                root.y-=.046f+spread*.065f+.025f*toss;
                var h=Mathf.Clamp(rawHeight,shortGrass?.38f:.46f,shortGrass?.59f:.94f)*(.48f+.34f*r+.54f*micro);
                float angle=toss*6.283185f+root.z;
                var side=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(.20f+h*.26f)*(.86f+.36f*toss);
                var heel=side*(.70f+.18f*micro)+Vector3.up*((r-.5f)*.085f);
                var top=root+Vector3.up*h+new Vector3(.22f*r-.05f,0,.09f-r*.18f);
                int k=j*4,t=j*6;
                p[k]=root-heel;p[k+1]=root+heel;p[k+2]=top+side;p[k+3]=top-side;
                float u=toss>.50f?.50f:0;
                tex[k]=new Vector2(u+.006f,.002f);tex[k+1]=new Vector2(u+.494f,.002f);
                tex[k+2]=new Vector2(u+.494f,.486f);tex[k+3]=new Vector2(u+.006f,.486f);
                float warm=Mathf.Lerp(.67f,1.15f,patch);
                var col=new Color((.52f+.42f*r)*warm,.64f+.33f*r,(.50f+.32f*r)*(1.94f-warm));
                colors[k]=colors[k+1]=colors[k+2]=colors[k+3]=col;
                faces[t]=k;faces[t+1]=k+1;faces[t+2]=k+2;faces[t+3]=k;faces[t+4]=k+2;faces[t+5]=k+3;
            }
            var mesh=new Mesh{name=name,indexFormat=p.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.vertices=p;mesh.uv=tex;mesh.colors32=colors;mesh.triangles=faces;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);return mesh;
        }
        public static bool Broadleaf(string n)=>n=="C8_Alder" || n=="C8_Birch" || n=="C8_Willow" || n=="C8_Apple" || n=="C8_Hazel" || n=="Juniper_Heath";

        // One mesh per species. Two submeshes join tapered branch sections and leafy sprays.
        public static Mesh Tree(string name,Bounds source,bool distant)
        {
            int seed=83;foreach(char ch in name)seed=unchecked(seed*31+ch);
            var rand=new System.Random(seed);
            float R(float min,float max)=>min+(float)rand.NextDouble()*(max-min);
            float height=source.max.y;
            float radius=(source.extents.x+source.extents.z)*.47f;
            bool shrub=height<2.5f,willow=name=="C8_Willow",birch=name=="C8_Birch";
            var verts=new List<Vector3>();var uv=new List<Vector2>();var tint=new List<Color32>();
            var bark=new List<int>();var leaves=new List<int>();
            void Point(Vector3 p,float x,float y, Color color){verts.Add(p);uv.Add(new Vector2(x,y));tint.Add(color);}
            void Branch(Vector3 a,Vector3 b,float ra,float rb,int sides)
            {
                var q=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
                int start=verts.Count;
                for(int j=0;j<=sides;j++)
                {
                    float f=(float)j/sides;
                    var d=q*new Vector3(Mathf.Cos(f*6.283185f),0,Mathf.Sin(f*6.283185f));
                    Point(a+d*ra,f,a.y*.5f,Color.white);Point(b+d*rb,f,b.y*.5f,Color.white);
                    if(j==0)continue;
                    int k=start+j*2;
                    bark.Add(k-2);bark.Add(k-1);bark.Add(k);bark.Add(k);bark.Add(k-1);bark.Add(k+1);
                }
            }
            void Spray(Vector3 basePoint, Vector3 direction,float w,Color color)
            {
                Vector3 side=Vector3.Cross(direction,Vector3.up).normalized*w;
                if(side.sqrMagnitude<.0001f)side=Vector3.right*w;
                int k=verts.Count;
                Point(basePoint-side,.005f,.504f,color);Point(basePoint+side,.995f,.504f,color);
                Point(basePoint+direction+side,.995f,.996f,color);Point(basePoint+direction-side,.005f,.996f,color);
                leaves.Add(k);leaves.Add(k+1);leaves.Add(k+2);leaves.Add(k);leaves.Add(k+2);leaves.Add(k+3);
            }
            float thickness=Mathf.Clamp(height*.025f,.045f,.21f);
            var top=new Vector3(R(-.08f,.08f)*radius,height*.94f,R(-.09f,.09f)*radius);
            Branch(Vector3.down*.24f,top,thickness,.019f,distant?5:9);
            int arms=shrub?10:17;
            for(int i=0;i<arms;i++)
            {
                float f=(i+.3f)/arms,theta=i*2.4f+R(-.26f,.26f);
                Vector3 axis=new Vector3(Mathf.Cos(theta),0,Mathf.Sin(theta));
                float reach=radius*R(.57f,.91f)*Mathf.Sqrt(1-f*f);
                var join=top*Mathf.Lerp(shrub?.025f:birch?.32f:.215f,.89f,f);
                var elbow=join+axis*reach*.48f+Vector3.up*height*.094f;
                var tip=join+axis*reach+Vector3.up*height*R(.10f,.17f);
                Branch(join,elbow,thickness*.46f,thickness*.23f,5);
                Branch(elbow,tip,thickness*.24f,.014f,4);
                int clusters=distant?3:6;
                for(int j=0;j<clusters;j++)
                {
                    var fork=Vector3.Lerp(elbow,tip,(j+.4f)/clusters);
                    float phi=theta+j*2.4f;
                    Vector3 radial=new Vector3(Mathf.Cos(phi),0,Mathf.Sin(phi));
                    var end=fork+radial*radius*.24f+Vector3.up*R(-.08f,.24f)*radius;
                    if(!distant)Branch(fork,end,.028f,.006f,3);
                    float value=R(.59f,.99f);
                    var color=new Color(value*.91f,value,willow?value:value*.85f);
                    int sprays=distant?2:5;
                    for(int s=0;s<sprays;s++)
                    {
                        float a=phi+s*2.40f;
                        float size=radius*(distant?.59f:.36f);
                        var dir=new Vector3(Mathf.Cos(a)*.67f,willow?R(-1.3f,.21f):R(-.32f,1.04f),Mathf.Sin(a)*.67f)*size;
                        Spray(end-dir*.21f,dir,size*R(.68f,1.15f),color);
                    }
                }
            }
            var mesh=new Mesh{name=name+(distant?" far":" canopy")};
            mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetColors(tint);mesh.subMeshCount=2;
            mesh.SetTriangles(bark,0);mesh.SetTriangles(leaves,1);mesh.RecalculateNormals();
            mesh.UploadMeshData(true);return mesh;
        }
    }
}
