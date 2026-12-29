using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
namespace JiGe{
 internal static partial class WidgetArt{
  static float NoticeSmooth(float t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
  static Color NoticeAlpha(Color c,float a){return Color.FromArgb(Math.Max(0,Math.Min(255,(int)(c.A*a))),c);}
  // Tangent-continuous fusion of two round lobes during only the brief peel phase.
  static PointF CirclePoint(PointF c,float r,double a){return new PointF(c.X+r*(float)Math.Cos(a),c.Y+r*(float)Math.Sin(a));}
  static PointF Tangent(PointF p,double a,float length){return new PointF(p.X-length*(float)Math.Sin(a),p.Y+length*(float)Math.Cos(a));}
  static float ClampCos(float v){return Math.Max(-1,Math.Min(1,v));}
  static GraphicsPath PeelFusion(PointF a,float ra,PointF b,float rb,float relax){
   var result=new GraphicsPath();float dx=b.X-a.X,dy=b.Y-a.Y,d=(float)Math.Sqrt(dx*dx+dy*dy);
   if(d+rb<=ra+.25f){result.AddEllipse(a.X-ra,a.Y-ra,2*ra,2*ra);return result;}
   if(relax<=.001f){result.AddEllipse(b.X-rb,b.Y-rb,2*rb,2*rb);return result;}
   double th=Math.Atan2(dy,dx),u=0,v=0;
   if(d<ra+rb){u=Math.Acos(ClampCos((ra*ra+d*d-rb*rb)/(2*ra*d)));v=Math.Acos(ClampCos((rb*rb+d*d-ra*ra)/(2*rb*d)));}
   double betaA=Math.Min(1.28,Math.Max(.52*relax,u+.19*relax));
   double betaB=Math.Min(1.49,Math.Max(.64*relax,v+.16*relax));
   double ap=th+betaA,am=th-betaA,bp=th+Math.PI+betaB,bm=th+Math.PI-betaB;
   PointF aP=CirclePoint(a,ra,ap),aM=CirclePoint(a,ra,am),bP=CirclePoint(b,rb,bp),bM=CirclePoint(b,rb,bm);
   float len=(float)Math.Sqrt((aM.X-bP.X)*(aM.X-bP.X)+(aM.Y-bP.Y)*(aM.Y-bP.Y));
   float handle=Math.Min((ra+rb)*.46f,Math.Max(1,len*.52f))*(.55f+.45f*relax);
   const float deg=180f/(float)Math.PI;
   result.StartFigure();
   result.AddArc(a.X-ra,a.Y-ra,2*ra,2*ra,(float)ap*deg,(float)(2*Math.PI-2*betaA)*deg);
   result.AddBezier(aM,Tangent(aM,am,handle),Tangent(bP,bp,-handle),bP);
   result.AddArc(b.X-rb,b.Y-rb,2*rb,2*rb,(float)bp*deg,(float)(2*Math.PI-2*betaB)*deg);
   result.AddBezier(bM,Tangent(bM,bm,handle),Tangent(aP,ap,-handle),aP);
   result.CloseFigure();return result;
  }
  static void PaintPeel(Graphics g,Image backdrop,GraphicsPath path,RectangleF material,float corner,WidgetUiPreferences ui,Color ink,bool dark,float t){
   PaintWidgetShell(g,path,material,corner,backdrop,100,ui,ink,0,0,new PointF(-.5f,-.3f),
     (ui.WidgetTheme==3||ui.WidgetTheme==5)?(float)Math.Sin(Math.PI*t)*.34f:0,PointF.Empty,backdrop==null?SizeF.Empty:new SizeF(backdrop.Width,backdrop.Height));
   if(ui.WidgetTheme==3||ui.WidgetTheme==5||ui.WidgetTheme==2){
    using(var veil=new SolidBrush(ui.WidgetTheme==2?(dark?Color.FromArgb(114,20,33,48):Color.FromArgb(156,250,253,255)):(dark?Color.FromArgb(104,20,29,42):Color.FromArgb(111,252,254,255))))g.FillPath(veil,path);
    using(var rim=new Pen(dark?Color.FromArgb(132,227,241,255):Color.FromArgb(191,255,255,255),.72f))g.DrawPath(rim,path);
   }
  }
  // Existing theme materials are allowed to use temporary clips internally.
  // Final premultiplied alpha is explicitly masked to the actual organic contour;
  // this guarantees their rectangular satin/textural backing can never leak.
  static void PaintMaskedFusion(Graphics g,Image backdrop,GraphicsPath shape,GraphicsPath source,RectangleF material,float corner,WidgetUiPreferences ui,Color ink,bool dark,float t){
   var bounds=Rectangle.Ceiling(shape.GetBounds());bounds.Inflate(3,3);bounds.Intersect(backdrop==null?Rectangle.Ceiling(g.VisibleClipBounds):new Rectangle(0,0,backdrop.Width,backdrop.Height));if(bounds.Width<=0||bounds.Height<=0)return;
   using(var layer=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb))
   using(var mask=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb)){
    using(var pg=Graphics.FromImage(layer)){pg.SmoothingMode=SmoothingMode.AntiAlias;pg.TranslateTransform(-bounds.X,-bounds.Y);PaintPeel(pg,backdrop,shape,material,corner,ui,ink,dark,t);}
    using(var mg=Graphics.FromImage(mask)){
     mg.SmoothingMode=SmoothingMode.AntiAlias;mg.TranslateTransform(-bounds.X,-bounds.Y);
     using(var white=new SolidBrush(Color.White))mg.FillPath(white,shape);
     mg.CompositingMode=CompositingMode.SourceCopy;
     using(var clear=new SolidBrush(Color.Transparent))mg.FillPath(clear,source);
    }
    var rect=new Rectangle(Point.Empty,bounds.Size);
    var ld=layer.LockBits(rect,ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);var md=mask.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
    try{
     var a=new byte[bounds.Width*4];var b=new byte[a.Length];
     for(int y=0;y<bounds.Height;y++){
      IntPtr lp=IntPtr.Add(ld.Scan0,y*ld.Stride),mp=IntPtr.Add(md.Scan0,y*md.Stride);
      Marshal.Copy(lp,a,0,a.Length);Marshal.Copy(mp,b,0,b.Length);
      for(int i=0;i<a.Length;i+=4){int alpha=b[i+3];for(int k=0;k<4;k++)a[i+k]=(byte)((a[i+k]*alpha+127)/255);}
      Marshal.Copy(a,0,lp,a.Length);
     }
    }finally{layer.UnlockBits(ld);mask.UnlockBits(md);}
    g.DrawImageUnscaled(layer,bounds.Location);
   }
  }
  static void NoticeString(Graphics g,string str,float px,FontStyle style,Color ink,RectangleF box,StringAlignment align=StringAlignment.Near){
   using(var f=new Font("Microsoft YaHei UI",px,style,GraphicsUnit.Pixel))using(var b=new SolidBrush(ink))using(var sf=new StringFormat{Alignment=align,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})g.DrawString(str,f,b,box,sf);
  }
  // Derive the emitting location from actual collapsed DockV2 geometry, not
  // from a fabricated common circular marker. Page selection is the production
  // DockV2.Select result and the notified identity is the actual selected slot.
  internal static PointF NoticeModeAnchor(RectangleF rect,WidgetUiPreferences ui,DockV2Device[] selected,string id,out float ra,DockSide side=DockSide.Right){
   int mode=ui.EffectiveDockStyle;var size=rect.Size;int n=Math.Max(1,selected.Length),slot=Array.FindIndex(selected,d=>d.Id==id);
   if(slot<0)slot=0;
   var target=DockV2.Target(mode,slot,n,size,side);PointF a;
   if(mode==0){
    ra=2.15f;float shift=ThemeCatalog.Luxury(ui.WidgetTheme)?10:0;
    a=DockV2.Across(side)?new PointF(rect.Left+rect.Width/2-15+shift,rect.Top+rect.Height/2):new PointF(rect.Left+rect.Width/2,rect.Top+rect.Height/2-15+shift);
   }else if(mode==2){
    ra=4; a=new PointF(rect.Left+target.X,rect.Top+target.Y);
   }else if(mode==1){
    // Selected ring lane, not always top ring. Use the actual shell's half width,
    // so a middle device emits from its left-hand arc while its ring stays intact.
    ra=Math.Max(4,Math.Min(rect.Width,rect.Height)/2-.8f);
    a=new PointF(rect.Left+target.X,rect.Top+target.Y);
   }else if(mode==3){
    ra=Math.Min(20,rect.Height/2-.8f);
    a=new PointF(rect.Left+target.X,rect.Top+target.Y);
   }else{
    var sp=SpecialEdgeCenter(size,side,mode,1);
    if(mode==5){ra=19;a=new PointF(rect.Left+sp.X+(side==DockSide.Left?9:side==DockSide.Right?-9:0),rect.Top+sp.Y+(side==DockSide.Top?6:-6));}
    else if(ui.WidgetTheme==10){ra=7;a=new PointF(rect.Left+sp.X-10,rect.Top+sp.Y-4);}
    else{ra=19.5f;a=new PointF(rect.Left+sp.X,rect.Top+sp.Y);}
   }return a;
  }
  static GraphicsPath NoticeModeSourceMask(RectangleF rect,WidgetUiPreferences ui,float ra,DockSide side){
   int mode=ui.EffectiveDockStyle;
   if(mode==4||mode==5){
    var p=SpecialEdgeCenter(rect.Size,side,mode,1);p=new PointF(p.X+rect.X,p.Y+rect.Y);
    if(mode==5)return Rounded(p.X-28,p.Y-27,70,54,19);
    var result=new GraphicsPath();
    if(ui.WidgetTheme==12)result.AddEllipse(p.X-19.5f,p.Y-19.5f,39,39);
    else{var points=new PointF[8];for(int i=0;i<8;i++){double a=(i+.5)*Math.PI/4;points[i]=new PointF(p.X+26*.78f*(float)Math.Cos(a),p.Y+18*.78f*(float)Math.Sin(a));}result.AddPolygon(points);}
    return result;
   }
   var d=new RectangleF(rect.X+.8f,rect.Y+.8f,rect.Width-1.6f,rect.Height-1.6f);
   return ThemeOutline(d,FrameRadius(d,Math.Min(rect.Width,rect.Height)/2),ui.WidgetTheme);
  }
  static void DrawStarNotice(Graphics g,RectangleF final,RectangleF dockRect,float t,string kind,string name,int pct,int severity,DockSide side){
   var r=Rectangle.Round(final);if(r.Width<20||r.Height<20)return;
   using(var card=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppArgb)){
    using(var cg=Graphics.FromImage(card)){
      cg.Clear(Color.Transparent);cg.SmoothingMode=SmoothingMode.None;
      StarSkin.Box(cg,new Rectangle(1,1,r.Width-2,r.Height-2),Color.FromArgb(216,StarSkin.Bg),StarSkin.Border,4);
      StarSkin.Glyph(cg,kind=="keyboard"?1:kind=="audio"?2:0,15,30,3,StarSkin.Pale);
      StarSkin.T(cg,severity==3?"电量紧急":severity==2?"电量警告":"低电量提醒",StarSkin.Dim,new Rectangle(62,6,r.Width-70,21),12);
      StarSkin.T(cg,name,StarSkin.Pale,new Rectangle(62,28,Math.Max(10,r.Width-158),23),16,true);
      StarSkin.T(cg,severity==3?"请立即充电":"建议充电",StarSkin.Dim,new Rectangle(62,53,Math.Max(10,r.Width-158),24),12);
      StarSkin.Digits(cg,pct+"%",new Rectangle(r.Width-93,27,79,34),3,severity==3?StarSkin.Pink:StarSkin.Cyan);
      StarSkin.PixStar(cg,r.Width-14,11,1);
    }
    var save=g.Save();g.SmoothingMode=SmoothingMode.None;g.InterpolationMode=InterpolationMode.NearestNeighbor;
    int step=6;float q=NoticeSmooth(t);var origin=new PointF(dockRect.Left+r.Width/2, dockRect.Top+dockRect.Height/2);
    if(t>=.999f)g.DrawImageUnscaled(card,r.Location);
    else for(int y=0;y<r.Height;y+=step)for(int x=0;x<r.Width;x+=step){
      int bw=Math.Min(step,r.Width-x),bh=Math.Min(step,r.Height-y);float lane=side==DockSide.Left?x/(float)r.Width:side==DockSide.Top?y/(float)r.Height:side==DockSide.Bottom?(r.Height-y)/(float)r.Height:(r.Width-x)/(float)r.Width;float age=q*1.25f-lane*.82f-(y/step%4)*.017f;
      if(age>.095f)g.DrawImage(card,new Rectangle(r.X+x,r.Y+y,bw,bh),new Rectangle(x,y,bw,bh),GraphicsUnit.Pixel);
      else if(age>=0&&card.GetPixel(Math.Min(r.Width-1,x+bw/2),Math.Min(r.Height-1,y+bh/2)).A>0){int z=age<.035f?2:4;StarSkin.F(g,(x/step+y/step)%2==0?StarSkin.Cyan:StarSkin.Pink,r.X+x,r.Y+y,Math.Min(z,bw),Math.Min(z,bh));}
    }g.Restore(save);
   }
  }
  internal static void DrawNoticeModeB(Graphics g,Image backdrop,RectangleF final,RectangleF dockRect,DockV2Device[] selected,string id,float t,WidgetUiPreferences ui,bool dark,string kind,string name,int pct,int severity,Bitmap gardenCard=null,DockSide side=DockSide.Right){
   if(t<=0)return;t=Math.Min(1,t);
   if(GardenLowBatterySkin.Applies(ui)){
    if(gardenCard!=null)GardenLowBatterySkin.Draw(g,gardenCard,final,t);else using(var transient=GardenLowBatterySkin.Card(ui,kind,name,pct,severity))GardenLowBatterySkin.Draw(g,transient,final,t);return;
   }
   if(ui.WidgetTheme==13){DrawStarNotice(g,final,dockRect,t,kind,name,pct,severity,side);return;}
   var ink=ThemeCatalog.Foreground(ui,dark?Color.White:Color.FromArgb(29,47,65));
   // The original dock cap is the source of the new round lobe. Its own texture
   // and glyph continue to be painted independently, unchanged, over the join.
   float ra;var origin=NoticeModeAnchor(dockRect,ui,selected,id,out ra,side);
   float detach=.40f,angle=(float)Math.Atan2(final.Top+final.Height/2-origin.Y,final.Left+final.Width/2-origin.X);
   float birth=NoticeSmooth(t/.30f),rb=DockV2.Mix(Math.Max(.65f,Math.Min(3.2f,ra*.65f)),21.5f,birth);
   float endDistance=Math.Min(ra+41,(float)Math.Sqrt(Math.Pow(final.Left+final.Width/2-origin.X,2)+Math.Pow(final.Top+final.Height/2-origin.Y,2)));float distance=DockV2.Mix(ra*.52f,endDistance,NoticeSmooth(t/detach));
   var endBubble=CirclePoint(origin,endDistance,angle);
   var bubble=t<detach?CirclePoint(origin,distance,angle):endBubble;
   float spread=NoticeSmooth((t-detach)/(.96f-detach));
   float width=DockV2.Mix(rb*2,final.Width,spread),height=DockV2.Mix(rb*2,final.Height,spread);
   float center=DockV2.Mix(bubble.Y,final.Top+final.Height/2,spread);
   float cx0=DockV2.Mix(bubble.X,final.Left+final.Width/2,spread);
   RectangleF box=new RectangleF(cx0-width/2,center-height/2,width,height);
   if(t>=.96f){box=final;center=final.Top+final.Height/2;}
   float grow=spread,corner=Math.Min(Math.Min(box.Width,box.Height)/2,DockV2.Mix(Math.Min(box.Width,box.Height)/2,Math.Max(2,ThemeCatalog.CornerRadius(ui)),spread));
   if(t<detach){
    float relax=1-NoticeSmooth((t-.27f)/.13f);
    if(distance+rb<=ra+.30f)return;
    using(var fused=PeelFusion(origin,ra,bubble,rb,relax)){
     using(var actual=NoticeModeSourceMask(dockRect,ui,ra,side))
       PaintMaskedFusion(g,backdrop,fused,actual,fused.GetBounds(),Math.Min(ra,rb),ui,ink,dark,t);
    }return;
   }
   using(var path=Rounded(box.X,box.Y,box.Width,box.Height,corner)){
    var material=box;
    var clip=g.Save();g.SetClip(path,CombineMode.Intersect);
    PaintPeel(g,backdrop,path,material,corner,ui,ink,dark,t);
    float a=NoticeSmooth((t-.55f)/.39f);float ia=NoticeSmooth((t-.41f)/.28f);
    if(ia>0){
     float slide=14*(1-a);
     float cx=DockV2.Mix(box.Left+box.Width/2,box.Left+37,NoticeSmooth((grow-.12f)/.60f)),cy=center+1+(ThemeCatalog.Luxury(ui.WidgetTheme)?9*a:0);
     Color severityInk=severity==3?(dark?Color.FromArgb(255,145,152):Color.FromArgb(164,35,55)):severity==2?(dark?Color.FromArgb(255,180,112):Color.FromArgb(162,65,20)):(dark?Color.FromArgb(255,204,111):Color.FromArgb(154,93,10));
     if(ThemeCatalog.Luxury(ui.WidgetTheme)||ui.WidgetTheme==6||ui.WidgetTheme==7||ui.WidgetTheme==8||ui.WidgetTheme==9||ui.WidgetTheme==11)severityInk=ThemeCatalog.DeviceAccent(ui,0,kind);
     if(ui.WidgetTheme==0||ui.WidgetTheme==1)severityInk=Color.FromArgb(255,203,105);
     float rr=Math.Min(21,box.Height*.30f);var ring=new RectangleF(cx-rr,cy-rr,rr*2,rr*2);
     DrawThemeRing(g,ring,pct/100f,ia,ui,ink,severityInk,false,false,width:2.7f);
     DrawDeviceGlyph(g,kind,null,new PointF(cx,cy),ThemeCatalog.Luxury(ui.WidgetTheme)?.94f*rr/36f:Math.Min(1.04f,rr/20f),ia,ui,NoticeAlpha(ink,ia),ThemeCatalog.Adaptive(ui.WidgetTheme));
     if(a>0&&ThemeCatalog.Luxury(ui.WidgetTheme)){
      if(ui.WidgetTheme==10)DrawGem(g,cx,final.Top+13,8.2f,5.8f,0,0,a);
      else DrawSuit(g,0,cx,final.Top+13,11f,NoticeAlpha(ThemeCatalog.C(0xf2d98d),a));
     }
     float tx=final.Left+69+slide;
     var sub=NoticeAlpha(ink,a*.77f);
     NoticeString(g,severity==3?"电量紧急":severity==2?"电量警告":"低电量提醒",11,FontStyle.Regular,sub,new RectangleF(tx,final.Top+8,190,20));
     NoticeString(g,name,16,FontStyle.Bold,NoticeAlpha(ink,a),new RectangleF(tx,final.Top+28,final.Right-tx-100,24));
     NoticeString(g,severity==3?"请立即充电":severity==2?"请尽快充电":"建议充电",11,FontStyle.Regular,sub,new RectangleF(tx,final.Top+52,190,23));
     NoticeString(g,pct+"%",27,FontStyle.Bold,NoticeAlpha(severityInk,a),new RectangleF(final.Right-108+slide,final.Top+14,95,52),StringAlignment.Far);
    }
    g.Restore(clip);
   }
  }
 }
}
