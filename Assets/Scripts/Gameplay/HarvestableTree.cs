using System.Collections;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    public sealed class HarvestableTree : MonoBehaviour
    {
        public float Health { get; private set; } = 100;
        public bool Fallen { get; private set; }
        public float Fraction => Health / 100;
        private Quaternion rest;
        private Coroutine motion;
        private void Awake() => rest = transform.rotation;
        public void Hit(float damage, Vector3 direction, PlayerInventory inventory)
        {
            if (Fallen) return;
            Health = Mathf.Max(0, Health-damage);
            if (motion != null) StopCoroutine(motion);
            Vector3 axis = Vector3.Cross(Vector3.up, direction.normalized);
            if (axis.sqrMagnitude < .01f) axis = Vector3.right;
            GameplayEffects.Chips(transform.position + Vector3.up*1.1f, direction);
            if (Health <= 0)
            {
                Fallen = true;
                foreach (Collider collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
                motion = StartCoroutine(Fall(axis, inventory));
            }
            else motion = StartCoroutine(Shake(axis));
        }
        private IEnumerator Shake(Vector3 axis)
        {
            float t=0;
            while(t<.35f) { t+=Time.deltaTime; transform.rotation=Quaternion.AngleAxis(Mathf.Sin(t*35)*2.4f*(1-t/.35f),axis)*rest; yield return null; }
            transform.rotation=rest;
        }
        private IEnumerator Fall(Vector3 axis, PlayerInventory inventory)
        {
            float t=0;
            while(t<1.15f) { t+=Time.deltaTime; transform.rotation=Quaternion.AngleAxis(Mathf.Clamp01(t/1.15f)*Mathf.Clamp01(t/1.15f)*88,axis)*rest; yield return null; }
            if (inventory != null)
            {
                if (inventory.TryAdd("wood", 25)) GameplayHud.ShowToast("+25 древесины");
                else { WorldPickup.Spawn("wood",25,transform.position+Vector3.up*.3f); GameplayHud.ShowToast("Рюкзак полон. Древесина лежит рядом."); }
            }
            GameObject stump=GameObject.CreatePrimitive(PrimitiveType.Cylinder); stump.name="Срубленный пень";
            stump.transform.position=transform.position+Vector3.up*.19f; stump.transform.localScale=new Vector3(.6f,.19f,.6f);
            stump.GetComponent<Renderer>().sharedMaterial=ItemModelFactory.Material("stump",new Color(.33f,.21f,.1f));
            Destroy(stump,120); Destroy(gameObject,5);
        }
    }
}
