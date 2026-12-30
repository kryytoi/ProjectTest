using UnityEngine;
using static UnityEngine.Mathf;
using static ProjectTest.Menu.Finish;
using static ProjectTest.Menu.TrailMesh;

namespace ProjectTest.Menu
{
    internal static class TrailGear
    {
        private static readonly Finish Rubber = new(0x211e1a,.13f);
        private static readonly Finish Upper = new(0xffffff,-.32f,dye:true);
        private static readonly Finish Canvas = new(0x79734c);
        private static readonly Finish Webbing = new(0x49432e);
        internal static readonly Vector3 PackCenter = new(0,1320,-241);
        internal static readonly Vector3 PocketCenter = new(0,-57,-99);

        internal static TrailMesh Boots()
        {
            var mesh = new TrailMesh();
            Boot(mesh,-1); Boot(mesh,1);
            return mesh;
        }

        private static void Boot(TrailMesh mesh, int side)
        {
            // The last follows the outward toe angle on the Idle bind. The laces,
            // tongue and eyelets use the same upper contours as the quarters.
            Vector3 At(float x,float y,float z) => new(side*(86 + .075f*(z+38) + x), y, z);
            Vector3 Last(float u,float y,float width,float heel,float toe,float power)
            {
                float a=u*Turn;
                float t=(Round(Cos(a),power)+1)*.5f;
                float z=Lerp(heel,toe,t);
                float swell=1+.12f*Sin((t-.32f)*PI);
                return At(Round(Sin(a),power)*width*swell,y,z);
            }
            // Tread blocks, a slightly sprung toe, inset stacked sole and contrasting welt.
            for (int i=0; i<9; i++)
            {
                float z=-111+i*34;
                float tread = i switch { 0 => 66, 8 => 73, 1 or 2 => 89, _ => 105 };
                mesh.Pad(Rubber,At(0,-5,z),new Vector3(tread,13,27),Quaternion.Euler(0,side*5,0),sides:8);
            }
            mesh.Grid(Rubber,24,5,(u,i) => {
                float y = i switch { 0 or 1 => -5, 2 => 0, 3 => 15, 4 => 22, _ => 23 };
                float w = i switch { 0 => 1, 1 => 54, 2 or 3 => 60, _ => 58 };
                Vector3 p = Last(u,y,w,-139,199,.66f);
                p.y += Max(0,p.z-142)*.14f;
                return p;
            },true,side<0);
            mesh.Grid(Dark,24,2,(u,i) => Last(u,20+i*4,i==1?61:57,-139,199,.66f),true,side<0);
            mesh.Grid(Edge,24,1,(u,i) => Last(u,24+i*2,61,-140,200,.66f),true,side<0);
            float[] height={23,32,48,61,71,83,101,119,139,155,175,199,218,225,222,210};
            float[] toe={194,196,193,181,151,94,54,31,21,18,19,22,24,22,16,10};
            float[] heel={-131,-133,-135,-133,-131,-128,-122,-115,-111,-109,-110,-110,-113,-112,-102,-95};
            float[] width={55,57,56,54,53,53,55,55,54,53,55,55,59,57,51,45};
            Vector3 Leather(float u,int i) => Last(u,height[i],width[i],heel[i],toe[i],i<6 ? .71f : .86f);
            mesh.Grid(Upper,24,height.Length-1,Leather,true,side<0,(u,i) =>
                i switch { 0 or 1 or 8 or 14 => .65f, 3 or 6 or 11 => 1.16f, _ => 1 });
            mesh.Grid(Dark,24,3,(u,i) => Leather(u,i+11)+new Vector3(side*Sin(u*Turn),0,Cos(u*Turn))*4,true,side<0);
            mesh.Grid(Rubber,14,4,(u,i) => {
                float a=(u-.5f)*.375f;
                return Leather(a,i)+new Vector3(side*Sin(a*Turn),i*1.12f,Cos(a*Turn)*3);
            },flip:side<0);
            mesh.Strap(Hide,21,7,Vector3.right,new[]{ At(0,43,-136),At(0,97,-129),At(0,170,-113),
                At(0,225,-117),At(0,242,-110),At(0,231,-97),At(0,208,-97) });
            var tongue = new Vector3[9];
            for(int i=0;i<tongue.Length;i++) tongue[i] = At(0,height[i+5]+3,toe[i+5]+3);
            mesh.Strap(Dark,53,9,Vector3.right,tongue);
            var lace = new Finish(0xb39972,.17f);
            Vector3 Eye(int s,int row) => At(s*26,height[5+row]+4,toe[5+row]+7);
            for (int s=-1;s<=1;s+=2)
            {
                var facing = new Vector3[8];
                for(int i=0;i<facing.Length;i++) facing[i] = Eye(s,i)-new Vector3(0,2,6);
                mesh.Strap(Upper,19,10,Vector3.right,facing);
                for (int i=0;i<7;i++)
                {
                    Vector3 eye = Eye(s,i);
                    mesh.Pad(Brass,eye,new Vector3(10,10,6),Quaternion.Euler(-22,0,0),sides:6);
                    if (i==6) continue;
                    Vector3 opposite = Eye(-s,i+1);
                    Vector3 middle = (eye+opposite)*.5f + new Vector3(0,5+s,9+s*2);
                    mesh.Cord(lace,2.5f,eye,middle,opposite);
                }
            }
            mesh.Cord(lace,2.5f,Eye(-1,6),At(0,184,40),Eye(1,6));
        }

