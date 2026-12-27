using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
namespace JiGe {
 internal class PopupRegression {
  static int n; static int checks;
  static void Assert(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);n++;Console.WriteLine("PASS "+name);}
  static ReleaseUpdatePopup Popup(){return Application.OpenForms.OfType<ReleaseUpdatePopup>().FirstOrDefault(p=>!p.IsDisposed&&p.Visible);}
  static void Wait(Func<bool> condition,int ms){var t=System.Diagnostics.Stopwatch.StartNew();while(!condition()&&t.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(20);}Application.DoEvents();}
  static void Pump(int ms){var t=System.Diagnostics.Stopwatch.StartNew();while(t.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(20);}}
  static void Capture(ReleaseUpdatePopup popup,string file){using(var b=new Bitmap(popup.Width,popup.Height)){popup.DrawToBitmap(b,new Rectangle(0,0,popup.Width,popup.Height));b.Save(file,ImageFormat.Png);}}
  static UpdateRelease FakeRelease(){Interlocked.Increment(ref checks);return new UpdateRelease{Version=new Version("1.0.6"),Asset=new Uri("https://gitee.com/Yao1212124/JiGe/releases/download/v1.0.6/JiGe-1.0.6-Setup-x64.exe"),Name="JiGe-1.0.6-Setup-x64.exe",Digest=new string('0',64),Size=100,Notes="模拟测试：国内更新源、国际备用线路、自动更新提醒。此版本号仅用于隔离测试，不存在公网发行。"};}
  [STAThread] static int Main(string[] args){try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);var source=new ReleaseUpdater(ReleaseUpdater.ReleaseRepository,"1.0.5",new DualReleaseTransport(UpdateRoute.Domestic));ApplicationPaths.Smoke=true;
   using(var root=new Form{StartPosition=FormStartPosition.Manual,Location=new Point(-2000,-2000),ShowInTaskbar=false,Size=new Size(820,656)})
   using(var panel=new Form{StartPosition=FormStartPosition.Manual,Location=new Point(-1800,-1800),ShowInTaskbar=false,Size=new Size(820,656)}){
    root.Show();bool game=true;int prior=checks;
    using(var p=new UpdatePrompts(root,()=>game,source,FakeRelease)){
     p.Schedule(1);Wait(()=>checks>prior,1500);Pump(250);
     Assert(checks==prior+1&&Popup()==null,"game postpones automatic reminder");
     game=false;p.Schedule(1);Wait(()=>Popup()!=null,2000);var first=Popup();Assert(first!=null,"desktop-only native popup");
     Capture(first,Path.Combine(args[0],"desktop-popup.png"));first.LaterAction.PerformClick();Pump(200);Assert(Popup()==null,"desktop later closes popup");
     panel.Show();p.RequestPanel(panel);Wait(()=>Popup()!=null,2000);var second=Popup();Assert(second!=null&&second!=first,"first control panel open reminds again");
     Capture(second,Path.Combine(args[0],"panel-popup.png"));Assert(checks==prior+1,"cached release avoids repeat network check");
     p.RequestPanel(panel);Pump(100);Assert(Application.OpenForms.OfType<ReleaseUpdatePopup>().Count()==1,"panel repeated request no duplicate");
     second.LaterAction.PerformClick();Pump(100);p.RequestPanel(panel);Pump(450);Assert(Popup()==null,"panel later suppresses repeated prompts in session");
    }
    panel.Hide();prior=checks;
    using(var p2=new UpdatePrompts(root,()=>false,source,FakeRelease)){
     panel.Show();p2.RequestPanel(panel);Wait(()=>Popup()!=null,2000);Assert(Popup()!=null&&checks==prior+1,"direct panel entry automatic check");
     Popup().LaterAction.PerformClick();Pump(100);
    }
    panel.Hide();prior=checks;
    using(var p3=new UpdatePrompts(root,()=>false,source,FakeRelease)){
     p3.Schedule(1);Wait(()=>Popup()!=null,2000);var desktop=Popup();Assert(desktop!=null,"desktop popup available");panel.Show();p3.RequestPanel(panel);Pump(100);
     Assert(Popup()==desktop&&Application.OpenForms.OfType<ReleaseUpdatePopup>().Count()==1,"opening panel focuses existing desktop popup");
     desktop.LaterAction.PerformClick();Pump(100);
    }
    prior=checks;using(var p4=new UpdatePrompts(root,()=>false,source,()=>{Interlocked.Increment(ref checks);return null;})){p4.Schedule(1);Wait(()=>checks>prior,1500);Pump(200);Assert(Popup()==null,"latest version no popup");}
   }
   Console.WriteLine("PASS popup tests "+n);return 0;
  }catch(Exception ex){Console.WriteLine(ex);return 1;}}
 }
}

