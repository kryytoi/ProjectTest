using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace ProjectTest.Menu
{
    // Belongs to the chair stage only. Local coordinates in metres. Mirskoy lane
    // is graded and skewed relative to the deck, so snow follows its survey.
    internal sealed class SolsticeSnow:MonoBehaviour
    {
        Mesh snow;
        Material crystal;
        static readonly float[] east={.141f,.13f,.132f,.137f,.158f,.171f,.205f,.223f,.262f};
        static readonly float[] west={.387f,.364f,.355f,.345f,.349f,.346f,.36f,.361f,.37f};
        static float Grade(float[] profile,float v){
            int i=Clamp(FloorToInt(v),0,profile.Length-2);
            return Lerp(profile[i],profile[i+1],v-i);
        }
        static float Wave(float x,float z)=>PerlinNoise(x*.9f+10,z*.76f+35)-.5f;
        static float Ridge(float d)=>Exp(-d*d);
        void Awake()
        {
            var points=new List<Vector3>(8000);
            var triangles=new List<int>(42000);
            var color=new List<Color32>(8000);
            void Grid(int columns,int rows,System.Func<float,float,Vector4> sample,bool reverse=false){
                int first=points.Count;
                for(int j=0;j<=rows;j++)for(int i=0;i<=columns;i++){
                    var p=sample(i/(float)columns,j/(float)rows);
                    points.Add(new Vector3(p.x,p.y,p.z));
                    color.Add(new Color32((byte)(255*Clamp01(p.w)),0,0,255));
                    if(i==columns||j==rows)continue;
                    int a=first+j*(columns+1)+i,b=a+1,c=a+columns+1,d=c+1;
                    triangles.Add(a);triangles.Add(reverse?b:c);triangles.Add(reverse?c:b);
                    triangles.Add(b);triangles.Add(reverse?d:c);triangles.Add(reverse?c:d);
                }
            }
            // Two compressed wheel tracks break through the thinner snow between
            // irregular ridges. The boots and chair stay on exposed planks.
            Grid(56,85,(u,v)=>{
                float run=-3.71f+v*(15+v*13);
                float t=(run+3.71f)/2.441f;
                float cross=Lerp(-7.12f,1.25f,u);
                float x=-1.818f+.1565f*(run+3.71f)+cross,z=run-.1565f*cross;
                float line=Clamp01(-cross/4.772f);
                float ground=Lerp(Grade(east,t),Grade(west,t),line)+Max(0,run-15.82f)*.011f;
                float crinkle=Wave(x*6,z*5), wind=Wave(x,z);
                float drift=Ridge((cross+.049f+wind*.42f)/(.43f+.141f*Sin(z*2.7f)))+
                    Ridge((cross+4.81f+wind*.68f)/.72f);
                float lip=Ridge((cross+.88f+Sin(z*2.1f)*.22f)/.39f)*Ridge((z-3)/3.3f);
                float depth=.019f+.033f*wind+crinkle*.021f+(.236f+.26f*Wave(x*.84f,z*.57f)+.067f*Sin(z*1.72f))*drift+.08f*lip;
                float dx=Abs(cross+2.42f+.082f*Sin(z*.73f)+.045f*Sin(z*1.27f));
                float track=Ridge((dx-.82f)/.152f);
                depth-=track*(.054f+.02f*crinkle);
                float rim=Max(cross,-4.77f-cross);
                depth-=Max(0,rim-.36f)*.31f;
                depth-=Max(0,run-18)*.14f;
                return new Vector4(x,ground+depth,z,.78f+.31f*depth-.52f*track+.19f*wind-.16f*Max(rim,0));
            });
            void Bank(float x0,float z0,float width,float depth,float rise,float baseY,int nx,int nz){
                Grid(nx,nz,(u,v)=>{
                    float a=2*u-1,b=2*v-1;
                    float x=x0+a*width,z=z0+b*depth;
                    float frost=Wave(x*2,z*2);
                    float roll=1-a*a-b*b+.19f*frost+.094f*Sin(7*a+4*b);
                    float crest=Clamp01(roll);
                    float y=baseY+rise*(.72f*Pow(crest,1.31f)+.29f*crest*Ridge((a+.15f+.18f*Sin(b*4))/.41f));
                    y+=rise*crest*(.18f*frost+.053f*Sin(b*8+a*11));
                    y+=Min(0,roll)*.165f;
                    return new Vector4(x,y,z,.51f+.45f*crest+.19f*frost);
                });
            }
            Bank(-.77f,1.34f,1.46f,.91f,.265f,.055f,22,10);
            Bank(.47f,1.46f,1.27f,1.19f,.29f,.015f,23,11);
            Bank(1.59f,.16f,.53f,1.86f,.29f,.061f,12,23);
            Bank(1.28f,-.89f,.52f,.54f,.121f,.066f,10,10);
            Bank(-1.27f,-.76f,.315f,.823f,.165f,.083f,12,16);
            Bank(-1.075f,.29f,.31f,.423f,.114f,.081f,10,9);
            Bank(.843f,.19f,.59f,.305f,.042f,.081f,14,9);
            Bank(.51f,-1.47f,.92f,.435f,.082f,.074f,19,9);
            Bank(2.6f,3.98f,3.25f,3.33f,.49f,-.1f,16,18);
            Bank(2.49f,9.23f,2.1f,3.32f,.74f,-.025f,15,12);
            Bank(-6.48f,3.9f,1.77f,2.91f,.66f,.014f,16,11);
            // Narrow caps collecting on the upper surface of the decorated boughs.
            for(int tier=0;tier<8;tier++){
                float r=.49f-.049f*tier,y=.22f+tier*.208f;
                for(int j=0;j<14;j++){
                    if((j+2*tier)%5==0)continue;
                    float theta=j*(PI/7)+.17f*tier;
                    float stem=Sin(theta),tip=Cos(theta);
                    Grid(4,4,(s,t)=>{
                        float a=s*2-1;
                        float length=Lerp(r*.45f,r+.021f,t);
                        float spread=a*Lerp(.068f,.012f,t)*(.56f+r);
                        float cap=Sin(t*PI)*.035f+.022f-.048f*a*a;
                        float h=y-.032f+(r-length)*.362f/(r-.029f)+cap;
                        return new Vector4(.92f+stem*length+tip*spread,h,.77f+tip*length-stem*spread,.57f+.38f*t-.2f*a*a);
                    });
                }
            }
            snow=new Mesh{name="Mirskoy / settled snow"};
            snow.SetVertices(points);snow.SetColors(color);snow.SetTriangles(triangles,0);snow.RecalculateNormals();
            snow.RecalculateBounds();snow.UploadMeshData(true);
            crystal=new Material(Resources.Load<Shader>("Frost/Drifts")){name="Moonlight / hoarfrost"};
            crystal.SetTexture("_Surface",Resources.Load<Texture2D>("CoastLink/Weathering"));
            gameObject.AddComponent<MeshFilter>().sharedMesh=snow;
            var draw=gameObject.AddComponent<MeshRenderer>();
            draw.sharedMaterial=crystal;
            draw.shadowCastingMode=ShadowCastingMode.Off;
        }
        void OnDestroy(){
            if(snow)Destroy(snow);
            if(crystal)Destroy(crystal);
        }
    }
}