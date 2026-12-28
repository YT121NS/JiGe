using System;using System.Drawing;using System.Drawing.Drawing2D;using System.Drawing.Imaging;using System.Drawing.Text;using System.Runtime.InteropServices;namespace JiGe{ internal static class GardenRainbowApproved {
 static readonly Color plum=Color.FromArgb(85,40,73);
 static readonly Color pink=Color.FromArgb(242,83,144);
 static readonly Color low=Color.FromArgb(201,55,70);
 static GraphicsPath Round(float x,float y,float w,float h,float r){
  var p=new GraphicsPath();float d=r*2;
  p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
 }
 static void Symbol(Graphics g,int k){
  using(var p=new Pen(plum,2.25f))using(var b=new SolidBrush(plum)){
   p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
   if(k==3){
    using(var pad=new GraphicsPath()){
     pad.AddBezier(-14,6,-12,-14,-10,-7,0,-7);
     pad.AddBezier(0,-7,10,-7,12,-14,14,6);
     pad.AddBezier(14,6,14,12,10,10,6,5);
     pad.AddLine(6,5,-6,5);pad.AddBezier(-6,5,-10,10,-14,12,-14,6);g.DrawPath(p,pad);
    }
    g.DrawLine(p,-8,-1,-4,-1);g.DrawLine(p,-6,-3,-6,1);g.FillEllipse(b,4,-1,2.6f,2.6f);g.FillEllipse(b,7,-4,2.6f,2.6f);
   }else if(k==0){
    using(var m=Round(-8,-12,16,24,8))g.DrawPath(p,m);
    g.DrawLine(p,0,-7,0,-3);
   }else if(k==1){
    using(var h=Round(-13,-8,26,16,3))g.DrawPath(p,h);
    for(int i=0;i<5;i++)g.FillEllipse(b,-10+i*4.5f,-4,2,2);
    g.DrawLine(p,-6,3,6,3);
   }else{
    g.DrawArc(p,-11,-11,22,22,180,180);g.DrawLine(p,-11,0,-11,4);g.DrawLine(p,11,0,11,4);
    foreach(int x in new[]{-12,6})using(var c=Round(x,-1,6,11,2.7f))g.FillPath(b,c);
   }
  }
 }
 static Color C(int hex){return Color.FromArgb(255,(hex>>16)&255,(hex>>8)&255,hex&255);}
 static void Arc(Graphics g,Brush brush,float width,int level,float radius=28){
  if(level<=0)return;
  using(var pen=new Pen(brush,width)){
   pen.StartCap=pen.EndCap=LineCap.Round;
   if(level>=100)g.DrawEllipse(pen,-radius,-radius,radius*2,radius*2);
   else g.DrawArc(pen,-radius,-radius,radius*2,radius*2,-90,level*3.6f);
  }
 }
 static void Dot(Graphics g,float x,float y,float r,Color c){
  using(var brush=new SolidBrush(c))g.FillEllipse(brush,x-r,y-r,2*r,2*r);
 }
 static void Ring(Graphics g,int style,int v,bool warning){
  float width=new[]{5.8f,4.3f,5.2f,5.6f}[style];
  Color light=warning?C(0xff9075):C(0xff9fc5),deep=warning?C(0xe33849):C(0xe83a82);
  using(var white=new SolidBrush(Color.FromArgb(215,255,255,255)))
  using(var fill=new LinearGradientBrush(new PointF(-19,-25),new PointF(20,26),light,deep)){
   if(style==3&&!warning){
    fill.InterpolationColors=new ColorBlend(5){Positions=new float[]{0,.25f,.5f,.72f,1},Colors=new[]{C(0x9287ec),C(0x43c6d2),C(0xffcf63),C(0xff8e81),C(0xf15498)}};
   }
   Arc(g,white,style==0?7.2f:style==1?2.5f:style==3?7.1f:4,100);
   Arc(g,fill,width,v);
   if(style==0){
    using(var gleam=new SolidBrush(Color.FromArgb(116,255,255,255)))Arc(g,gleam,1.2f,v,29.25f);
   }
   if(v<=0||v>=100)return;
   double t=(3.6*v-90)*Math.PI/180;
   float x=(float)Math.Cos(t)*28,y=(float)Math.Sin(t)*28;
   var save=g.Save();g.TranslateTransform(x,y);
   if(style==0){
    Dot(g,0,0,4.2f,Color.White);Dot(g,0,0,3.3f,deep);Dot(g,-.8f,-.9f,1.35f,Color.White);
   }else if(style==1){
    for(int k=0;k<5;k++){
     double a=k*Math.PI*.4-Math.PI/2;
     float dx=(float)Math.Cos(a)*3.35f,dy=(float)Math.Sin(a)*3.35f;
     Dot(g,dx,dy+.5f,2.95f,Color.FromArgb(40,94,59,98));Dot(g,dx,dy,2.8f,Color.White);
    }
    Dot(g,0,0,2.6f,C(0xffb632));Dot(g,-.6f,-.65f,1,C(0xffea8f));
   }else if(style==2){
    using(var h=new GraphicsPath())using(var pen=new Pen(Color.White,1.35f)){pen.LineJoin=LineJoin.Round;
     h.AddBezier(0,5.5f,-12,-2,-4,-9,0,-4);h.AddBezier(0,-4,4,-9,12,-2,0,5.5f);h.CloseFigure();
     using(var b=new SolidBrush(deep))g.FillPath(b,h);g.DrawPath(pen,h);Dot(g,-2.9f,-2.8f,1,Color.FromArgb(210,255,255,255));
    }
   }else{
    using(var path=new GraphicsPath())using(var pen=new Pen(Color.White,1.4f)){
     path.AddBezier(0,-6,1.4f,-1.5f,1.5f,-1.4f,6,0);path.AddBezier(6,0,1.5f,1.4f,1.4f,1.5f,0,6);
     path.AddBezier(0,6,-1.4f,1.5f,-1.5f,1.4f,-6,0);path.AddBezier(-6,0,-1.5f,-1.4f,-1.4f,-1.5f,0,-6);
     using(var b=new SolidBrush(warning?deep:C(0xffba36)))g.FillPath(b,path);g.DrawPath(pen,path);
    }
   }
   g.Restore(save);
  }
 }

 static float Sin(double k){return (float)Math.Sin(k);}
 static float Wave(float t){return .5f-.5f*(float)Math.Cos(t*2*Math.PI);}
 static float Clamp(float t){return Math.Max(0,Math.Min(1,t));}
 static float Ease(float t){t=Clamp(t);return t*t*(3-2*t);}
 static PointF At(float t,int v){double a=(-90+3.6*v*t)*Math.PI/180;return new PointF(28*(float)Math.Cos(a),28*Sin(a));}
 static void Daisy(Graphics g,PointF pos,float scale,float angle,bool peach){
  if(scale<.16f)return;
  var state=g.Save();g.TranslateTransform(pos.X,pos.Y);g.RotateTransform(angle);g.ScaleTransform(scale,scale);
  for(int k=0;k<5;k++){
   g.RotateTransform(72);
   Dot(g,0,-3.35f,2.85f,peach?C(0xffc3d8):Color.White);
  }
  Dot(g,0,0,2.6f,C(0xffb632));Dot(g,-.6f,-.65f,1,C(0xffef9c));
  g.Restore(state);
 }
 static void Petal(Graphics g, float x,float y,float size,float angle,Color c){
  if(size<.06f)return;
  var save=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(size,size);
  using(var b=new SolidBrush(c))using(var path=new GraphicsPath()){
   path.AddBezier(0,3,-7,-4,-1,-5,0,-3);path.AddBezier(0,-3,1,-5,7,-4,0,3);
   g.FillPath(b,path);
  }g.Restore(save);
 }
 static void Spark(Graphics g,float x,float y,float z,Color c){
  if(z<.03)return;
  var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(z,z);
  using(var b=new SolidBrush(c))g.FillPolygon(b,new PointF[]{new PointF(0,-4),new PointF(1,-1),new PointF(3,0),new PointF(1,1),new PointF(0,4),new PointF(-1,1),new PointF(-3,0),new PointF(-1,-1)});
  g.Restore(st);
 }

 static void Charge(Graphics g,int v,float t,int strength){
  if(v<=0||v>=100||strength==0)return;
  var end=At(1,v);
  if(strength==1){
   float light=Wave(t);
   Daisy(g,end,1+.19f*light,7*light,false);
   Spark(g,end.X+8,end.Y-5,.72f*Wave(Clamp((t-.24f)/.56f)),Color.White);
   return;
  }
  bool lively=strength==3;
  int count=Math.Max(1,Math.Min(lively?7:6,(int)Math.Round(v/(lively?10f:13f))));
  for(int i=0;i<count;i++){
   float f=Clamp((t-.035f-i*.512f/count)/.38f);
   float h=Ease(f/.38f)*(1-Ease((f-.54f)/.46f));
   PointF pt=At((.32f+i)*.96f/count,v);
   Petal(g,pt.X,pt.Y,h*.85f,40+i*58,C(0x58b884));
   Daisy(g,pt,(lively?.88f:.75f)*h,42*f,i%2==0);
  }
  float bloom=Wave(Clamp((t-.59f)/.36f));
  Daisy(g,end,1+(lively?.38f:.27f)*bloom,12*bloom,false);
  float dir=(float)((3.6*v-90)*Math.PI/180)+3.14159f;
  for(int i=0;i<count;i++){
   float f=Clamp((t-.60f-i*.025f)/.32f);
   float r=7+f*7,theta=dir+(i-1)*1.14f;
   Spark(g,end.X+r*(float)Math.Cos(theta),end.Y+r*Sin(theta),Wave(f)*(i==1?.8f:.6f),i==1?Color.White:C(0xffce38));
  }
  if(lively)for(int i=0;i<4;i++){
   float f=Clamp((t-.57f-i*.022f)/.36f);
   float theta=dir+(i<2?-1:1)*(1.04f+.24f*(i%2)+.46f*f);
   float r=5+Ease(f)*(12+3*(i%2));
   Petal(g,end.X+r*(float)Math.Cos(theta),end.Y+r*Sin(theta)-3*f,Wave(f)*.96f,110*i+180*f,i%2==0?C(0xff87b3):Color.White);
  }
 }
 static float Mix(float a,float b,float c,float n){return n<=2?a+(b-a)*(n-1):b+(c-b)*(n-2);}
 const double RAD=Math.PI/180;
 static float Q(float x){return x*x;}
 static float S(float a,float b,float v){return Ease((v-a)/(b-a));}
 static float L(float a,float b,float t){return a+(b-a)*t;}
 static int B(float v){return Math.Max(0,Math.Min(255,(int)(v+.5f)));}
 static int RGB(float r,float g,float b){return (B(r)<<16)|(B(g)<<8)|B(b);}
 static int Tint(int a,int b,float u){
  u=Clamp(u);return RGB(L(a>>16,b>>16,u),L((a>>8)&255,(b>>8)&255,u),L(a&255,b&255,u));
 }
 static float Bell(float x,float y){float t=x*x+y*y;return t>6?0:(float)Math.Exp(-t);}
 static float Cos(double a){return (float)Math.Cos(a);}
 static float Gate(float t,float start,float end){return S(start,end,t);}
 static float Spring(float t){if(t<=0)return 0;return t>.65f?1:1-(float)Math.Exp(-10.9*t)*(Cos(12*t)+.90833f*Sin(12*t));}
 static float Tilt(float t){
   return -S(.51f,.96f,t)+S(1.11f,1.55f,t)+.32f*Bell((t-2.11f)/.19f,0)-.87f*S(2.49f,3.14f,t)+.87f*S(3.72f,4.10f,t);
 }
 static float Drop(float t){
   return S(1.62f,2.10f,t)-.668f*S(2.51f,3.17f,t)-.332f*S(3.69f,4.105f,t)
    +.026f*Bell((t-2.08f)/.098f,0)-.017f*Bell((t-3.14f)/.148f,0)+.016f*Bell((t-3.7f)/.09f,0);
 }
 static float Depth(float t){
   return S(1.255f,1.80f,t)-S(4.00f,4.59f,t)-.18f*Bell((t-1.25f)/.10f,0)-.09f*Bell((t-4.56f)/.125f,0);
 }
 struct Pose {
  public float roll,co,si,yaw,pitch,x,y,bowC,bowS,bx,by,blink,lx,rx,ly,ry,drop,depth,scale,behind,blush;
  public Pose(float t){
   float surprise=S(1.1f,1.44f,t)-S(2.65f,3.04f,t);
   float joy=S(2.58f,2.98f,t)-S(4.59f,5.22f,t);
   float lean=-.85f*surprise+.37f*joy-.21f*Bell((t-3.22f)/.23f,0);
   float bounce=Bell((t-1.49f)/.17f,0)+.62f*Bell((t-2.90f)/.22f,0);
   roll=lean*6.4f;co=Cos(roll*RAD);si=Sin(roll*RAD);
   yaw=lean*.09f;pitch=-.031f*surprise-.018f*joy;
   depth=0;drop=0;scale=1;behind=0;
   x=1137+si*55;y=313-103*co+1.3f*lean*lean-5.3f*bounce;
   lx=1038-3.5f*surprise+2*joy;rx=1230-3.2f*joy;
   ly=306-5.4f*bounce+1.5f*surprise;ry=306-3.6f*bounce;
   float lag=Bell((t-1.62f)/.18f,0)-.28f*Bell((t-1.87f)/.21f,0)+.6f*Bell((t-3.03f)/.20f,0);
   double bow=(29+lean*2.4f+6.8f*lag)*RAD;
   bowC=Cos(bow);bowS=Sin(bow);bx=108+70*yaw;by=-72+pitch*52+4*lag;
   blink=S(1.10f,1.23f,t)-S(1.29f,1.43f,t)+S(2.89f,3.09f,t)-S(3.61f,3.88f,t)+S(4.20f,4.34f,t)-S(4.52f,4.68f,t);
   blush=.16f*surprise+.88f*joy;
  }
 }
 static int Cream(float x,float y,float z){
   float a=Clamp(.57f-.35f*x-.58f*y+.12f*z);
   int col=Tint(0xD0CCDB,0xF5EAEA,Clamp(z*1.52f+.13f-.42f*y));
   return Tint(col,0xfffcfa,a*a*.92f);
 }
 static int Ear(int bg,float x,float y,int dir){
    float u=(x*.86f-dir*y*.51f)/53f,v=(x*.51f*dir+y*.86f)/73f;
    float z=1-u*u-v*v;
    if(z<0)return bg;
    float w=(float)Math.Sqrt(z);int c=Cream(u,v,w);
    c=Tint(c,0xe2cfd2,.53f*Bell(u*1.25f,(v-.12f)*1.52f));
    return Tint(c,0xfffffd,S(.34f,0,w)*.86f);
 }
 static int Paw(int bg,float dx,float dy){
    if(Math.Abs(dx)>80||Math.Abs(dy)>70)return bg;
    float u=dx/42f,v=dy/30.4f;
    float z=1-Q(u*(1+.074f*v))-v*v;
    if(z<=0)return Tint(bg,0x4b507c,.4f*Bell((dx-2)/33,(dy-13)/26));
    float w=(float)Math.Sqrt(z);
    int c=Cream(u,v,w);
    return Tint(c,0xb9b7cd,.36f*S(.04f,1f,v));
 }
 static int BowPart(int bg,float x,float y,float side){
    float u=(x-51*side)/46f,v=(y+(side==1?5:4))/(side==1?44f:51f);
    float xx=u*(1-.1f*v),yy=v*(1-side*u*.14f);
    float t=1-xx*xx-yy*yy;
    if(t<0)return bg;
    float z=(float)Math.Sqrt(t);
    float glint=Clamp(.58f-.44f*u-.33f*v+.05f*z);
    int c=Tint(0xe83259,0xff6b84,z*.84f+.12f-.1f*v);
    c=Tint(c,0xffb3c5,.74f*glint*glint+.11f*S(.42f,0,z));
    float crease=Bell((x-side*32)/16,(y+2)/11)+.35f*Bell((x-side*34)/13,(y-9)/6);
    c=Tint(c,0xde1844,.82f*crease+.27f*Bell((x-side*26)/27,(y-8)/27));
    return c;
 }
 static int Bow(int bg,float dx,float dy,ref Pose p){
   float u=dx*p.bowC+dy*p.bowS,v=dy*p.bowC-dx*p.bowS;
   if(Math.Abs(u)>121||Math.Abs(v)>80)return bg;
   int c=BowPart(bg,u,v,u<0?-1:1);
   float z=1-Q(dx/27.6f)-Q(dy/27.6f);
   if(z<0)return Tint(c,0x9b0c34,.56f*Bell((dx-2)/21,(dy-7)/22));
   float a=Clamp(.5f-.26f*dx/28-.52f*dy/28);
   c=Tint(0xe93858,0xff778d,(float)Math.Sqrt(z)*.64f+.3f*a);
   return Tint(c,0xffabb9,a*a*.8f);
 }
 static int Eye(int bg,float x,float y,float blink){
   float u=x/15f,v=(y-blink*(1-3*u*u))/(18.3f*(1-.92f*blink));
   float z=1-u*u-v*v;
   if(z<0)return bg;
   return Tint(0x35141a,0x896164,.05f+.7f*Bell((u+.54f)*1.7f,(v+.66f)*1.44f)+.16f*(1-z));
 }
 static int Model(int bg,float X,float Y,ref Pose p){
    float a=(X-p.x)/p.scale,b=(Y-p.y)/p.scale;
    float x=a*p.co+b*p.si,y=b*p.co-a*p.si;
    int c=bg;
    float qx=(X-1136)/100;
    float edge=286+6*qx*qx;
    // Short chibi torso, attached to the moving head and behind the foreground lip.
    // The visible tip of the outfit is a rose-pink pinafore over cream sleeves.
    // Head, face, bow, moving paws and all Pose curves use the approved v2 code.
    if(Y<edge){
     float r=p.roll*.23f*(float)RAD,ct=Cos(r),st=Sin(r);
     float tx=a*ct+b*st,ty=b*ct-a*st;
     float tv=(ty-132f)/57f;
     float half=75f+11f*Clamp((ty-99f)/71f);
     float tu=tx/half;
     // Soft shoulder sleeves, separately rounded rather than a white oval.
     float su=(Math.Abs(tx)-67f)/23f,sv=(ty-111f)/21f;
     float sleeve=1-Q(su)-Q(sv);
     if(sleeve>=0){
      float light=(float)Math.Sqrt(sleeve);
      c=Tint(0xd4bfc9,0xfff6ef,Clamp(.28f+.61f*light-.15f*sv));
     }
     float torso=1-Q(tu)-Q(tv);
     if(torso>=0){
      float zt=(float)Math.Sqrt(torso);
      float illum=Clamp(.54f-.34f*tu-.28f*tv+.19f*zt);
      int fabric=Tint(0xdd477b,0xff91b3,Clamp(.14f+.74f*zt-.12f*tv));
      fabric=Tint(fabric,0xffc1d1,illum*illum*.53f);
      fabric=Tint(fabric,0xba3763,.19f*Bell(tu*1.45f,(tv+.49f)*1.54f));
      // A pale shirt at neckline; the two dress straps stay pink.
      float neck=1-Q(tx/39f)-Q((ty-86f)/18f);
      if(neck>0)fabric=Tint(fabric,0xffe9e8,Clamp(neck*2.8f));
      float seam=Math.Abs(Math.Abs(tx)-42f);
      if(ty<121f)fabric=Tint(fabric,0xfbc1cf,.32f*Bell(seam/3.4f,(ty-97f)/19f));
      // Tiny pearl buttons on the two straps.
      float bx=Math.Abs(tx)-38f,by=ty-113f;
      float button=1-Q(bx/5.7f)-Q(by/5.9f);
      fabric=Tint(fabric,0xb83b65,.40f*Bell((bx-1.2f)/5.2f,(by-1.7f)/5.4f));
      if(button>=0)fabric=Tint(0xdcb9b8,0xfff8eb,Clamp(.34f+.63f*(float)Math.Sqrt(button)-.13f*by/6f));
      c=fabric;
     }
    }
    if(y<0){
     c=Ear(c,x+100+36*p.yaw,y+63,-1);
     c=Ear(c,x-105+36*p.yaw,y+65,1);
    }
    float u=x/159f,v=y/103f;
    float z=1-Q(u*(1-.13f*v))-v*v;
    if(z>=0){
      float d=(float)Math.Sqrt(z);
      c=Cream(u,v,d);
      c=Tint(c,0xc6bdce,S(.58f,1,v)*.25f);
      c=Tint(c,0xb44967,.34f*Bell((x-p.bx-1)/60,(y-p.by-10)/40));
      c=Tint(c,0x8b7387,.17f*Bell((Math.Abs(X-1137)-95)/44,(Y-295)/24));
      float fx=x-p.yaw*119*d,fy=y-p.pitch*119*d;
      if(Math.Abs(fx)<26&&Math.Abs(fy-42)<24){
       float m=1-Q(fx/17f)-Q((fy-42)/12f);
       if(m>=0)c=Tint(0xffb200,0xfff759,Clamp((53-fy)/22)*.95f);
       else c=Tint(c,0x975235,.2f*Bell(fx/14,(fy-48)/11));
      }
      c=Tint(c,0xf69ab0,p.blush*.48f*Bell((Math.Abs(fx)-102)/25f,(fy-53)/15f));
      c=Eye(c,Math.Abs(fx)-76,fy-22,p.blink);
    } else if(y>0&&Y>263&&Y<337){
     c=Tint(c,0x406799,.38f*(1-p.behind)*Bell((X-1137)/130,(Y-p.y-90)/21));
    }
    if(y>-15&&y<87&&Math.Abs(x)>118){
      float s=Math.Abs(x),side=x<0?-1:1;
      for(int k=-1;k<=1;k++){
       float start=130-5*k*k,finish=178-9*k-10*k*k;
       float f=Clamp((s-start)/(finish-start));
       float line=38+21*k+f*(11*k+3)+1.8f*4*f*(f-1);
       float dist=Q(y-line)+Q(s-L(start,finish,f));
       if(dist<18)c=Tint(0x4e1220,0x964257,.46f-.13f*(y-line));
      }
    }
    c=Bow(c,x-p.bx,y-p.by,ref p);
    if(Y>247){
     float q=(X-1137)/166;
     float lip=S(edge-1.4f,edge+.6f,Y)*p.behind;
     float occlusion=Bell(q*1.4f,(Y-edge-1)/12f);
     int front=Tint(bg,0x5286b5,occlusion*.18f);
     front=Tint(front,0xe3f6ff,.45f*Bell(q*1.3f,(Y-edge)/3f));
     c=Tint(c,front,lip);
    }
    if(Y>250){c=Paw(c,X-p.lx,Y-p.ly);c=Paw(c,X-p.rx,Y-p.ry);}
    return c;
 }
 static int Clean(int bg,float x,float y){
  float mask=S(942,954,x)*S(1348,1331,x)*S(363,339,y);
  if(mask<=0)return bg;
  float top=218+46*S(932,1340,x);
  float sky=286+18*S(1254,1348,x)+5*S(1000,925,x);
  int white=Tint(0xfbf7f6,0xdbd9e2,S(top-8,sky+1,y));
  int c=Tint(0xf2eef7,white,S(top-1,top+1,y));
  c=Tint(c,Tint(0xaed6f8,0xbfe1ff,S(286,367,y)),S(sky-1,sky+1,y));
  mask*=1-S(1283,1302,x)*S(311,334,y); mask=L(mask,S(910,1013,x)*S(1370,1266,x)*S(369,337,y)*(1-S(1283,1302,x)*S(311,334,y)),S(278,304,y));
  return Tint(bg,c,mask);
 }

 static Color A(int c,float a){return Color.FromArgb(B(a*255),(c>>16)&255,(c>>8)&255,c&255);}
 static GraphicsPath StarShape(){
   var p=new GraphicsPath();
   p.AddBezier(0,-17,3,-5,4,-4,16,0);
   p.AddBezier(16,0,4,3,3,5,0,17);
   p.AddBezier(0,17,-4,5,-5,3,-16,0);
   p.AddBezier(-16,0,-5,-4,-4,-6,0,-17);
   p.CloseFigure();return p;
 }
 static void DreamStar(Graphics g,float x,float y,float size,float alpha,float angle){
   if(size<.01f||alpha<.01f)return;
   var st=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(size,size);
   using(var p=StarShape()){
    using(var halo=new SolidBrush(A(0xffdf87,alpha*.13f)))g.FillEllipse(halo,-23,-23,46,46);
    using(var b=new LinearGradientBrush(new PointF(-8,-12),new PointF(9,14),A(0xfff8b6,alpha),A(0xffbb3e,alpha)))g.FillPath(b,p);
    using(var gleam=new SolidBrush(A(0xffffff,.55f*alpha)))g.FillEllipse(gleam,-3.7f,-7.2f,3.2f,5.7f);
   }g.Restore(st);
 }
 static void Puff(Graphics g,float x,float y,float z,float alpha){
   if(z<.01f||alpha<.01f)return;
   var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(z,z);
   using(var silhouette=new GraphicsPath()){
    silhouette.AddBezier(-31,7,-35,-3,-26,-11,-17,-10);
    silhouette.AddBezier(-17,-10,-14,-28,7,-29,13,-13);
    silhouette.AddBezier(13,-13,26,-16,35,-5,30,6);
    silhouette.AddBezier(30,6,26,14,-21,16,-31,7);
    silhouette.CloseFigure();
    using(var b=new LinearGradientBrush(new PointF(0,-26),new PointF(0,17),A(0xfffafa,alpha),A(0xd3d6ef,alpha)))g.FillPath(b,silhouette);
    using(var hi=new SolidBrush(A(0xffffff,alpha*.58f)))g.FillEllipse(hi,-9,-18,12,6);
   }g.Restore(st);
 }
 static void BloomFlower(Graphics g,float x,float y,float z,float alpha,int tone){
   if(z<.03f||alpha<.03f)return;
   var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(z,z);
   using(var green=new LinearGradientBrush(new PointF(-20,-10),new PointF(22,18),A(0xc5f0a0,alpha),A(0x73b956,alpha))){
    var st2=g.Save();g.RotateTransform(-36);g.FillEllipse(green,-19,-3,26,12);g.Restore(st2);
    st2=g.Save();g.RotateTransform(35);g.FillEllipse(green,-7,-3,26,12);g.Restore(st2);
   }
   g.TranslateTransform(0,-12);
   for(int i=0;i<5;i++){
     var st2=g.Save();g.RotateTransform(i*72+9);
     using(var p=new LinearGradientBrush(new PointF(-7,-22),new PointF(7,-3),A(0xfff0f6,alpha),A(tone,alpha)))g.FillEllipse(p,-8,-23,16,20);
     g.Restore(st2);
   }
   using(var b=new LinearGradientBrush(new PointF(-7,-6),new PointF(7,8),A(0xfff4a7,alpha),A(0xffb742,alpha)))g.FillEllipse(b,-8,-8,16,16);
   using(var h=new SolidBrush(A(0xffffff,.72f*alpha)))g.FillEllipse(h,-4,-5,4,3);
   g.Restore(st);
 }
 static void FallingPetal(Graphics g,float x,float y,float z,float angle,float a,int col){
   if(z<.025f||a<.02f)return;
   var st=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(z,z);
   using(var p=new GraphicsPath()){
    p.AddBezier(0,9,-12,1,-11,-10,0,-5);p.AddBezier(0,-5,11,-10,12,1,0,9);p.CloseFigure();
    using(var b=new LinearGradientBrush(new PointF(-5,-8),new PointF(7,8),A(0xfff8f8,a),A(col,a)))g.FillPath(b,p);
   }g.Restore(st);
 }
 static void Butterfly(Graphics g,float x,float y,float phase,float alpha,float angle){
   if(alpha<.015f)return;
   var st=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(1.28f,1.28f);
   float flap=.44f+.56f*Math.Abs(Cos(phase*2*Math.PI));
   for(int side=-1;side<=1;side+=2){
     var w=g.Save();g.ScaleTransform(side*flap,1);
     using(var upper=new GraphicsPath()){
       upper.AddBezier(0,0,7,-25,29,-32,34,-15);
       upper.AddBezier(34,-15,39,2,16,12,0,0);upper.CloseFigure();
       using(var b=new LinearGradientBrush(new PointF(7,-24),new PointF(28,8),A(0xffe1ea,alpha),A(0xe96eb6,alpha)))g.FillPath(b,upper);
       using(var h=new SolidBrush(A(0xffffff,.52f*alpha)))g.FillEllipse(h,17,-23,11,7);
       using(var dot=new SolidBrush(A(0xffed9d,alpha)))g.FillEllipse(dot,22,-9,6,5);
     }
     using(var lower=new GraphicsPath()){
       lower.AddBezier(0,1,12,0,34,10,25,24);lower.AddBezier(25,24,15,30,3,14,0,1);lower.CloseFigure();
       using(var b=new LinearGradientBrush(new PointF(6,2),new PointF(28,23),A(0xfac6eb,alpha),A(0xa995e9,alpha)))g.FillPath(b,lower);
     }
     g.Restore(w);
   }
   using(var b=new LinearGradientBrush(new PointF(-4,-11),new PointF(5,13),A(0xffdfa5,alpha),A(0xdba05e,alpha)))g.FillEllipse(b,-4,-12,8,27);
   using(var p=new Pen(A(0xca8f60,alpha),1.5f)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,-1,-10,-6,-18);g.DrawLine(p,1,-10,6,-18);}
   g.Restore(st);
 }
 static void RainbowEffect(Graphics g,float t){
   // A surprise: golden star jumps from Kitty's paw and paints a rainbow bridge
   // through the upper sky, a garden-wide bloom rolls along the grass, then the
   // rainbow and the flowers release little candy petals before restoring idle.
   const float cx=620,cy=235,rx=347,ry=172;
   float release=S(1.14f,1.55f,t),build=S(1.55f,2.94f,t);
   float shine=S(1.52f,1.79f,t)*(1-S(4.28f,5.14f,t));
   int[] pastels={0xff91a8,0xffb992,0xffe78d,0xbce59c,0xa6e0f7,0xc2b2ed};
   for(int i=0;i<6;i++){
     float r=rx-i*13,y=ry-i*12;
     float grow=S(1.55f+.033f*i,2.94f+.033f*i,t);
     if(grow<.026f||shine<.005f)continue;
     var arc=new RectangleF(cx-r,cy-y,r*2,y*2);
     using(var pen=new Pen(A(pastels[i],shine),15.2f)){
       pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,arc,0,-180*grow);
     }
     using(var pen=new Pen(A(0xffffff,shine*.32f),2.5f)){
       pen.StartCap=pen.EndCap=LineCap.Round;
       g.DrawArc(pen,new RectangleF(cx-r,cy-y-3,r*2,y*2),0,-180*grow);
     }
   }
   float near=S(1.54f,1.98f,t)*(1-S(4.32f,5.18f,t));
   float far=S(2.83f,3.18f,t)*(1-S(4.40f,5.25f,t));
   Puff(g,cx+rx-37,cy+7,1.25f*near,near);
   Puff(g,cx-rx+32,cy+8,1.27f*far,far);
   float star=S(1.13f,1.31f,t)*(1-S(3.12f,3.56f,t));
   float tx,ty;
   if(t<1.55f){tx=L(1038,cx+rx,release);ty=L(282,cy,release);}
   else {double a=-Math.PI*build;tx=cx+rx*Cos(a);ty=cy+ry*Sin(a);}
   DreamStar(g,tx,ty,1.55f*star,star,18+90*build);
   // Three luminous little starlets follow the leading star along the same path.
   for(int i=0;i<3;i++){
     float offset=.10f+.10f*i,f=Clamp((t-1.55f-offset)/1.39f);
     float vis=S(1.55f+offset,1.72f+offset,t)*(1-S(3.07f+offset,3.54f+offset,t));
     double a=-Math.PI*Ease(f);
     DreamStar(g,cx+(rx-8-i*11)*Cos(a),cy+(ry-8-i*10)*Sin(a),(.47f+.13f*(i%2))*vis,vis,30*i+75*f);
   }
   // At the landing, the magical bridge releases stars across the sky and petals
   // around the cloud's outer edges. The garden grass blooms in a sweeping wave.
   for(int i=0;i<9;i++){
     float start=2.88f+.065f*i,p=Clamp((t-start)/1.22f),w=Ease(p),a=Wave(p);
     if(a<.01f)continue;
     float x=272+79*i+10*Sin(i*2.1),y=195-95*Sin((i+1)*Math.PI/10)-24*w;
     DreamStar(g,x,y,(.42f+.22f*(i%3))*a,a,15*i+24*w);
     FallingPetal(g,x+18*Cos(i*3.5),y+26*w+13,.60f*a,90*i+100*w,a*.8f,pastels[i%pastels.Length]);
   }
   for(int i=0;i<8;i++){
     float start=3.18f+.055f*i,p=Clamp((t-start)/1.68f);
     float a=S(start,start+.27f,t)*(1-S(4.56f,5.32f,t));
     if(a<.01f)continue;
     float grow=a*(1+.13f*Bell((t-start-.34f)/.12f,0));
     float x=256+i*136,y=895+14*Sin(i*1.7);
     BloomFlower(g,x,y,1.05f*grow,a,pastels[(i+2)%pastels.Length]);
     for(int k=0;k<2;k++){
       float f=Clamp((t-(start+.23f+k*.15f))/.75f),v=Wave(f);
       FallingPetal(g,x+(k==0?-1:1)*(9+28*f),y-17-30*Ease(f),.72f*v,40*i+190*f,v*.85f,pastels[i%pastels.Length]);
     }
   }
   // The rainbow's final surprise hatches a tiny iridescent butterfly: it flies
   // to Kitty, rests beside her bow for a moment, then flutters off the top edge.
   float fly=S(3.08f,4.18f,t),exit=S(4.56f,5.28f,t);
   float life=S(3.04f,3.24f,t)*(1-S(4.92f,5.31f,t));
   float bx=L(309,1216,fly)+128*exit;
   float by=L(209,108,fly)-70*Sin(fly*Math.PI)-48*exit+8*Sin((t-3.1f)*11)*(1-S(4.02f,4.22f,t));
   float flap=(t-3.08f)*(t<4.18f?5.2f:2.8f);
   Butterfly(g,bx,by,flap,life,-20+25*fly-24*exit);
   for(int k=0;k<4;k++){
    float age=t-.06f*k;
    float f=S(3.08f,4.18f,age),e=S(4.56f,5.28f,age);
    float a=S(3.14f,3.30f,age)*(1-S(4.75f,5.18f,age))*(1-k*.19f);
    if(a<.015f)continue;
    DreamStar(g,L(309,1216,f)+128*e-30-k*10,L(209,108,f)-70*Sin(f*Math.PI)-48*e+5*k,.22f*a,a*.56f,20*k);
   }
   // Edge-only confetti deliberately leaves the real device rings and text clear.
   for(int i=0;i<6;i++){
     float start=3.07f+.07f*i,p=Clamp((t-start)/1.33f),a=Wave(p);
     float x=(i<3?116:1440)+(i<3?1:-1)*24*Sin(p*Math.PI);
     float y=265+75*(i%3)+90*p;
     DreamStar(g,x,y,.52f*a,a,25*i+40*p);
     FallingPetal(g,x+(i<3?13:-13),y+27,.68f*a,55*i+180*p,a,pastels[(i+1)%pastels.Length]);
   }
 }

 internal static GardenPose NativePose(float t){var p=new Pose(t);return new GardenPose(p.x-1137,p.y-210,p.roll,p.scale,0,0);} internal static void NativeEffects(Graphics g,float t){RainbowEffect(g,t);}
 internal static void Paint(Graphics g,float t){
    
    Pose pose=new Pose(t);
    int w=251,h=187;
    using(var model=new Bitmap(w,h,PixelFormat.Format32bppPArgb)){
      int[] pix=new int[w*h];
      for(int y=0;y<h;y++)for(int x=0;x<w;x++){
        float px=889+x*2+.5f,py=y*2+.5f;
        int black=Model(0,px,py,ref pose),white=Model(0xffffff,px,py,ref pose);
        int br=(black>>16)&255,bg=(black>>8)&255,bb=black&255;
        int loss=(((white>>16)&255)-br+((white>>8)&255)-bg+(white&255)-bb+1)/3;
        int a=Math.Max(0,Math.Min(255,255-loss));
        pix[y*w+x]=(a<<24)|(Math.Min(a,br)<<16)|(Math.Min(a,bg)<<8)|Math.Min(a,bb);
      }
      var data=model.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,model.PixelFormat);
      Marshal.Copy(pix,0,data.Scan0,pix.Length);model.UnlockBits(data);
      g.DrawImage(model,new RectangleF(889,0,w*2,h*2));
    }
    RainbowEffect(g,t);
 }
}}
