using System.Collections;
using System.Linq;
using UnityEngine;

namespace ProjectTest.Gameplay.Editor
{
    public static partial class CoastPlayChecks
    {
        static void Grade(PlacedBuildPiece piece,int grade)
        {
            piece.State.grade=grade;
            piece.State.hp=piece.State.MaxHp;
            piece.RefreshCondition();
        }
        static void ReviewYards(CoastInteriors rooms)
        {
            string[] props={"Service mast","Dock cleats","Caged tank","Winter woodstack","Rain collectors",
                "Garden bench","Ore skip","Sandbag cover","Cable reel","Runway beacon","Manifold","Checkpoint"};
            var list=rooms.GetComponentsInChildren<MeshFilter>(true)
                .Where(m=>props.Contains(m.name) && m.transform.parent.name.StartsWith("Interior ")).ToList();
            var places=list.Select(m=>m.transform.parent.name.Substring(9)).Distinct().ToList();
            Check(list.Count==rooms.OutsideCount && list.All(m=>m.TryGetComponent<Collider>(out _)),"grounded exterior props at "+places.Count+" buildings");
            foreach(string prefix in new[]{"Mirskoy","Cloudsville","Police","Mines","EVO","Argon","Airfield","Kane","RoadFuel","NF","FM"})
                Check(places.Any(name=>name.Contains(prefix)),"exterior coverage "+prefix);
            foreach(string name in props){
                var all=list.Where(m=>m.name==name).ToList();
                Note("Exterior "+name+" "+all.Count);
                var item=all.FirstOrDefault(m=>m.gameObject.activeInHierarchy);
                if(!item)continue;
                var t=item.transform;
                Photo("Outlands-"+name.Replace(' ','-'),t.TransformPoint(new Vector3(2.4f,1.76f,2.4f)),t.position+Vector3.up*.71f,48);
            }
        }
        static IEnumerator ReviewSentries(CoastFront front,CoastWorld scene)
        {
            int before=front.ReviewShotCount;
            var gun=front.Sentry(1);
            Vector3 p=gun.Barrel.position;
            Vector3 watch=default;
            bool found=false;
            for(int j=0;j<24 && !found;j++){
                var test=p+Quaternion.Euler(0,15*j,0)*Vector3.forward*14;
                if(!CoastRules.Ground(test,out var floor) || Mathf.Abs(floor.y-p.y)>9)continue;
                if(Physics.CheckCapsule(floor+Vector3.up*.39f,floor+Vector3.up*1.52f,.33f,~0,QueryTriggerInteraction.Ignore))continue;
                if(Physics.Linecast(floor+Vector3.up*1.17f,p,out var cover,CoastRules.FloorMask,QueryTriggerInteraction.Ignore) &&
                    cover.collider.GetComponentInParent<CoastTarget>()!=gun)continue;
                watch=floor;found=true;
            }
            Check(found,"open firing lane at Breach "+p);
            if(!found)yield break;
            scene.Teleport(watch);
            float end=Time.time+5;
            while(Time.time<end && (!gun.Tracking || front.ReviewShotCount==before))yield return null;
            Check(gun.Tracking && front.ReviewShotCount>before,"sentries track and shoot before healing, shots "+(front.ReviewShotCount-before)+" target "+watch);
            var rayOrigin=watch+Vector3.up*1.17f;
            Check(Physics.Raycast(rayOrigin,p-rayOrigin,out var hit,22,~0,QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<CoastTarget>()==gun,"line of fire reaches rotating Breach gun");
            foreach(int i in new[]{0,1,3}){
                var barrel=front.Sentry(i).Barrel;
                Photo("Outlands-sentry-"+i,barrel.position+barrel.rotation*new Vector3(2.1f,1.14f,2.4f),barrel.position+Vector3.up*.05f,45);
            }
        }
    }
}
