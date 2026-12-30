#if UNITY_ANDROID && !UNITY_EDITOR
using System.Collections.Generic;
using System.Net;
using UnityEngine;
namespace ProjectTest.Menu
{
    internal static class AndroidAccessPoint
    {
        // A few Android Wi-Fi drivers drop incoming UDP broadcasts when power saving.
        // Acquire only while a foreground owner is waiting for another player.
        sealed class DiscoveryLock : System.IDisposable
        {
            AndroidJavaObject handle;
            public DiscoveryLock(AndroidJavaObject value){handle=value;}
            public void Dispose(){
                var value=handle;
                handle=null;
                if(value==null)return;
                try{value.Call("release");}
                catch(System.Exception){ }
                finally{value.Dispose();}
            }
        }
        internal static System.IDisposable Listen(){
            AndroidJavaObject handle=null;
            try{
                var context=UnityEngine.Android.AndroidApplication.currentContext;
                using var wifi=context.Call<AndroidJavaObject>("getSystemService","wifi");
                handle=wifi?.Call<AndroidJavaObject>("createMulticastLock","ProjectTest:CoastLink");
                if(handle==null)return null;
                handle.Call("setReferenceCounted",false);
                handle.Call("acquire");
                return new DiscoveryLock(handle);
            }catch(System.Exception){
                handle?.Dispose();
                // Unicast discovery via the gateway and joining by IP still work.
                return null;
            }
        }

        // Called once from the main thread. ACCESS_NETWORK_STATE is already
        // part of the player. No SSID, location or mobile data binding needed.
        internal static void Collect(HashSet<IPAddress> probes)
        {
            try{
                var ctx=UnityEngine.Android.AndroidApplication.currentContext;
                using var manager=ctx.Call<AndroidJavaObject>("getSystemService","connectivity");
                if(manager==null)return;
                var nets=manager.Call<AndroidJavaObject[]>("getAllNetworks");
                if(nets==null)return;
                try{
                    foreach(var net in nets){
                        using var cap=manager.Call<AndroidJavaObject>("getNetworkCapabilities",net);
                        if(cap==null || !cap.Call<bool>("hasTransport",1))continue;
                        using var links=manager.Call<AndroidJavaObject>("getLinkProperties",net);
                        if(links==null)continue;
                        using var routes=links.Call<AndroidJavaObject>("getRoutes");
                        int n=routes.Call<int>("size");
                        for(int i=0;i<n;i++){
                            using var route=routes.Call<AndroidJavaObject>("get",i);
                            if(!route.Call<bool>("isDefaultRoute"))continue;
                            using var gateway=route.Call<AndroidJavaObject>("getGateway");
                            if(gateway!=null && IPAddress.TryParse(gateway.Call<string>("getHostAddress"),out var ip)
                                && LanRoom.Local(ip))probes.Add(ip);
                        }
                    }
                }finally{foreach(var net in nets)net?.Dispose();}
            }catch(System.Exception){
                // Broadcast, managed interface discovery and direct IP still work.
            }
        }
    }
}
#endif
