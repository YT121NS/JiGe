using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
namespace JiGe {
 internal sealed class TutorialSampleReflow {
  readonly WidgetUiPreferences prefs;
  readonly List<WidgetTile> tiles=new List<WidgetTile>(), leaving=new List<WidgetTile>();
  readonly Dictionary<string,WidgetTile> from=new Dictionary<string,WidgetTile>();
  WidgetUiLayout target;float width,height,fw,fh;LayoutOrnamentTween tween;LayoutOrnament[] ornaments;
  internal float Width{get{return width;}} internal bool Moving{get{return tween!=null;}}
  internal TutorialSampleReflow(int theme,bool percent,bool hidden){
   prefs=new WidgetUiPreferences{WidgetTheme=theme,Accent=ThemeCatalog.Accent(theme),ShowPercent=percent,Layout=2,Dense=true};
   target=new WidgetUiLayout(hidden?2:3,2,true,percent,prefs.ItemGap,theme);width=target.Width;height=target.PanelHeight;
   var ids=Ids(hidden);for(int i=0;i<ids.Length;i++){var t=Tile(ids[i]);var at=target.At(i);t.X=at.X;t.Y=at.Y;t.Alpha=1;tiles.Add(t);}
  }
  int[] Ids(bool hidden){return hidden?new[]{0,2}:new[]{0,1,2};}
  WidgetTile Tile(int i){var d=new WidgetDevice("tutorial-sample-"+i,"示例设备"){Kind=new[]{"mouse","keyboard","headset"}[i]};
   var r=new Reading("示例电量"){Level=new[]{"68%","86%","52%"}[i],Online="已响应",Charge="未充电"};
   return new WidgetTile{Device=d,Reading=r,Fill=WidgetArt.Fill(r),GlobalIndex=i};}
  LayoutOrnament[] Ornaments(float w,float h,IEnumerable<PointF> p){return WidgetArt.LayoutOrnaments(new RectangleF(6,4,Math.Max(1,w-12),Math.Max(1,h-16)),prefs,p);}
  internal void Begin(bool hidden){
   var start=ornaments??Ornaments(width,height,tiles.Where(t=>t.Alpha>.0001f).Select(t=>new PointF(t.X,t.Y)));
   fw=width;fh=height;from.Clear();foreach(var tile in leaving.Concat(tiles))from[tile.Device.Id]=tile;
   tiles.Clear();foreach(int id in Ids(hidden))tiles.Add(Tile(id));
   leaving.Clear();foreach(var tile in from.Values.Where(t=>!tiles.Any(n=>n.Device.Id==t.Device.Id)))leaving.Add(new WidgetTile{Device=tile.Device,Reading=tile.Reading,GlobalIndex=tile.GlobalIndex});
   target=new WidgetUiLayout(tiles.Count,2,true,prefs.ShowPercent,prefs.ItemGap,prefs.WidgetTheme);
   tween=new LayoutOrnamentTween(prefs.WidgetTheme,start,Ornaments(target.Width,target.PanelHeight,Enumerable.Range(0,tiles.Count).Select(i=>target.At(i))));
   Seek(0);
  }
  internal void Seek(float t){if(tween==null)return;t=WidgetVisualMotion.Clamp(t);float ease=WidgetVisualMotion.LayoutEase(t);
   ornaments=tween.Frame(ease);width=fw+(target.Width-fw)*ease;height=fh+(target.PanelHeight-fh)*ease;
   WidgetVisualMotion.ApplyLayoutTiles(t,ease,tiles,leaving,from,target,fw,fh,target.Width,target.PanelHeight,width,height,0);
   if(t>=1){leaving.Clear();ornaments=null;tween=null;}
  }
  internal Bitmap Render(int w,int h){
   var stable=new WidgetUiLayout(3,2,true,prefs.ShowPercent,prefs.ItemGap,prefs.WidgetTheme);
   float zoom=Math.Max(.01f,Math.Min(w/stable.Width,h/stable.PanelHeight));
   using(var bg=new Bitmap(28,20)){using(var g=Graphics.FromImage(bg))using(var brush=new LinearGradientBrush(new Rectangle(0,0,28,20),Color.FromArgb(211,233,222),Color.FromArgb(117,157,139),38))g.FillRectangle(brush,0,0,28,20);
    return WidgetArt.Render(width,height,zoom,86,leaving.Concat(tiles),0,"","",prefs,backdrop:ThemeCatalog.SamplesBackdrop(prefs.WidgetTheme)||prefs.BlurStrength>0?bg:null,cacheLuxuryShell:!Moving,motionOrnaments:ornaments);
   }
  }
 }
}
