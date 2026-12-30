using UnityEngine;

namespace ProjectTest.Gameplay
{
    // Late enough to sample both the animated bit and the rider's posed palms.
    [DefaultExecutionOrder(325)]
    public sealed class Bridle:MonoBehaviour
    {
        WildAnimal horse;
        Transform head,seat;
        PlayerEquipmentView gear;
        readonly LineRenderer[] reins=new LineRenderer[2];
        const int Segments=14;
        internal void Fit(WildAnimal animal,Transform skull,Transform player){
            horse=animal;head=skull;seat=animal.Seat;gear=player.GetComponent<PlayerEquipmentView>();
            FieldKit.Make("Saddle",seat);
            var bit=FieldKit.Make("Bridle",head);
            var leather=bit.GetComponent<MeshRenderer>().sharedMaterial;
            for(int i=0;i<reins.Length;i++){
                var obj=new GameObject(i==0?"Left rein":"Right rein");
                obj.transform.SetParent(transform,false);
                var line=reins[i]=obj.AddComponent<LineRenderer>();
                line.sharedMaterial=leather;line.useWorldSpace=true;
                line.generateLightingData=true;line.positionCount=Segments+1;
                line.startColor=line.endColor=new Color32(91,51,34,255);
                line.startWidth=.019f;line.endWidth=.015f;
                line.numCornerVertices=1;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        void LateUpdate(){
            if(!horse || !seat || !head)return;
            for(int i=0;i<2;i++){
                int side=2*i-1;
                var start=head.TransformPoint(.116f*side,-.374f,.345f);
                var end=horse.Mounted && gear ? gear.ReinGrip(i==1):seat.TransformPoint(side*.038f,.222f,.235f);
                var cheek=head.TransformPoint(side*.211f,-.389f,.017f);
                var neck=seat.TransformPoint(side*.34f,horse.Mounted?.103f:-.143f,.67f);
                for(int j=0;j<=Segments;j++){
                    float t=(float)j/Segments,u=1-t;
                    reins[i].SetPosition(j,u*u*u*start+3*u*u*t*cheek+3*u*t*t*neck+t*t*t*end);
                }
            }
        }
    }
}
