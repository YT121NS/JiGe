using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
namespace JiGe {
 // Data-only private skin. Never opens a path from a theme or embeds its art.
 internal static class GardenLowBatterySkin {
   internal static bool Applies(WidgetUiPreferences prefs) {
      return prefs!=null&&prefs.LocalSkin!=null&&prefs.LocalSkin.IsGarden&&prefs.LocalSkin.GardenData!=null;
   }
   static readonly Color Ink=Color.FromArgb(85,40,73);
   static readonly Color Muted=Color.FromArgb(106,75,104);
   static GraphicsPath Round(RectangleF bounds,float r) {
      var p=new GraphicsPath();float d=2*r;
      p.AddArc(bounds.X,bounds.Y,d,d,180,90);p.AddArc(bounds.Right-d,bounds.Y,d,d,270,90);
      p.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);p.AddArc(bounds.X,bounds.Bottom-d,d,d,90,90);p.CloseFigure();return p;
   }
   static void Label(Graphics g,string value,float px,FontStyle style,Color c,RectangleF rect,StringAlignment align=StringAlignment.Near){
      using(var f=new Font("Microsoft YaHei UI",px,style,GraphicsUnit.Pixel))
      using(var sf=new StringFormat{Alignment=align,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
      using(var brush=new SolidBrush(c))
        g.DrawString(value,f,brush,rect,sf);
   }
   static void Asset(Graphics g,LocalTheme skin,string key,RectangleF dest){
      byte[] data;
      if(!skin.GardenData.TryGetValue(key,out data))return;
      using(var ms=new MemoryStream(data,false))using(var image=Image.FromStream(ms,true,true)){
       float s=Math.Min(dest.Width/image.Width,dest.Height/image.Height);
       g.DrawImage(image,new RectangleF(dest.X+(dest.Width-image.Width*s)/2,dest.Y+(dest.Height-image.Height*s)/2,image.Width*s,image.Height*s));
      }
   }
   internal static Bitmap Card(WidgetUiPreferences ui,string kind,string name,int pct,int severity){
     var card=new Bitmap(668,172,PixelFormat.Format32bppPArgb);
     try{
       using(var g=Graphics.FromImage(card)){
        g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.ScaleTransform(2,2);
        // Three rounded material layers, in the same ivory, sky-blue and rose family as the existing panel.
        var shadow=new RectangleF(2,4,330,81);
        using(var p=Round(shadow,23))using(var b=new SolidBrush(Color.FromArgb(86,108,148,183)))g.FillPath(b,p);
        var shell=new RectangleF(1,1,332,80);
        using(var p=Round(shell,23))
        using(var b=new LinearGradientBrush(shell,Color.FromArgb(249,255,255),Color.FromArgb(194,224,247),90f))g.FillPath(b,p);
        var middle=new RectangleF(4,3.5f,326,74);
        using(var p=Round(middle,21))using(var b=new LinearGradientBrush(middle,Color.FromArgb(239,251,255),Color.FromArgb(226,238,251),95f))g.FillPath(b,p);
        var front=new RectangleF(7,6,320,68);
        using(var p=Round(front,18))using(var b=new LinearGradientBrush(front,Color.FromArgb(255,255,253),Color.FromArgb(239,248,255),85f))
        using(var line=new Pen(Color.FromArgb(240,255,255,255),1)) {g.FillPath(b,p);g.DrawPath(line,p);}
        var warn=severity==3?Color.FromArgb(186,44,70):severity==2?Color.FromArgb(204,73,92):Color.FromArgb(211,58,115);
        // Canonical native device glyph, using the exact same visual as Mini. Percent and severity are live arguments.
        var center=new PointF(35,40);
        using(var b=new SolidBrush(Color.White))g.FillEllipse(b,12,17,46,46);
        using(var rail=new Pen(Color.FromArgb(230,223,236),3.2f))g.DrawEllipse(rail,14,19,42,42);
        if(pct>0)using(var pen=new Pen(warn,3.2f)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,14,19,42,42,-90,Math.Min(100,pct)*3.6f);}
        WidgetArt.GardenMiniGlyph(g,kind,center,.92f,Ink);
        Label(g,severity==3?"电量紧急":severity==2?"电量警告":"低电量提醒",11,FontStyle.Bold,warn,new RectangleF(66,10,178,14));
        Label(g,name,15,FontStyle.Bold,Ink,new RectangleF(66,25,178,23));
        Label(g,severity==3?"请立即充电":severity==2?"请尽快充电":"建议充电",11,FontStyle.Regular,Muted,new RectangleF(66,49,178,17));
        Asset(g,ui.LocalSkin,"layer-04-small-cloud.png",new RectangleF(260,11,58,37));
        Asset(g,ui.LocalSkin,"garden-character.png",new RectangleF(277,6,35,36));
        Label(g,pct+"%",23,FontStyle.Bold,warn,new RectangleF(239,41,78,29),StringAlignment.Far);
       }
       return card;
     }catch{card.Dispose();throw;}
   }
   internal static void Draw(Graphics g,Bitmap card,RectangleF target,float t){
      if(t<=0)return;
      float q=Math.Max(0,Math.Min(1,t));q=q*q*(3-2*q);
      // The card unfolds within its real bounds; never repaint the already-visible Kitty dock art.
      float w=target.Width*(.85f+.15f*q),h=target.Height*(.92f+.08f*q);
      var box=new RectangleF(target.Right-w,target.Y+(target.Height-h)/2,w,h);
      if(q>=.999f)g.DrawImage(card,target);
      else DedicatedPanelArt.ImageAlpha(g,card,box,new RectangleF(0,0,card.Width,card.Height),q);
   }
 }
}
