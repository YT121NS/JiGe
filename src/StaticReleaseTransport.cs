using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
namespace JiGe {
 internal interface IStaticReleaseTransport {
  string LatestTag(string repo);
  UpdateRelease Describe(string repo, string tag, Version version);
 }
 // A first-class web release discovery source, independent of the REST API.
 // Never attempt REST as a fallback or retry after any website rate limit.
 internal sealed class StaticReleaseTransport:IReleaseTransport,IStaticReleaseTransport {
  static StaticReleaseTransport(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;}
  const long MaximumAsset=128L*1024*1024;
  static bool TrustedOrigin(Uri u){return u!=null&&u.IsAbsoluteUri&&u.Scheme=="https"&&u.IsDefaultPort&&String.IsNullOrEmpty(u.UserInfo)&&String.IsNullOrEmpty(u.Fragment);}
  internal static string TagFromLocation(Uri origin,string location,string repo){
   Uri u;
   if(String.IsNullOrWhiteSpace(location)||!Uri.TryCreate(origin,location,out u)||!TrustedOrigin(u)||u.Host!="github.com"||u.Query!="")throw new InvalidDataException("更新版本来源不可信");
   string prefix="/"+repo+"/releases/tag/";
   if(!u.AbsolutePath.StartsWith(prefix,StringComparison.Ordinal))throw new InvalidDataException("更新版本来源不可信");
   string tag=u.AbsolutePath.Substring(prefix.Length);
   if(!Regex.IsMatch(tag,@"^v[0-9]{1,8}\.[0-9]{1,8}\.[0-9]{1,8}(\.[0-9]{1,8})?$")||tag!="v"+new Version(tag.Substring(1)).ToString())throw new InvalidDataException("版本号不合法");
   return tag;
  }
  internal static bool AssetLocation(Uri canonical,Uri u){
   if(!TrustedOrigin(u))return false;
   if(u.Host=="github.com")return u.AbsoluteUri==canonical.AbsoluteUri;
   return u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com";
  }
  internal static string DigestFromChecksum(string text,string name){
   if(text==null)throw new InvalidDataException("缺少安装包校验信息");
   // Require exactly one SHA-256 line bound to exactly this release's installer.
   var m=Regex.Match(text.TrimEnd('\r','\n'),@"\A([0-9a-fA-F]{64})[ \t]+\*?"+Regex.Escape(name)+@"\z");
   if(!m.Success)throw new InvalidDataException("安装包 SHA-256 文件异常");
   return m.Groups[1].Value;
  }
  static HttpWebResponse Request(Uri u,string method){
   GitHubTransport.CheckRateLimit(DateTime.UtcNow);
   var req=(HttpWebRequest)WebRequest.Create(u);
   req.Method=method;req.AllowAutoRedirect=false;req.UserAgent="JiGe-Release-Updater";req.Accept="application/octet-stream";req.Timeout=10000;req.ReadWriteTimeout=10000;
   try{return (HttpWebResponse)req.GetResponse();}
   catch(WebException ex){
    using(var failed=ex.Response as HttpWebResponse){
     if(failed!=null){var until=GitHubTransport.RateLimitUntil((int)failed.StatusCode,failed.Headers,DateTime.UtcNow);if(until.HasValue){GitHubTransport.RememberRateLimit(until.Value);throw new ReleaseRateLimitException(until.Value);}}
    }throw;
   }
  }
  public string LatestTag(string repo){
   var u=new Uri("https://github.com/"+repo+"/releases/latest");
   using(var res=Request(u,"HEAD")){
    int status=(int)res.StatusCode;
    if(status!=301&&status!=302&&status!=303&&status!=307&&status!=308)throw new InvalidDataException("官方最新版地址异常");
    return TagFromLocation(u,res.Headers["Location"],repo);
   }
  }
  static long Read(Uri canonical,string method,Stream output,long limit){
   Uri u=canonical;
   for(int n=0;n<6;n++){
    if(!AssetLocation(canonical,u))throw new InvalidDataException("更新文件来源不可信");
    using(var res=Request(u,method)){
     int status=(int)res.StatusCode;
     if(status==301||status==302||status==303||status==307||status==308){
      var loc=res.Headers["Location"];Uri next;
      if(String.IsNullOrWhiteSpace(loc)||!Uri.TryCreate(u,loc,out next))throw new InvalidDataException("下载跳转异常");
      u=next;continue;
     }
     if(status!=200||res.ContentLength>limit)throw new InvalidDataException("更新文件大小异常");
     if(method=="HEAD"){if(res.ContentLength<1)throw new InvalidDataException("缺少安装包大小");return res.ContentLength;}
     using(var source=res.GetResponseStream()){
      byte[] bytes=new byte[32768];long total=0;int read;var started=DateTime.UtcNow;
      while((read=source.Read(bytes,0,bytes.Length))>0){
       if((DateTime.UtcNow-started).TotalMinutes>4||(total+=read)>limit)throw new InvalidDataException("下载超时或体积异常");
       output.Write(bytes,0,read);
      }
      if(res.ContentLength>=0&&total!=res.ContentLength)throw new InvalidDataException("下载文件不完整");
      return total;
     }
    }
   }throw new InvalidDataException("更新链接跳转过多");
  }
  public UpdateRelease Describe(string repo,string tag,Version version){
   string name="JiGe-"+version+"-Setup-x64.exe";string prefix="https://github.com/"+repo+"/releases/download/"+tag+"/";
   var asset=new Uri(prefix+name);
   string digest;
   using(var mem=new MemoryStream()){
    Read(new Uri(prefix+"SHA256.txt"),"GET",mem,4096);
    digest=DigestFromChecksum(new UTF8Encoding(false,true).GetString(mem.ToArray()).TrimStart('\uFEFF'),name);
   }
   long size=Read(asset,"HEAD",null,MaximumAsset);
      string notes=null;
   try{using(var mem=new MemoryStream()){Read(new Uri(prefix+"UpdateNotes.txt"),"GET",mem,16384);notes=ReleaseNotes.Parse(mem.ToArray(),version);}}catch(IOException){}catch(WebException){}catch(InvalidDataException){}catch(ArgumentException){}
   return new UpdateRelease{Version=version,Asset=asset,Name=name,Digest=digest,Size=size,Notes=notes};
  }
  public string Metadata(Uri address){throw new InvalidOperationException("Static release discovery does not query REST.");}
  public void Download(Uri address,Stream destination,long limit){Read(address,"GET",destination,limit);}
 }
}

