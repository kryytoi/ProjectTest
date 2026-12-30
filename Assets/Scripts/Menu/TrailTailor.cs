using UnityEngine;
using static UnityEngine.Mathf;
using static ProjectTest.Menu.Finish;
using static ProjectTest.Menu.TrailMesh;

namespace ProjectTest.Menu
{
    /// <summary>Sections measured in the unanimated Idle bind. Ease and folds are in mm.</summary>
    internal sealed class TrailTailor
    {
        private readonly Vector3[] samples;
        internal TrailTailor(TrailRig rig) => samples = rig.Samples;

        private enum Cut { Torso, Leg, Sleeve }
        private struct Section
        {
            public float X, Z, Width, Depth;
            public Vector3 At(float u, float height, float ease = 0, float power = .9f)
            {
                float a = u*Turn;
                return new Vector3(X + Round(Sin(a),power)*(Width + ease), height,
                    Z + Round(Cos(a),power)*(Depth + ease));
            }
        }

        // Fold both sides into one pattern so that even a sparsely sampled band has
        // contributions on the front and back. Sleeves run along the T-pose's X axis.
        private Section Measure(Cut cut, float height)
        {
            float left = Infinity, right = -Infinity, front = -Infinity, back = Infinity;
            foreach (Vector3 p in samples)
            {
                float x = Abs(p.x), y = p.y;
                if (cut == Cut.Sleeve)
                {
                    if (y<1300 || Abs(x-height)>23) continue;
                    x=y;
                }
                else if (Abs(y-height)>22 || (y>1300 && x>182)) continue;
                left = Min(left,x); right = Max(right,x);
                front = Max(front,p.z); back = Min(back,p.z);
            }
            if (cut == Cut.Torso) left = -right;
            if (right <= left || front <= back)
                return cut switch {
                    Cut.Torso => new Section { Width=154,Depth=123,Z=-15 },
                    Cut.Leg => new Section { Width=65,Depth=75,X=89,Z=-24 },
                    _ => new Section { Width=62,Depth=58,X=1423,Z=-60 } };
            return new Section { X=(right+left)/2, Z=(front+back)/2, Width=(right-left)/2, Depth=(front-back)/2 };
        }

        private static float Ripple(float u, float y) =>
            2.7f * Sin(Turn*7*u + y*.009f) + 1.8f * Cos(Turn*11*u - y*.015f);

