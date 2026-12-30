using System.Collections.Generic;
using ProjectTest.Mobile;
using UnityEngine;

namespace ProjectTest.Menu
{
    /// <summary>Separately skinned outer layers over the original, tintable body atlas.</summary>
    public sealed class PlayerOutfit : MonoBehaviour
    {
        private readonly Dictionary<string, GameObject> items = new();
        private readonly Dictionary<string, Material> materials = new();
        private readonly List<Mesh> meshes = new();
        private Texture2D grain;
        private Shader shader;
        private Transform harness, spine;
        private bool torsoCovered, legsCovered;

        // The last variant of each slot maps to the existing unequipped state.
        private static readonly Dictionary<string, (string name, Color color)[]> Variants = new()
        {
            ["Shirt"] = new (string, Color)[] {
                ("Олива", new Color32(126, 116, 69, 255)), ("Графит", new Color32(68, 74, 82, 255)),
                ("Песок", new Color32(155, 137, 104, 255)), ("Хвоя", new Color32(63, 82, 59, 255)),
                ("Без футболки", Color.clear) },
            ["Pants"] = new (string, Color)[] {
                ("Графит", new Color32(35, 38, 43, 255)), ("Хаки", new Color32(62, 65, 46, 255)),
                ("Сланец", new Color32(44, 57, 70, 255)), ("Без брюк", Color.clear) },
            ["Glasses"] = new (string, Color)[] {
                ("Тёмные очки", new Color32(11, 13, 16, 255)), ("Янтарные", new Color32(113, 74, 28, 255)),
                ("Без очков", Color.clear) },
            ["Shoes"] = new (string, Color)[] {
                ("Базовая", new Color32(42, 37, 31, 255)), ("Берцы", new Color32(69, 51, 35, 255)),
                ("Серые", new Color32(70, 74, 80, 255)), ("Без обуви", Color.clear) },
            ["Backpack"] = new (string, Color)[] { ("Надет", Color.white), ("Снят", Color.clear) }
        };

        private static int VariantIndex(string key)
        {
            int off = Variants[key].Length - 1;
            if (!GamePreferences.Equipped(key)) return off;
            return Mathf.Clamp(PlayerPrefs.GetInt(GamePreferences.Prefix + "Variant." + key, 0), 0, off - 1);
        }

        public static string VariantName(string key) => Variants[key][VariantIndex(key)].name;
        // Clothes only change in the main menu. Transfer these visual choices once per join.
        // No winter currency, progression or local preference keys are shared.
        [System.Serializable]
        public sealed class Appearance
        {
            public int shirt, pants, shoes, glasses, backpack;
            public int cap=-1, accessory=-1, suit=-1;
            public static Appearance Local()
            {
                var seasonal=WinterBook.Current;
                return new Appearance {
                    shirt=VariantIndex("Shirt"), pants=VariantIndex("Pants"), shoes=VariantIndex("Shoes"),
                    glasses=VariantIndex("Glasses"), backpack=VariantIndex("Backpack"),
                    cap=seasonal.cap, accessory=seasonal.back, suit=seasonal.suit
                };
            }
            internal int Variant(string key)
            {
                int id=key switch {
                    "Shirt"=>shirt, "Pants"=>pants, "Shoes"=>shoes, "Glasses"=>glasses,
                    "Backpack"=>backpack, _=>0
                };
                return id>=0 && id<Variants[key].Length ? id : 0;
            }
        }
        Appearance partner;
        public void UsePartnerLook(Appearance look)
        {
            partner=look??new Appearance();
            if(partner.cap!=0 && partner.cap!=9)partner.cap=-1;
            if(partner.accessory<1 || partner.accessory==9 || partner.accessory>14)partner.accessory=-1;
            if(partner.suit<15 || partner.suit>18)partner.suit=-1;
            if(items.Count!=0)Refresh();
        }
        int Suit=>partner?.suit??WinterBook.Current.suit;
        int Pack=>partner?.accessory??WinterBook.Current.back;
        int Hat=>partner?.cap??WinterBook.Current.cap;
        int Selection(string key)=>partner!=null?partner.Variant(key):VariantIndex(key);
        Color VariantColor(string key) => Variants[key][Selection(key)].color;

        public void StepVariant(string key, int delta)
        {
            int count = Variants[key].Length;
            int next = (VariantIndex(key) + delta % count + count) % count;
            bool wear = next != count - 1;
            if (wear && count > 2) PlayerPrefs.SetInt(GamePreferences.Prefix + "Variant." + key, next);
            GamePreferences.Equip(key, wear);
            Refresh();
        }

