using UnityEngine;

namespace ProjectTest.Gameplay
{
    // One target state for the visual, the physical leaf and the save file.
    // Reversing mid-swing keeps the current angle, including on a remote peer.
    public sealed class BuildDoor : MonoBehaviour
    {
        public Transform[] Hinges = new Transform[0];
        public float[] Angles = new float[0];
        public bool Open { get; private set; }
        public bool Moving { get; private set; }
        private float fraction;
        public void Restore(bool open)
        {
            Open = open;
            Moving = false;
            fraction = open ? 1f : 0f;
            Apply();
        }
        public void Toggle() => SetOpen(!Open);
        public void SetOpen(bool open)
        {
            if (Open == open) return;
            Open = open;
            Moving = true;
            var piece=GetComponent<PlacedBuildPiece>();
            if(piece && piece.State!=null)ImpactSounds.Door(transform.position,piece.State.grade>=3,open);
        }
        private void Update()
        {
            if (!Moving) return;
            float target = Open ? 1f : 0f;
            fraction = Mathf.MoveTowards(fraction, target, Time.deltaTime / .52f);
            Apply();
            Moving = fraction != target;
        }
        private void Apply()
        {
            float t = Mathf.SmoothStep(0f, 1f, fraction);
            for (int i = 0; i < Hinges.Length; i++)
            {
                if (!Hinges[i]) continue;
                float angle = i < Angles.Length ? Angles[i] : 100f;
                Hinges[i].localRotation = Quaternion.Euler(0, angle * t, 0);
            }
        }
    }
}
