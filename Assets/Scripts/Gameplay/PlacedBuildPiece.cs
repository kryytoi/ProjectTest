using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    public sealed class PlacedBuildPiece : MonoBehaviour
    {
        public string Id;
        public bool Floor, Wall;
        public Vector3 Size;
        public BuildingPieceState State { get; private set; }
        public BuildOption Option { get; private set; }
        public BuildDoor Door { get; private set; }
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color[] Tint =
        {
            new Color(.56f, .44f, .28f), new Color(.44f, .26f, .12f), new Color(.50f, .49f, .45f),
            new Color(.34f, .38f, .41f), new Color(.47f, .59f, .67f)
        };
        public void Bind(BuildOption option, BuildingPieceState state)
        {
            Id = option.Id; Option = option; State = state; Size = option.Size; Floor = option.Floor; Wall = option.Wall;
            if (Id == "door" || Id == "gate") Door = GetComponent<BuildDoor>();
            if (Door != null) Door.Restore(state.open);
            RefreshCondition();
        }

        int drawnGrade;
        readonly List<Transform> cladding = new();
        void RebuildShell()
        {
            if (Option.Furnishing || drawnGrade == State.grade) return;
            foreach (var old in cladding)
                if (old) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
            cladding.Clear();
            drawnGrade = State.grade;
            foreach (var view in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (view.GetComponent<FoundationSupports>()) continue;
                view.enabled = drawnGrade == 0;
            }
            if (drawnGrade == 0) return;
            string group = "Grade/" + drawnGrade + "/";
            void Add(string name, Transform parent)
            {
                var shell = CoastHardware.Make(group + name, parent, Vector3.zero);
                if (!shell) throw new System.InvalidOperationException("Missing construction model " + group + name);
                cladding.Add(shell);
            }
            if (Id != "door") Add(Id=="foundation" || Id=="ceiling" ? "floor" : Id, transform);
            if (Door)
                foreach (var hinge in Door.Hinges)
                {
                    var leaf=hinge.GetComponentInChildren<BoxCollider>(true).transform;
                    Add(Id=="gate" ? "gate_leaf" : "door_leaf", leaf);
                    if (Id=="gate" && leaf.localPosition.x<0)
                        cladding[cladding.Count-1].localScale=new Vector3(-1,1,1);
                }
        }
        public void RefreshCondition()
        {
            RebuildShell();
            float condition = Mathf.Clamp01((float)State.hp / State.MaxHp);
            var block = new MaterialPropertyBlock();
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (renderer.name.StartsWith("Grade/"))
                {
                    if (condition >= .999f) renderer.SetPropertyBlock(null);
                    else
                    {
                        block.Clear();
                        block.SetFloat("_WearLevel", 1f - condition);
                        renderer.SetPropertyBlock(block);
                    }
                    continue;
                }
                var mat = renderer.sharedMaterial;
                Color baseColor = mat && mat.HasProperty(ColorId) ? mat.GetColor(ColorId) : Color.white;
                Color materialColor = Option.Furnishing ? baseColor : Color.Lerp(baseColor, Tint[State.grade], .8f);
                renderer.GetPropertyBlock(block);
                block.SetColor(ColorId, Color.Lerp(new Color(.2f, .055f, .025f), materialColor, condition));
                renderer.SetPropertyBlock(block);
            }
        }

        public IEnumerable<Transform> Sockets(bool forFloor)
        {
            string prefix = forFloor ? "SnapFloor_" : "SnapWall_";
            foreach (Transform child in transform)
                if (child.name.StartsWith(prefix)) yield return child;
        }
    }
}
