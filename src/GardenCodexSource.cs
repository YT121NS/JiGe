using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
namespace JiGe { internal static class GardenCodexSource {
 static Bitmap bow;static string archive;
 static Graphics g;
 internal static bool Allocated {get{return bow!=null;}}
 internal static void Release(){if(bow!=null){bow.Dispose();bow=null;}archive=null;g=null;}
 internal static readonly float[] Length={0,2.72f,3.76f,3.24f,5.32f,0,3.84f,4.28f,3.08f};
 static float S(float t){return (float)Math.Sin(t);}
 static float C(float t){return (float)Math.Cos(t);}
 static float K(float t){return Math.Max(0,Math.Min(1,t));}
 static float E(float x){x=K(x);return x*x*(3-2*x);}
 static float R(float t,float a,float b){return E((t-a)/(b-a));}
 static float W(float t,float a,float b,float c,float d){return R(t,a,b)*(1-R(t,c,d));}
 static Color Col(int c,float a=1){return Color.FromArgb((int)(K(a)*255),Color.FromArgb(c));}
 static void Oval(float x,float y,float w,float h,int c,float a=1){
 using(var b=new SolidBrush(Col(c,a)))g.FillEllipse(b,x-w/2,y-h/2,w,h);}
 static void Egg(float x,float y,float w,float h,int a,int b,float alpha=1){
 using(var q=new LinearGradientBrush(new RectangleF(x-w/2-1,y-h/2-1,w+2,h+2),Col(a,alpha),Col(b,alpha),75f))g.FillEllipse(q,x-w/2,y-h/2,w,h);}
 static void Line(float x,float y,float u,float v,int c,float w,float a=1){
 using(var p=new Pen(Col(c,a),w)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,x,y,u,v);}}
 static void Curve(float x,float y,float u,float v,float z,float k,int c,float w,float a=1){
 using(var p=new Pen(Col(c,a),w)){p.StartCap=p.EndCap=LineCap.Round;g.DrawBezier(p,x,y,u,v,u,v,z,k);}}
 static void Star(float x,float y,float r,float a=1,bool pink=false){
 if(a<=.01||r<.2)return;var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(r,r);
 using(var p=new GraphicsPath()){p.AddBezier(0,-1,.16f,-.12f,.16f,-.15f,.88f,0);p.AddBezier(.88f,0,.16f,.15f,.16f,.12f,0,1);p.AddBezier(0,1,-.16f,.12f,-.16f,.15f,-.88f,0);p.AddBezier(-.88f,0,-.16f,-.15f,-.16f,-.12f,0,-1);
 using(var b=new SolidBrush(Col(pink?0xff84ad:0xffca49,a)))g.FillPath(b,p);}
 Oval(0,0,.4f,.4f,0xfffeec,a);g.Restore(st);}
 static void Heart(float x,float y,float size,float angle,float alpha){
 if(alpha<.01||size<.25)return;var s=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(size/20,size/20);
 using(var p=new GraphicsPath()){
 p.AddBezier(0,9,-18,-1,-7,-14,0,-6);p.AddBezier(0,-6,7,-14,18,-1,0,9);
 using(var b=new LinearGradientBrush(new RectangleF(-11,-11,22,22),Col(0xffb4cc,alpha),Col(0xf45187,alpha),70f))g.FillPath(b,p);}
 Oval(-4.7f,-5,3,2,0xfff5fd,alpha*.85f);g.Restore(s);}
 static void Prepare(LocalTheme skin){
 if(bow!=null&&archive==skin.GardenArchive)return;Release();
 bow=new Bitmap(208,168,PixelFormat.Format32bppPArgb);
 // This theme member is byte-identical to the Codex handoff kitty.png (SHA256 4bc52b...).
 using(var bytes=new MemoryStream(skin.GardenData["layer-02-kitty.png"],false))
 using(var raw=Image.FromStream(bytes,true,true))
 using(var d=Graphics.FromImage(bow))using(var p=new GraphicsPath()){
 d.TranslateTransform(-192,-18);p.AddBezier(207,87,213,25,283,10,302,60);p.AddLine(302,60,308,84);p.AddBezier(308,84,320,85,324,87,330,94);p.AddBezier(330,94,382,70,405,128,360,165);p.AddBezier(360,165,337,186,309,171,298,139);p.AddBezier(298,139,286,139,282,132,277,126);p.AddBezier(277,126,246,141,202,129,207,87);d.SetClip(p);d.DrawImageUnscaled(raw,0,0);}
 archive=skin.GardenArchive;
 }
 static void Paw(float x,float y,float tilt,float raised){
 var a=g.Save();g.TranslateTransform(x,y);g.RotateTransform(tilt);
 Oval(0,4,39,29,0x6485b8,.19f*(1-raised));Egg(0,0,38-5*raised,28+10*raised,0xfffcfa,0xe8dfe3);
 Oval(-3,-6,20,9,0xfffefe,.28f);
 if(raised>0){Oval(0,4,14,10,0xffa7ba,raised);for(int j=-1;j<=1;j++)Oval(j*7,-6+Math.Abs(j)*2,4.5f,5,0xffb5c4,raised);}
 g.Restore(a);}
 static void Face(float x,float y,float angle,float blink,float cheek,float dx,float dy,float bounce,float spin,float wink){
 var h=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);
 for(int i=-1;i<=1;i+=2){var e=g.Save();g.TranslateTransform(i*48,-30);g.RotateTransform(i*32);Egg(0,0,42,61,0xfffcfb,0xe3d8db);Egg(0,1,30,44,0xf1e3e3,0xfdf7f6);g.Restore(e);}
 Egg(0,1,141,98,0xfffbfa,0xe7dcdf);
 Egg(0,-2,140,96,0xfffcfb,0xf4eaea);
 for(int i=-1;i<=1;i+=2){
 for(int j=-1;j<=1;j++){float xi=i*(58-2*Math.Abs(j)),yi=16+j*10;Curve(xi,yi,xi+i*9,yi+j*2,xi+i*19,yi+j*4+1,0x663444,3.4f);}
 float ex=i*34+dx,ey=12+dy,b=i==1?Math.Max(blink,wink):blink;
 if(b<.82f){Egg(ex,ey,13.5f,16*(1-b),0x381927,0x643040);Oval(ex-2.6f,ey-3*(1-b),2.5f,2.8f*(1-b),0xffffff,.45f);}
 else Curve(ex-6,ey-1,ex,ey+2,ex+6,ey-1,0x572839,2.35f);
 if(cheek>0)for(int j=0;j<6;j++)Oval(i*44,26,24-2*j,12-j,0xff829c,.12f*cheek);}
 Egg(0,21,15.5f,10.5f,0xffef65,0xf7ad0a);Oval(-2,19,5,2,0xfffaad,.8f);
 var v=g.Save();g.TranslateTransform(49,-39+bounce);g.RotateTransform(spin);g.ScaleTransform(1+.012f*bounce,1-.02f*bounce);
 g.DrawImage(bow,-49,-43,96,77);g.Restore(v);g.Restore(h);}
 static void Flutter(float x,float y,float t,float a,float scale){
 var st=g.Save();g.TranslateTransform(x,y);g.RotateTransform(12*S(5*t));g.ScaleTransform(scale,scale);
 for(int i=-1;i<=1;i+=2){float w=5+7*Math.Abs(S(t*15));Egg(i*w*.57f,-4,w,14,0xffb0bc,0xf376a5,a);Egg(i*w*.48f,5,w*.74f,9,0xd2baff,0xa88bdc,a);Oval(i*w*.6f,-6,3,4,0xfff5d8,a);}
 Egg(0,0,3.7f,11,0xffe178,0xd98d26,a);g.Restore(st);}
 static void Puff(float x,float y,float u){
 float a=R(u,0,.21f);
 Egg(x,y+3,46,16,0xc1ddf9,0x86bfeb,a*.55f);Egg(x-13,y,20,13,0xffffff,0xe1ebff,a);
 Egg(x+13,y,20,13,0xffffff,0xe1ebff,a);Egg(x,y-4,27,20,0xffffff,0xe4edfc,a);}
 static void Rainbow(float u,float t){
 if(u<=0)return;
 int[] colors={0xff88ab,0xffb174,0xffdf74,0x94dcb6,0x88cffb,0xc3acec};
 for(int j=0;j<6;j++)using(var p=new Pen(Col(colors[j],.86f),4.4f)){
 p.StartCap=p.EndCap=LineCap.Round;float l=181+j*3,r=143-j*3;
 float arcSweep=165*u,h=230-8*j,y=12+4*j;
 // GDI+ reports misleading OutOfMemory for a nearly-zero round-capped arc.
 // Below 0.1 degree its line length is subpixel; render its original limiting
 // circular cap rather than throwing, while keeping all visible arc geometry.
 if(arcSweep<.1f){
   float rad=185*3.14159265f/180;
   Oval(l+r+r*C(rad),y+h*.5f+h*.5f*S(rad),4.4f,4.4f,colors[j],.86f);
 }else g.DrawArc(p,l,y,r*2,h,185,arcSweep);}
 for(int i=0;i<5;i++){float z=K(u-i*.036f),k=3.23f+2.88f*z;
 Star(324+137*C(k),127+105*S(k),8-i,1-R(u,.93f,1));}
 Puff(190,118,u);Puff(458,107,R(u,.75f,1));
 float sweep=R(t,1.6f,2.98f);
 for(int i=0;i<8;i++){float k=3.27f+2.82f*sweep-i*.035f;
 Star(324+135*C(k),127+105*S(k),10-i,W(sweep,0,.12f,.85f,1));}
 for(int i=0;i<6;i++){float k=3.44f+.46f*i;Star(324+140*C(k),127+110*S(k),4+3*S(6*t+i),R(u,.8f,1));}
 }

 // User-approved 04 addition: little original-style meadow sprouts bloom in time
 // with the existing rainbow, only inside the original bottom meadow strip.
 static void GrassBlade(float x,float y,float side,float h,float growth,float phase){
   if(growth<=.015f)return;
   var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(growth,growth);
   g.RotateTransform(side*7*S(phase));
   using(var p=new GraphicsPath()){
     p.AddBezier(-.6f,0,-2,-h*.35f,side*4,-h*.82f,side*6,-h);
     p.AddBezier(side*6,-h,side*7,-h*.56f,side*4,-h*.12f,1.4f,0);
     p.CloseFigure();
     using(var brush=new LinearGradientBrush(new RectangleF(-9,-h-1,18,h+2),Col(0xb0db70),Col(0x71aa43),85f))g.FillPath(brush,p);
   }g.Restore(st);
 }
 static void Sprout(float x,float y,float h,float growth,float phase){
   if(growth<=.015f)return;
   GrassBlade(x-4.4f,y,-1,h*.78f,growth,phase+.4f);
   GrassBlade(x+4.8f,y,1,h*.91f,growth,phase-.5f);
   GrassBlade(x,y,.22f,h,growth,phase);
 }
 static void MeadowFlower(float x,float y,float h,float grow,float bloom,int tone,float phase){
   if(grow<=.015f)return;
   var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(grow,grow);
   g.RotateTransform(4*S(phase));
   Curve(0,0,-1,-h*.48f,1,-h,0x75b84e,1.8f);
   var leaf=g.Save();g.TranslateTransform(-1.7f,-h*.35f);g.RotateTransform(-40);Egg(0,0,4.8f,9,0xc4e88c,0x78b94c);g.Restore(leaf);
   leaf=g.Save();g.TranslateTransform(2.1f,-h*.60f);g.RotateTransform(45);Egg(0,0,4.5f,8.5f,0xc5e98b,0x75b34e);g.Restore(leaf);
   if(bloom>.025f){
     var top=g.Save();g.TranslateTransform(1,-h);g.ScaleTransform(bloom*1.20f,bloom*1.20f);
     float petalR=tone==1?4.7f:4.5f;
     for(int i=0;i<5;i++){
       var p=g.Save();g.RotateTransform(i*72-18);g.TranslateTransform(0,-petalR);
       Egg(0,0,8.2f,11,tone==0?0xffeef3:tone==1?0xfffdce:0xfffdf2,tone==0?0xef83a5:tone==1?0xf3c443:0xe8e4e9);
       g.Restore(p);
     }
     Egg(0,0,8,7.5f,0xfff28b,0xefb43b);Oval(-1,-1.3f,2.6f,2,0xfffbd6,.65f);
     g.Restore(top);
   }
   g.Restore(st);
 }
 static void MeadowGrow(float t){
   // Denser, visibly taller meadow growth on the approved existing meadow only.
   // Flower centres and petals stay in the lower scene band (also preserved by compact layout).
   float[] gx={121,158,193,218,256,291,319,378,403,446,478,522,555,589,634,668,704};
   for(int i=0;i<gx.Length;i++){
     float start=.44f+i*.035f;
     float growth=R(t,start,start+.72f)*(1-R(t,3.89f+i*.012f,4.86f+i*.008f));
     Sprout(gx[i],435-(i%3)*2,16+(i%4)*2.6f,growth,t*3+i*.9f);
   }
   float[] fx={143,181,237,272,326,362,418,462,510,563,607,658,689};
   for(int i=0;i<fx.Length;i++){
     float start=.62f+i*.045f;
     float grow=R(t,start,start+.72f)*(1-R(t,3.84f+i*.022f,4.86f));
     float bloom=R(t,start+.31f,start+.91f)*(1-R(t,3.87f+i*.019f,4.54f));
     float y=437+(i%3)*1.3f;
     MeadowFlower(fx[i],y,20+(i%4)*2.1f,grow,bloom,i%3,t*2.5f+i);
   }
 }
 static void Draw(int mode,float t,float lookX,float lookY){
 // Render only the approved character/effects. Live device tiles are painted separately.
 float x=575,y=103,angle=0,blink=0,cheek=0,dx=0,dy=0,bounce=0,spin=0,wink=0,pl=0,pr=0,wave=0,tilt=0,cx=0,cy=0,ca=0,fly=0;
 float f=W(t,.2f,.6f,Length[mode]-.8f,Length[mode]-.18f);
 if(mode==1){
 float d=Math.Max(0,t-.56f);
 bounce=4*W(t,.35f,.55f,.55f,.68f)-10*S(d*13)*(float)Math.Exp(-3*d)*f;
 spin=23*S(d*13)*(float)Math.Exp(-2*d)*f;
 blink=W(t,.34f,.45f,.67f,.8f);angle=-7*W(t,.4f,.85f,1.03f,1.65f);cheek=f*.56f;
 y+=3*blink;ca=W(t,.05f,.35f,.65f,.98f);cx=676-35*ca;cy=34+20*ca+3*blink;
 }
 if(mode==2){
 blink=W(t,.22f,.33f,.45f,.56f);float hide=W(t,.52f,1.08f,1.8f,2.24f),peek=W(t,1.8f,2.24f,2.57f,2.94f);
 y+=111*hide+27*peek-7*W(t,2.77f,2.98f,2.99f,3.29f);x-=27*peek;angle=25*peek;
 dx=-3*peek;pl=6*W(t,1.1f,1.22f,1.25f,1.45f);pr=6*W(t,1.41f,1.55f,1.58f,1.78f);
 wink=W(t,2.94f,3.05f,3.1f,3.23f);cheek=peek;
 ca=W(t,.03f,.29f,.55f,.82f);cx=446+68*ca;cy=55+25*ca;}
 if(mode==3){
 blink=W(t,.42f,.55f,1.13f,1.44f);cheek=W(t,.32f,.71f,1.91f,2.66f);angle=8*S((t-.36f)*4.6f)*cheek;
 y+=4*blink;dx=-3*cheek;dy=-3*cheek;
 ca=W(t,.02f,.34f,.59f,.9f);cx=445+91*ca;cy=82+29*ca;}
 if(mode==4){
 float u=W(t,.38f,1.64f,3.84f,4.88f);
 Rainbow(u,t);MeadowGrow(t);
 float p=R(t,1.29f,2.96f),leave=R(t,3.66f,4.62f);
 cx=188+425*p+106*leave;cy=120-67*p-59*S(3.141593f*p)+9*S(p*18)-26*leave;fly=W(t,1.28f,1.5f,4.04f,4.55f);
 dx=K((cx-410)/185)*6*fly-3*f;dy=-3.6f*f;angle=-6*f+9*p*f;
 blink=W(t,3.03f,3.14f,3.32f,3.48f);cheek=W(t,2.7f,3,3.68f,4.13f);
 bounce=2*blink;}
 if(mode==6){
 ca=W(t,.04f,.44f,2.84f,3.34f);float rub=W(t,.36f,.65f,2.72f,3.2f);
 cx=460+89*ca+27*S((t-.5f)*6.3f)*rub;cy=32+31*ca+5*C(t*12.6f)*rub;
 angle=6*S((t-.59f)*6.3f)*rub;x+=5*S((t-.59f)*6.3f)*rub;y+=rub*(5+2*C(t*12.6f));
 blink=W(t,.42f,.65f,2.78f,3.07f);cheek=rub;
 for(int i=0;i<3;i++){float q=(t-.74f-i*.7f)/.78f;if(q>0&&q<1)Heart(490-11*q,80-32*q,11, -15, S(q*3.141593f));}
 }
 if(mode==7){
 ca=W(t,.04f,.46f,3.38f,3.93f);
 float u=3.65f*(t-.51f),v=u-.33f;
 cx=567-128*C(u);cy=99+54*S(u);dx=-5*C(v)*ca;dy=3.6f*S(v)*ca;angle=-6*C(v)*ca;x+=dx*1.65f;y+=dy;blink=W(t,1.8f,1.87f,1.91f,2.03f);}
 if(mode==8){
 wave=W(t,.35f,.77f,2.09f,2.54f);angle=7*wave;x+=5*wave;
 tilt=wave*(-24+26*S((t-.66f)*12));pl=wave*(37+3*S(12*t));cheek=wave;wink=W(t,.8f,.93f,1.23f,1.42f);}
 // Only genuine mouse coordinates drive the head. Click animation has priority and
 // smoothly neutralises an existing tracked pose in its first, pre-action 160ms.
 float follow=mode==0?1:1-R(t,0,.16f);
 x+=5.5f*lookX*follow;y+=3.6f*lookY*follow;
 angle+=6.5f*lookX*follow;dx+=3.8f*lookX*follow;dy+=3f*lookY*follow;
 var save=g.Save();
 float dip=mode==2?W(t,.47f,.86f,2.64f,2.91f):0;
 using(var mask=new GraphicsPath()){
 mask.AddLine(0,0,816,0);mask.AddLine(816,0,816,140);mask.AddBezier(676,140,619,143+15*(1-dip),538,143+15*(1-dip),453,140);mask.AddLine(453,140,0,140);mask.CloseFigure();g.SetClip(mask);}
 Oval(575,147,120,15,0x6485a8,.13f*(1-dip));Face(x,y,angle,blink,cheek,dx,dy,bounce,spin,wink);g.Restore(save);
 Paw(534-22*wave+tilt*.25f,144-pl,tilt,wave);Paw(614,144-pr,0,0);
 if(mode==1){float a=W(t,.52f,.75f,.93f,1.41f);Star(679,49,10*a,a);Star(575,29,6*a,a,true);}
 if(mode==3){
 float q=R(t,.56f,1.38f);Heart(524-43*q,126-42*q,29*W(t,.53f,.9f,1.32f,1.54f),-14,f);
 for(int i=0;i<6;i++){float v=(t-1.26f-.034f*i)/1.1f;if(v<0||v>1)continue;
 Heart(481+(i-2.5f)*18*v+6*S(6*v+i),84-(40+17*(i%3))*v,10+i%3*3,i*8-24,W(v,0,.23f,.67f,1));}}
 if(mode==4)Flutter(cx,cy,t,fly,1.2f-.41f*W(t,2.76f,3.1f,3.62f,3.92f));
 if(mode==8){Star(473,97,9*wave,wave);Star(462,78,5*wave,wave,true);}

 }
 internal static void Paint(Graphics dst,LocalTheme skin,int mode,float time,float lookX=0,float lookY=0){
   Prepare(skin);
   var state=dst.Save();g=dst;
   try {
     // Match the original 816x484 proof's cloud landmarks to native 1536x1024 art.
     // This changes presentation coordinates only; original Face/Paw/Draw stays verbatim.
     g.TranslateTransform(-140.5f,-23.3f);g.ScaleTransform(2.225f,2.21f);
     g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     Draw(mode,time,lookX,lookY);
   }finally{g.Restore(state);g=null;}
 }
}}