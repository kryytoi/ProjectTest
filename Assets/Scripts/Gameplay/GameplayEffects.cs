using System.Collections;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    public static class GameplayEffects
    {
        static readonly EffectDebris[] splinters=new EffectDebris[21];
        static int next;
        public static void Chips(Vector3 point, Vector3 direction,bool stone=false)
        {
            var material=stone?ItemModelFactory.Material("mineral chips",new Color(.42f,.46f,.49f)):ItemModelFactory.Material("wood chips",new Color(.64f,.42f,.21f));
            for(int i=0;i<7;i++)
            {
                var part=splinters[next];
                if(!part)
                {
                    var block=GameObject.CreatePrimitive(PrimitiveType.Cube);block.name="Harvest debris";
                    var collider=block.GetComponent<Collider>(); collider.enabled=false; Object.Destroy(collider);
                    splinters[next]=part=block.AddComponent<EffectDebris>();part.Surface=block.GetComponent<Renderer>();
                    part.Surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                next=(next+1)%splinters.Length;
                var chip=part.gameObject;
                chip.SetActive(true);
                chip.transform.position=point; chip.transform.localScale=(stone?new Vector3(.029f,.021f,.034f):new Vector3(.02f,.009f,.064f))*Random.Range(.55f,1.3f);
                part.Surface.sharedMaterial=material;
                part.Velocity=direction*.8f+Random.insideUnitSphere*1.8f+Vector3.up*1.3f;
                part.Until=Time.time+.5f;
            }
        }
        public static void Tracer(Vector3 start, Vector3 end)
        {
            var go=new GameObject("Bullet tracer"); var line=go.AddComponent<LineRenderer>();
            line.positionCount=2; line.SetPosition(0,start); line.SetPosition(1,end);
            line.startWidth=.012f; line.endWidth=.003f;
            line.sharedMaterial=ItemModelFactory.Material("tracer",new Color(1,.82f,.36f));
            Object.Destroy(go,.055f);
        }
        public static void Flash(Vector3 position)
        {
            var go=new GameObject("Muzzle flash"); var light=go.AddComponent<Light>();
            go.transform.position=position; light.color=new Color(1,.69f,.22f); light.range=3; light.intensity=3;
            Object.Destroy(go,.045f);
        }
    }
    public sealed class EffectDebris : MonoBehaviour
    {
        public Vector3 Velocity;
        public Renderer Surface;
        public float Until;
        private void Update()
        {
            if(Until>0 && Time.time>=Until){gameObject.SetActive(false);return;}
            Velocity+=Vector3.down*9.8f*Time.deltaTime; transform.position+=Velocity*Time.deltaTime; transform.Rotate(120*Time.deltaTime,230*Time.deltaTime,0);
        }
    }
}
