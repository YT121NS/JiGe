using System;using System.IO;using System.Drawing;using System.Drawing.Drawing2D;using System.Drawing.Imaging;using System.Windows.Forms;using System.Diagnostics;using System.Linq;using System.Collections.Generic;using System.Runtime.InteropServices;using System.Security.Cryptography;using System.Reflection;using JiGe;
class GardenDockPacingR7 {
 sealed class HiddenLayer:Form {protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000;return p;}}}
 static double Q(List<double> v,double p){var a=v.OrderBy(x=>x).ToArray();return a[(int)Math.Ceiling((a.Length-1)*p)];}
 static void Digest(Bitmap b,Rectangle rect,SHA256 sha,Stream log){var area=new Rectangle(0,0,rect.Width,rect.Height);var d=b.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);try{var line=new byte[area.Width*4];for(int y=0;y<area.Height;y++){Marshal.Copy(IntPtr.Add(d.Scan0,y*d.Stride),line,0,line.Length);sha.TransformBlock(line,0,line.Length,null,0);}}finally{b.UnlockBits(d);}}
 [STAThread] static void Main(string[] a){
  ApplicationPaths.Smoke=true;Directory.CreateDirectory(ApplicationPaths.DataDirectory);ThemeStore.Install(a[0],(n,o)=>true);string why;var skin=LocalThemes.Read(GardenResources.ThemeId,null,out why);if(skin==null)throw new Exception(why);
  var ui=new WidgetUiPreferences{Motion=2,Scale=80,Opacity=100,IconStyle=0,ShowPercent=true};ui.UseLocal(skin);var layout=new WidgetUiLayout(4,1,false,true,8,ui.LayoutTheme);var tiles=new WidgetTile[4];var page=new DockV2Device[4];string[] kinds={"mouse","keyboard","audio","controller"};string[] levels={"84%","62%","未知","72%"};
  for(int i=0;i<4;i++){var d=new WidgetDevice("test"+i,"模拟");d.Kind=kinds[i];var r=new Reading("test"){Level=levels[i],Online="已响应",Charge="未充电"};var pt=layout.At(i);tiles[i]=new WidgetTile{Device=d,Reading=r,Fill=WidgetArt.Fill(r),Alpha=1,X=pt.X,Y=pt.Y,PowerFrame=WidgetPowerTrack.StaticFrame(r,0)};page[i]=new DockV2Device{Id=d.Id,Kind=d.Kind,Percent=i==2?-1:int.Parse(levels[i].TrimEnd('%')),Audio=i==2,SourceTile=tiles[i]};}
  var openLogical=new SizeF(layout.Width,layout.PanelHeight);var offsets=tiles.Select(t=>new PointF(t.X-openLogical.Width/2,t.Y+60-openLogical.Height/2)).ToArray();
  var all=new List<double>();int over16=0,total=0;
  using(var form=new HiddenLayer())using(var buffer=new DockDib())using(var sha=SHA256.Create()){
   var hwnd=form.Handle;var method=typeof(GardenDockNative).GetMethod("PrepareTransition",BindingFlags.Static|BindingFlags.NonPublic);
   foreach(float zoom in new[]{.8f,1.2f})foreach(var side in new[]{DockSide.Left,DockSide.Right,DockSide.Top,DockSide.Bottom})for(int style=6;style<=8;style++){
    ui.SetEffectiveDockStyle(style);GardenInteractionArt.Release();GardenRuntime.Release();GardenDockNative.Release();
    var closed=DockV2.ClosedSize(style,page.Length,side,ui.LayoutTheme);
    using(var exact=WidgetArt.Render(layout.Width,layout.PanelHeight,zoom,100,tiles,0,"","",ui)){
      if(method!=null)method.Invoke(null,new object[]{ui});
      var normal=new Rectangle(-6000,-6000,exact.Width,exact.Height);
      foreach(bool opening in new[]{false,true}){
       // Production captures the full open source before starting animation.
       if(opening){using(var snap=WidgetArt.Render(layout.Width,layout.PanelHeight,zoom,100,tiles,0,"","",ui)){}if(method!=null)method.Invoke(null,new object[]{ui});}
       var elapsed=new List<double>();
       for(int i=0;i<=30;i++){float phase=i/30f,q=opening?1-DockV2.EaseLive(phase,opening):DockV2.EaseLive(phase,opening);var size=DockV2.TransitSize(openLogical,closed,q,phase,opening,2,style,ui.LayoutTheme,side,page,page,offsets);var frame=new Rectangle(-6000,-6000,Math.Max(1,(int)Math.Round(size.Width*zoom)),Math.Max(1,(int)Math.Round(size.Height*zoom)));frame=DockV2.EndpointFrame(frame,normal,DockV2.EndpointBlend(q));var logical=new SizeF(frame.Width/zoom,frame.Height/zoom);
        try{var sw=Stopwatch.StartNew();var bitmap=buffer.Ensure(Math.Max(exact.Width+16,frame.Width),Math.Max(exact.Height+12,frame.Height));using(var g=Graphics.FromImage(bitmap)){Widget.DrawDockComposition(g,frame,logical,zoom,ui,side,q,page,page,null,1,offsets,DockV2.EndpointBlend(q),normal,exact,null,Color.Empty,0,openLogical,0,1,null,null,null,opening);g.Flush(FlushIntention.Sync);}if(!buffer.Present(hwnd,frame,false,255))throw new Exception("Native hidden presentation failed");sw.Stop();elapsed.Add(sw.Elapsed.TotalMilliseconds);total++;if(sw.Elapsed.TotalMilliseconds>16.7)over16++;
        using(var fs=SHA256.Create()){Digest(bitmap,frame,fs,null);fs.TransformFinalBlock(new byte[0],0,0);Console.WriteLine("FRAME "+style+" "+side+" "+zoom+" "+opening+" "+i+" "+BitConverter.ToString(fs.Hash).Replace("-",""));}}catch(Exception ex){Console.WriteLine("FRAMEFAIL "+style+" "+side+" "+zoom+" "+opening+" "+i+" q="+q+" "+ex); }
       }
       all.AddRange(elapsed);Console.WriteLine("TRANSITION "+style+" "+side+" "+zoom+" "+(opening?"open":"close")+" p95="+Q(elapsed,.95).ToString("F2")+" max="+elapsed.Max().ToString("F2"));
      }
    }
   }
   sha.TransformFinalBlock(new byte[0],0,0);Console.WriteLine("PIXELS per-frame");Console.WriteLine("SUMMARY "+total+" frames p50="+Q(all,.5).ToString("F2")+" p95="+Q(all,.95).ToString("F2")+" max="+all.Max().ToString("F2")+" over16.7="+over16+"; no visible window");GardenInteractionArt.Release();GardenRuntime.Release();GardenDockNative.Release();
  }
 }
}