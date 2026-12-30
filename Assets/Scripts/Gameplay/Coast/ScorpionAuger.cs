using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    // One rotor, three material slots. The casing overlaps the forearm cuff
    // and ends beyond the curled hand before tapering to the cutting point.
    internal static class ScorpionAuger
    {
        public static Mesh Create()
        {
            var points = new List<Vector3>(1800);
            var triangles = new[] {new List<int>(), new List<int>(), new List<int>()};
            Vector3 Point(float angle, float radius, float z) =>
                new Vector3(Mathf.Cos(angle)*radius, Mathf.Sin(angle)*radius, z);

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int slot)
            {
                int i = points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                var t = triangles[slot];
                t.Add(i); t.Add(i+1); t.Add(i+2);
                t.Add(i); t.Add(i+2); t.Add(i+3);
            }

            void Shell(float z0, float r0, float z1, float r1, int slot, bool vents=false)
            {
                for (int i=0; i<24; i++)
                {
                    float a=i*Mathf.PI/12, b=(i+1)*Mathf.PI/12;
                    Quad(Point(a,r0,z0), Point(b,r0,z0), Point(b,r1,z1), Point(a,r1,z1),
                         vents && i%4==0 ? 1 : slot);
                }
            }

            Shell(0,.063f,.016f,.093f,0);
            Shell(.016f,.093f,.051f,.093f,0);
            Shell(.051f,.093f,.056f,.087f,2);
            Shell(.056f,.087f,.067f,.087f,1);
            Shell(.067f,.087f,.073f,.094f,2);
            Shell(.073f,.094f,.164f,.088f,0,true);
            Shell(.164f,.088f,.182f,.084f,2);
            Shell(.182f,.084f,.194f,.075f,0);
            Shell(.194f,.075f,.46f,.016f,1);
            Shell(.46f,.016f,.485f,.016f,0);
            Shell(.485f,.016f,.537f,.0002f,2);

            // Helical steel flight, with a bright chamfer along the cutting edge.
            Vector3 Rim(int i,int p)
            {
                float t=i/112f, z=.19f+.297f*t, radius=.077f-.063f*t;
                float height=.024f*(1-.82f*t);
                float bevel=p==1 || p==3 ? .8f : p==2 ? 1 : -.28f;
                return Point(t*8.6f*Mathf.PI, radius+height*bevel, z+height*(p-2)*.52f);
            }
            for(int i=0;i<112;i++)
                for(int p=0;p<4;p++)
                    Quad(Rim(i,p),Rim(i+1,p),Rim(i+1,p+1),Rim(i,p+1),p==1 ? 2 : 0);

            var mesh = new Mesh {name="Scorpion | crystal auger"};
            mesh.SetVertices(points);
            mesh.subMeshCount=3;
            for (int i=0;i<3;i++) mesh.SetTriangles(triangles[i],i,false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}