        internal TrailMesh Shirt()
        {
            var mesh = new TrailMesh();
            // Alternating tight and slack courses form actual ridges at the waist.
            float[] levels = { 1032,1034,1043,1060,1086,1101,1116,1136,1151,1176,1206,1250,1295,1340,1380,1412,1446,1470,1490,1503 };
            float[] ease = { 14,30,31,29,27,27,15,22,15,21,17,15,14,13,13,14,15,14,12,8 };
            var bands = new Section[levels.Length];
            for (int i=0;i<levels.Length;i++) bands[i] = Measure(Cut.Torso,levels[i]);
            // Taper from the shoulder saddle into a neck opening, not a closed cone.
            bands[16].Width = 181;
            bands[17].Width = 153;
            bands[18] = new Section { Width=111, Depth=107, Z=-39 };
            bands[19] = new Section { Width=76, Depth=84, Z=-33 };
            Vector3 Body(float u,int i)
            {
                float a = u*Turn, y = levels[i];
                float drape = Sin(2*a + y*.014f) * 7 + Sin(a*3-y*.016f)*4;
                if (i>=16) drape = -Max(0,Cos(a)) * (i-15)*7;
                return bands[i].At(u,y+drape,ease[i]+Ripple(u,y),.89f);
            }
            mesh.Grid(Finish.Cloth,32,levels.Length-1, Body,true,shading:(u,i) =>
                i switch { 0 or 1 => .56f, 3 or 6 or 8 => .74f, 5 or 7 or 9 => 1.08f, _ => .97f });
            // Stand, rolled edge and turn-down points. The opening dips at the throat.
            Vector3 Collar(float u, int i)
            {
                float a = Turn*u;
                float rx = i switch { 0 => 97, 1 => 96, 2 => 83, 3 => 79, _ => 72 };
                float y = i switch { 0 => 1482, 1 => 1493, 2 => 1536, 3 => 1540, _ => 1524 };
                return new Vector3(rx*Sin(a),y-Max(0,Cos(a))*42,-33+(rx+9)*Cos(a));
            }
            mesh.Grid(Seam,28,4,Collar,true,shading:(u,i) => i==4 ? .35f : i==3 ? 1.3f : 1);
            for (int s=-1; s<=1; s+=2)
            {
                Vector3 point = new(s*58,1426,Body(.045f,16).z+10);
                Vector3 wing = new(s*106,1484,33);
                Vector3 neck = new(s*11,1497,59);
                Vector3 throat = new(s*9,1454,Body(0,16).z+8);
                mesh.Grid(Finish.Cloth,5,4,(u,i) => Vector3.Lerp(Vector3.Lerp(throat,point,u),
                    Vector3.Lerp(neck,wing,u),i/4f) + Vector3.forward*(8*Sin(PI*u)),flip:s<0);
                mesh.Cord(Seam,2,throat,point,wing);
                Sleeve(mesh,s);
            }
            // Placket follows each fold instead of floating in front of the fabric.
            var placket = new Vector3[15];
            for (int i=0;i<placket.Length;i++) placket[i] = Body(0,i+2) + Vector3.forward*3;
            mesh.Strap(Seam,22,6,Vector3.right,placket);
            foreach (int j in new[] { 0,4,8,10,12,14 })
                mesh.Pad(Steel,placket[j]+Vector3.forward*5,new Vector3(10,10,5),Quaternion.identity,sides:8);
            Vector3 pocket = Body(.069f,13) + Vector3.forward * 8;
            Quaternion slope = Quaternion.Euler(-5,19,-3);
            mesh.Pad(Seam,pocket,new Vector3(91,98,14),slope,-.03f,1);
            mesh.Pad(Finish.Cloth,pocket+slope*new Vector3(0,36,8),new Vector3(96,31,9),slope,.04f,1);
            mesh.Pad(Brass,pocket+slope*new Vector3(0,31,14),new Vector3(9,9,4),slope,sides:8);
            return mesh;
        }

        private void Sleeve(TrailMesh mesh, int side)
        {
            float[] levels = { 128,157,187,214,246,264,283,297,308,319,335,351,354,353 };
            float[] allowance = { 7,13,15,13,12,17,11,17,10,15,16,15,13,1 };
            var bands = new Section[levels.Length];
            for (int i=0;i<levels.Length;i++) bands[i]=Measure(Cut.Sleeve,Max(193,levels[i]));
            Vector3 Arm(float u,int i)
            {
                float x=levels[i], a=Turn*u;
                float slack = allowance[i] + 2*Sin(6*a+x*.024f);
                Vector3 p = bands[i].At(u,0,slack);
                float wave = Sin(a*2+x*.02f)*4 + Sin(a)*5;
                return new Vector3(side*(x+wave),p.x,p.z);
            }
            mesh.Grid(Finish.Cloth,20,13,Arm,true,side>0,(u,i) => i switch { 6 or 8 or 13 => .58f, 9 or 12 => .74f, _ => 1 });
            mesh.Grid(Seam,20,2,(u,i) => Arm(u,9+i) + new Vector3(0,Sin(u*Turn),Cos(u*Turn))*2,true,side>0);
        }