        internal static Vector3 Face(TrailRig rig)
        {
            Vector3 nose = new(0,1635,-1000);
            foreach(Vector3 p in rig.Samples)
                if (p.y > 1560 && p.y < 1720 && Abs(p.x)<18 && p.z>nose.z) nose=p;
            float eyeY = nose.y+29, brow=nose.z-23;
            foreach(Vector3 p in rig.Samples)
                if (Abs(p.y-eyeY)<22 && Abs(p.x)>18 && Abs(p.x)<65) brow=Max(brow,p.z);
            return new Vector3(0,eyeY,Max(brow+10,nose.z-6));
        }

        internal static TrailMesh Glasses()
        {
            var mesh = new TrailMesh();
            var acetate = new Finish(0x101115,.56f);
            var lens = new Finish(0xffffff,.95f,.26f,true);
            var hinge = new Finish(0x938c7b,.66f,.9f);
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 Lens(float u,float radius)
                {
                    float a = u*Turn;
                    float y = Round(Cos(a),.69f)*radius;
                    float x = Round(Sin(a),.67f)*radius*(1+.085f*y);
                    return new Vector3(s*(39+x*32),y*21+x*1.8f,3.8f-5*x-4.8f*x*x-2.4f*y*y);
                }
                mesh.Grid(lens,24,5,(u,i) => Lens(u,.004f+i*.201f),true,s<0);
                var rim = new Vector3[25];
                for(int j=0;j<=24;j++) rim[j]=Lens(j/24f,1);
                mesh.Strap(acetate,6,5.3f,Vector3.forward,rim);
                Vector3 At(float x,float y,float z) => new(s*x,y,z);
                mesh.Strap(acetate,9,5,Vector3.up,new[]{ At(69,10,-4),At(76,10,-9),At(80,9,-24),
                    At(82,8,-64),At(82,7,-99),At(80,5,-119),At(78,-5,-137),At(75,-17,-148) });
                mesh.Pad(hinge,At(75,11,-7),new Vector3(6,3,4),Quaternion.identity,sides:8);
                mesh.Cord(acetate,2.6f,At(9,3,4),At(11,-3,1),At(14,-9,-5));
            }
            mesh.Cord(acetate,3.3f,new(-10,6,4),new(-5,9,6),new(0,10,7),new(5,9,6),new(10,6,4));
            return mesh;
        }

        private static void Buckle(TrailMesh mesh, Vector3 p)
        {
            Vector3 At(float x,float y) => p + new Vector3(x,y,0);
            mesh.Cord(Brass,2.4f,At(-14,-9),At(-15,10),At(15,10),At(14,-9),At(-14,-9));
            mesh.Cord(Brass,1.8f,At(0,-10),At(0,5));
        }

