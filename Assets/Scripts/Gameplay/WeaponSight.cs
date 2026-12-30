using ProjectTest.Mobile;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    // Orbit (0) supplies aim, equipment (300) places the stock, then align the
    // eye to the actual sight. One camera, no second world render on mobile.
    [DefaultExecutionOrder(350)]
    public sealed class WeaponSight : MonoBehaviour
    {
        public InventoryEntry Item { get; private set; }
        public bool Active => Item != null;
        PlayerEquipmentView view;
        MobileThirdPersonCamera orbit;
        Camera eye;
        Transform gun;
        MeshRenderer body;
        Material original, lens;
        float normalFov, near, aimFov, start;
        Vector3 offset;

        public void Bind(Camera main, PlayerEquipmentView equipment)
        {
            eye=main;
            view=equipment;
            if(eye)orbit=eye.GetComponent<MobileThirdPersonCamera>();
        }

        public void Raise(InventoryEntry item)
        {
            if(Active || !eye || !orbit || !view.HeldWeapon) return;
            gun=view.HeldWeapon;
            string id=ItemCatalog.CanonicalId(item.itemId);
            bool longRange=id=="m700" || id=="barret";
            bool magnified=longRange || id=="aug";
            bool reflex=id=="arx" || id=="scar_l" || id=="m4a1";
            normalFov=eye.fieldOfView;
            near=eye.nearClipPlane;
            // Optical centres and rear lens planes in Tools/Coast/FieldGear/build.py.
            aimFov=Mathf.Min(normalFov*.83f,longRange?17f:magnified?25f:reflex?31f:37f);
            float height=magnified?.155f:reflex?.16f:id=="spas12"?.114f:.1337f;
            float relief=(magnified?.019f:.022f)/(.82f*Mathf.Tan(.5f*aimFov*Mathf.Deg2Rad));
            offset=new Vector3(0,height,magnified?-.122f-relief:reflex?.038f-relief:-.207f);
            if(id!="spas12")
            {
                var shader=Resources.Load<Shader>("Survival/SightGlass");
                body=gun.GetComponentInChildren<MeshRenderer>();
                if(!body || !shader || !shader.isSupported) return;
                if(!lens) lens=new Material(shader);
                original=body.sharedMaterial;
                lens.SetTexture("_BaseMap",original.GetTexture("_BaseMap"));
                lens.SetFloat("_Cross",magnified?1:reflex?0:-1);
                body.sharedMaterial=lens;
            }
            Item=item;
            view.Sighted=true;
            start=Time.unscaledTime;
            orbit.AimSensitivity=Mathf.Clamp(aimFov/normalFov,.32f,.83f);
            eye.nearClipPlane=.034f;
        }

        public void Lower()
        {
            if(!Active)return;
            if(view)view.Sighted=false;
            if(body && original) body.sharedMaterial=original;
            body=null;
            if(eye){eye.fieldOfView=normalFov;eye.nearClipPlane=near;}
            if(orbit)orbit.AimSensitivity=1;
            Item=null;
        }

        void LateUpdate()
        {
            if(!Active)return;
            if(!eye || !gun || gun!=view.HeldWeapon || MobilePlayerController.UIBlocked || view.Reloading)
            {Lower();return;}
            float blend=Mathf.SmoothStep(0,1,(Time.unscaledTime-start)/.14f);
            eye.fieldOfView=Mathf.Lerp(normalFov,aimFov,blend);
            eye.transform.SetPositionAndRotation(gun.TransformPoint(offset),gun.rotation);
        }

        void OnDisable()=>Lower();
        void OnDestroy(){if(lens)Destroy(lens);}
    }
}
