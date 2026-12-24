using System;using System.Drawing;using System.Drawing.Imaging;using System.Collections.Generic;using System.Diagnostics;using System.Globalization;using System.IO;using System.Linq;using System.Runtime.InteropServices;using System.Threading;using System.Windows.Forms;
namespace JiGe {
 internal sealed partial class Widget {
  internal void InstallControllerFixture(int theme,string kind,string level,bool cached){
   ConfigureVisualPreview(theme,0,3,false,1,false);
   devices.Clear();audioWidget=null;
   var d=new WidgetDevice("fixture-controller","模拟无线手柄"){Kind=kind,Transport="模拟蓝牙",VidPid=""};
   if(level=="未知") d.ShowKnownBatteryUnavailable(DateTime.UtcNow);
   else d.Apply(true,new Reading("模拟测试"){Level=level,Online="已响应",Charge="未充电",Source="模拟测试",Cached=cached},DateTime.UtcNow);
   devices.Add(d);receivedSample=true;ChangeLayout();
  }
  internal bool FixtureReady {get{return dedicatedPanel!=null&&dedicatedPanel.Ready;}}
  internal DedicatedPanelHost FixtureHost {get{return dedicatedPanel;}}
  internal QuickCenter FixturePane {get{return quickCenter;}}
  internal QuickDeviceContext FixtureContext {get{return MiniContext(devices.Single());}}
  internal Bitmap FixtureWidgetImage(){return DedicatedWidgetImage(tiles);}
  internal void RemoveControllerFixture(){devices.Clear();ChangeLayout();}
 }
 internal static class ControllerR5Proof {
  [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
  [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(uint tid);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformation(IntPtr h,int n,System.Text.StringBuilder s,int l,out int a);
  sealed class Frame:IDisposable {internal long Time;internal Bitmap Pixels;internal Rectangle Bounds;internal string Kind;internal double RenderMs;public void Dispose(){Pixels.Dispose();}}
  static int checks;
  static void Assert(bool yes,string desc){if(!yes)throw new Exception(desc);checks++;Console.WriteLine("PASS "+desc);}
  static void Pump(int ms){var w=Stopwatch.StartNew();while(w.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(2);}}
  static void Wait(Func<bool> ok,int ms=4000){var w=Stopwatch.StartNew();while(!ok()&&w.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(2);}if(!ok())throw new Exception("Native widget route timeout");}
  static void Click(Widget w,Point pt){var packed=(IntPtr)((pt.Y<<16)|(pt.X&0xffff));SendMessage(w.Handle,0x201,(IntPtr)1,packed);SendMessage(w.Handle,0x202,IntPtr.Zero,packed);}
  static void Record(Widget w,string root,int theme,string kind,string level,bool cached){
   string dir=Path.Combine(root,theme+"-"+kind+"-"+(cached?"cached":level.Replace("%","pct")));Directory.CreateDirectory(dir);
   w.InstallControllerFixture(theme,kind,level,cached);Pump(1000);
   var ctx=w.FixtureContext;
   Assert(ctx.Controller&&((level!="未知"&&!cached)==ctx.HasDisplayPercent),"battery confidence "+kind+" "+level+" cached="+cached);
   Assert(Widget.IsModernMini(new WidgetDevice("kind",kind){Kind=kind}),"controller is dedicated mini route "+kind);
   var pt=w.VisualTilePoint(0);Assert(!pt.IsEmpty,"recognized controller tile rendered "+theme);
   var frames=new List<Frame>();var clock=Stopwatch.StartNew();
   var src=w.FixtureWidgetImage();frames.Add(new Frame{Kind="source",Time=0,Bounds=new Rectangle(w.Bounds.Location,src.Size),Pixels=src});
   Click(w,pt);Wait(()=>w.FixtureHost!=null);
   var host=w.FixtureHost;
   host.FramePresented+=(b,r)=>frames.Add(new Frame{Kind="overlay",Time=clock.ElapsedMilliseconds,Bounds=r,Pixels=b.Clone(new Rectangle(Point.Empty,r.Size),PixelFormat.Format32bppPArgb),RenderMs=host.LastRenderMs});
   Wait(()=>w.FixtureReady);Pump(100);
   var pane=w.FixturePane;
   Assert(pane!=null&&!pane.IsDisposed&&pane.IsDedicated&&pane.ContextId=="fixture-controller"&&pane.Opacity==1,"native controller pane open from actual HWND click "+theme);
   Assert(pane.DedicatedLuxuryTheme==(theme==10||theme==12?theme:0),"native themed controller pane "+theme);
   Assert(pane.Controls.OfType<ComboBox>().Count()==0&&pane.Controls.OfType<TrackBar>().Count()==0&&pane.Controls.OfType<FlowLayoutPanel>().Count()==0,"no fabricated controller controls "+theme);
   Assert(pane.Controls.OfType<Button>().Count(b=>b.Visible)==6,"six existing common actions "+theme);
   Assert(pane.Controls.Cast<Control>().Where(c=>c.Visible).All(c=>pane.ClientRectangle.Contains(c.Bounds)),"all native controls fit "+theme);
   var heading=pane.Controls.OfType<Label>().FirstOrDefault(l=>l.Text.StartsWith("手柄"));
   Assert(heading!=null,"controller-specific heading "+theme);
   using(var shot=pane.SnapshotDedicated()){
    shot.Save(Path.Combine(dir,"native-panel.png"),ImageFormat.Png);
    frames.Add(new Frame{Kind="open",Time=clock.ElapsedMilliseconds,Bounds=pane.Bounds,Pixels=(Bitmap)shot.Clone()});
   }
   Pump(450);host.Reverse(false);Wait(()=>w.FixtureHost==null);Assert(pane.IsDisposed,"collapse releases native pane "+theme);Pump(80);
   var end=w.FixtureWidgetImage();frames.Add(new Frame{Time=clock.ElapsedMilliseconds,Kind="source",Bounds=new Rectangle(w.Bounds.Location,end.Size),Pixels=end});
   var canvas=frames.Select(f=>f.Bounds).Aggregate(Rectangle.Union);canvas.Inflate(12,12);
   var lines=new List<string>{"frame,time_ms,render_ms,kind,x,y,width,height"};int index=0;
   foreach(var f in frames)using(f){
    using(var composed=new Bitmap(canvas.Width,canvas.Height,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(composed)){
     g.Clear(Color.FromArgb(234,238,243));g.DrawImageUnscaled(f.Pixels,f.Bounds.X-canvas.X,f.Bounds.Y-canvas.Y);
     composed.Save(Path.Combine(dir,"frame-"+index.ToString("000")+".png"),ImageFormat.Png);
    }
    lines.Add(index+","+f.Time+","+f.RenderMs.ToString("F3",CultureInfo.InvariantCulture)+","+f.Kind+","+f.Bounds.X+","+f.Bounds.Y+","+f.Bounds.Width+","+f.Bounds.Height);index++;
   }
   File.WriteAllLines(Path.Combine(dir,"frame-timing.csv"),lines);
   Assert(frames.Count>20,"real overlay frames captured "+frames.Count+" theme="+theme);
   Pump(850);
  }
  [STAThread] static int Main(string[] args){
   Directory.CreateDirectory(args[0]);Console.SetOut(new StreamWriter(Path.Combine(args[0],"controller-r5.log")){AutoFlush=true});
   var name=new System.Text.StringBuilder(256);int n;
   if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out n)||!name.ToString().StartsWith("JiGeCornerProof-")){Console.WriteLine("FAIL private desktop");return 2;}
   try{
    Program.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    using(var w=new Widget()){
     w.Show();Pump(850);
     Record(w,args[0],0,"controller","未知",false);
     Record(w,args[0],10,"controller","72%",false);
     Record(w,args[0],12,"gamepad","未知",false);
     Record(w,args[0],10,"gamepad","56%",true);
     w.RemoveControllerFixture();Pump(600);Assert(w.VisualTilePoint(0).IsEmpty,"controller fixture removal leaves no ghost device");
     w.Close();
    }
    Console.WriteLine("TOTAL PASS "+checks);return 0;
   }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
  }
 }
}