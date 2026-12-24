using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Security.Cryptography;
namespace JiGe {
 internal static class ReleasePreviewTests {
  sealed class FakeAudio:IAudioOutput {
   public OutputSnapshot Read(){return new OutputSnapshot(new OutputDevice[0],null,null);}
   public void SetDefault(string id,OutputRole role){throw new Exception("No hardware");}
   public void Dispose(){}
  }
  sealed class Fake:IReleaseTransport {
   public string Tag="v1.1.0", Host="https://github.com/YT121NS/JiGe", Digest;public bool Fail, Pre, Rate; public int Meta, Downloads;public byte[] Bytes=Encoding.UTF8.GetBytes("LOCAL NONEXECUTABLE RELEASE FIXTURE");
   public Fake(){using(var h=SHA256.Create())Digest=BitConverter.ToString(h.ComputeHash(Bytes)).Replace("-","").ToLowerInvariant();}
   public string Metadata(Uri url){Meta++;if(Rate)throw new ReleaseRateLimitException(DateTime.UtcNow.AddMinutes(2));if(Fail)throw new IOException("fixture timeout");Check(url.AbsoluteUri=="https://api.github.com/repos/YT121NS/JiGe/releases/latest","fixed API endpoint");
    var name="JiGe-"+Tag.TrimStart('v')+"-Setup-x64.exe";
    return "{\"tag_name\":\""+Tag+"\",\"draft\":false,\"prerelease\":"+Pre.ToString().ToLowerInvariant()+",\"assets\":[{\"name\":\""+name+"\",\"state\":\"uploaded\",\"digest\":\"sha256:"+Digest+"\",\"browser_download_url\":\""+Host+"/releases/download/"+Tag+"/"+name+"\",\"size\":"+Bytes.Length+"}]}";
   }
   public void Download(Uri u,Stream d,long limit){Downloads++;d.Write(Bytes,0,Bytes.Length);}
  }
  static int pass;
  static void Check(bool ok,string text){if(!ok)throw new Exception("FAIL "+text);Console.WriteLine("PASS "+text);pass++;}
  static void Throws(Action action,string text){try{action();}catch(InvalidDataException){Check(true,text);return;}throw new Exception("FAIL "+text);}
  static IEnumerable<Control> All(Control p){foreach(Control c in p.Controls){yield return c;foreach(var n in All(c))yield return n;}}
  static Button Btn(Control p,string name){return All(p).OfType<Button>().Single(c=>c.Text==name);}
  static void Pump(int ms){var s=System.Diagnostics.Stopwatch.StartNew();while(s.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(2);}}
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int index);
  [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int index,int value);
  static void Shot(Control p,string file){p.Refresh();using(var b=new Bitmap(p.Width,p.Height)){p.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(file,ImageFormat.Png);}}
  [STAThread]static int Main(string[] args){try{
   Program.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
   var now=new DateTime(2026,12,24,10,0,0,DateTimeKind.Utc);
   var headers=new System.Net.WebHeaderCollection();headers["X-RateLimit-Remaining"]="0";headers["X-RateLimit-Reset"]=((long)(now.AddMinutes(3)-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds).ToString();
   Check(GitHubTransport.RateLimitUntil(403,headers,now)==now.AddMinutes(3),"respect primary rate-limit reset");
   Check(System.Net.ServicePointManager.SecurityProtocol==System.Net.SecurityProtocolType.Tls12,"production transport modern TLS only");
   headers["Retry-After"]="400";Check(GitHubTransport.RateLimitUntil(403,headers,now)==now.AddSeconds(400),"later Retry-After respected");
   Check(GitHubTransport.RateLimitUntil(401,headers,now)==null,"ordinary access errors not mistaken for rate limiting");
   var fallback=new System.Net.WebHeaderCollection();Check(GitHubTransport.RateLimitUntil(429,fallback,now)==now.AddMinutes(1),"fallback waits for metadata limit");
   Check(GitHubTransport.RateLimitUntil(403,fallback,now)==null,"general 403 not mislabeled as exhausted API quota");
   GitHubTransport.RememberRateLimit(now.AddSeconds(60));
   bool blocked=false;try{GitHubTransport.CheckRateLimit(now);}catch(ReleaseRateLimitException ex){blocked=ex.RetryAfterUtc==now.AddSeconds(60);}
   Check(blocked,"no another metadata request before server reset");
   GitHubTransport.CheckRateLimit(now.AddSeconds(61));Check(true,"server reset allows retry");
   var fake=new Fake();var source=new ReleaseUpdater("YT121NS/JiGe","1.0.1",fake);var blank=new ReleaseUpdater("","1.0.1",fake);
   Check(ReleaseUpdater.ReleaseRepository=="YT121NS/JiGe","reviewed repo exact owner/name");Check(!new ReleaseUpdater().Configured,"isolated candidate default never reaches repository");Check(blank.Check()==null&&fake.Meta==0,"unconfigured never calls network");Check(source.Check().Version==new Version("1.1.0"),"stable newer release");
   fake.Tag="v1.0.1";Check(source.Check()==null,"equal version ignored");fake.Tag="v1.0.0";Check(source.Check()==null,"prior public version ignored");fake.Tag="v0.9.0";Check(source.Check()==null,"old version ignored");fake.Tag="v1.1.0";fake.Pre=true;Check(source.Check()==null,"prerelease ignored"); fake.Pre=false;
   var trusted=typeof(GitHubTransport).GetMethod("Trusted",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);Func<string,bool,bool> allowed=(u,m)=>(bool)trusted.Invoke(null,new object[]{new Uri(u),m}); Check(allowed("https://api.github.com/repos/YT121NS/JiGe/releases/latest",true),"metadata HTTPS API allowed");Check(allowed("https://github.com/YT121NS/JiGe/releases/download/v1.1.0/JiGe-1.1.0-Setup-x64.exe",false)&&allowed("https://release-assets.githubusercontent.com/a",false),"release HTTPS hosts allowed");Check(!allowed("http://api.github.com/repos/YT121NS/JiGe/releases/latest",true)&&!allowed("https://api.github.com:444/a",true)&&!allowed("https://api.github.com.evil.test/a",true)&&!allowed("https://user@github.com/a",false),"HTTP, non-default-port, lookalike and userinfo rejected");fake.Host="https://github.com/other/JiGe";Throws(()=>source.Check(),"same host different repository rejected");fake.Host="https://example.com";Throws(()=>source.Check(),"foreign origin rejected");fake.Host="https://github.com/YT121NS/JiGe";
   string previous=fake.Digest;fake.Digest="";Throws(()=>source.Check(),"missing digest rejected");fake.Digest=previous;
   var release=source.Check();fake.Bytes[0]^=1;Throws(()=>source.Fetch(release,Path.Combine(args[0],"tampered")),"tampered bytes rejected");fake.Bytes[0]^=1;
   using(var audio=new FakeAudio())using(var p=new ControlPanelWindow(()=>new ControlDevice[0],()=>audio,audio.Read(),1f)){
    p.UpdateSource=blank;p.UpdateInstalled=()=>false;p.UpdateGame=()=>false;
    p.ClientSize=new Size(1040,700);p.ShowInTaskbar=false;p.StartPosition=FormStartPosition.Manual;p.Location=new Point(-30000,-30000);
    var h=p.Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000000);
    p.Show();Pump(100);Check(p.Handle!=GetForegroundWindow()&&!Screen.AllScreens.Any(s=>s.Bounds.IntersectsWith(p.Bounds)),"offscreen nonactivating");
    p.Navigate(6);Pump(500);Btn(p,"检查更新").PerformClick();Pump(100);Shot(p,Path.Combine(args[0],"01-unconfigured.png"));
    Check(All(p).OfType<Label>().Any(c=>c.Text=="未配置更新源，未联网"),"real About no-source state");
    p.UpdateSource=source;Btn(p,"检查更新").PerformClick();Pump(300);Check(All(p).OfType<Label>().Any(c=>c.Text.Contains("发现新版本 1.1.0")),"real About newer release");
    Shot(p,Path.Combine(args[0],"02-new-version.png")); foreach(var b in All(p).OfType<Button>().Where(b=>new[]{"检查更新","立即更新","稍后","设备适配","诊断与报告","开源许可证","重新查看新手教程","更新日志","复制反馈模板"}.Contains(b.Text))) Console.WriteLine("FONT "+b.Text+" "+b.Font.Size+" "+b.Font.Style); typeof(ControlPanelWindow).GetMethod("SetContentScroll",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(p,new object[]{9999}); Pump(200);Shot(p,Path.Combine(args[0],"06-bottom.png")); typeof(ControlPanelWindow).GetMethod("SetContentScroll",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(p,new object[]{0});Pump(200);Shot(Btn(p,"检查更新").Parent,Path.Combine(args[0],"02-update-card.png"));int before=fake.Downloads;
    Btn(p,"稍后").PerformClick();Pump(80);Check(fake.Downloads==before,"later does not download");Shot(p,Path.Combine(args[0],"03-later.png"));
    p.UpdateInstalled=()=>true;string approved=null;p.InstallApproved=path=>approved=path;
    Btn(p,"检查更新").PerformClick();Pump(200);Btn(p,"立即更新").PerformClick();Pump(500);Check(fake.Downloads==before+1&&approved!=null,"explicit click downloads verified fixture");ReleaseUpdater.Verify(release,approved);Shot(p,Path.Combine(args[0],"04-verified.png"));
    File.Delete(approved);Directory.Delete(Path.GetDirectoryName(approved));
    fake.Fail=true;Btn(p,"检查更新").PerformClick();Pump(300);Check(All(p).OfType<Label>().Any(c=>c.Text.Contains("检查失败")),"failed check visible");Check(Btn(p,"打开发布页").Visible,"generic failure exposes official manual fallback");Shot(p,Path.Combine(args[0],"05-failed.png"));
    fake.Fail=false;fake.Rate=true;Btn(p,"检查更新").PerformClick();Pump(300);Check(All(p).OfType<Label>().Any(c=>c.Text.Contains("GitHub 查询受限")&&c.Text.Contains("后重试")),"rate limit time is visible");
    Check(Btn(p,"打开发布页").Visible&&!Btn(p,"稍后").Visible&&fake.Downloads==before+1,"rate limit does not download or auto-open browser");Shot(p,Path.Combine(args[0],"07-rate-limit.png"));
    fake.Rate=false;Btn(p,"检查更新").PerformClick();Pump(300);Check(Btn(p,"立即更新").Visible&&Btn(p,"稍后").Visible,"normal new-release UI recovers after rate limit");p.Hide();
   }
   Check(!ReleaseUpdater.Installed(AppDomain.CurrentDomain.BaseDirectory),"candidate directory recognized as portable");
   Console.WriteLine("PASS TOTAL "+pass);return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
 }
}


