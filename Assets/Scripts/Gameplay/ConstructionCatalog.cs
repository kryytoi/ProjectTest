using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    [Serializable]
    public sealed class BuildOption
    {
        public string Id, Title;
        public int Category;
        public GameObject Prefab;
        public Sprite Icon;
        public bool Floor, Wall;
        public Vector3 Size;
        public int WoodCost;
        public bool Furnishing => Id == "workbench" || Id == "craft_crate" || Id == "cupboard" || Id == "furnace";
        public bool GroundPiece => Id == "foundation" || Id == "gate" || Id == "fence" || Id == "bridge" || Id == "rails";
        public bool Slab => Floor && Id != "ramp_floor" && Id != "bridge" && Id != "rails";
        public BuildCost Cost => Id switch {
            "workbench" => new BuildCost("wood", WoodCost, "parts", 4),
            "craft_crate" => new BuildCost("wood", WoodCost, "stone", 2),
            "rails" => new BuildCost("wood", WoodCost, "iron", 4),
            "bridge" or "gate" => new BuildCost("wood", WoodCost, "parts", 2),
            _ => new BuildCost("wood", WoodCost,
            Id == "furnace" ? "stone" : Id == "cupboard" ? "parts" : null,
            Id == "furnace" ? 30 : Id == "cupboard" ? 1 : 0)
        };
    }

    [CreateAssetMenu(menuName = "Project Test/Construction Catalogue")]
    public sealed class ConstructionCatalog : ScriptableObject
    {
        public BuildOption[] Options = new BuildOption[0];
        public Sprite HammerIcon;
        public BuildOption Find(string id) => Array.Find(Options, item => item.Id == id);

        // The source asset is shared with the existing scene and construction importer.
        // Derive variants on a clone so neither the prefab nor the asset is modified.
        public ConstructionCatalog ForSurvival()
        {
            var result = Instantiate(this);
            var options = new List<BuildOption>(result.Options);
            var floor = result.Find("floor");
            var door = result.Find("door_wall");
            door.Title = "Дверной проём";
            result.Find("craft_crate").Title = "Деревянный ящик";
            result.Find("ramp_floor").Title = "Лестница";
            options.Insert(0, new BuildOption { Id = "foundation", Title = "Фундамент", Floor = true, Category = 1,
                Prefab = floor.Prefab, Icon = floor.Icon, Size = floor.Size });
            options.Add(new BuildOption { Id = "ceiling", Title = "Потолок", Floor = true, Category = 1,
                Prefab = floor.Prefab, Icon = floor.Icon, Size = floor.Size });
            options.Add(new BuildOption { Id = "door", Title = "Дверь", Category = 1,
                Prefab = door.Prefab, Icon = door.Icon, Size = new Vector3(.96f, 2.2f, .153f) });
            options.Add(new BuildOption { Id = "cupboard", Title = "Эмбер-шкаф", Category = 3,
                Size = new Vector3(1f, 1.8f, .65f) });
            options.Add(new BuildOption { Id = "furnace", Title = "Печь", Category = 3,
                Size = new Vector3(1.1f, 1.35f, 1.1f) });
            options.Add(new BuildOption { Id="workbench", Title="Главный верстак", Category=3, WoodCost=30,
                Size=new Vector3(1.82f,1.60f,.8f), Icon=RoadModels.BenchIcon });
            foreach (var item in options)
            {
                if (item.WoodCost > 0) continue;
                switch (item.Id)
                {
                    case "cupboard": item.WoodCost = 25; break;
                    case "furnace": case "door": case "low_wall": item.WoodCost = 5; break;
                    case "craft_crate": case "foundation": item.WoodCost = 15; break;
                    case "gate": case "bridge": case "fence": item.WoodCost = 20; break;
                    default: item.WoodCost = 10; break;
                }
            }
            result.Options = options.ToArray();
            return result;
        }
    }
}
