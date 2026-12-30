using UnityEngine;
namespace ProjectTest.Gameplay {
    public sealed class PortTarget : MonoBehaviour {
        internal KanePort port;
        internal int slot;
        public float HP=>port?port.Health(slot):0;
        public void Hit(float amount){if(port && amount>0 && float.IsFinite(amount)){
            if(SharedCoast.Visiting)SharedCoast.EnemyHit("port",slot,transform.position);else port.Strike(slot,amount);
        }}
    }
}