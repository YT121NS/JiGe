#if JIGE_VISUAL_PREVIEW
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Forms;
namespace JiGe {
 internal sealed partial class Widget {
  internal void ReflowFixture(string root,int theme,int hide,int layout,bool full){
   // Actual WidgetPrefs/OrderedTiles/ChangeLayout, exact production geometry +
   // RenderLayoutSurface; top-level form remains unshown throughout.
   initialized=true;receivedSample=true;userHidden=true;ui.WidgetTheme=theme;ui.Accent=ThemeCatalog.Accent(theme);ui.Layout=layout;ui.PageSize=4;ui.Motion=2;ui.EdgeAutoHide=false;ui.Scale=100;ui.IconStyle=1;layoutPreviewManual=true;
   devices.Clear();controlPreferences=new ControlPreferences();settings.KeyboardFirst=false;
   var now=DateTime.UtcNow;var mouse=new WidgetDevice("fixture-mouse","模拟鼠标"){Kind="mouse"};mouse.Apply(true,new Reading("fixture"){Level="92%",Charge="未充电",Online="已响应"},now);
   var key=new WidgetDevice("fixture-keyboard","模拟键盘"){Kind="keyboard"};key.Apply(true,new Reading("fixture"){Level="67%",Charge="未充电",Online="已响应"},now);
   devices.Add(mouse);devices.Add(key);audioWidget=WidgetDevice.AudioTile(new OutputSnapshot(new[]{new OutputDevice("fixture-audio","模拟耳机",true)},"fixture-audio","fixture-audio"));
   // Exact first state.
   ChangeLayout();ApplyLayoutFrame(1);FinishLayoutFrame();
   Reflow0893Tests.Check(tiles.Count==3&&!Visible,"three production tiles before hide "+theme+"/"+hide);
   var target=hide==0?mouse:hide==1?key:audioWidget;
   var c=new ControlDevice{Id=target.Id,Name=target.Name,Kind=target.Kind};
   var rootCase=Path.Combine(root,"theme"+theme.ToString("00")+"-hide"+hide+"-layout"+layout);
   Directory.CreateDirectory(rootCase);
   using(var bg=Reflow0893Tests.Backdrop(new Size(560,550),theme==4||theme==5||theme==9||theme==11)){
    var stats=new List<string>{"direction,frame,width,height,active,leaving,draw_ms"};
    var initial=RenderLayoutSurface(bg,theme==5?Color.FromArgb(29,47,65):Color.White,null);
    Reflow0893Tests.Save(initial,bg,Path.Combine(rootCase,"before.png"));initial.Dispose();
    foreach(bool hidden in new[]{true,false}){
     if(hide==2)controlPreferences.SetAudioWidgetShown(!hidden);else controlPreferences.SetHidden(c,hidden);
     ChangeLayout(); int count=hidden?2:3;Reflow0893Tests.Check(tiles.Count==count,"actual preference applies "+theme+"/"+hide+"/"+hidden);
     int frames=full?24:18;
     for(int j=0;j<=frames;j++){
      float t=j/(float)frames;ApplyLayoutFrame(t);
      if(t==1){FinishLayoutFrame();Reflow0893Tests.Check(leaving.Count==0&&layoutOrnamentFrame==null,"final no retired ornament/tile");}
      var sw=Stopwatch.StartNew();using(var b=RenderLayoutSurface(bg,theme==5?Color.FromArgb(29,47,65):Color.White,null)){
       sw.Stop();stats.Add(String.Format(System.Globalization.CultureInfo.InvariantCulture,"{0},{1},{2:F2},{3:F2},{4},{5},{6:F2}",hidden?"hide":"show",j,width,height,tiles.Count,leaving.Count,sw.Elapsed.TotalMilliseconds));
       Reflow0893Tests.Save(b,bg,Path.Combine(rootCase,(hidden?"hide":"show")+"-"+j.ToString("000")+".png"));
      }
     }
    }
    System.IO.File.WriteAllLines(Path.Combine(rootCase,"frames.csv"),stats);
   }
   // Actual game guard must defer changing layout and apply on exiting.
   ApplyGameModeState(true);
   if(hide==2)controlPreferences.SetAudioWidgetShown(false);else controlPreferences.SetHidden(c,true);
   ChangeLayout();Reflow0893Tests.Check(gameLayoutPending&&tiles.Count==3&&!Visible,"game hidden layout deferred");
   ApplyGameModeState(false);ApplyLayoutFrame(1);FinishLayoutFrame();Reflow0893Tests.Check(tiles.Count==2&&!gameLayoutPending&&!Visible,"game exit applies latest display preference");
  }
 }
 internal static class Reflow0893Tests {
  internal static void Check(bool ok,string text){if(!ok)throw new Exception(text);}
  internal static Bitmap Backdrop(Size size,bool light){
   var b=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(b)){
    using(var brush=new LinearGradientBrush(new Rectangle(Point.Empty,size),light?Color.FromArgb(230,240,244):Color.FromArgb(22,54,67),light?Color.FromArgb(177,207,220):Color.FromArgb(15,34,52),48))g.FillRectangle(brush,0,0,size.Width,size.Height);
    g.SmoothingMode=SmoothingMode.AntiAlias;for(int i=0;i<9;i++)using(var p=new Pen(light?Color.FromArgb(43,255,255,255):Color.FromArgb(38,120,202,180),18))g.DrawBezier(p,-40,i*55,180,i*55-75,360,i*55+65,size.Width+40,i*55);
   }return b;
  }
  internal static void Save(Bitmap source,Bitmap bg,string path){
   using(var screen=(Bitmap)bg.Clone())using(var g=Graphics.FromImage(screen)){
    // Real component rendered at constant desktop anchor; no redrawing UI.
    g.DrawImageUnscaled(source,(bg.Width-source.Width)/2,(bg.Height-source.Height)/2);screen.Save(path,ImageFormat.Png);
   }
  }
  [STAThread]static int Main(string[] args){try{
   Program.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   string root=args[0];Directory.CreateDirectory(root);bool rep=args.Contains("representative");bool all=args.Contains("all");
   int[] themes=rep?new[]{10,12,4,3,5}:Enumerable.Range(0,13).ToArray();
   foreach(int theme in themes)foreach(int hide in rep?new[]{0,2}:new[]{0,1,2})using(var widget=new Widget()){
    widget.ReflowFixture(root,theme,hide,1,all);Console.WriteLine("PASS production hide/show theme="+theme+" device="+hide+" no window");
   }
   return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
 }
}
#endif
