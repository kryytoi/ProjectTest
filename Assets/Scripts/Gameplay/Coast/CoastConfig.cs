using UnityEngine;
namespace ProjectTest.Gameplay
{
    [CreateAssetMenu(menuName="Project Test/Coast balance")]
    public sealed class CoastConfig : ScriptableObject
    {
        [Min(1)] public int graceSeconds = 2400, raidSeconds = 1800, emberSeconds = 86400;
        [Min(1)] public int treeSeconds = 300, stoneSeconds = 120, ironSeconds = 120, steelSeconds = 120, coalSeconds = 120;
        [Min(1)] public int lootSeconds = 900, bossSeconds = 1800;
        [Range(0,1)] public float oreEmberChance = .04f;
        [Range(25,70)] public int targetFps = 30;
        [Range(75,220)] public float vegetationDistance = 132;
        [Range(160,450)] public float sceneryDistance = 290;
        public int Respawn(string id)
        {
            switch(id)
            {
                case "wood": return treeSeconds;
                case "iron_ore": return ironSeconds;
                case "steel_ore": return steelSeconds;
                case "coal": return coalSeconds;
                default: return stoneSeconds;
            }
        }
    }
}
