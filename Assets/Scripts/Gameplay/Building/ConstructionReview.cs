#if UNITY_EDITOR || COAST_LAN_QA
using UnityEngine;
namespace ProjectTest.Gameplay
{
    public sealed partial class ConstructionSystem
    {
        public PlacedBuildPiece ReviewPiece(string id, Vector3 point, float yaw=0, PlacedBuildPiece parent=null)
        {
            if(!CoastRules.TestMode)throw new System.InvalidOperationException();
            var option=Catalog.Find(id);
            if(option==null)return null;
            var instance=CreateInstance(option);
            AddStructure(instance,option,point,yaw,parent?bases[parent.State.baseId]:null,parent);
            Physics.SyncTransforms();
            return instance.GetComponent<PlacedBuildPiece>();
        }
        public void ReviewClear(PlacedBuildPiece piece)
        {
            if(!CoastRules.TestMode)throw new System.InvalidOperationException();
            var state=piece.State;
            var house=bases[state.baseId];
            RemovePiece(state,false);
            if(!world.pieces.Exists(p=>p.baseId==house.id)){world.bases.Remove(house);bases.Remove(house.id);}
            SaveWorld();
        }
    }
}
#endif
