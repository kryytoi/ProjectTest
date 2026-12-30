using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    // The authored floor collider, wall sockets and 3 m grid stay unchanged.
    // The underframe is one local mesh, derived from the ground on reload.
    internal sealed class FoundationSupports : MonoBehaviour
    {
        private Mesh mesh;
        private Vector4 previous;
        private readonly List<Vector3> vertices=new(384);
        private readonly List<Vector2> texels=new(384);
        private readonly List<int> indices=new(576);

        public static void Attach(GameObject root)
        {
            var deck=root.GetComponentInChildren<MeshRenderer>();
            if(!deck)return;
            var part=new GameObject("Ground supports");
            part.transform.SetParent(root.transform,false);
            var supports=part.AddComponent<FoundationSupports>();
            supports.mesh=new Mesh{name="Foundation frame"};
            part.AddComponent<MeshFilter>().sharedMesh=supports.mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial=deck.sharedMaterial;
        }

        public static Vector3 Corner(Vector3 size,int i) => new Vector3(
            (i%2==0?1:-1)*size.x*.46f,0,(i<2?1:-1)*size.z*.46f);

        public void Restore(Vector3 size)
        {
            var grades=Vector4.zero;
            for(int i=0;i<4;i++)
            {
                Vector3 point=transform.TransformPoint(Corner(size,i));
                grades[i]=CoastRules.Ground(point,out var ground)?ground.y:point.y;
            }
            Fit(size,transform.position.y,grades);
            // This component is now static. Do not retain the builder buffers.
            mesh.UploadMeshData(true);
            vertices.Clear();vertices.TrimExcess();
            texels.Clear();texels.TrimExcess();
            indices.Clear();indices.TrimExcess();
        }

        public void Fit(Vector3 size,float elevation,Vector4 grades)
        {
            var heights=Vector4.one*elevation-grades;
            for(int i=0;i<4;i++)heights[i]=Mathf.Clamp(heights[i],.01f,.65f);
            if((previous-heights).sqrMagnitude<.000001f)return;
            previous=heights;
            vertices.Clear(); texels.Clear(); indices.Clear();
            for(int i=0;i<4;i++)
            {
                var corner=Corner(size,i);
                float drop=heights[i];
                // Slightly buried bottom and a raised post cap avoid open seams.
                Beam(corner+Vector3.down*(drop+.065f),corner+Vector3.up*.145f,.165f,.165f);
                Beam(corner+Vector3.up*.044f,corner+Vector3.up*.092f,.20f,.20f);
                if(drop>.14f)
                    Beam(corner+Vector3.down*(drop+.06f),corner+Vector3.down*(drop-.084f),.236f,.236f);

                var x=Vector3.right*(i%2==0?-1:1);
                var z=Vector3.forward*(i<2?-1:1);
                if(i%2==0)Beam(corner,corner+x*(size.x*.92f),.139f,.14f);
                if(i<2)Beam(corner,corner+z*(size.z*.92f),.139f,.14f);
                if(drop>.30f)
                {
                    var bottom=corner+Vector3.down*(drop-.082f);
                    Beam(bottom,corner+x*.42f,.078f,.093f);
                    Beam(bottom,corner+z*.42f,.078f,.093f);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,texels);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
        }

        private void Beam(Vector3 start,Vector3 end,float width,float depth)
        {
            Vector3 axis=(end-start).normalized;
            Vector3 a=Vector3.Cross(axis,Mathf.Abs(axis.y)>.999f?Vector3.right:Vector3.up).normalized;
            Vector3 b=Vector3.Cross(axis,a)*(depth*.5f);
            a*=width*.5f;
            Quad(start-a-b,start-a+b,start+a+b,start+a-b);
            Quad(end-a-b,end+a-b,end+a+b,end-a+b);
            Quad(start-a-b,start+a-b,end+a-b,end-a-b);
            Quad(start+a-b,start+a+b,end+a+b,end+a-b);
            Quad(start+a+b,start-a+b,end-a+b,end+a+b);
            Quad(start-a+b,start-a-b,end-a-b,end-a+b);
        }
        private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            int i=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            float u=(b-a).magnitude,v=(d-a).magnitude;
            texels.Add(Vector2.zero);texels.Add(new Vector2(u,0));texels.Add(new Vector2(u,v));texels.Add(new Vector2(0,v));
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        private void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
