using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    /// <summary>Original low-poly item models. Gun barrels point along local +Z.</summary>
    public static class ItemModelFactory
    {
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        private static readonly Dictionary<string, (Vector3 pivot, Vector3 dir)> NeutralArmorBones = new Dictionary<string, (Vector3, Vector3)>
        {
            { "Head", (new Vector3(0.004f, 1.575f, -0.008f), Vector3.zero) },
            { "Spine2", (new Vector3(0f, 1.362f, -0.053f), Vector3.zero) },
            { "Spine1", (new Vector3(0f, 1.256f, -0.037f), Vector3.zero) },
            { "Spine", (new Vector3(0f, 1.164f, -0.022f), Vector3.zero) },
            { "Hips", (new Vector3(0f, 1.086f, -0.005f), Vector3.zero) },
            { "LeftArm", (new Vector3(-0.192f, 1.409f, -0.023f), new Vector3(-0.048f, -0.227f, 0.010f)) },
            { "RightArm", (new Vector3(0.192f, 1.409f, -0.023f), new Vector3(0.048f, -0.227f, 0.010f)) },
            { "LeftForeArm", (new Vector3(-0.240f, 1.182f, -0.013f), new Vector3(-0.040f, -0.226f, 0.058f)) },
            { "RightForeArm", (new Vector3(0.240f, 1.182f, -0.013f), new Vector3(0.040f, -0.226f, 0.058f)) },
            { "LeftUpLeg", (new Vector3(-0.083f, 1.038f, 0.010f), new Vector3(-0.052f, -0.438f, 0.093f)) },
            { "RightUpLeg", (new Vector3(0.083f, 1.038f, 0.010f), new Vector3(0.052f, -0.438f, 0.093f)) },
            { "LeftLeg", (new Vector3(-0.135f, 0.600f, 0.103f), new Vector3(-0.047f, -0.491f, -0.025f)) },
            { "RightLeg", (new Vector3(0.135f, 0.600f, 0.103f), new Vector3(0.047f, -0.491f, -0.025f)) }
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Materials.Clear();

        public static Material ArmorMaterial()
        {
            if (Materials.TryGetValue("CoastArmor", out var existing) && existing != null) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = "Survival / CoastArmor", enableInstancing = true };
            var atlas = Resources.Load<Texture2D>("Survival/Armor/ArmorAtlas");
            var metal = Resources.Load<Texture2D>("Survival/Armor/ArmorMetal");
            if (atlas != null) mat.SetTexture("_BaseMap", atlas);
            mat.SetColor("_BaseColor", Color.white);
            if (metal != null)
            {
                mat.SetTexture("_MetallicGlossMap", metal);
                mat.SetFloat("_Metallic", 1f);
                mat.SetFloat("_Smoothness", 1f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.SetFloat("_Metallic", 0.25f);
                mat.SetFloat("_Smoothness", 0.35f);
            }
            Materials["CoastArmor"] = mat;
            return mat;
        }

        private static GameObject BuildGroundArmor(string id, GameObject asset, Transform parent)
        {
            var root = new GameObject(id);
            if (parent != null) root.transform.SetParent(parent, false);
            Material mat = ArmorMaterial();
            var renderers = new List<Renderer>();
            float minY = float.MaxValue;
            Vector3 centerSum = Vector3.zero;
            int count = 0;

            foreach (MeshFilter mf in asset.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                string key = NeutralArmorBones.ContainsKey(mf.gameObject.name) ? mf.gameObject.name : mf.sharedMesh.name;
                Vector3 pos = Vector3.zero;
                Quaternion rot = Quaternion.identity;
                if (NeutralArmorBones.TryGetValue(key, out var info))
                {
                    pos = info.pivot;
                    if (info.dir.sqrMagnitude > 1e-6f)
                        rot = Quaternion.FromToRotation(Vector3.down, info.dir.normalized);
                }

                var child = new GameObject(key);
                child.transform.SetParent(root.transform, false);
                child.transform.SetLocalPositionAndRotation(pos, rot);
                child.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                renderers.Add(mr);

                Bounds b = mf.sharedMesh.bounds;
                Vector3 worldCenter = pos + rot * b.center;
                minY = Mathf.Min(minY, worldCenter.y - b.extents.magnitude * 0.55f);
                centerSum += worldCenter;
                count++;
            }

            if (count > 0)
            {
                Vector3 avg = centerSum / count;
                Vector3 shift = new Vector3(-avg.x, -minY, -avg.z);
                for (int i = 0; i < root.transform.childCount; i++)
                    root.transform.GetChild(i).localPosition += shift;
                var lod = root.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.014f, renderers.ToArray()) });
                lod.RecalculateBounds();
            }
            return root;
        }
        public static Material Material(string name, Color color, float metal = 0)
        {
            if (Materials.TryGetValue(name, out var existing) && existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = "Survival / " + name; material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metal); material.SetFloat("_Smoothness", .28f); material.enableInstancing = true;
            Materials[name] = material; return material;
        }
        public static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material, Vector3 rotation = default)
        {
            GameObject part = GameObject.CreatePrimitive(type); part.name = name;
            part.transform.SetParent(parent, false); part.transform.localPosition = position;
            part.transform.localScale = scale; part.transform.localRotation = Quaternion.Euler(rotation);
            part.GetComponent<Renderer>().sharedMaterial = material;
            var collider = part.GetComponent<Collider>(); collider.enabled = false;
            if (Application.isPlaying) Object.Destroy(collider); else Object.DestroyImmediate(collider);
            return part.transform;
        }
        public static GameObject Build(string id, Transform parent = null)
        {
            id = ItemCatalog.CanonicalId(id);
            ItemDefinition item = ItemCatalog.Get(id);
            if(id=="oil")return RoadModels.OilCan(parent);
            if(id=="saddle")return FieldKit.Make("Saddle",parent).gameObject;
            if(id=="scrap"){var pile=CoastRules.Model("parts");pile.transform.SetParent(parent,false);return pile;}
            if(id=="axe" || id=="pickaxe")
            {
                var tool=CoastRules.Model(id);
                if(tool)
                {
                    tool.transform.SetParent(parent,false);
                    return tool;
                }
            }
            if (item != null && item.Kind == ItemKind.Armor)
            {
                var armorAsset = Resources.Load<GameObject>("Survival/Armor/" + id);
                if (armorAsset != null) return BuildGroundArmor(id, armorAsset, parent);
            }
            if (Application.isPlaying)
            {
                var existing = Resources.Load<GameObject>("Survival/Models/" + id);
                if (existing != null) return Object.Instantiate(existing, parent, false);
            }
            var root = new GameObject(item?.Name ?? id); if (parent != null) root.transform.SetParent(parent, false);
            if (item != null && id != "wood" && id != "leather" && id != "axe" &&
                item.Kind != ItemKind.Ammo && item.Kind != ItemKind.Weapon && item.Kind != ItemKind.Armor)
            {
                GameObject model = CoastRules.Model(id);
                if (model != null)
                {
                    model.transform.SetParent(root.transform, false);
                    if (id == "stone" || id == "iron_ore" || id == "steel_ore" || id == "coal")
                        model.transform.localScale *= .25f;
                    foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
                }
                return root;
            }
            Material steel = Material("gunmetal", new Color(.13f,.155f,.17f), .7f);
            Material dark = Material("rubber", new Color(.055f,.066f,.07f));
            Material silver = Material("machined steel", new Color(.47f,.51f,.53f), .85f);
            Material wood = Material("walnut", new Color(.32f,.17f,.085f));
            Material olive = Material("olive polymer", new Color(.28f,.32f,.19f));
            Material tan = Material("sand polymer", new Color(.57f,.46f,.29f));
            Material brass = Material("brass", new Color(.81f,.61f,.26f), .8f);
            Transform p = root.transform;
            void Box(string name, Vector3 position, Vector3 scale, Material mat, Vector3 rotation = default) => Part(p,name,PrimitiveType.Cube,position,scale,mat,rotation);
            void Tube(string name, Vector3 position, float radius, float length, Material mat, Vector3 rotation = default) =>
                Part(p,name,PrimitiveType.Cylinder,position,new Vector3(radius,length*.5f,radius),mat,rotation);
            if (item == null) return root;
            if (item.Kind == ItemKind.Weapon)
            {
                bool compact = id == "mp7", drum = id == "ppsh41", bullpup = id == "aug";
                bool sniper = id == "barret" || id == "m700", shotgun = id == "spas12" || id == "saiga12";
                float length = compact ? .38f : sniper ? 1.12f : drum ? .82f : .76f;
                Material furniture = drum || id == "ak47" || id == "m700" ? wood : id == "scar_l" || id == "arx" ? tan : bullpup ? olive : dark;
                float bodyLength = compact ? .18f : bullpup ? .43f : .3f;
                Box("Receiver",new Vector3(0,.065f,.12f),new Vector3(.075f,.095f,bodyLength), id == "barret" ? tan : steel);
                Box("Stock",new Vector3(0,.015f,-.18f),new Vector3(.065f,.115f,compact ? .12f : .26f),furniture, new Vector3(-8,0,0));
                Box("Butt plate",new Vector3(0,.005f,-.32f),new Vector3(.08f,.14f,.025f),dark);
                Box("Pistol grip",new Vector3(0,-.06f,.005f),new Vector3(.055f,.14f,.065f),furniture,new Vector3(-18,0,0));
                Box("Trigger guard bottom",new Vector3(0,-.034f,.087f),new Vector3(.035f,.012f,.075f),steel);
                Box("Trigger guard front",new Vector3(0,-.013f,.122f),new Vector3(.035f,.05f,.012f),steel);
                float front = length-.34f;
                Tube("Barrel",new Vector3(0,.074f,(front+.22f)*.5f),.027f,front-.1f,steel,new Vector3(90,0,0));
                Tube("Muzzle brake",new Vector3(0,.074f,front+.01f),sniper ? .055f : .039f,.075f,steel,new Vector3(90,0,0));
                Transform muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(p,false); muzzle.localPosition = new Vector3(0,.074f,front+.06f);
                Box("Fore-end",new Vector3(0,.04f,.28f),new Vector3(.085f,.095f,compact ? .1f : .22f),furniture);
                if (drum)
                {
                    Tube("Drum magazine",new Vector3(0,-.10f,.155f),.20f,.12f,steel,new Vector3(0,0,90));
                    for (int i = 0; i < 8; i++) Box("Barrel shroud vent",new Vector3(.025f,.084f,.29f+i*.033f),new Vector3(.008f,.024f,.015f),dark);
                }
                else
                {
                    float magZ = bullpup ? -.12f : compact ? .01f : .16f;
                    Box("Magazine",new Vector3(0,-.075f,magZ),new Vector3(.06f,shotgun ? .16f : .205f,.086f),steel,new Vector3(id=="ak47" || id=="saiga12" ? -16 : -6,0,0));
                    for (int i = 0; i < 3; i++) Box("Magazine ribs",new Vector3(.032f,-.045f-i*.047f,magZ),new Vector3(.007f,.009f,.076f),silver);
                }
                if (sniper || bullpup)
                {
                    Box("Scope mount",new Vector3(0,.14f,.04f),new Vector3(.04f,.07f,.20f),steel);
                    Tube("Scope",new Vector3(0,.197f,.07f),.055f,sniper ? .30f : .22f,dark,new Vector3(90,0,0));
                    Tube("Objective lens",new Vector3(0,.197f,sniper ? .225f : .185f),.045f,.008f,Material("scope glass",new Color(.075f,.25f,.30f),.6f),new Vector3(90,0,0));
                }
                else
                {
                    Box("Top rail",new Vector3(0,.125f,.17f),new Vector3(.036f,.023f,.27f),steel);
                    for (int i = 0; i < 7; i++) Box("Rail tooth",new Vector3(0,.14f,.065f+i*.033f),new Vector3(.044f,.008f,.015f),silver);
                    Box("Front sight",new Vector3(0,.15f,.36f),new Vector3(.026f,.07f,.023f),steel);
                }
                if (id == "barret") foreach (float side in new[] { -1f,1f })
                    Box("Bipod",new Vector3(side*.085f,-.06f,.42f),new Vector3(.018f,.24f,.025f),steel,new Vector3(0,0,side*28));
                if (id == "spas12")
                {
                    Tube("Pump magazine tube",new Vector3(0,.014f,.37f),.026f,.34f,silver,new Vector3(90,0,0));
                    Box("Pump slide",new Vector3(0,.015f,.3f),new Vector3(.10f,.08f,.18f),dark);
                }
                Box("Rarity badge",new Vector3(.043f,.07f,.095f),new Vector3(.005f,.028f,.08f),Material("badge "+item.Rarity,item.Color));
            }
            else if (id == "axe")
            {
                Box("Ash handle",new Vector3(0,0,.10f),new Vector3(.042f,.043f,.65f),wood);
                Box("Head socket",new Vector3(0,0,.38f),new Vector3(.08f,.08f,.11f),steel);
                Box("Steel axe blade",new Vector3(.07f,0,.39f),new Vector3(.18f,.045f,.18f),silver,new Vector3(0,0,-8));
                Box("Blade edge",new Vector3(.17f,0,.39f),new Vector3(.016f,.037f,.19f),silver);
            }
            else if (item.Kind == ItemKind.Ammo)
            {
                bool shell = id == "ammo12";
                Material casing = shell ? Material("red shells",new Color(.67f,.13f,.10f)) : brass;
                float h = id == "ammo9" ? .09f : shell ? .13f : .16f;
                for (int i=0;i<3;i++)
                {
                    float x = (i-1)*.046f;
                    Tube("Cartridge casing",new Vector3(x,h*.42f,0),shell ? .039f : .028f,h*.8f,casing);
                    Tube("Primer rim",new Vector3(x,.008f,0),shell ? .043f : .032f,.015f,brass);
                    Part(p,"Projectile",PrimitiveType.Sphere,new Vector3(x,h*.85f,0),new Vector3(.029f,shell ? .014f : .05f,.029f),shell ? casing : silver);
                }
            }
            else if (id == "wood")
            {
                for (int i=0;i<3;i++)
                {
                    Tube("Log bark",new Vector3((i-1)*.15f,i==1?.13f:.06f,0),.15f,.5f,wood,new Vector3(90,0,0));
                    Tube("Cut end",new Vector3((i-1)*.15f,i==1?.13f:.06f,.253f),.135f,.006f,tan,new Vector3(90,0,0));
                }
            }
            else if (id == "leather")
            {
                Material hide = Material("cured leather", new Color(.44f, .25f, .13f));
                Tube("Rolled hide", new Vector3(0, .065f, 0), .13f, .36f, hide, new Vector3(90, 18, 0));
                Box("Folded flap", new Vector3(.02f, .022f, .04f), new Vector3(.24f, .024f, .30f), hide, new Vector3(0, 18, 0));
                foreach (float z in new[] { -.09f, .09f })
                    Tube("Leather strap", new Vector3(0, .065f, z), .138f, .024f, dark, new Vector3(90, 18, 0));
            }
            return root;
        }
    }
}