        // Close only the flexible areas the rigid guards cannot wrap. Transfer
        // skin weights from the real body on both sides of each joint.
        internal TrailMesh Gussets(bool sleeves)
        {
            var mesh=new TrailMesh();
            if(sleeves){
                float[] level={239,266,301,329,353,372,386,401,414,430,449,470,493,524,561,589,600,622,629};
                float[] roll={-1,4,6,5,8,7,3,7,4,8,5,9,5,6,4,5,8,6,0};
                var rings=new Section[level.Length];
                for(int i=0;i<level.Length;i++)rings[i]=Measure(Cut.Sleeve,level[i]);
                for(int sign=-1;sign<=1;sign+=2){
                    Vector3 Bend(float u,int i){
                        float x=level[i],a=Turn*u;
                        var r=rings[i];
                        float t=InverseLerp(472,633,x);
                        // Taper the cuff as far as the wrist. The hand itself stays free.
                        r.Width=Min(r.Width,Lerp(65,40,t));
                        r.Depth=Min(r.Depth,Lerp(66,41,t));
                        Vector3 p=r.At(u,0,roll[i]+1.6f*Sin(a*5+x*.046f),.95f);
                        return new Vector3(sign*(x+Sin(a*2-x*.026f)*(i>15?1.8f:6)),p.x,p.z);
                    }
                    mesh.Grid(Finish.Cloth,16,level.Length-1,Bend,true,sign>0,(u,i)=>
                        i switch {6 or 8 or 10 or 18=>.62f,4 or 7 or 11=>1.15f,_=>.94f});
                    foreach(int edge in new[]{3,12,16}){
                        mesh.Grid(Seam,16,1,(u,i)=>Bend(u,edge+i)+new Vector3(0,Sin(u*Turn),Cos(u*Turn))*1.6f,true,sign>0);
                    }
                }
                // A short standing collar under the upper edge of the vest.
                float[] y={1330,1370,1410,1440,1463,1480,1497,1516,1524,1522};
                float[] w={169,175,179,174,150,119,89,80,78,66};
                float[] d={106,114,118,116,112,106,92,87,85,77};
                mesh.Grid(Finish.Cloth,24,y.Length-1,(u,i)=>{
                    float a=Turn*u;
                    return new Vector3(Sin(a)*w[i],y[i]-Max(0,Cos(a))*i*3.1f,-34+d[i]*Cos(a));
                },true,shading:(u,i)=>i switch{6 or 9=>.6f,8=>1.18f,_=>.96f});
            }else{
                float[] y={378,424,467,485,507,522,544,563,576,597,616,645,688,750,803,848,882,914,943,969};
                float[] roll={0,4,5,3,7,4,9,6,10,5,8,6,3,3,4,4,5,7,6,1};
                var limb=new Section[y.Length];
                for(int i=0;i<y.Length;i++)limb[i]=Measure(Cut.Leg,y[i]);
                for(int side=-1;side<=1;side+=2){
                    Vector3 Knee(float u,int i){
                        float a=Turn*u;
                        var p=limb[i].At(u,y[i]+5*Sin(a*2+y[i]*.024f),roll[i]+1.6f*Cos(a*7+i*.22f),.96f);
                        p.x=side*Max(p.x,1.8f);
                        return p;
                    }
                    mesh.Grid(Finish.Cloth,18,y.Length-1,Knee,true,side<0,(u,i)=>i switch{
                        3 or 5 or 7 or 9=>.63f,4 or 6 or 8=>1.07f,_=>.87f});
                    mesh.Grid(Seam,18,1,(u,i)=>Knee(u,9+i)+new Vector3(side*Sin(u*Turn),0,Cos(u*Turn))*2,true,side<0);
                }
                float[] seat={885,914,938,973,1024,1064};
                var bands=new Section[seat.Length];
                for(int j=0;j<seat.Length;j++)bands[j]=Measure(Cut.Torso,seat[j]);
                mesh.Grid(Finish.Cloth,22,seat.Length-1,(u,i)=>bands[i].At(u,
                    seat[i]+Abs(Sin(Turn*u))*Max(0,961-seat[i]),4+Ripple(u,seat[i]),.95f),true);
            }
            return mesh;
        }

