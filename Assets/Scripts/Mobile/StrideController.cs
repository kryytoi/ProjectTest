using UnityEngine;

namespace ProjectTest.Mobile
{
    // CharacterController owns all translation and gravity, including the jump.
    // The animation graphs own the body. Hands and swimming are solved after sampling.
    public sealed class StrideController
    {
        public string State {get; private set;}="";
        readonly Animator animator;
        float rose,landed,airTime;
        bool airborne;
        static readonly int Pace=Animator.StringToHash("Pace");
        public StrideController(Animator player){
            animator=player;
            Reset();
        }
        public void Reset(){
            airborne=false;
            rose=landed=-20;
            airTime=0;
            State="Idle";
            animator.Rebind();
            animator.SetFloat(Pace,1);
            animator.Play("Base Layer.Idle",0,0);
            animator.Update(0);
        }
        public void Die()=>Blend("Down",.075f,1);
        static bool Moving(string id)=>id is "Run" or "Walk" or "Sneak";
        void Blend(string id,float fade,float pace){
            animator.SetFloat(Pace,pace);
            if(State==id)return;
            float offset=0;
            if(Moving(id)){
                if(Moving(State)){
                    var state=animator.IsInTransition(0)?animator.GetNextAnimatorStateInfo(0):animator.GetCurrentAnimatorStateInfo(0);
                    offset=Mathf.Repeat(state.normalizedTime,1);
                }else if(pace<0)offset=.995f;
            }
            animator.CrossFade("Base Layer."+id,fade/Mathf.Max(.08f,animator.GetCurrentAnimatorStateInfo(0).length),0,offset);
            State=id;
        }
        public void Tick(float speed,bool backwards,bool crouch,bool inAir,float rise,bool swimming,bool mounted,bool vehicle,float max){
            if(mounted || swimming){
                airborne=false;airTime=0;landed=-20;
                Blend(vehicle?"Drive":"Idle",.13f,1);return;
            }
            if(inAir){
                airTime+=Time.deltaTime;
                if(!airborne && (rise>1 || airTime>.085f)){
                    airborne=true;
                    rose=rise>1?Time.time:-20;
                }
                if(airborne){
                    Blend(Time.time-rose<.31f?"Leap":"Fall",.065f,1);
                    return;
                }
            }else{
                if(airborne && airTime>.16f)landed=Time.time;
                airborne=false;airTime=0;
                if(!crouch && Time.time-landed<(speed>1?.15f:.27f)){
                    Blend("Land",.066f,1);return;
                }
            }
            bool moving=speed>(Moving(State)?.075f:.17f);
            float threshold=max*(State=="Run"?.51f:.61f);
            string id=crouch?(moving?"Sneak":"Crouch"):!moving?"Idle":speed>threshold?"Run":"Walk";
            float nominal=id=="Run"?4.25f:id=="Sneak"?1.43f:1.85f;
            Blend(id,crouch?.145f:.12f,moving?(backwards?-1:1)*Mathf.Clamp(speed/nominal,.42f,1.56f):1);
        }
    }
}
