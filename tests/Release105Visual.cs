using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Linq;
using System.Diagnostics;
namespace JiGe {
 internal sealed partial class ControlPanelWindow {internal void TestRoutesScroll(){SetContentScroll(P(1010));}}
 internal sealed class Release105Visual:IReleaseTransport,IStaticReleaseTransport {
  string root;
  public string Metadata(Uri u){throw new NotSupportedException();}
  public string LatestTag(string repo){return "v1.0.5";}
  public UpdateRelease Describe(string repo,string tag,Version version){var f=new FileInfo(Path.Combine(root,"01 安装升级版","JiGe-1.0.5-Setup-x64.exe"));return new UpdateRelease{Version=version,Name=f.Name,Asset=new Uri("https://gitee.com/Yao1212124/JiGe/releases/download/v1.0.5/"+f.Name),Size=f.Length,Digest=StaticReleaseTransport.DigestFromChecksum(File.ReadAllText(Path.Combine(f.DirectoryName,"SHA256.txt")),f.Name),Notes=ReleaseNotes.Parse(File.ReadAllBytes(Path.Combine(f.DirectoryName,"UpdateNotes.txt")),version)};}
  public void Download(Uri u,Stream dst,long size){using(var f=File.OpenRead(Path.Combine(root,"01 安装升级版","JiGe-1.0.5-Setup-x64.exe")))f.CopyTo(dst);}
  static void Draw(Form f,string path){Application.DoEvents();using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(path,ImageFormat.Png);}}
  static void Pump(int ms){var w=Stopwatch.StartNew();while(w.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(15);}}
  sealed class DemoAudio:IAudioOutput {public OutputSnapshot Read(){return new OutputSnapshot(new OutputDevice[0],null,null);}public void SetDefault(string id,OutputRole role){throw new InvalidOperationException();}public void Dispose(){}}
  [STAThread]static int Main(string[] args){try{
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);ApplicationPaths.Smoke=true;
   var self=new Release105Visual{root=args[0]};var updater=new ReleaseUpdater(ReleaseUpdater.ReleaseRepository,"1.0.3",self);var r=updater.Check();
   if(r==null||r.Version.ToString()!="1.0.5"||r.Notes==null||!r.Notes.Contains("Gitee")||!r.Notes.Contains("40 秒"))throw new Exception("release notes mismatch");
   using(var win=new ReleaseUpdatePopup(r,"1.0.3",updater,false,true,()=>true,()=>false,p=>{})){win.StartPosition=FormStartPosition.Manual;win.Location=new Point(-15000,-15000);win.Show();Pump(120);Draw(win,Path.Combine(args[0],"qa","v1.0.5-update-popup.png"));win.Hide();}
   using(var panel=new ControlPanelWindow(()=>new ControlDevice[0],()=>new DemoAudio(),new OutputSnapshot(new OutputDevice[0],null,null),1f)){panel.StartPosition=FormStartPosition.Manual;panel.Location=new Point(-15000,-15000);panel.Show();Pump(200);panel.Navigate(5);Pump(450);panel.TestRoutesScroll();Pump(100);Draw(panel,Path.Combine(args[0],"qa","v1.0.5-update-route.png"));panel.Hide();}
   Console.WriteLine("PASS actual version-specific 1.0.5 notes; native popup and settings screenshots");return 0;
  }catch(Exception ex){Console.WriteLine(ex);return 1;}}
 }
}

