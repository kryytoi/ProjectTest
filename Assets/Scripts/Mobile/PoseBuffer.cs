using System.Collections.Generic;
using UnityEngine;
namespace ProjectTest.Mobile
{
    // Undo only the procedural layer before Legacy Animation samples the next frame.
    public sealed class PoseBuffer
    {
        readonly Transform[] joints;
        readonly Quaternion[] rotations;
        readonly Vector3[] positions;
        bool written;
        public PoseBuffer(Transform root){
            var list=new List<Transform>();
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
                if(t.name.Contains("mixamorig:"))list.Add(t);
            joints=list.ToArray(); rotations=new Quaternion[joints.Length];positions=new Vector3[joints.Length];
        }
        public void Capture(){
            for(int i=0;i<joints.Length;i++)joints[i].GetLocalPositionAndRotation(out positions[i],out rotations[i]);
            written=true;
        }
        public void Restore(){
            if(!written)return;
            for(int i=0;i<joints.Length;i++)if(joints[i])joints[i].SetLocalPositionAndRotation(positions[i],rotations[i]);
            written=false;
        }
    }
}