        public void Build(float height = 1.8f)
        {
            if (items.Count > 0) return;
            shader = Resources.Load<Shader>("GameMenu/TrailWear/TrailFinish");
            if (!shader) { Debug.LogError("Missing TrailWear/TrailFinish shader",this); return; }
            grain = TrailMesh.Grain();
            // Only rigid items here: ReplaceStaticVisual uses presence of a skinned renderer
            // to decide whether it still needs to instantiate the animated character.
            float scale = height/1.8f;
            Transform bag = Item("Backpack");
            bag.localPosition = TrailGear.PackCenter * (.001f*scale);
            bag.localScale = Vector3.one*scale;
            var shell = Rigid(bag,"Backpack body",TrailGear.Rucksack());
            var pocket = Rigid(bag,"Front pocket",TrailGear.Pocket());
            pocket.transform.localPosition = TrailGear.PocketCenter*.001f;
            harness = Rigid(bag,"Shoulder straps",TrailGear.Harness()).transform;
            Lod(shell,.40f,.009f);
            Lod(pocket,.25f,.022f);
            Lod(harness.GetComponent<Renderer>(),.4f,.035f);
            Transform glasses = Item("Glasses");
            glasses.localPosition = new Vector3(0,1.68f,.125f)*scale;
            glasses.localScale = Vector3.one*scale;
            Lod(Rigid(glasses,"Curved lenses and frame",TrailGear.Glasses()),.18f,.015f);
            Refresh();
        }

        public void FollowSkeleton(Transform body)
        {
            if (!body || items.ContainsKey("Shirt")) return;
            if (items.Count == 0) Build();
            if (!shader) return;
            var clothing = body.GetComponent<MaleTextureClothing>();
            if (!clothing) clothing = body.gameObject.AddComponent<MaleTextureClothing>();
            clothing.Bind(body);
            TrailRig rig = TrailRig.From(clothing.BodyRenderers);
            if (rig != null)
            {
                winterRig=rig;
                Transform pack = items["Backpack"].transform;
                rig.Attach(pack,"Spine2",TrailGear.PackCenter);
                spine = pack.parent;
                // Keep the prop at its authored 38 cm height after skin calibration.
                pack.localScale *= transform.lossyScale.y / pack.lossyScale.y;
                rig.Attach(items["Glasses"].transform,"Head",TrailGear.Face(rig));
                var tailor = new TrailTailor(rig);
                Garment("Shirt",tailor.Shirt(),rig);
                Garment("Pants",tailor.Trousers(),rig);
                Garment("Shoes",TrailGear.Boots(),rig);
            }
            else Debug.LogWarning("Trail wear: no readable Mixamo skin, using the painted underlayer.",body);
            Refresh();
        }

        private void Start()
        {
            // MenuStage lifts the bag off the skeleton during assembly. Do not leave
            // body-shaped shoulder loops sticking up behind a freestanding bag.
            if (harness && spine && harness.parent.parent != spine) harness.gameObject.SetActive(false);
        }

        public Mesh FittedSkin(Mesh mesh,bool upper,bool lower)=>winterRig?.FittedBody(mesh,upper,lower)??mesh;
        string liningUpper,liningLower;
        void Underlay(){
            Color shirt = VariantColor("Shirt"), pants = VariantColor("Pants"), shoes = VariantColor("Shoes");
            if(Suit>=15)shirt=pants=FrostArt.Dye(Suit);
            if(!string.IsNullOrEmpty(liningUpper))shirt=liningUpper.Contains("leather")?new Color32(92,54,34,255):new Color32(54,58,58,255);
            if(!string.IsNullOrEmpty(liningLower))pants=liningLower.Contains("leather")?new Color32(135,79,51,255):new Color32(60,63,64,255);
            foreach (MaleTextureClothing clothing in GetComponentsInChildren<MaleTextureClothing>(true))
                clothing.SetOutfit(shirt, pants, shoes);
        }
        public void SetArmorLining(string vest,string pants){
            liningUpper=vest;liningLower=pants;
            Underlay();
            if(winterRig==null)return;
            Fit("Sleeve lining",vest,true);Fit("Knee lining",pants,false);
            void Fit(string key,string id,bool upper){
                bool enabled=!string.IsNullOrEmpty(id);
                if(enabled && !items.ContainsKey(key))
                    Garment(key,new TrailTailor(winterRig).Gussets(upper),winterRig);
                if(!items.TryGetValue(key,out var item) || !item)return;
                item.SetActive(enabled);
                if(enabled)materials[key].color=id.Contains("leather")?new Color32(101,59,39,255):
                    id.Contains("iron")?new Color32(68,62,54,255):new Color32(48,52,56,255);
            }
        }

