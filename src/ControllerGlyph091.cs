using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace JiGe {
 internal static partial class WidgetArt {
  static GraphicsPath ControllerShape(){
   var p=new GraphicsPath();
   p.StartFigure();p.AddBezier(-14,-7,-12,-12,-6,-11,-3,-9);
   p.AddLine(-3,-9,3,-9);p.AddBezier(3,-9,7,-11,13,-12,14,-7);
   p.AddBezier(14,-7,16,-3,20,11,14,12);p.AddBezier(14,12,10,12,8,6,5,6);
   p.AddLine(5,6,-5,6);p.AddBezier(-5,6,-8,6,-10,12,-14,12);
   p.AddBezier(-14,12,-20,11,-16,-3,-14,-7);p.CloseFigure();return p;
  }
  internal static void DrawControllerOutline(Graphics g,PointF at,float scale,Color ink,float stroke,float innerStroke=0){
   var state=g.Save();g.TranslateTransform(at.X,at.Y);g.ScaleTransform(scale,scale);
   using(var shape=ControllerShape())using(var pen=new Pen(ink,stroke){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
   using(var inner=new Pen(ink,innerStroke>0?innerStroke:stroke){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
    g.DrawPath(pen,shape);g.DrawEllipse(inner,-10,-6,4.5f,4.5f);
    g.DrawLine(inner,-7,3,-2,3);g.DrawLine(inner,-4.5f,.5f,-4.5f,5.5f);
    g.DrawEllipse(inner,2,1,4.5f,4.5f);
    foreach(var q in new[]{new PointF(7,-6),new PointF(10,-3),new PointF(7,0),new PointF(4,-3)})g.DrawEllipse(inner,q.X-.55f,q.Y-.55f,1.1f,1.1f);
   }g.Restore(state);
  }
  internal static void DrawMiniControllerGlyph(Graphics g,PointF center,float scale,Color ink,int style,float alpha){
   var state=g.Save();try{g.TranslateTransform(center.X,center.Y);g.ScaleTransform(scale,scale);DrawControllerGlyph(g,Color.FromArgb((int)(255*Math.Max(0,Math.Min(1,alpha))),ink),Color.White,false,style,alpha);}finally{g.Restore(state);}
  }
  // Pixel theme uses the same approved device vector and controls; only its palette and rasterization differ.
  // This is deliberately unrelated to the game-mode button asset/game.png.
  internal static void DrawStarControllerGlyph(Graphics g,Rectangle bounds){
   var state=g.Save();try{
    g.SmoothingMode=SmoothingMode.None;g.PixelOffsetMode=PixelOffsetMode.None;
    float k=Math.Min(bounds.Width/36f,bounds.Height/24f);
    g.TranslateTransform(bounds.Left+bounds.Width/2f,bounds.Top+bounds.Height/2f);g.ScaleTransform(k,k);
    DrawControllerOutline(g,PointF.Empty,1,StarSkin.Pale,2.6f,1.7f);
   }finally{g.Restore(state);}
  }
  static void DrawControllerGlyph(Graphics g,Color white,Color ink,bool outline,int style,float alpha){
   if(style!=0){DrawControllerOutline(g,PointF.Empty,1,outline?Tint(ink,(int)(232*alpha)):white,style==1?1.7f:2.6f);return;}
   using(var shape=ControllerShape()){using(var brush=new SolidBrush(Tint(white,(int)(255*alpha))))g.FillPath(brush,shape);
    if(outline)using(var stroke=new Pen(Tint(ink,(int)(174*alpha)),.9f))g.DrawPath(stroke,shape);
   }
   DockFill(g,ink,-10,-6,5,5,2.5f,alpha);DockFill(g,ink,2,1,5,5,2.5f,alpha);
   DockFill(g,ink,-8,2,6,1.6f,.7f,alpha);DockFill(g,ink,-5.8f,-.2f,1.6f,6,.7f,alpha);
   foreach(var q in new[]{new PointF(7,-6),new PointF(10,-3),new PointF(7,0),new PointF(4,-3)})DockFill(g,ink,q.X-.9f,q.Y-.9f,1.8f,1.8f,.9f,alpha);
  }
 }
}