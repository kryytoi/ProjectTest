using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    public enum ItemKind { Resource, Ammo, Weapon, Tool, Armor, Explosive, Consumable }
    public enum ItemRarity { Common, Green, Purple, Red }
    public enum AmmoKind { None, NineMM, Rifle556, Gauge12 }
    public enum ArmorSlot { None = 0, Chestplate = 1, Helmet = 2, LegArmor = 3 }

    public static class ItemCatalog
    {
        private const string Folder = "Survival/Items/";
        private static ItemDefinition[] items;
        private static readonly Dictionary<string, ItemDefinition> ById = new Dictionary<string, ItemDefinition>();

        // Load on demand, on the main thread. An unexported project can still use the same defaults.
        public static ItemDefinition[] All
        {
            get
            {
                if (items == null || items.Length == 0 || items[0] == null)
                {
                    ById.Clear();
                    items = Defaults();
                    foreach (var item in items) ById.Add(item.Id, item);
                }
                return items;
            }
        }

        // Also used by save callbacks off the main thread; never load assets here.
        internal static string CanonicalId(string id) =>
            id == "vest" ? "iron_chest" : id == "helmet" ? "leather_helmet" : id;

        public static ItemDefinition Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            id = CanonicalId(id);
            if (ById.TryGetValue(id, out var item) && item != null) return item;
            _ = All;
            return ById.TryGetValue(id, out item) ? item : null;
        }

        private static ItemDefinition Define(string id, string name, ItemKind kind, ItemRarity rarity, string description,
            AmmoKind ammo = AmmoKind.None, int magazine = 0, float damage = 0, float interval = .15f,
            float reload = 2, float range = 100, bool automatic = false, int pellets = 1,
            ArmorSlot armor = ArmorSlot.None, float protection = 0, int armorTier = 0, int stack = 0)
        {
            var item = Resources.Load<ItemDefinition>(Folder + id);
            if (item != null && item.Id == id) return item;
            item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.name = item.Id = id;
            item.Name = name;
            item.Kind = kind;
            item.Rarity = rarity;
            item.Description = description;
            item.Ammo = ammo;
            item.MagazineSize = magazine;
            item.Damage = damage;
            item.FireInterval = interval;
            item.ReloadSeconds = reload;
            item.Range = range;
            item.Automatic = automatic;
            item.Pellets = pellets;
            item.Armor = armor;
            item.ArmorTier = armorTier;
            item.Protection = protection;
            item.StackSize = stack > 0 ? stack : kind == ItemKind.Resource ? 1000 : kind == ItemKind.Ammo ? 250 : 1;
            return item;
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Project Test/Gameplay/Export missing Item Definitions")]
        public static void ExportDefaults()
        {
            const string root = "Assets/Resources/Survival";
            if (!UnityEditor.AssetDatabase.IsValidFolder(root + "/Items"))
                UnityEditor.AssetDatabase.CreateFolder(root, "Items");
            foreach (var item in All)
            {
                string path = "Assets/Resources/" + Folder + item.Id + ".asset";
                if (UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDefinition>(path) == null)
                    UnityEditor.AssetDatabase.CreateAsset(item, path);
            }
            UnityEditor.AssetDatabase.SaveAssets();
        }
#endif

        private static ItemDefinition Armor(string id, string name, ArmorSlot slot, int tier, int percent)
        {
            string zone = slot == ArmorSlot.Helmet ? "голову" : slot == ArmorSlot.Chestplate ? "торс" : "ноги";
            return Define(id, name, ItemKind.Armor, (ItemRarity)(tier - 1),
                $"Тир {tier}. Снижает урон при попадании в {zone} на {percent}%.",
                armor: slot, armorTier: tier, protection: percent / 100f);
        }

        private static ItemDefinition[] Defaults() => new[]
        {
            Define("scrap","Скрап",ItemKind.Resource,ItemRarity.Common,"В синих и жёлтых бочках и снаряжении охраны. Нужен для изучения чертежей."),
            Define("oil","Нефть",ItemKind.Resource,ItemRarity.Green,"Из красных бочек. Припаркуй машину у исправной колонки и подойди к ней.",stack:100),
            Define("saddle","Седло",ItemKind.Resource,ItemRarity.Green,"Подойди к лошади и закрепи седло.", stack:1),
            Define("wood", "Древесина", ItemKind.Resource, ItemRarity.Common, "Ресурс, получаемый при рубке деревьев."),
            Define("ammo9", "Патроны 9 мм", ItemKind.Ammo, ItemRarity.Common, "Для ППШ-41 и MP7.", AmmoKind.NineMM),
            Define("ammo556", "Патроны 5.56", ItemKind.Ammo, ItemRarity.Common, "Для AK47, M4A1, SCAR-L, AUG и ARX.", AmmoKind.Rifle556),
            Define("ammo12", "12 калибр", ItemKind.Ammo, ItemRarity.Common, "Для Barret, Saiga-12, M700 и SPAS-12.", AmmoKind.Gauge12),
            Define("axe", "Каменный топор", ItemKind.Tool, ItemRarity.Common, "Ударь по стволу, чтобы добыть древесину.", damage: 25, interval: .7f, range: 3.2f),
            Define("ppsh41", "ППШ-41", ItemKind.Weapon, ItemRarity.Green, "Пистолет-пулемёт с барабанным магазином.", AmmoKind.NineMM, 71, 18, .085f, 2.8f, 90, true),
            Define("mp7", "MP7", ItemKind.Weapon, ItemRarity.Green, "Компактный пистолет-пулемёт.", AmmoKind.NineMM, 40, 19, .08f, 2, 90, true),
            Define("ak47", "AK47", ItemKind.Weapon, ItemRarity.Purple, "Автомат. Можно найти в жёлтой и красной комнатах.", AmmoKind.Rifle556, 30, 32, .12f, 2.4f, 180, true),
            Define("m4a1", "M4A1", ItemKind.Weapon, ItemRarity.Purple, "Штурмовая винтовка из жёлтой и красной комнат.", AmmoKind.Rifle556, 30, 28, .095f, 2.1f, 180, true),
            Define("scar_l", "SCAR-L", ItemKind.Weapon, ItemRarity.Purple, "Штурмовая винтовка из жёлтой и красной комнат.", AmmoKind.Rifle556, 30, 34, .13f, 2.3f, 190, true),
            Define("aug", "AUG", ItemKind.Weapon, ItemRarity.Red, "Очень редкая винтовка с компоновкой булл-пап.", AmmoKind.Rifle556, 30, 36, .1f, 2.4f, 200, true),
            Define("arx", "ARX", ItemKind.Weapon, ItemRarity.Red, "Очень редкий автомат с тактическим обвесом.", AmmoKind.Rifle556, 30, 39, .105f, 2.2f, 200, true),
            Define("barret", "Barret", ItemKind.Weapon, ItemRarity.Red, "Очень редкая дальнобойная винтовка.", AmmoKind.Gauge12, 10, 110, 1.1f, 3.1f, 350),
            Define("saiga12", "Saiga-12", ItemKind.Weapon, ItemRarity.Red, "Очень редкий полуавтоматический дробовик.", AmmoKind.Gauge12, 8, 15, .35f, 2.7f, 60, pellets: 8),
            Define("m700", "M700", ItemKind.Weapon, ItemRarity.Purple, "Винтовка с продольно-скользящим затвором. Добыча из комнат.", AmmoKind.Gauge12, 5, 90, 1.25f, 2.8f, 300),
            Define("spas12", "SPAS-12", ItemKind.Weapon, ItemRarity.Green, "Помповый дробовик для ближнего боя.", AmmoKind.Gauge12, 8, 12, .8f, 3, 50, pellets: 8),
            Define("leather", "Кожа", ItemKind.Resource, ItemRarity.Common, "Материал для кожаной брони. Ищи в домах и магазинах."),
            Armor("leather_helmet", "Кожаный шлем", ArmorSlot.Helmet, 1, 15),
            Armor("leather_chest", "Кожаный нагрудник", ArmorSlot.Chestplate, 1, 20),
            Armor("leather_legs", "Кожаные поножи", ArmorSlot.LegArmor, 1, 10),
            Armor("iron_helmet", "Железный шлем", ArmorSlot.Helmet, 2, 30),
            Armor("iron_chest", "Железный нагрудник", ArmorSlot.Chestplate, 2, 35),
            Armor("iron_legs", "Железные поножи", ArmorSlot.LegArmor, 2, 25),
            Armor("steel_helmet", "Стальной шлем", ArmorSlot.Helmet, 3, 45),
            Armor("steel_chest", "Стальной нагрудник", ArmorSlot.Chestplate, 3, 50),
            Armor("steel_legs", "Стальные поножи", ArmorSlot.LegArmor, 3, 40),
            Armor("assault_helmet", "Штурмовой шлем", ArmorSlot.Helmet, 4, 60),
            Armor("assault_chest", "Штурмовой нагрудник", ArmorSlot.Chestplate, 4, 65),
            Armor("assault_legs", "Штурмовые поножи", ArmorSlot.LegArmor, 4, 55),
            Define("pickaxe", "Каменная кирка", ItemKind.Tool, ItemRarity.Common, "Разбивает камни и рудные жилы.", damage: 25, interval: .7f, range: 3.2f),
            Define("stone", "Камень", ItemKind.Resource, ItemRarity.Common, "Материал для строительства и улучшения базы."),
            Define("iron_ore", "Железная руда", ItemKind.Resource, ItemRarity.Common, "Переплавь в железо с помощью угля."),
            Define("steel_ore", "Стальная руда", ItemKind.Resource, ItemRarity.Green, "Переплавь в сталь с помощью угля."),
            Define("coal", "Уголь", ItemKind.Resource, ItemRarity.Common, "Топливо для переплавки руды."),
            Define("iron", "Железо", ItemKind.Resource, ItemRarity.Green, "Металл для строительства и улучшений."),
            Define("steel", "Сталь", ItemKind.Resource, ItemRarity.Purple, "Прочный металл для усиления базы."),
            Define("ember", "Эмберы", ItemKind.Resource, ItemRarity.Purple, "Переложи в эмбер-шкаф, чтобы поддерживать базу."),
            Define("parts", "Компоненты", ItemKind.Resource, ItemRarity.Green, "Детали для строительства и изготовления предметов."),
            Define("c4", "Заряд C4", ItemKind.Explosive, ItemRarity.Red, "Возьми в руки и используй у постройки.", stack: 10),
            Define("dynamite", "Динамит", ItemKind.Explosive, ItemRarity.Purple, "Возьми в руки и используй у постройки.", stack: 10),
            Define("cobalt", "Кобальт-бомба", ItemKind.Explosive, ItemRarity.Red, "Возьми в руки и используй у постройки.", stack: 10),
            Define("food", "Еда", ItemKind.Consumable, ItemRarity.Common, "Восстанавливает сытость.", stack: 20),
            Define("medkit", "Аптечка", ItemKind.Consumable, ItemRarity.Green, "Восстанавливает до 60 ед. здоровья.", stack: 10),
            Define("bandage", "Бинт", ItemKind.Consumable, ItemRarity.Common, "Чистая перевязочная лента. Восстанавливает до 25 ед. здоровья.", stack: 10)
        };
        public static string AmmoId(AmmoKind ammo) => ammo == AmmoKind.NineMM ? "ammo9" : ammo == AmmoKind.Rifle556 ? "ammo556" : ammo == AmmoKind.Gauge12 ? "ammo12" : null;
        public static string AmmoName(AmmoKind ammo) => ammo == AmmoKind.NineMM ? "9 мм" : ammo == AmmoKind.Rifle556 ? "5.56" : ammo == AmmoKind.Gauge12 ? "12 калибр" : "";
        public static Color RarityColor(ItemRarity rarity) => rarity == ItemRarity.Green ? new Color(.32f,.83f,.49f) :
            rarity == ItemRarity.Purple ? new Color(.7f,.4f,1f) : rarity == ItemRarity.Red ? new Color(1f,.28f,.32f) : new Color(.63f,.69f,.65f);
        public static string RarityName(ItemRarity rarity) => rarity == ItemRarity.Green ? "ОБЫЧНОЕ" : rarity == ItemRarity.Purple ? "РЕДКОЕ" : rarity == ItemRarity.Red ? "ЛЕГЕНДАРНОЕ" : "РЕСУРС / СНАРЯЖЕНИЕ";
    }
}
