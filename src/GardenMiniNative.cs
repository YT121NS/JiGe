using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
namespace JiGe {
 internal sealed partial class QuickCenter {
   LocalTheme gardenSkin;
   bool GardenMini {get{return dedicated&&gardenSkin!=null&&gardenSkin.IsGarden;}}
   internal static readonly Color GardenInk=Color.FromArgb(85,40,73),GardenPink=Color.FromArgb(232,58,130);
   Bitmap GardenMaterial(){
     var result=new Bitmap(Math.Max(1,Width),Math.Max(1,Height),PixelFormat.Format32bppPArgb);
     {
       var files=gardenSkin.GardenData;
       string type=context.Audio?"audio":context.Mouse?"mouse":context.Controller?"controller":"keyboard";
       using(var s=new MemoryStream(files["garden-"+type+".png"],false))
       using(var im=Image.FromStream(s,true,true))
       using(var g=Graphics.FromImage(result)){
         g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.SmoothingMode=SmoothingMode.AntiAlias;
         g.Clear(Color.FromArgb(212,234,250));g.DrawImage(im,new Rectangle(0,0,Width,Height));
         float k=Width/342f;
         using(var layer=new MemoryStream(files["layer-03-rainbow.png"],false))
         using(var rainbow=Image.FromStream(layer,true,true))g.DrawImage(rainbow,new RectangleF(87*k,9*k,48*k,22*k));
         using(var layer=new MemoryStream(files["garden-character.png"],false))
         using(var kitty=Image.FromStream(layer,true,true))g.DrawImage(kitty,new RectangleF(173*k,4*k,42*k,36*k));
         GardenBow(g,new PointF(242*k,22*k),.69f*k,0,1f);
       }
     } return result;
   }
   static void GardenBow(Graphics g,PointF at,float scale,float angle,float alpha){
      var st=g.Save();g.TranslateTransform(at.X,at.Y);g.RotateTransform(angle);g.ScaleTransform(scale,scale);
      using(var p=new GraphicsPath()){
        p.AddBezier(0,0,-16,-11,-18,10,0,3);p.AddBezier(0,3,18,10,16,-11,0,0);p.CloseFigure();
        using(var b=new LinearGradientBrush(new RectangleF(-18,-8,36,16),Color.FromArgb((int)(255*alpha),255,173,200),Color.FromArgb((int)(255*alpha),239,88,145),90))g.FillPath(b,p);
      }using(var b=new SolidBrush(Color.FromArgb((int)(255*alpha),245,115,161)))g.FillEllipse(b,-3,-4,6,8);
      g.Restore(st);
   }
   static void GardenAction(Graphics g,Rectangle b,string text,Font font,float hover,bool down,bool enabled,float toggle,float utility,float time,float lift){
     float w=b.Width,h=b.Height,s=Math.Max(.4f,w/80f);bool isToggle=AppleMiniDesign.IsToggle(text);
     var fg=enabled?GardenInk:Color.FromArgb(155,143,160);
     Color card=down?Color.FromArgb(224,239,246):hover>.1f?Color.FromArgb(240,249,253):Color.FromArgb(248,252,255);
     using(var path=RoundOutline(new RectangleF(1,1,w-2,h-2),Math.Min(23,h*.45f)))
     using(var fill=new SolidBrush(card))using(var pen=new Pen(Color.FromArgb(235,Color.White),1.1f)){
         g.FillPath(fill,path);g.DrawPath(pen,path);
     }
     if(isToggle){
        float k=w/165f;float sw=47*k,sh=24*k,x=8*k,y=(h-sh)/2;
        using(var path=RoundOutline(new RectangleF(x,y,sw,sh),sh))using(var brush=new SolidBrush(toggle>.5f?Color.FromArgb(244,131,178):Color.FromArgb(204,222,231)))g.FillPath(brush,path);
        float dia=20*k,cx=x+2*k+(sw-dia-4*k)*toggle;using(var b1=new SolidBrush(Color.White))g.FillEllipse(b1,cx,y+2*k,dia,dia);
        AppleMiniDesign.ActionGlyph(g,text,new RectangleF(cx+5*k,y+7*k,10*k,10*k),GardenInk);
        string title=text.Contains("游戏")?"游戏模式":"免打扰";using(var f=new Font("Microsoft YaHei UI",Math.Max(8,9.4f*k),FontStyle.Bold))
        TextRenderer.DrawText(g,title,f,new Rectangle((int)(65*k),3,(int)(w-68*k),(int)(h*.52f)),fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
        using(var f=new Font("Microsoft YaHei UI",Math.Max(7,8*k)))
        TextRenderer.DrawText(g,toggle>.5f?"已开启":"已关闭",f,new Rectangle((int)(65*k),(int)(h*.52f),(int)(w-68*k),(int)(h*.43f)),Color.FromArgb(119,106,132),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
        GardenBow(g,new PointF(w-14*k,9*k-lift*2*k),.40f*k*(1+lift*.14f),lift*25f,1);
     }else{
        float d=Math.Min(w*.29f,h*.35f);var icon=new RectangleF((w-d)/2,9*s,d,d);
        if(text.Contains("刷新")&&time>0&&time<1){var st=g.Save();g.TranslateTransform(icon.X+icon.Width/2,icon.Y+icon.Height/2);g.RotateTransform(time*360);AppleMiniDesign.ActionGlyph(g,text,new RectangleF(-d/2,-d/2,d,d),fg);g.Restore(st);}
        else AppleMiniDesign.ActionGlyph(g,text,icon,fg);
        using(var f=new Font("Microsoft YaHei UI",Math.Max(7,Math.Min(10,9*s))))
        TextRenderer.DrawText(g,text,f,new Rectangle(1,(int)(h*.51f),(int)w-2,(int)(h*.46f)),fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
     }
   }
   static void PaintGardenRing(Graphics g,QuickDeviceContext c,PointF center,float radius){
      float sw=radius*.17f;using(var pen=new Pen(Color.FromArgb(222,234,241),sw))g.DrawEllipse(pen,center.X-radius,center.Y-radius,radius*2,radius*2);
      int n;bool known=c.HasDisplayPercent&&Int32.TryParse(c.Level.TrimEnd('%'),out n);n=known?int.Parse(c.Level.TrimEnd('%')):0;
      bool warning=known&&c.WarningColors&&!c.Cached&&n<=20&&c.Charge!="充电中";
      if(known&&n>0){using(var pen=new Pen(c.Cached?Color.FromArgb(154,154,168):warning?Color.FromArgb(213,77,91):GardenPink,sw)){pen.StartCap=pen.EndCap=LineCap.Round;if(n>=100)g.DrawEllipse(pen,center.X-radius,center.Y-radius,radius*2,radius*2);else g.DrawArc(pen,center.X-radius,center.Y-radius,radius*2,radius*2,-90,n*3.6f);}}
      var type=c.Audio?"audio":c.Mouse?"mouse":c.Controller?"controller":"keyboard";
      WidgetArt.GardenMiniGlyph(g,type,center,radius/40f,GardenInk);
   }
 }
 internal static partial class WidgetArt{
    internal static void GardenMiniGlyph(Graphics g,string type,PointF center,float scale,Color color){
        var opts=new WidgetUiPreferences{IconStyle=1};DrawDeviceGlyph(g,type,null,center,scale,.99f,opts,color,false);
    }
 }
}