        internal static TrailMesh Rucksack()
        {
            var mesh = new TrailMesh();
            // Sagged canvas shell, split leather base, stuffed lid and side pouches.
            mesh.Pad(Canvas,Vector3.zero,new Vector3(286,359,153),Quaternion.identity,-.055f,6,24);
            mesh.Pad(Hide,new(0,-159,0),new Vector3(306,61,169),Quaternion.identity,.03f,2,20);
            mesh.Pad(Edge,new(0,-137,-1),new Vector3(309,8,172),Quaternion.identity,rumple:1,sides:20);
            mesh.Pad(new Finish(0x87815a),new(0,126,-13),new Vector3(311,121,182),Quaternion.Euler(4,0,-2),-.04f,5,24);
            mesh.Cord(Hide,4,new(-147,104,-88),new(-116,87,-102),new(-63,75,-107),
                new(0,70,-107),new(52,75,-108),new(123,84,-100),new(147,98,-84));
            mesh.Strap(Dark,19,9,Vector3.forward,new[]{ new Vector3(-46,158,33),new(-40,192,35),
                new(-25,208,34),new(20,208,34),new(40,194,34),new(46,156,34) });
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 At(float x,float y,float z) => new(s*x,y,z);
                mesh.Pad(Webbing,At(149,-45,0),new Vector3(63,166,121),Quaternion.Euler(0,s*3,-s*4),.05f,4);
                mesh.Pad(Canvas,At(155,23,-1),new Vector3(61,52,128),Quaternion.identity,rumple:3);
                mesh.Strap(Hide,21,6,Vector3.forward,new[]{ At(142,61,0),At(184,39,0),At(186,22,0),At(182,-41,0) });
                mesh.Pad(Brass,At(185,-19,0),new Vector3(6,13,12),Quaternion.identity,sides:8);
                mesh.Strap(Hide,25,7,Vector3.right,new[]{ At(80,151,58),At(82,178,36),At(84,186,-24),
                    At(85,172,-80),At(88,142,-105),At(88,86,-108),At(86,52,-99),At(84,34,-94),At(81,6,-119) });
                mesh.Cord(Edge,1.7f,At(78,171,-81),At(78,142,-109),At(78,85,-112),At(76,49,-104));
                mesh.Stitches(At(95,140,-110),At(95,87,-113));
                Buckle(mesh,At(87,62,-110));
                for(int j=0;j<3;j++)
                    mesh.Pad(Dark,At(88,96+j*15,-112),new Vector3(5,5,3),Quaternion.identity,sides:6);
            }
            // Faded stamped leather diamond and its two lash slots.
            Quaternion diamond = Quaternion.Euler(0,0,43);
            mesh.Pad(Edge,new(0,125,-107),new Vector3(55,55,7),diamond);
            for(int s=-1;s<=1;s+=2)
                mesh.Pad(Dark,new(s*8,125,-111),new Vector3(5,23,3),Quaternion.identity,sides:6);
            return mesh;
        }

        internal static TrailMesh Pocket()
        {
            var mesh = new TrailMesh();
            mesh.Pad(Webbing,Vector3.zero,new Vector3(246,154,65),Quaternion.identity,.05f,3,20);
            mesh.Pad(Canvas,new(0,-12,-16),new Vector3(227,127,43),Quaternion.identity,.055f,3,20);
            mesh.Pad(new Finish(0x696642),new(0,52,-23),new Vector3(254,60,52),Quaternion.Euler(5,0,2),-.035f,3,20);
            mesh.Cord(Dark,3,new(-118,37,-45),new(-84,26,-51),new(0,24,-51),new(87,31,-52),new(117,39,-42));
            mesh.Strap(Hide,28,7,Vector3.right,new[]{ new Vector3(0,68,-50),new(0,22,-53),new(0,-32,-43) });
            Buckle(mesh,new(0,3,-54));
            void Patch(int rgb, Vector3 center, float angle, float width, float height)
            {
                Quaternion q = Quaternion.Euler(0,0,angle);
                mesh.Pad(new Finish(rgb),center,new Vector3(width,height,5),q,.05f,1);
                float x = width*.41f,y=height*.38f;
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 At(float a,float b) => center+q*new Vector3(a,b,-3);
                    mesh.Stitches(At(-x,s*y),At(x,s*y),8);
                    mesh.Stitches(At(s*x,-y),At(s*x,y),8);
                }
            }
            Patch(0x97563d,new(-61,-22,-40),-12,69,47);
            Patch(0x686f67,new(64,-33,-40),8,55,36);
            Patch(0xbca575,new(51,50,-51),-3,52,22);
            return mesh;
        }

        internal static TrailMesh Harness()
        {
            var mesh = new TrailMesh();
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 At(float x,float y,float z) => new(s*x,y,z);
                var strap = new[]{ At(89,126,59),At(102,174,91),At(110,197,146),At(112,198,213),
                    At(105,171,275),At(101,118,337),At(103,67,352),At(113,8,344),At(146,-48,305),
                    At(172,-84,245),At(169,-91,164),At(141,-113,75),At(109,-134,37) };
                mesh.Strap(Webbing,43,16,Vector3.right,strap);
                mesh.Strap(Hide,23,7,Vector3.right,new[]{ At(104,116,346),At(103,67,363),At(113,8,355),At(146,-48,316) });
            }
            return mesh;
        }
    }
}
