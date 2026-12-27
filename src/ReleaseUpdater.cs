using System;
using System.IO;
using System.Net;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using Microsoft.Win32;
namespace JiGe {
 internal sealed class UpdateRelease {
  internal Version Version; internal Uri Asset; internal string Name, Digest, Notes; internal long Size;
 }
 internal interface IReleaseTransport {
  string Metadata(Uri address);
  void Download(Uri address,Stream destination,long limit);
 }
 internal sealed class ReleaseRateLimitException:IOException {
  internal readonly DateTime RetryAfterUtc;
  internal ReleaseRateLimitException(DateTime retryAfterUtc):base("GitHub update query rate limit"){RetryAfterUtc=retryAfterUtc;}
  internal string UserMessage {get {return "GitHub 查询受限，"+RetryAfterUtc.ToLocalTime().ToString("MM-dd HH:mm")+" 后重试";}}
 }
 internal sealed class GitHubTransport:IReleaseTransport {
  // The legacy .NET Framework target otherwise defaults to SSL3/TLS1.0 on
  // some supported Windows hosts. Use modern TLS before any updater requests.
  // This is process-local; no registry, proxy or certificate validation change.
  static GitHubTransport(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;}
  static readonly object LimitGate=new object();
  static DateTime? retryNotBefore;
  internal static DateTime? RateLimitUntil(int status,WebHeaderCollection headers,DateTime now){
   if(headers==null)return status==429?(DateTime?)now.AddMinutes(1):null;
   var remain=headers["X-RateLimit-Remaining"];var retryHeader=headers["Retry-After"];
   if(status!=429&&!(status==403&&(remain=="0"||!String.IsNullOrWhiteSpace(retryHeader))))return null;
   DateTime? result=null;long unix;
   if(Int64.TryParse(headers["X-RateLimit-Reset"],out unix)){
    try {var reset=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(unix);if(reset>now)result=reset;}
    catch(ArgumentOutOfRangeException){}
   }
   long seconds;DateTimeOffset retryDate;DateTime? retry=null;
   if(Int64.TryParse(retryHeader,out seconds)&&seconds>=0){try{retry=now.AddSeconds(seconds);}catch(ArgumentOutOfRangeException){}}
   else if(DateTimeOffset.TryParse(retryHeader,out retryDate))retry=retryDate.UtcDateTime;
   if(retry.HasValue&&(!result.HasValue||retry.Value>result.Value))result=retry;
   if(!result.HasValue||result.Value<=now)result=now.AddMinutes(1);
   return result;
  }
  internal static void RememberRateLimit(DateTime until){lock(LimitGate){if(!retryNotBefore.HasValue||retryNotBefore.Value<until)retryNotBefore=until;}}
  internal static void CheckRateLimit(DateTime now){lock(LimitGate){if(retryNotBefore.HasValue&&retryNotBefore.Value>now)throw new ReleaseRateLimitException(retryNotBefore.Value);retryNotBefore=null;}}
  static bool Trusted(Uri u,bool metadata) {
   if(u==null || !u.IsAbsoluteUri || u.Scheme!="https" || !u.IsDefaultPort || !String.IsNullOrEmpty(u.UserInfo))return false;
   return metadata?u.Host=="api.github.com":u.Host=="github.com"||u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com";
  }
  static void Read(Uri u,bool metadata,Stream output,long limit) {
   if(metadata)CheckRateLimit(DateTime.UtcNow);
   for(int n=0;n<6;n++){
    if(!Trusted(u,metadata))throw new InvalidDataException("更新地址不可信");
    var request=(HttpWebRequest)WebRequest.Create(u);
    request.AllowAutoRedirect=false; request.UserAgent="JiGe-Release-Updater";request.Accept=metadata?"application/vnd.github+json":"application/octet-stream";request.Timeout=10000;request.ReadWriteTimeout=10000;
    HttpWebResponse response;
    try{response=(HttpWebResponse)request.GetResponse();}
    catch(WebException ex){
     using(var failed=ex.Response as HttpWebResponse){
      if(metadata&&failed!=null){var until=RateLimitUntil((int)failed.StatusCode,failed.Headers,DateTime.UtcNow);if(until.HasValue){RememberRateLimit(until.Value);throw new ReleaseRateLimitException(until.Value);}}
     }
     throw;
    }
    using(response){
     int code=(int)response.StatusCode;
     if(code>=300 && code<400){u=new Uri(u,response.Headers["Location"]);continue;}
     if(code!=200 || response.ContentLength>limit)throw new InvalidDataException("更新文件大小异常");
     using(var source=response.GetResponseStream()){
      var bytes=new byte[32768];long total=0;int read;var started=DateTime.UtcNow;
      while((read=source.Read(bytes,0,bytes.Length))>0){
       if((DateTime.UtcNow-started).TotalMinutes>4 || (total+=read)>limit) throw new InvalidDataException("下载超时或体积异常");
       output.Write(bytes,0,read);
      }
     }return;
    }
   }
   throw new InvalidDataException("更新链接跳转过多");
  }
  public string Metadata(Uri address){using(var data=new MemoryStream()){Read(address,true,data,1024*1024);return Encoding.UTF8.GetString(data.ToArray());}}
  public void Download(Uri address,Stream output,long limit){Read(address,false,output,limit);}
 }
 internal sealed class ReleaseUpdater {
  // Set ONLY in the reviewed release build, after its exact GitHub repository is confirmed.
  internal const string ReleaseRepository="YT121NS/JiGe";
  const long MaximumAsset=128L*1024*1024;
  readonly string repo; readonly IReleaseTransport transport; readonly Version current;
  internal bool Configured {get {return Regex.IsMatch(repo??"",@"^[A-Za-z0-9-]+/[A-Za-z0-9_.-]+$")&&!repo.EndsWith("/.")&&!repo.EndsWith("/..");}}
  internal ReleaseUpdater():this(ApplicationPaths.Isolated?"":ReleaseRepository,Program.Version,new DualReleaseTransport(UpdateRouteSettings.Load())){}
  internal ReleaseUpdater(string repository,string version,IReleaseTransport transport){repo=repository;current=new Version(version);this.transport=transport;}
  static object Field(Dictionary<string,object> r,string name){object value;return r.TryGetValue(name,out value)?value:null;}
  internal UpdateRelease Check(){
   if(!Configured)return null;var dual=transport as DualReleaseTransport;if(dual!=null)return dual.Check(repo,current);
   var web=transport as IStaticReleaseTransport;
   if(web!=null){string latest=web.LatestTag(repo);var version=new Version(latest.Substring(1));if(version<=current)return null;return web.Describe(repo,latest,version);}
   var json=new JavaScriptSerializer{MaxJsonLength=1024*1024}.DeserializeObject(transport.Metadata(new Uri("https://api.github.com/repos/"+repo+"/releases/latest"))) as Dictionary<string,object>;
   if(json==null)throw new InvalidDataException("发行信息异常");
   if(!Object.Equals(Field(json,"draft"),false)||!Object.Equals(Field(json,"prerelease"),false))return null;
   string tag=Field(json,"tag_name") as string;
   if(tag==null||!Regex.IsMatch(tag,@"^v?[0-9]{1,8}\.[0-9]{1,8}\.[0-9]{1,8}(\.[0-9]{1,8})?$"))throw new InvalidDataException("版本号不合法");
   var newVersion=new Version(tag.TrimStart('v')); if(newVersion<=current)return null;
   string name="JiGe-"+newVersion+"-Setup-x64.exe";
   string expected="https://github.com/"+repo+"/releases/download/"+tag+"/"+name;
   var assets=Field(json,"assets") as IEnumerable;
   if(assets!=null)foreach(var item in assets){
    var asset=item as Dictionary<string,object>;if(asset==null||!Object.Equals(Field(asset,"name"),name))continue;
    var digest=Field(asset,"digest") as string;var url=Field(asset,"browser_download_url") as string;long size;
    if(!Object.Equals(Field(asset,"state"),"uploaded") || url!=expected || digest==null || !Regex.IsMatch(digest,@"^sha256:[0-9a-fA-F]{64}$") ||
       !Int64.TryParse(Convert.ToString(Field(asset,"size")),out size) || size<1 || size>MaximumAsset)throw new InvalidDataException("新版安装包的来源、大小或 SHA-256 校验信息不完整");
    return new UpdateRelease{Version=newVersion,Asset=new Uri(url),Name=name,Digest=digest.Substring(7),Size=size,Notes=ReleaseNotes.Normalize(Field(json,"body") as string)};
   }
   throw new InvalidDataException("新版尚未提供可信安装包");
  }
  internal string Fetch(UpdateRelease release,string folder){return Fetch(release,folder,null,System.Threading.CancellationToken.None);}
  internal string Fetch(UpdateRelease release,string folder,IProgress<long> progress,System.Threading.CancellationToken token){
   var file=FetchOneWithFallback(release,folder,progress,token);return file;
  }
  string FetchOneWithFallback(UpdateRelease release,string folder,IProgress<long> progress,System.Threading.CancellationToken token){
   try{return FetchOne(release,folder,progress,token);}
   catch(Exception ex){
    if(ex is InvalidDataException||ex is OperationCanceledException||!(ex is WebException||ex is IOException))throw;
    var dual=transport as DualReleaseTransport;if(dual==null)throw;token.ThrowIfCancellationRequested();
    var alternate=dual.Alternate(release,repo);if(alternate==null)throw;
    if(progress!=null)progress.Report(0);return FetchOne(alternate,folder,progress,token);
   }
  }
  string FetchOne(UpdateRelease release,string folder,IProgress<long> progress,System.Threading.CancellationToken token){
   Directory.CreateDirectory(folder);var file=Path.Combine(folder,release.Name);var partial=file+".part";
   try {
    using(var output=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var monitor=new UpdateProgressStream(output,progress,token)){token.ThrowIfCancellationRequested();transport.Download(release.Asset,monitor,release.Size);}token.ThrowIfCancellationRequested();
    Verify(release,partial);
    File.Move(partial,file);return file;
   }catch{if(File.Exists(partial))File.Delete(partial);throw;}
  }
  internal static void Verify(UpdateRelease release,string file){
   using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(stream.Length!=release.Size)throw new InvalidDataException("安装包大小校验失败");
    using(var hash=SHA256.Create()){string actual=BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
     if(!String.Equals(actual,release.Digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("安装包 SHA-256 校验失败");}
   }
  }
  internal static bool Installed(string baseDirectory) {
   if(ApplicationPaths.Isolated)return false;
   string key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{A96B2F55-75A3-4F43-9DD8-47318F50EF16}_is1";
   try {foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})using(var root=RegistryKey.OpenBaseKey(RegistryHive.CurrentUser,view))using(var entry=root.OpenSubKey(key)){
     if(entry==null)continue;var location=entry.GetValue("InstallLocation") as string;
     if(!String.IsNullOrWhiteSpace(location)&&String.Equals(Path.GetFullPath(location).TrimEnd('\\'),Path.GetFullPath(baseDirectory).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))return true;
   }}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(ArgumentException){}
   return false;
  }
 }
}

