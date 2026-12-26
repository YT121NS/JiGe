using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
namespace JiGe {
    internal sealed class CatalogEntry {
        internal string Id,Name,Version,Art,Hash,Minimum;
        internal bool Compatible {get{return new System.Version(Minimum)<=new System.Version(Program.Version);}}
        internal int Size;
        internal LocalTheme Cover(byte[] colors){
            return new LocalTheme{Id=Id,Name=Name,Version=Version,Top=Rgb(colors,0),Bottom=Rgb(colors,3),
                Ink=0xf5faff,Accent=Rgb(colors,6),Charge=0xffe992,Author="几格",Minimum="1.0.3"};
        }
        static int Rgb(byte[] b,int i){return b[i]*65536+b[i+1]*256+b[i+2];}
    }
    // Only a random loopback port. No remote URLs, directory serving, or custom roots.
    internal sealed class SampleCatalogServer:IDisposable {
        readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly HashSet<string> files;
        internal readonly string Url;
        internal volatile int Mode;
        internal int Packs,Covers,Pages;
        readonly string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sample-feed");
        internal SampleCatalogServer(){
            files=new HashSet<string>(Directory.GetFiles(root).Select(p=>"/"+Path.GetFileName(p)),StringComparer.Ordinal);
            listener.Start(8);
            Url="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/";
            Task.Run((Action)Serve);
        }
        void Serve(){
            while(!stop.IsCancellationRequested){
                try{using(var client=listener.AcceptTcpClient()){
                    client.ReceiveTimeout=1800;client.SendTimeout=1800;client.NoDelay=true;
                    var stream=client.GetStream();var req=new StringBuilder();
                    while(req.Length<4096){int c=stream.ReadByte();if(c<0)break;req.Append((char)c);if(c==10&&req.ToString().EndsWith("\r\n\r\n"))break;}
                    var fields=req.ToString().Split(' ');
                    if(fields.Length<3||fields[0]!="GET"||!files.Contains(fields[1]))continue;
                    string name=fields[1].Substring(1);
                    bool pack=name.EndsWith(".jigetheme");
                    if(pack)Interlocked.Increment(ref Packs);else if(name.EndsWith(".cover"))Interlocked.Increment(ref Covers);else Interlocked.Increment(ref Pages);
                    int mode=Mode;
                    if(mode==1){Send(stream,"HTTP/1.1 503 Offline\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");continue;}
                    string file=Path.Combine(root,name);
                    LocalThemes.Regular(root);LocalThemes.Regular(file);
                    if(new FileInfo(file).Length>65536)continue;
                    byte[] bytes=File.ReadAllBytes(file);
                    if(pack&&mode==2&&bytes.Length>0)bytes[bytes.Length/2]^=1;
                    if(pack&&mode==3){if(stop.Token.WaitHandle.WaitOne(1550))break;}
                    Send(stream,"HTTP/1.1 200 OK\r\nContent-Length: "+bytes.Length+"\r\nConnection: close\r\n\r\n");
                    int chunk=pack?Math.Max(1,bytes.Length/20):Math.Max(bytes.Length,1);
                    for(int j=0;j<bytes.Length;j+=chunk){
                        if(pack&&stop.Token.WaitHandle.WaitOne(75))break;
                        stream.Write(bytes,j,Math.Min(chunk,bytes.Length-j));
                    }
                }}catch(IOException){}catch(SocketException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}catch(ObjectDisposedException){break;}
            }
        }
        static void Send(Stream s,string message){var b=Encoding.ASCII.GetBytes(message);s.Write(b,0,b.Length);}
        public void Dispose(){stop.Cancel();listener.Stop();}
    }
    internal sealed class CatalogClient {
        readonly string url;
        internal readonly string Cache=Path.Combine(ApplicationPaths.DataDirectory,"catalog-v1");
        internal string Status="";
        internal int Retries;
        internal CatalogClient(SampleCatalogServer server){url=server==null?null:server.Url;}
        internal static bool Bundled {
            get {
#if JIGE_CANDIDATE_BUILD && !M8_BUNDLED
                return false;
#else
                return true;
#endif
            }
        }
        static string BundleRoot {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sample-feed");}}
        static byte[] ReadBundled(string name,string digest,int limit,CancellationToken token){
            token.ThrowIfCancellationRequested();
            if(Path.GetFileName(name)!=name||name.Contains(":"))throw new InvalidDataException("主题文件名无效。");
            string file=Path.Combine(BundleRoot,name);
            LocalThemes.Regular(BundleRoot);LocalThemes.Regular(file);
            using(var input=File.OpenRead(file)){
                if(input.Length<1||input.Length>limit)throw new InvalidDataException("随包主题文件大小异常。");
                var data=new byte[(int)input.Length];
                for(int offset=0;offset<data.Length;){
                    token.ThrowIfCancellationRequested();
                    int n=input.Read(data,offset,data.Length-offset);
                    if(n==0)throw new EndOfStreamException();
                    offset+=n;
                }
                Verify(data,digest);return data;
            }
        }
        static void Verify(byte[] data,string digest){
            using(var sha=SHA256.Create()){
                if(!String.Equals(BitConverter.ToString(sha.ComputeHash(data)).Replace("-",""),digest,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("文件校验失败，已拒绝加载。");
            }
        }
        byte[] Fetch(string key,string digest,int limit,CancellationToken token,Action<int> progress=null){
            if(Bundled)return ReadBundled(key,digest,limit,token);
            for(int attempt=0;;attempt++){
                token.ThrowIfCancellationRequested();
                var req=(HttpWebRequest)WebRequest.Create(url+key);
                req.Proxy=null;req.AllowAutoRedirect=false;req.KeepAlive=false;req.Timeout=1200;req.ReadWriteTimeout=1200;
                try{
                    using(token.Register(req.Abort))
                    using(var reply=(HttpWebResponse)req.GetResponse())
                    using(var input=reply.GetResponseStream())
                    using(var mem=new MemoryStream()){
                        if(reply.StatusCode!=HttpStatusCode.OK||reply.ContentLength<1||reply.ContentLength>limit)throw new InvalidDataException("目录或文件大小异常。");
                        byte[] b=new byte[2048];int n;
                        while((n=input.Read(b,0,b.Length))>0){
                            token.ThrowIfCancellationRequested();
                            if(mem.Length+n>limit)throw new InvalidDataException("文件超出限制。");
                            mem.Write(b,0,n);
                            if(progress!=null)progress((int)(mem.Length*99/reply.ContentLength));
                        }
                        token.ThrowIfCancellationRequested();
                        if(mem.Length!=reply.ContentLength)throw new IOException("下载中断");
                        var data=mem.ToArray();Verify(data,digest);return data;
                    }
                }catch(WebException e){
                    if(e.Response!=null)e.Response.Dispose();token.ThrowIfCancellationRequested();
                    if(attempt>0||e.Status==WebExceptionStatus.ProtocolError)throw new IOException(e.Status==WebExceptionStatus.Timeout?"下载超时，请重试。":"当前离线，无法连接目录。",e);
                }catch(IOException){token.ThrowIfCancellationRequested();if(attempt>0)throw;}
                Retries++;if(token.WaitHandle.WaitOne(200))token.ThrowIfCancellationRequested();
            }
        }
        byte[] Cached(string name,string digest,int max,bool refresh,CancellationToken token){
            token.ThrowIfCancellationRequested();
            if(Bundled){Status="本地主题库";return ReadBundled(name,digest,max,token);}
            string path=Path.Combine(Cache,name);byte[] old=null;bool fresh=false;
            try{
                if(File.Exists(path)&&new FileInfo(path).Length<=max){
                    var b=File.ReadAllBytes(path);Verify(b,digest);old=b;
                    var age=DateTime.UtcNow-File.GetLastWriteTimeUtc(path);
                    fresh=age>=TimeSpan.Zero&&age<TimeSpan.FromMinutes(15);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
            if(!refresh&&fresh){Status="本地缓存";return old;}
            byte[] data;
            try{data=Fetch(name,digest,max,token);}
            catch(IOException){if(old==null)throw;Status=fresh?"离线 · 已验证缓存":"离线 · 缓存已过期，仅供浏览";return old;}
            token.ThrowIfCancellationRequested();Status="本机模拟服务";
            var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Cache);File.WriteAllBytes(tmp,data);
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }catch(IOException){}catch(UnauthorizedAccessException){}
            finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
            return data;
        }
        internal CatalogEntry[] Page(int page,bool refresh,CancellationToken token){
            if(page<1||page>CatalogPins.Pages.Length)throw new ArgumentOutOfRangeException("page");
            var data=Cached("page"+page+".txt",CatalogPins.Pages[page-1],8192,refresh,token);
            return Parse(data);
        }
        internal static IEnumerable<CatalogEntry> SavedEntries(){
            for(int j=0;j<CatalogPins.Pages.Length;j++){
                var file=Path.Combine(Bundled?BundleRoot:Path.Combine(ApplicationPaths.DataDirectory,"catalog-v1"),"page"+(j+1)+".txt");
                CatalogEntry[] rows;
                try{
                    if(!File.Exists(file)||new FileInfo(file).Length>8192)continue;
                    LocalThemes.Regular(file);
                    var bytes=File.ReadAllBytes(file);Verify(bytes,CatalogPins.Pages[j]);rows=Parse(bytes);
                }catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}catch(InvalidDataException){continue;}
                foreach(var row in rows)yield return row;
            }
        }
        static CatalogEntry[] Parse(byte[] data){
            return Encoding.UTF8.GetString(data).Split('\n').Select(line=>{
                var v=line.Split('|');int n;
                if(v.Length!=7||!LocalThemes.ValidToken(v[0]+"@"+v[6])||!LocalThemes.ValidToken(v[0]+"@"+v[2])||!int.TryParse(v[3],out n)||n<1||n>65536)throw new InvalidDataException("目录无效。");
                return new CatalogEntry{Id=v[0],Name=v[1],Version=v[2],Size=n,Art=v[4],Hash=v[5],Minimum=v[6]};
            }).ToArray();
        }
        internal LocalTheme Preview(CatalogEntry entry,CancellationToken token){
            return entry.Cover(Cached(entry.Id+".cover",entry.Art,9,false,token));
        }
        internal byte[] Download(CatalogEntry entry,CancellationToken token,Action<int> progress){
            var data=Fetch(entry.Id+".jigetheme",entry.Hash,entry.Size,token,progress);
            token.ThrowIfCancellationRequested();return data;
        }
        internal static string Install(CatalogEntry entry,byte[] bytes,CancellationToken token,string expectedLocal=null){
            if(!entry.Compatible)throw new InvalidDataException("请先升级几格。");
            token.ThrowIfCancellationRequested();
            Verify(bytes,entry.Hash);Directory.CreateDirectory(ApplicationPaths.DataDirectory);
            var file=Path.Combine(ApplicationPaths.DataDirectory,"download-"+Guid.NewGuid().ToString("N")+".tmp");
            try{
                File.WriteAllBytes(file,bytes);
                return ThemeStore.Install(file,delegate(LocalTheme d,LocalTheme prev){
                    if(d.Id!=entry.Id||d.Version!=entry.Version||d.Minimum!=entry.Minimum||(prev==null?null:prev.Version)!=expectedLocal)throw new InvalidDataException("主题已存在或版本不符，请刷新后重试。");
                    return true;
                },token);
            }finally{try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
    }
}

