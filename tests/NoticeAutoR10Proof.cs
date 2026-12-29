using System;using System.Drawing;using System.Drawing.Drawing2D;using System.Drawing.Imaging;using System.IO;using System.Linq;using System.Collections.Generic;using System.Windows.Forms;
namespace JiGe {
 internal class NoticeAutoR10Proof {
 static int n; static void Check(bool v,string name){if(!v)throw new Exception("FAIL "+name);n++;Console.WriteLine("PASS "+name);}
 static Rectangle Dock(Rectangle work,DockSide side,int along,int width,int height){return side==DockSide.Left?new Rectangle(work.Left+6,work.Top+along,width,height):side==DockSide.Right?new Rectangle(work.Right-width-6,work.Top+along,width,height):side==DockSide.Top?new Rectangle(work.Left+along,work.Top+6,width,height):new Rectangle(work.Left+along,work.Bottom-height-6,width,height);}
 static bool Inward(Rectangle f,Rectangle a,DockSide p){return p==DockSide.Right?f.Right<=a.Left:p==DockSide.Left?f.Left>=a.Right:p==DockSide.Top?f.Top>=a.Bottom:f.Bottom<=a.Top;}
 static IEnumerable<Control> All(Control c){foreach(Control x in c.Controls){yield return x;foreach(var child in All(x))yield return child;}}
 sealed class FakeAudio:IAudioOutput {public OutputSnapshot Read(){return new OutputSnapshot(new OutputDevice[0],null,null);}public void SetDefault(string id,OutputRole role){throw new Exception("No hardware");}public void Dispose(){}}
 static Bitmap Background(Size s){var b=new Bitmap(s.Width,s.Height);using(var g=Graphics.FromImage(b))using(var grad=new LinearGradientBrush(new Rectangle(Point.Empty,s),Color.FromArgb(35,53,78),Color.FromArgb(75,110,135),35)){g.FillRectangle(grad,new Rectangle(Point.Empty,s));}return b;}
 static void Preview(string path,DockSide side,WidgetUiPreferences ui){var work=new Rectangle(0,0,680,420);int mode=ui.EffectiveDockStyle;bool garden=GardenLowBatterySkin.Applies(ui);var page=new[]{new DockV2Device{Id="fixture-mouse",Kind="mouse",Percent=10,GlobalIndex=0},new DockV2Device{Id="fixture-key",Kind="keyboard",Percent=62,GlobalIndex=1}};var selected=DockV2.Select(page,mode,ui.DockCount,ui.DockPins,null);var sz=DockV2.ClosedSize(mode,selected.Length,side,garden?ui.LayoutTheme:ui.WidgetTheme);int along=DockV2.Across(side)?(work.Width-(int)sz.Width)/2:(work.Height-(int)sz.Height)/2;var a=Dock(work,side,along,(int)sz.Width,(int)sz.Height);var p=NoticePlacement.Build(work,a,1,side,true);Check(work.Contains(p.Final)&&!p.Final.IntersectsWith(a)&&Inward(p.Final,a,side),"native preview placement "+side+" theme "+ui.WidgetTheme);
 using(var bg=Background(work.Size))using(var output=(Bitmap)bg.Clone())using(var g=Graphics.FromImage(output)){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   WidgetArt.DrawNoticeModeB(g,bg,p.Final,a,selected,"fixture-mouse",1,ui,true,"mouse","无线鼠标",10,2,null,side);
   var state=g.Save();g.TranslateTransform(a.X,a.Y);using(var crop=bg.Clone(a,PixelFormat.Format32bppArgb)){
    if(garden){var l=new WidgetUiLayout(page.Length,ui.Layout,ui.Dense,ui.ShowPercent,ui.ItemGap,ui.LayoutTheme);GardenDockNative.Draw(g,sz,1,ui,side,1,page,selected,new PointF[0],new SizeF(l.Width,l.PanelHeight),null);}
    else if(ui.WidgetTheme==13){g.Restore(state);state=g.Save();StarEdgePreview.DrawIntegrated(g,a,1,mode,side,1,true,a,a,null,selected);}
    else WidgetArt.DrawDockV2(g,sz,1,ui,side,1,page,selected,null,1,crop,foreground:Color.White);
   }g.Restore(state);output.Save(path,ImageFormat.Png);
 }
 // actual native popup constructor + PaintFrame entry point with synthetic input only; not shown on user desktop.
 var sample=new UiBatterySample("fixture-mouse","无线鼠标",DateTime.UtcNow,10,false);var notice=new UiBatteryNotice(sample,2,true,false);var ctx=new NoticeVisualContext{Work=work,Dock=a,Side=side,Scale=1,Attach=true,Animate=true,Id="fixture-mouse",Kind="mouse",Selected=selected,Ui=ui,FallbackDark=true};
 using(var win=new LowBatteryNoticeWindow(notice,ctx,work,0,4,false,null,(fr,dr,sz2)=>new Bitmap(Math.Max(1,sz2.Width),Math.Max(1,sz2.Height)))){
  Check(work.Contains(win.Placement.Final)&&!win.Placement.Final.IntersectsWith(a),"actual popup layout "+side+" theme "+ui.WidgetTheme);
  using(var paint=new Bitmap(win.Placement.Frame.Width,win.Placement.Frame.Height))using(var gg=Graphics.FromImage(paint)){foreach(float t in new[]{.12f,.4f,.7f,1f})win.PaintFrame(gg,t);}
 }
 }
 [STAThread] static int Main(string[] args){try{ApplicationPaths.Smoke=true;Directory.CreateDirectory(ApplicationPaths.DataDirectory);Directory.CreateDirectory(args[0]);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 foreach(var w in new[]{new Rectangle(0,0,1920,1040),new Rectangle(-2560,-120,2560,1400),new Rectangle(1920,0,1280,680),new Rectangle(0,0,800,560)})foreach(var side in new[]{DockSide.Left,DockSide.Right,DockSide.Top,DockSide.Bottom})foreach(float z in new[]{.65f,1f,1.5f,2f})foreach(int lane in new[]{0,1,2}){
  int across=DockV2.Across(side)?w.Width:w.Height;int dw=(int)(DockV2.Across(side)?120*z:48*z),dh=(int)(DockV2.Across(side)?48*z:120*z);int alongLen=DockV2.Across(side)?dw:dh;
  int along=lane==0?0:lane==1?(across-alongLen)/2:across-alongLen;var a=Dock(w,side,along,dw,dh);var q=NoticePlacement.Build(w,a,z,side,true);
  if(!w.Contains(q.Final)||q.Final.IntersectsWith(a)||!Inward(q.Final,a,side))throw new Exception("geometry "+w+" "+side+" "+z+" "+lane+" "+q.Final+" "+a);n++;
 }
 Console.WriteLine("PASS four directions, corners, DPI, four monitor coordinate shapes: "+n);
 var work=new Rectangle(-1600,0,1600,860);var floating=new Rectangle(-280,720,260,100);var f=NoticePlacement.Build(work,floating,1,DockSide.None,false);Check(work.Contains(f.Final)&&f.Final.Right<=floating.Left&&f.Final.Y<floating.Y,"floating lower-right auto left-up");
 foreach(var side in new[]{DockSide.Left,DockSide.Right,DockSide.Top,DockSide.Bottom}){var a=Dock(work,side,80,48,96);var q=NoticePlacement.Build(work,a,1,side,false);Check(!q.Attached&&work.Contains(q.Final)&&!q.Final.IntersectsWith(a),"reduced motion fallback "+side);}
 var cfg=Path.Combine(args[0],"notice-migration.ini");File.WriteAllText(cfg,"version=1\nenabled=1\ncorner=3\nseconds=9\nvolume=64\n");var options=UiNotificationOptions.Load(cfg);Check(options.Seconds==9&&options.Volume==64&&options.Save(cfg)&&!File.ReadAllText(cfg).Contains("corner="),"legacy corner ignored and removed, other settings retained");
 var ui=new WidgetUiPreferences{WidgetTheme=3,Scale=80,Opacity=100,ShowPercent=true};ui.Save(Path.Combine(args[0],"fixture.ini"));
 foreach(var side in new[]{DockSide.Left,DockSide.Right,DockSide.Top,DockSide.Bottom})Preview(Path.Combine(args[0],"glass-"+side+".png"),side,ui);
 ui.WidgetTheme=13;foreach(var side in new[]{DockSide.Left,DockSide.Right,DockSide.Top,DockSide.Bottom})Preview(Path.Combine(args[0],"star-"+side+".png"),side,ui);
 var result=ThemeStore.Install(args[1],(x,o)=>true);string why;var skin=LocalThemes.Read(GardenResources.ThemeId,null,out why);Check(skin!=null,"exact original private pack imports unchanged");ui.UseLocal(skin);foreach(var side in new[]{DockSide.Left,DockSide.Right,DockSide.Top,DockSide.Bottom})Preview(Path.Combine(args[0],"garden-"+side+".png"),side,ui);
 using(var audio=new FakeAudio())using(var p=new ControlPanelWindow(()=>new ControlDevice[0],()=>audio,audio.Read(),1f)){p.DockPreferencesFixturePath=Path.Combine(args[0],"fixture.ini");p.ClientSize=new Size(1040,700);p.ShowInTaskbar=false;p.StartPosition=FormStartPosition.Manual;p.Location=new Point(-30000,-30000);p.Show();p.Navigate(3);Application.DoEvents();Check(!All(p).Any(x=>x.AccessibleName=="提醒位置"||x.Text=="提醒位置"),"manual corner selector removed in actual settings");Check(All(p).Any(x=>x.AccessibleName=="提醒停留秒数")&&All(p).Any(x=>x.AccessibleName=="提醒音量"),"other notice controls retained");p.Hide();}
 Console.WriteLine("PASS TOTAL "+n);return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
 }
}
