using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
namespace JiGe {
 internal enum UpdateRoute { Auto=0, Domestic=1, International=2 }
 internal static class UpdateRouteSettings {
  static string FilePath {get{return Path.Combine(ApplicationPaths.DataDirectory,"update-route-v1.txt");}}
  internal static UpdateRoute Load(){try{if(!File.Exists(FilePath)||new FileInfo(FilePath).Length>16)return UpdateRoute.Auto;int i;if(Int32.TryParse(File.ReadAllText(FilePath).Trim(),out i)&&i>=0&&i<=2)return (UpdateRoute)i;}catch(IOException){}catch(UnauthorizedAccessException){}return UpdateRoute.Auto;}
  internal static bool Save(UpdateRoute route){if((int)route<0||(int)route>2)return false;try{Directory.CreateDirectory(Path.GetDirectoryName(FilePath));string temp=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,((int)route).ToString(),Encoding.ASCII);if(File.Exists(FilePath))File.Replace(temp,FilePath,null);else File.Move(temp,FilePath);return true;}finally{if(File.Exists(temp))File.Delete(temp);}}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}}
 }
 internal sealed class GiteeReleaseTransport:IReleaseTransport,IStaticReleaseTransport {
  internal const string Repository="Yao1212124/JiGe";
  const long MaximumAsset=128L*1024*1024;
  static GiteeReleaseTransport(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;}
  internal static bool Trusted(Uri u){return u!=null&&u.IsAbsoluteUri&&u.Scheme=="https"&&u.IsDefaultPort&&String.IsNullOrEmpty(u.UserInfo)&&String.IsNullOrEmpty(u.Fragment);}
  internal static string TagFromLocation(Uri origin,string location){Uri u;if(String.IsNullOrWhiteSpace(location)||!Uri.TryCreate(origin,location,out u)||!Trusted(u)||u.Host!="gitee.com"||u.Query!="")throw new InvalidDataException("Gitee 版本地址异常");string prefix="/"+Repository+"/releases/tag/";if(!u.AbsolutePath.StartsWith(prefix,StringComparison.Ordinal))throw new InvalidDataException("Gitee 版本来源不可信");string tag=u.AbsolutePath.Substring(prefix.Length);if(!Regex.IsMatch(tag,@"^v[0-9]{1,8}\.[0-9]{1,8}\.[0-9]{1,8}(\.[0-9]{1,8})?$")||tag!="v"+new Version(tag.Substring(1)).ToString())throw new InvalidDataException("版本号不合法");return tag;}
  internal static bool AssetLocation(Uri canonical,Uri u){if(!Trusted(u)||!Trusted(canonical)||canonical.Host!="gitee.com"||canonical.Query!="")return false;string canonicalPrefix="/"+Repository+"/releases/download/";if(!canonical.AbsolutePath.StartsWith(canonicalPrefix,StringComparison.Ordinal))return false;string[] parts=canonical.AbsolutePath.Substring(canonicalPrefix.Length).Split('/');if(parts.Length!=2||!Regex.IsMatch(parts[0],@"^v[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?$")||!Regex.IsMatch(parts[1],@"^(JiGe-[0-9.]+-Setup-x64\.exe|SHA256\.txt|UpdateNotes\.txt)$"))return false;string name=parts[1];if(u.Host=="gitee.com"){if(u.AbsoluteUri==canonical.AbsoluteUri)return true;return u.Query==""&&Regex.IsMatch(u.AbsolutePath,"^/"+Regex.Escape(Repository)+@"/attach_files/[0-9]+/download/"+Regex.Escape(name)+"$");}
   return u.Host=="foruda.gitee.com"&&Regex.IsMatch(u.AbsolutePath,@"^/attach_file/[0-9]+/"+Regex.Escape(name)+"$",RegexOptions.IgnoreCase)&&!String.IsNullOrEmpty(u.Query);
  }
  static HttpWebResponse Request(Uri u,string method){var req=(HttpWebRequest)WebRequest.Create(u);req.Proxy=null;req.Method=method;req.AllowAutoRedirect=false;req.UserAgent="JiGe-Release-Updater";req.Accept="application/octet-stream";req.Timeout=8000;req.ReadWriteTimeout=10000;return (HttpWebResponse)req.GetResponse();}
  static bool Redirect(int status){return status==301||status==302||status==303||status==307||status==308;}
  public string LatestTag(string ignored){var u=new Uri("https://gitee.com/"+Repository+"/releases/latest");using(var res=Request(u,"GET")){if(!Redirect((int)res.StatusCode))throw new InvalidDataException("Gitee 最新发行版地址异常");return TagFromLocation(u,res.Headers["Location"]);}}
  static long Read(Uri canonical,string method,Stream output,long limit){Uri u=canonical;for(int n=0;n<6;n++){if(!AssetLocation(canonical,u))throw new InvalidDataException("Gitee 更新文件来源不可信");using(var res=Request(u,method)){int status=(int)res.StatusCode;if(Redirect(status)){Uri next;if(!Uri.TryCreate(u,res.Headers["Location"],out next))throw new InvalidDataException("Gitee 下载跳转异常");u=next;continue;}if(status!=200||res.ContentLength>limit)throw new InvalidDataException("下载文件大小异常");if(method=="HEAD"){if(res.ContentLength<1)throw new InvalidDataException("缺少文件大小");return res.ContentLength;}using(var source=res.GetResponseStream()){var bytes=new byte[32768];long total=0;int read;var started=DateTime.UtcNow;while((read=source.Read(bytes,0,bytes.Length))>0){if((DateTime.UtcNow-started).TotalMinutes>4||(total+=read)>limit)throw new InvalidDataException("下载超时或体积异常");output.Write(bytes,0,read);}if(res.ContentLength>=0&&res.ContentLength!=total)throw new InvalidDataException("下载文件不完整");return total;}}}throw new InvalidDataException("Gitee 下载链接跳转过多");}
  public UpdateRelease Describe(string ignored,string tag,Version version){string name="JiGe-"+version+"-Setup-x64.exe";string prefix="https://gitee.com/"+Repository+"/releases/download/"+tag+"/";Uri asset=new Uri(prefix+name);string digest;using(var mem=new MemoryStream()){Read(new Uri(prefix+"SHA256.txt"),"GET",mem,4096);digest=StaticReleaseTransport.DigestFromChecksum(new UTF8Encoding(false,true).GetString(mem.ToArray()).TrimStart('\uFEFF'),name);}long size=Read(asset,"HEAD",null,MaximumAsset);string notes=null;try{using(var mem=new MemoryStream()){Read(new Uri(prefix+"UpdateNotes.txt"),"GET",mem,16384);notes=ReleaseNotes.Parse(mem.ToArray(),version);}}catch(IOException){}catch(WebException){}catch(ArgumentException){}return new UpdateRelease{Version=version,Asset=asset,Name=name,Digest=digest,Size=size,Notes=notes};}
  public string Metadata(Uri address){throw new InvalidOperationException();}
  public void Download(Uri address,Stream destination,long limit){Read(address,"GET",destination,limit);}
 }
 internal sealed class DualReleaseTransport:IReleaseTransport {
  readonly IStaticReleaseTransport domestic,international;
  readonly UpdateRoute route;
  internal DualReleaseTransport(UpdateRoute route):this(route,new GiteeReleaseTransport(),new StaticReleaseTransport()){}
  internal DualReleaseTransport(UpdateRoute route,IStaticReleaseTransport domestic,IStaticReleaseTransport international){this.route=route;this.domestic=domestic;this.international=international;}
  internal static UpdateRelease Discover(IStaticReleaseTransport transport,string repo,Version current){string tag=transport.LatestTag(repo);var version=new Version(tag.Substring(1));return version<=current?null:transport.Describe(repo,tag,version);}
  internal UpdateRelease Check(string repo,Version current){
   if(route==UpdateRoute.Domestic)return Discover(domestic,repo,current);
   if(route==UpdateRoute.International)return Discover(international,repo,current);
   Exception first=null;bool domesticChecked=false;
   try{var release=Discover(domestic,repo,current);domesticChecked=true;if(release!=null)return release;}catch(Exception ex){if(!(ex is WebException||ex is IOException||ex is ArgumentException))throw;first=ex;}
   try{return Discover(international,repo,current);}catch(Exception ex){if(!(ex is WebException||ex is IOException||ex is ArgumentException))throw;if(domesticChecked)return null;throw new IOException("两条更新线路暂时不可用",first??ex);}
  }
  internal UpdateRelease Alternate(UpdateRelease original,string repo){if(route!=UpdateRoute.Auto)return null;var other=original.Asset.Host=="gitee.com"?international:domestic;try{var alt=other.Describe(repo,"v"+original.Version,original.Version);if(alt!=null&&alt.Version==original.Version&&alt.Name==original.Name&&alt.Size==original.Size&&String.Equals(alt.Digest,original.Digest,StringComparison.OrdinalIgnoreCase))return alt;}catch(Exception ex){if(!(ex is WebException||ex is IOException||ex is ArgumentException))throw;}return null;}
  public string Metadata(Uri address){throw new InvalidOperationException();}
  public void Download(Uri address,Stream destination,long limit){if(address.Host=="gitee.com")((IReleaseTransport)domestic).Download(address,destination,limit);else if(address.Host=="github.com")((IReleaseTransport)international).Download(address,destination,limit);else throw new InvalidDataException("不可信的下载地址");}
  internal static string ReleasePage(UpdateRoute route){return route==UpdateRoute.International?"https://github.com/YT121NS/JiGe/releases":"https://gitee.com/"+GiteeReleaseTransport.Repository+"/releases";}
 }
}