        public void SetArmorCoverage(bool torso, bool legs, bool helmet)
        {
            headCovered=helmet;
            if(hatStyle)hatStyle.SetActive(!headCovered);
            torsoCovered = torso;
            legsCovered = legs;
            ApplyVisibility();
        }

        TrailRig winterRig;GameObject packStyle,hatStyle;
        int packId=-1,capId=-1;
        bool headCovered;
        public void Winter(){
            if(winterRig==null)return;
            void Dress(ref int last,ref GameObject part,int id,bool hat){
                if(last==id)return;
                if(part)Destroy(part);last=id;
                if(id<0)return;
                part=FrostArt.Model(id,transform);
                winterRig.Attach(part.transform,hat?"Head":"Spine2",hat?new Vector3(0,1710,7):new Vector3(0,1300,-205));
                if(hat){part.transform.localRotation*=Quaternion.Euler(0,180,0);part.SetActive(!headCovered);}
            }
            Dress(ref capId,ref hatStyle,Hat,true);Dress(ref packId,ref packStyle,Pack,false);
            foreach(string k in new[]{"Shirt","Pants"}){
                if(!materials.TryGetValue(k,out var mat))continue;
                if(Suit>=15){mat.EnableKeyword("_WINTER");mat.SetTexture("_KnitMap",FrostArt.Knit(Suit));mat.color=Color.white;}
                else mat.DisableKeyword("_WINTER");
            }
        }
        private void ApplyVisibility()
        {
            foreach (var item in items)
            {
                if (!item.Value) continue;
                if(item.Key.EndsWith(" lining")){
                    item.Value.SetActive(item.Key=="Sleeve lining"?torsoCovered:legsCovered);
                    continue;
                }
                bool covered = (item.Key == "Shirt" && torsoCovered) || (item.Key == "Pants" && legsCovered);
                bool festive=Suit>=15 && (item.Key=="Pants"||item.Key=="Shirt");
                bool equipped=partner==null ? GamePreferences.Equipped(item.Key) : Selection(item.Key)<Variants[item.Key].Length-1;
                item.Value.SetActive(!covered && (festive||equipped) && (item.Key!="Backpack"||Pack<0));
            }
        }

        public void Refresh()
        {
            ApplyVisibility();
            foreach (var pair in materials) if(Variants.ContainsKey(pair.Key))pair.Value.color = VariantColor(pair.Key);
            Underlay();
            Winter();
        }

        private Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name) { layer = gameObject.layer };
            go.transform.SetParent(parent,false);
            return go.transform;
        }

        private Transform Item(string key)
        {
            Transform item = Child(transform,key);
            items.Add(key,item.gameObject);
            materials.Add(key,new Material(shader) { name="Trail wear / "+key, mainTexture=grain });
            return item;
        }

        private Renderer Rigid(Transform parent,string name,TrailMesh pattern)
        {
            GameObject part = Child(parent,name).gameObject;
            Mesh mesh = pattern.Bake(name);
            meshes.Add(mesh);
            mesh.UploadMeshData(true);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials[parent.name];
            return renderer;
        }

        private void Garment(string key, TrailMesh pattern, TrailRig rig)
        {
            Transform item = Item(key);
            Mesh mesh = pattern.Bake(key);
            var vertices=mesh.vertices;var printUV=new Vector2[vertices.Length];
            for(int i=0;i<vertices.Length;i++)printUV[i]=new Vector2(.5f+vertices[i].x*1.35f,vertices[i].y*.55f);
            mesh.uv3=printUV;
            meshes.Add(mesh);
            rig.Skin(mesh,pattern,key == "Shoes");
            var skin = item.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.bones = rig.Bones;
            skin.rootBone = transform;
            skin.sharedMesh = mesh;
            skin.sharedMaterial = materials[key];
            skin.localBounds = new Bounds(Vector3.up*.93f,new Vector3(2.2f,2.45f,2.3f));
            // At distance the always-present dyed body is the zero-extra-draw LOD.
            Lod(skin,1.8f,key == "Shoes" ? .14f : .105f,Vector3.up*.9f);
        }

        private static void Lod(Renderer renderer, float size, float threshold, Vector3 center = default)
        {
            var group = renderer.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(threshold,new[] { renderer }) });
            group.localReferencePoint = center;
            group.size = size;
        }

        private void OnDestroy()
        {
            void Release(Object value)
            {
                if (!value) return;
                if (Application.isPlaying) Destroy(value);
                else DestroyImmediate(value);
            }
            foreach (Material material in materials.Values) Release(material);
            foreach (Mesh mesh in meshes) Release(mesh);
            Release(grain);
        }
    }
}
