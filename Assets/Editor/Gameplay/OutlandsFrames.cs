using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectTest.Gameplay.Editor
{
    public static partial class CoastPlayChecks
    {
        static string CaptureRun=>SessionState.GetString("Coast.VisualRun","");
        // Keep both passes at the aspect ratio and pixel dimensions of the supplied phone clip.
        static void SetView(bool restore)
        {
            if(CaptureRun=="")return;
            var editor=typeof(EditorWindow).Assembly;
            var type=editor.GetType("UnityEditor.GameView");
            var view=EditorWindow.GetWindow(type);
            const BindingFlags instance=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
            var selected=type.GetProperty("selectedSizeIndex",instance);
            const string prior="Outlands.PriorSize";
            if(restore){
                int previous=SessionState.GetInt(prior,-1);
                if(previous>=0)selected.SetValue(view,previous);
                SessionState.SetInt(prior,-1);
                SessionState.SetString("Coast.VisualRun","");
                return;
            }
            SessionState.SetInt(prior,(int)selected.GetValue(view));
            Type sizes=editor.GetType("UnityEditor.GameViewSizes");
            var registry=typeof(ScriptableSingleton<>).MakeGenericType(sizes).GetProperty("instance",BindingFlags.Public|BindingFlags.Static).GetValue(null);
            var method=sizes.GetMethod("GetGroup");
            var groupType=method.GetParameters()[0].ParameterType;
            var current=type.GetProperty("currentSizeGroupType",instance)?.GetValue(view) ??
                Enum.Parse(groupType,"Android");
            object group=method.Invoke(registry,new[]{current});
            string[] names=(string[])group.GetType().GetMethod("GetDisplayTexts").Invoke(group,null);
            int i=Array.FindIndex(names,s=>s.Contains("ProjectTest 1280x590"));
            if(i<0){
                var sizeType=editor.GetType("UnityEditor.GameViewSize");
                var kind=Enum.Parse(editor.GetType("UnityEditor.GameViewSizeType"),"FixedResolution");
                var size=Activator.CreateInstance(sizeType,instance,null,new object[]{kind,1280,590,"ProjectTest 1280x590"},null);
                group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});
                i=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null)-1;
            }
            selected.SetValue(view,i);
            view.Repaint();
        }
        static IEnumerator DisplayFrame(string label)
        {
            var end=Time.frameCount+5;
            while(Time.frameCount<end)yield return null;
            Canvas.ForceUpdateCanvases();
            var folder="Tools/Outlands/"+CaptureRun;
            Directory.CreateDirectory(folder);
            Note("FRAME "+label+" "+Screen.width+" x "+Screen.height);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(folder+"/"+label+".png"));
            end=Time.frameCount+5;
            while(Time.frameCount<end)yield return null;
        }
        static IEnumerator VisualWalk(PlayerInventory bag,CoastWorld world)
        {
            var player=bag.GetComponent<MobilePlayerController>();
            var hud=Get<GameplayHud>();
            var orbit=Camera.main.GetComponent<MobileThirdPersonCamera>();
            foreach(var pair in new (string id,int count)[]{("wood",86),("stone",44),("iron",12),("medkit",2),("food",4),("ammo556",30),("ak47",1),("scrap",19)})
                if(ItemCatalog.Get(pair.id)!=null)bag.TryAdd(pair.id,pair.count);
            var axe=bag.Entries.FirstOrDefault(e=>e.itemId=="axe");
            if(axe!=null)bag.Equip(axe.uid);
            void Point(float angle,float pitch){
                player.FaceDirection(Quaternion.Euler(0,angle,0)*Vector3.forward);
                orbit.ReviewAngle(angle,pitch);
            }
            IEnumerator Wait(float dt){float t=Time.realtimeSinceStartup+dt;while(Time.realtimeSinceStartup<t)yield return null;}
            var ready=Wait(2.2f);while(ready.MoveNext())yield return null;
            Point(-89,13);
            var frame=DisplayFrame("coast");while(frame.MoveNext())yield return null;
            world.Teleport(new Vector3(1246,26.5f,775.2f));
            var settle=Wait(1.6f);while(settle.MoveNext())yield return null;
            Point(-5,22);
            frame=DisplayFrame("room");while(frame.MoveNext())yield return null;
            Point(61,27);
            frame=DisplayFrame("storage");while(frame.MoveNext())yield return null;
            Button("Interact");
            Check(hud.IsOpen,"opens real Mirskoy crate for comparison");
            if(hud.IsOpen){frame=DisplayFrame("loot");while(frame.MoveNext())yield return null;hud.Close();}
            yield return null;
            hud.OpenInventory();
            frame=DisplayFrame("bag");while(frame.MoveNext())yield return null;
            hud.Close();yield return null;
            hud.OpenWorkshop();
            frame=DisplayFrame("craft");while(frame.MoveNext())yield return null;
            hud.Close();yield return null;
            world.Teleport(new Vector3(1183,26,791));
            Point(89,12);
            settle=Wait(1.7f);while(settle.MoveNext())yield return null;
            frame=DisplayFrame("village");while(frame.MoveNext())yield return null;
            var field=new Vector3(-833,29.8f,-37);
            world.Teleport(field);Point(24,11);
            settle=Wait(1.7f);while(settle.MoveNext())yield return null;
            frame=DisplayFrame("airfield");while(frame.MoveNext())yield return null;
        }
    }
}
