#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace ProjectTest.Gameplay
{
    public static class BuildingRuleChecks
    {
        [UnityEditor.MenuItem("Tools/Project Test/Coast/Test Construction Rules")]
        public static void Run()
        {
            void Check(bool ok, string error)
            {
                if (!ok) throw new InvalidOperationException(error);
            }
            var home = BaseMaintenance.Start(100, 2400);
            Check(!home.Expired(2499) && home.Expired(2500), "Foundation 40 min");
            var cupboard = new BuildingPieceState { uid = "cab", id = "cupboard" };
            cupboard.contents.Add(new InventoryEntry { itemId = "ember", quantity = 3 });
            home.cupboardId = cupboard.uid;
            home.Advance(200, cupboard, 86400, 2400);
            Check(home.paidUntil == 86600 && cupboard.Embers == 2 && home.deadline == 0, "One day paid");
            Check(!home.Advance(201, cupboard, 86400, 2400) && cupboard.Embers == 2, "No double charge");
            home.Advance(200 + 2 * 86400 + 45, cupboard, 86400, 2400);
            Check(home.paidUntil == 200 + 3 * 86400 && cupboard.Embers == 0, "Offline catch-up");
            home.Advance(200 + 3 * 86400 + 3000, cupboard, 86400, 2400);
            Check(home.Expired(200 + 3 * 86400 + 3000), "Offline expiry");
            home = BaseMaintenance.Start(100, 2400);
            home.LoseCupboard(300, 1800);
            Check(home.raided && !home.Expired(2099) && home.Expired(2100), "Raid 30 min");
            home.cupboardId = cupboard.uid;
            cupboard.contents.Add(new InventoryEntry { itemId = "ember", quantity = 1 });
            home.Advance(2099, cupboard, 86400, 2400);
            Check(!home.raided && home.deadline == 0 && !home.Expired(2100), "Restoration before deadline");
            var items = new List<BuildingPieceState> {
                new BuildingPieceState { uid = "foundation", grounded = true },
                new BuildingPieceState { uid = "wall", supports = { "foundation" } },
                new BuildingPieceState { uid = "ceiling", supports = { "wall", "other" } },
                new BuildingPieceState { uid = "other", supports = { "ceiling" } }
            };
            Check(BuildingRules.Supported(items).Count == 4, "Connected roof");
            items.RemoveAt(1);
            Check(BuildingRules.Supported(items).Count == 1, "Unsupported cycle collapses");
            Check(BuildingRules.Damage(0, "axe") == 0 && BuildingRules.Damage(0, "ak47") == 0 &&
                  BuildingRules.Damage(4, "c4") < BuildingRules.Damage(0, "c4") &&
                  BuildingRules.Damage(4, "cobalt") > BuildingRules.Damage(4, "dynamite"), "Raid damage types");
            UnityEngine.Debug.Log("Construction rules PASS (10 checks)");
        }
    }
}
#endif
