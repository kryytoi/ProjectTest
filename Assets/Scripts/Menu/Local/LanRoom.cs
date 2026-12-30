using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace ProjectTest.Menu
{
    // One world owner and one guest. No Unity calls on socket threads.
    // All game messages share an ordered TCP stream. UDP is discovery only.
    public sealed class LanRoom : IDisposable
    {
        public static LanRoom Current { get; private set; }
        public static bool Active => Current != null;
        public static bool IsGuest => Current != null && !Current.Host;
        public static string Notice;
        public static void Leave(){var old=Current;Current=null;old?.Dispose();}
        public static void Use(LanRoom room){if(Current!=room){Leave();Current=room;}}
        public const int Port=39752;
        const int Limit=1024*1024;
        internal const string Protocol="PTCoast/6.3";
        internal const string Query=Protocol+" FIND";
        internal static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        public readonly bool Host;
        public string Name { get; private set; }
        public string Address { get; private set; }
        public volatile string Error;
        public volatile bool Joining;
        public bool Connected => link!=null && link.Alive;
        public int Generation=>link?.Number??0;
        public long BytesSent=>link?.BytesSent??0;
        public long BytesReceived=>link?.BytesReceived??0;
        volatile bool closed;
        volatile Link link;
        int serial;
        TcpListener server;
        UdpClient discovery;
        TcpClient connecting;
        readonly string password;
        readonly string advert=Guid.NewGuid().ToString("N");
        readonly object gate=new object();
        public LanRoom(bool host,string name,string pass)
        {
            Host=host;Name=Clean(name);password=pass??"";
        }
        public static string Clean(string name)
        {
            var sb=new StringBuilder();
            foreach(char c in (name??"").Trim()){
                if(sb.Length>=24)break;
                if(char.IsLetterOrDigit(c)||" ._-".IndexOf(c)>=0)sb.Append(c);
            }
            return sb.ToString().Trim();
        }
        internal static void Worker(string name,ThreadStart action)
        {
            new Thread(action){Name="Coast "+name,IsBackground=true}.Start();
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        IDisposable wifiListener;
#endif
        public void ListenForDiscovery(bool active)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(active && Host && !closed)wifiListener??=AndroidAccessPoint.Listen();
            else {wifiListener?.Dispose();wifiListener=null;}
#endif
        }
        public bool StartHost()
        {
            if(!Host||closed||server!=null)return false;
            if(string.IsNullOrEmpty(Name)){Error="Введи название комнаты";return false;}
            try{
                server=new TcpListener(IPAddress.Any,Port);
                server.Start(3);
                discovery=new UdpClient(Port);
                discovery.Client.ReceiveTimeout=1000;
                ListenForDiscovery(true);
                Worker("broadcast",Answer);
                Worker("accept",Listen);
                return true;
            }catch(Exception){Error="Порт комнаты занят. Закрой другую сессию.";Dispose();return false;}
        }
        internal static bool Local(IPAddress a)
        {
            if(a==null || a.AddressFamily!=AddressFamily.InterNetwork)return false;
            var b=a.GetAddressBytes();
            return b[0]==10 || b[0]==127 || (b[0]==192 && b[1]==168) ||
                (b[0]==172 && b[1]>=16 && b[1]<=31) || (b[0]==169 && b[1]==254) ||
                (b[0]==100 && b[1]>=64 && b[1]<128);
        }
        public void Join(string ip)
        {
            if(Host || closed || Joining || Connected)return;
            Error=null;
            if(!IPAddress.TryParse(ip,out var dest) || !Local(dest)){Error="Нужен локальный IPv4 хозяина";return;}
            Joining=true;
            Worker("join",()=>{
                TcpClient candidate=null;
                try{
                    candidate=new TcpClient(AddressFamily.InterNetwork);
                    lock(gate){if(closed)return;connecting=candidate;}
                    var op=candidate.BeginConnect(dest,Port,null,null);
                    using(var done=op.AsyncWaitHandle)if(!done.WaitOne(4800))throw new TimeoutException();
                    candidate.EndConnect(op);
                    Setup(candidate);
                    var stream=candidate.GetStream();
                    string prompt=Read(stream,256);
                    if(prompt=="FULL"){Error="Оба места заняты";return;}
                    if(!prompt.StartsWith(Protocol+" ",StringComparison.Ordinal)){Error="Нужна та же версия игры";return;}
                    string nonce=prompt.Substring(Protocol.Length+1);
                    Write(stream,Proof(password,nonce));
                    string reply=Read(stream,256);
                    if(!reply.StartsWith("OK ",StringComparison.Ordinal)){Error="Неверный пароль";return;}
                    Name=Clean(reply.Substring(3));Address=dest.ToString();
                    if(Attach(candidate))candidate=null;
                }catch(Exception){if(!closed)Error="Нет ответа. Проверь Wi-Fi и адрес комнаты.";}
                finally{candidate?.Close();lock(gate)connecting=null;Joining=false;}
            });
        }
        static void Setup(TcpClient c){c.NoDelay=true;c.ReceiveTimeout=5300;c.SendTimeout=5300;}
        void Listen()
        {
            while(!closed){
                TcpClient candidate=null;
                try{
                    candidate=server.AcceptTcpClient();
                    if(!Local(((IPEndPoint)candidate.Client.RemoteEndPoint).Address))continue;
                    Setup(candidate);
                    var stream=candidate.GetStream();
                    if(Connected){Write(stream,"FULL");continue;}
                    var bytes=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
                    string nonce=Convert.ToBase64String(bytes);
                    Write(stream,Protocol+" "+nonce);
                    var proof=Read(stream,128);
                    if(!String.Equals(proof,Proof(password,nonce),StringComparison.Ordinal)){
                        Write(stream,"BAD");continue;
                    }
                    Write(stream,"OK "+Name);
                    if(Attach(candidate))candidate=null;
                }catch(Exception){if(closed)return;}
                finally{candidate?.Close();}
            }
        }
        // Never put the password into advertisements, logs or gameplay packets.
        static string Proof(string pass,string nonce)
        {
            using(var hmac=new HMACSHA256(Utf8.GetBytes(Protocol+"|"+pass)))
                return Convert.ToBase64String(hmac.ComputeHash(Utf8.GetBytes(nonce)));
        }
        bool Attach(TcpClient candidate)
        {
            lock(gate){
                if(closed || Connected)return false;
                candidate.ReceiveTimeout=15000;
                var next=new Link(candidate,++serial);
                link=next;
                next.Start();
                return true;
            }
        }
        void Answer()
        {
            Address=LocalAddresses(out var unused);
            var from=new IPEndPoint(IPAddress.Any,0);
            while(!closed){
                try{
                    var data=discovery.Receive(ref from);
                    if(!Local(from.Address)||data.Length!=Query.Length||Utf8.GetString(data)!=Query)continue;
                    var reply=Utf8.GetBytes(Protocol+"|"+(password.Length>0?"1":"0")+"|"+(Connected?"1":"0")+"|"+Name+"|"+advert);
                    discovery.Send(reply,reply.Length,from);
                }catch(Exception){if(closed)return;}
            }
        }
        internal static string LocalAddresses(out HashSet<IPAddress> probes)
        {
            probes=new HashSet<IPAddress>{IPAddress.Broadcast,IPAddress.Loopback};
            var local=new List<string>();
            try{
                foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){
                    if(n.NetworkInterfaceType==NetworkInterfaceType.Loopback || n.OperationalStatus==OperationalStatus.Down)continue;
                    var info=n.GetIPProperties();
                    foreach(var u in info.UnicastAddresses){
                        if(!Local(u.Address)||IPAddress.IsLoopback(u.Address))continue;
                        if(n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)local.Insert(0,u.Address.ToString());
                        else local.Add(u.Address.ToString());
                        try{
                            var b=u.Address.GetAddressBytes();var mask=u.IPv4Mask?.GetAddressBytes();
                            if(mask==null||mask.Length!=4)continue;
                            for(int i=0;i<4;i++)b[i]|=(byte)~mask[i];
                            probes.Add(new IPAddress(b));
                        }catch(Exception){}
                    }
                    try{foreach(var gateway in info.GatewayAddresses)if(Local(gateway.Address))probes.Add(gateway.Address);}catch(Exception){}
                }
            }catch(Exception){}
            if(local.Count==0){
                try{foreach(var address in Dns.GetHostAddresses(Dns.GetHostName()))
                    if(Local(address)&&!IPAddress.IsLoopback(address))local.Add(address.ToString());}catch(Exception){}
            }
            return string.Join("  /  ",local.ToArray());
        }
        // A reconnect on the listener thread must not redirect replies to another guest.
        Link selected;
        public int SelectPeer()
        {
            selected=link;
            return selected?.Number??0;
        }
        public bool Send(string frame)=>(selected??link)?.Queue(frame)==true;
        public bool ReadNext(out string message)
        {
            message=null;var active=selected??link;
            return active!=null && active.ReadNext(out message);
        }
        public void DropPeer()=>(selected??link)?.Close();
        public void Dispose()
        {
            lock(gate){
                if(closed)return;closed=true;
                ListenForDiscovery(false);
                try{server?.Stop();}catch(Exception){}
                try{discovery?.Close();}catch(Exception){}
                try{connecting?.Close();}catch(Exception){}
                link?.Close();
            }
        }
        static string Read(NetworkStream stream,int limit)
        {
            byte[] header=new byte[4];Fill(stream,header);
            int length=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(header,0));
            if(length<0||length>limit)throw new InvalidDataException();
            if(length==0)return "";
            byte[] body=new byte[length];Fill(stream,body);return Utf8.GetString(body);
        }
        static void Fill(NetworkStream stream,byte[] buf)
        {
            for(int i=0;i<buf.Length;){
                int n=stream.Read(buf,i,buf.Length-i);
                if(n<=0)throw new EndOfStreamException();
                i+=n;
            }
        }
        static int Write(NetworkStream stream,string text)
        {
            int length=Utf8.GetByteCount(text);
            if(length>Limit)throw new InvalidDataException();
            var buffer=new byte[length+4];
            Buffer.BlockCopy(BitConverter.GetBytes(IPAddress.HostToNetworkOrder(length)),0,buffer,0,4);
            Utf8.GetBytes(text,0,text.Length,buffer,4);
            stream.Write(buffer,0,buffer.Length);
            return length+4;
        }
        sealed class Link
        {
            readonly TcpClient socket;
            readonly NetworkStream stream;
            readonly ConcurrentQueue<string> inbox=new ConcurrentQueue<string>(),outbox=new ConcurrentQueue<string>();
            readonly AutoResetEvent ready=new AutoResetEvent(false);
            int ended,queuedIn,queuedOut;
            long rx,tx;
            internal readonly int Number;
            internal bool Alive=>Volatile.Read(ref ended)==0;
            internal long BytesSent=>Interlocked.Read(ref tx);
            internal long BytesReceived=>Interlocked.Read(ref rx);
            internal Link(TcpClient client,int id){Number=id;socket=client;stream=client.GetStream();}
            internal void Start(){Worker("read",Receive);Worker("write",Send);}
            internal void Close()
            {
                if(Interlocked.Exchange(ref ended,1)!=0)return;
                ready.Set();
                try{socket.Close();}catch(Exception){}
            }
            internal bool Queue(string frame)
            {
                if(!Alive||string.IsNullOrEmpty(frame))return false;
                if(outbox.Count>=512 || Interlocked.Add(ref queuedOut,frame.Length)>Limit*3){Close();return false;}
                outbox.Enqueue(frame);ready.Set();return true;
            }
            internal bool ReadNext(out string frame){
                if(!inbox.TryDequeue(out frame))return false;
                Interlocked.Add(ref queuedIn,-frame.Length);return true;
            }
            void Receive()
            {
                try{
                    while(Alive){
                        var frame=Read(stream,Limit);
                        Interlocked.Add(ref rx,Utf8.GetByteCount(frame)+4);
                        if(frame.Length==0)continue;
                        if(inbox.Count>=512 || Interlocked.Add(ref queuedIn,frame.Length)>Limit*3)break;
                        inbox.Enqueue(frame);
                    }
                }catch(Exception){}finally{Close();}
            }
            void Send()
            {
                try{
                    while(Alive){
                        if(outbox.TryDequeue(out var frame)){
                            Interlocked.Add(ref queuedOut,-frame.Length);
                            Interlocked.Add(ref tx,Write(stream,frame));
                        }else if(!ready.WaitOne(1800) && Alive)Interlocked.Add(ref tx,Write(stream,""));
                    }
                }catch(Exception){}finally{Close();}
            }
        }
    }

    public sealed class RoomBrowser : IDisposable
    {
        public sealed class Room
        {
            public string Address,Name; public bool Locked,Full; internal DateTime Seen;
        }
        readonly Dictionary<string,Room> found=new Dictionary<string,Room>();
        UdpClient client;
        volatile bool closed;
        public volatile string Error;
        readonly HashSet<IPAddress> hotspot=new HashSet<IPAddress>();
        public RoomBrowser(){
#if UNITY_ANDROID && !UNITY_EDITOR
            // The hotspot may not provide Internet. Preserve the Wi-Fi gateway
            // as a discovery target even if cellular is still the default route.
            AndroidAccessPoint.Collect(hotspot);
#endif
            LanRoom.Worker("discover",Browse);
        }
        public void List(List<Room> result)
        {
            result.Clear();
            lock(found)foreach(var row in found.Values)if((DateTime.UtcNow-row.Seen).TotalSeconds<5)result.Add(row);
        }
        void Browse()
        {
            try{
                client=new UdpClient(0){EnableBroadcast=true};
                client.Client.ReceiveTimeout=440;
                LanRoom.LocalAddresses(out var probes);
                probes.UnionWith(hotspot);
                var from=new IPEndPoint(IPAddress.Any,0);
                var query=LanRoom.Utf8.GetBytes(LanRoom.Query);
                var next=DateTime.MinValue;
                while(!closed){
                    if(DateTime.UtcNow>=next){
                        next=DateTime.UtcNow.AddSeconds(1.25);
                        foreach(var ip in probes){
                            try{client.Send(query,query.Length,new IPEndPoint(ip,LanRoom.Port));}catch(Exception){}
                        }
                    }
                    try{
                        var data=client.Receive(ref from);
                        if(data.Length>192 || from.Port!=LanRoom.Port)continue;
                        var parts=LanRoom.Utf8.GetString(data).Split('|');
                        if(parts.Length!=5 || parts[0]!=LanRoom.Protocol || !LanRoom.Local(from.Address)
                            || !Guid.TryParseExact(parts[4],"N",out _))continue;
                        var address=from.Address.ToString();
                        string id=parts[4];
                        var room=new Room{Address=address,Name=LanRoom.Clean(parts[3]),Locked=parts[1]=="1",Full=parts[2]=="1",Seen=DateTime.UtcNow};
                        lock(found){
                            // A host can answer on several interfaces. Keep one stable row.
                            if(found.TryGetValue(id,out var old) && (room.Seen-old.Seen).TotalSeconds<3
                                && IPAddress.IsLoopback(IPAddress.Parse(old.Address)))room.Address=old.Address;
                            if(found.Count>=48 && !found.ContainsKey(id))found.Clear();
                            found[id]=room;
                        }
                    }catch(SocketException){}catch(DecoderFallbackException){}
                }
            }catch(Exception){if(!closed)Error="Поиск недоступен. Введи IP комнаты.";}
            finally{client?.Close();}
        }
        public void Dispose(){closed=true;client?.Close();}
    }
}
