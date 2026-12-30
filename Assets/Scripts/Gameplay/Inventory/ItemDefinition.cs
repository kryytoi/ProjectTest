using UnityEngine;

namespace ProjectTest.Gameplay
{
    [CreateAssetMenu(menuName = "Project Test/Предмет", fileName = "Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        public string Id, Name;
        [TextArea] public string Description;
        public ItemKind Kind;
        public ItemRarity Rarity;
        [Min(1)] public int StackSize = 1;
        public AmmoKind Ammo;
        public ArmorSlot Armor;
        [Range(0, 4)] public int ArmorTier;
        [Min(0)] public int MagazineSize;
        [Min(1)] public int Pellets = 1;
        [Min(0)] public float Damage, FireInterval, ReloadSeconds, Range;
        [Range(0, 1)] public float Protection;
        public bool Automatic;
        public bool CanHold => Kind == ItemKind.Weapon || Kind == ItemKind.Tool || Kind == ItemKind.Explosive;
        public int MaxStack => Kind == ItemKind.Weapon || Kind == ItemKind.Tool || Kind == ItemKind.Armor
            ? 1 : Mathf.Clamp(StackSize, 1, 9999);
        public bool Stackable => MaxStack > 1;
        public Color Color => ItemCatalog.RarityColor(Rarity);
    }
}
