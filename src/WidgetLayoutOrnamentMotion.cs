using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
namespace JiGe {
 internal enum LayoutOrnamentKind { Gem,Suit0,Suit1,Suit2,Suit3,Porcelain,Sun,Line }
 internal sealed class LayoutOrnament {
  internal LayoutOrnamentKind Kind; internal float X,Y,Size,EndY,Alpha=1;
  internal LayoutOrnament Clone(){return (LayoutOrnament)MemberwiseClone();}
 }
 internal sealed class LayoutOrnamentTween {
  internal readonly LayoutOrnament[] Start,End;
  internal readonly int Theme;
  readonly int[] match;
  internal LayoutOrnamentTween(int theme,LayoutOrnament[] start,LayoutOrnament[] end){
   Theme=theme;Start=start;End=end;match=Enumerable.Repeat(-1,start.Length).ToArray();
   var used=new bool[end.Length];
   // Global nearest matching by primitive kind. Existing separators follow
   // actual remaining rings. New/retired ones fade rather than switch lanes.
   while(true){int a=-1,b=-1;float best=float.MaxValue;
    for(int i=0;i<start.Length;i++)if(match[i]<0&&start[i].Alpha>.001f)
     for(int j=0;j<end.Length;j++)if(!used[j]&&start[i].Kind==end[j].Kind){
      float dx=start[i].X-end[j].X,dy=start[i].Y-end[j].Y,dist=dx*dx+dy*dy;
      if(dist<best){a=i;b=j;best=dist;}
     }
    if(a<0)break;match[a]=b;used[b]=true;
   }
  }
  internal LayoutOrnament[] Frame(float ease){
   ease=DockV2.Clamp(ease);if(ease>=1)return End.Select(n=>n.Clone()).ToArray();
   var result=new List<LayoutOrnament>();var used=new bool[End.Length];
   for(int i=0;i<Start.Length;i++){
    var a=Start[i];int j=match[i];
    if(j>=0){used[j]=true;var b=End[j];var n=a.Clone();n.X=DockV2.Mix(a.X,b.X,ease);n.Y=DockV2.Mix(a.Y,b.Y,ease);n.EndY=DockV2.Mix(a.EndY,b.EndY,ease);n.Size=DockV2.Mix(a.Size,b.Size,ease);n.Alpha=DockV2.Mix(a.Alpha,b.Alpha,ease);result.Add(n);}
    else{var n=a.Clone();n.Alpha*=1-DockV2.Smooth(ease/.64f);if(n.Alpha>.0001f)result.Add(n);}
   }
   for(int j=0;j<End.Length;j++)if(!used[j]){var n=End[j].Clone();n.Alpha*=DockV2.Smooth((ease-.12f)/.88f);if(n.Alpha>.0001f)result.Add(n);}
   return result.ToArray();
  }
 }
 internal static partial class WidgetArt {
  internal static LayoutOrnament[] LayoutOrnaments(RectangleF surface,WidgetUiPreferences ui,IEnumerable<PointF> origins){
   var pts=origins.ToArray();var result=new List<LayoutOrnament>();
   Action<LayoutOrnamentKind,float,float,float> add=(kind,x,y,size)=>result.Add(new LayoutOrnament{Kind=kind,X=x,Y=y,Size=size});
   if(pts.Length==1&&ThemeCatalog.Luxury(ui.WidgetTheme)){
    add(ui.WidgetTheme==10?LayoutOrnamentKind.Gem:LayoutOrnamentKind.Suit0,pts[0].X,surface.Top+21,ui.WidgetTheme==10?.8f:11.8f);return result.ToArray();
   }
   var slots=ThemeOrnaments.Slots(surface,pts,ui.WidgetTheme,ui.ShowPercent);
   if(slots.Length==0)return result.ToArray();
   if(ui.WidgetTheme==9){float top=slots.Min(s=>s.Y);float x=slots.Where(s=>Math.Abs(s.Y-top)<6).OrderBy(s=>Math.Abs(s.X-(surface.Left+surface.Width/2))).First().X;add(LayoutOrnamentKind.Sun,x,surface.Top+12,1);}
   bool vertical=ThemeCatalog.Luxury(ui.WidgetTheme)&&pts.Length>1&&pts.All(p=>Math.Abs(p.X-pts[0].X)<1)&&pts.Any(p=>Math.Abs(p.Y-pts[0].Y)>20);
   foreach(var slot in slots){
    float x=slot.X,y=slot.Y;
    if(vertical){if(ui.WidgetTheme==10)add(LayoutOrnamentKind.Gem,x,y,.8f);else for(int j=0;j<4;j++)add((LayoutOrnamentKind)((int)LayoutOrnamentKind.Suit0+j),x+(j-1.5f)*18,y,10.5f);continue;}
    bool room=ThemeOrnaments.FitsLane(surface,pts,slot);
    if(!room&&ui.WidgetTheme!=4){float yy=Math.Max(surface.Top+8,y+20);if(ui.WidgetTheme==10)add(LayoutOrnamentKind.Gem,x,yy,.48f);else if(ui.WidgetTheme==9)add(LayoutOrnamentKind.Porcelain,x,yy,.44f);else for(int j=0;j<4;j++)add((LayoutOrnamentKind)((int)LayoutOrnamentKind.Suit0+j),x+(j-1.5f)*8,yy,6);continue;}
    if(ui.WidgetTheme==10)add(LayoutOrnamentKind.Gem,x,y+25,1);
    else if(ui.WidgetTheme==12)for(int j=0;j<4;j++)add((LayoutOrnamentKind)((int)LayoutOrnamentKind.Suit0+j),x,y+31+j*21,10.5f);
    else if(ui.WidgetTheme==9)add(LayoutOrnamentKind.Porcelain,x,y+24,1);
    else if(ui.WidgetTheme==4)result.Add(new LayoutOrnament{Kind=LayoutOrnamentKind.Line,X=x,Y=y+23,EndY=Math.Min(surface.Bottom-12,y+119)});
   }return result.ToArray();
  }
  static void DrawLayoutMotionOrnaments(Graphics g,GraphicsPath outline,RectangleF surface,LayoutOrnament[] nodes,WidgetTile[] tiles,float tx,float ty){
   var state=g.Save();g.SetClip(outline,CombineMode.Intersect);
   foreach(var n in nodes){float a=DockV2.Clamp(n.Alpha);if(a<=.0001f)continue;
    if(n.Kind==LayoutOrnamentKind.Gem)DrawLuxuryGemMotif(g,n.X,n.Y,n.Size,tx,ty,a);
    else if(n.Kind>=LayoutOrnamentKind.Suit0&&n.Kind<=LayoutOrnamentKind.Suit3){int j=(int)n.Kind-(int)LayoutOrnamentKind.Suit0;DrawSuit(g,j,n.X,n.Y,n.Size,Tint(TC(j%2==0?0xf2d98d:0xedaf90),(int)(255*a)));}
    else if(n.Kind==LayoutOrnamentKind.Porcelain)DrawPorcelainMotif(g,n.X,n.Y,n.Size,a);
    else if(n.Kind==LayoutOrnamentKind.Sun)DrawPorcelainSunOnWater(g,surface,new[]{new PointF(n.X,0)},tiles.Where(t=>t.Alpha>.001f).Select(t=>new PointF(t.X,t.Y)).ToArray(),a);
    else if(n.Kind==LayoutOrnamentKind.Line)using(var pen=new Pen(Color.FromArgb((int)(35*a),27,59,92),.7f))g.DrawLine(pen,n.X,n.Y,n.X,n.EndY);
   }
   g.Restore(state);
  }
 }
}
