using System.Collections;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectTest.Gameplay
{
    public sealed class SurvivalBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            MobilePlayerController.UIBlocked=false;
            SceneManager.sceneLoaded-=Loaded; SceneManager.sceneLoaded+=Loaded;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AfterLoad() => Loaded(SceneManager.GetActiveScene(),LoadSceneMode.Single);
        private static void Loaded(Scene scene,LoadSceneMode mode)
        {
            if((scene.name!="SampleScene" && scene.name!="Coast") || FindAnyObjectByType<SurvivalBootstrap>()!=null) return;
            var motor=FindAnyObjectByType<MobilePlayerController>();
            if(scene.name=="Coast" && motor) motor.enabled=false;
            new GameObject("Survival gameplay").AddComponent<SurvivalBootstrap>();
        }
        private IEnumerator Start()
        {
            // GameSession first finishes assembling the existing animated avatar.
            yield return null; yield return null;
            var motor=FindAnyObjectByType<MobilePlayerController>(); if(motor==null) yield break;
            MenuUI.EnsureEventSystem();
            var outfit=motor.VisualRoot.GetComponent<PlayerOutfit>();
            if(outfit==null) outfit=motor.VisualRoot.gameObject.AddComponent<PlayerOutfit>();
            outfit.Build();
            var body=PlayerIdleAnimation.ReplaceStaticVisual(motor.VisualRoot); if(body!=null) outfit.FollowSkeleton(body.transform);
            var inventory=motor.GetComponent<PlayerInventory>(); if(inventory==null) inventory=motor.gameObject.AddComponent<PlayerInventory>();
            CoastSession session=null;
            if(CoastRules.Active)
            {
                motor.enabled=false;
                session=gameObject.AddComponent<CoastSession>();
                session.LoadGround(inventory);
                motor.enabled=true;
            }
            var view=motor.gameObject.AddComponent<PlayerEquipmentView>(); view.Bind(inventory,motor.VisualRoot);
            Terrain terrain=Terrain.activeTerrain;
            TreeHarvestSystem trees=null;
            if(terrain!=null) { trees=gameObject.AddComponent<TreeHarvestSystem>(); trees.Bind(terrain); }
            var combat=motor.gameObject.AddComponent<PlayerCombat>(); combat.Bind(inventory,view,trees);
            var hud=gameObject.AddComponent<GameplayHud>(); hud.Bind(inventory,combat);
            var construction=gameObject.AddComponent<ConstructionSystem>();
            try { construction.Bind(inventory,hud,combat); }
            catch(System.Exception ex)
            {
                Debug.LogException(ex);
                construction.enabled=false;
                construction=null;
            }
            if(session) session.Bind(inventory,combat,construction);
            var map=gameObject.AddComponent<IslandMapOverlay>(); map.Bind(motor.transform,hud);
        }
        private void OnDestroy() => MobilePlayerController.UIBlocked=false;
    }
}