        internal TrailMesh Trousers()
        {
            var mesh = new TrailMesh();
            float[] seat = { 903,927,949,980,1010,1044,1071,1091,1095 };
            var waist = new Section[seat.Length];
            for (int i=0;i<seat.Length;i++) waist[i]=Measure(Cut.Torso,seat[i]);
            mesh.Grid(Finish.Cloth,28,seat.Length-1,(u,i) => {
                float crotch = Pow(Abs(Sin(u*Turn)),.8f) * Max(0, 958-seat[i]);
                return waist[i].At(u,seat[i]+crotch,i==8 ? 0 : 11+Ripple(u,seat[i]),.79f);
            },true);
            mesh.Grid(Dark,28,2,(u,i) => waist[5+i].At(u,seat[5+i],15,.8f),true);
            mesh.Pad(Steel,waist[6].At(0,1067,17),new Vector3(52,35,9),Quaternion.identity);
            for (int s=-1; s<=1; s+=2) Leg(mesh,s);
            return mesh;
        }

        private void Leg(TrailMesh mesh, int s)
        {
            float[] levels = { 184,192,216,235,249,267,284,302,343,392,455,496,518,539,555,571,593,617,643,659,684,725,780,831,872,913,947,980,1004 };
            float[] ease = { 3,6,9,21,13,24,15,23,20,18,17,18,24,15,22,16,17,16,23,14,20,19,16,16,16,14,11,8,2 };
            var bands = new Section[levels.Length];
            for (int i=0;i<levels.Length;i++) bands[i] = Measure(Cut.Leg,levels[i]);
            Vector3 LegPoint(float u,int i)
            {
                float a=Turn*u, y=levels[i];
                float wave = 7*Sin(a*2 + y*.022f + s*.55f) + 5*Sin(a + y*.011f);
                float slack = ease[i] + Ripple(u,y+s*15);
                Vector3 p = bands[i].At(u,y+wave,slack,.89f);
                p.x = s * Max(1,p.x);
                return p;
            }
            mesh.Grid(Finish.Cloth,22,levels.Length-1,LegPoint,true,s<0,(u,i) =>
                i switch { 4 or 6 or 13 or 15 or 19 => .63f, 3 or 5 or 12 or 18 => 1.1f, _ => .94f });
            var seam = new Vector3[23];
            for (int i=0;i<seam.Length;i++) seam[i] = LegPoint(.267f,i+2) + Vector3.right*s;
            mesh.Cord(Seam,2.1f,seam);
            // Gusseted, bellows-pleated cargos, turned slightly forward to wrap the thigh.
            Vector3 center = LegPoint(.197f,23) - Vector3.up*8;
            Quaternion q = Quaternion.Euler(0,69*s,-4*s);
            Vector3 At(float x,float y,float z) => center + q*new Vector3(x,y,z);
            mesh.Pad(Seam,center,new Vector3(135,152,43),q,-.05f,2);
            mesh.Pad(Finish.Cloth,At(0,-5,18),new Vector3(115,130,21),q,.01f,2);
            mesh.Pad(Seam,At(0,-12,28),new Vector3(28,102,9),q,.14f,1);
            mesh.Pad(Finish.Cloth,At(0,55,26),new Vector3(139,48,18),q,.05f,1.4f);
            mesh.Stitches(At(-52,42,36),At(52,42,36));
            for(int k=-1;k<=1;k+=2)
                mesh.Pad(Steel,At(k*39,55,36),new Vector3(11,11,5),q,sides:8);
            // Reinforced knees hug the moving folds rather than using rigid pads.
            mesh.Grid(Seam,9,7,(u,i) => {
                float arc=(u-.5f)*.32f;
                return LegPoint(arc,12+i) + new Vector3(s*Sin(arc*Turn),0,Cos(arc*Turn))*3;
            },flip:s<0);
        }
    }
}
