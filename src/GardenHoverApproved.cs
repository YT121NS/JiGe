using System;using System.Drawing;using System.Drawing.Drawing2D;using System.Drawing.Imaging;using System.Drawing.Text;using System.Runtime.InteropServices;namespace JiGe{ internal static class GardenHoverApproved {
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
 static float Tilt(float t){return -S(.89f,1.38f,t)+2*S(2.18f,2.97f,t)-S(3.85f,4.395f,t);}
 struct Pose {
  public float roll,co,si,yaw,pitch,x,y,bowC,bowS,bx,by,blink,lx,rx,ly,ry;
  public Pose(float t){
   float lean=Tilt(t), active=S(.83f,1.25f,t)-S(3.9f,4.42f,t);
   roll=lean*6.4f;co=Cos(roll*RAD);si=Sin(roll*RAD);
   yaw=lean*.080f;pitch=-.022f*active+.056f*Bell((t-2.47f)/.22f,0);
   x=1137+si*55; y=313-103*co+1.3f*lean*lean;
   float weight=Tilt(t-.052f);
   lx=1038+3.2f*active+weight*2.6f;rx=1230-3.2f*active+weight*2.6f;
   ly=306-weight*3.4f-1.3f*active;ry=306+weight*3.4f-1.3f*active;
   float delay=Tilt(t-.091f)-lean;
   double bow=(29+4.6f*delay)*RAD;
   bowC=Cos(bow);bowS=Sin(bow);bx=108+70*yaw+delay*3;by=-72+pitch*67+delay*3;
   blink=S(1.74f,1.826f,t)-S(1.844f,1.977f,t);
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
    float a=X-p.x,b=Y-p.y;
    float x=a*p.co+b*p.si,y=b*p.co-a*p.si;
    int c=bg;
    if(Y>=270 && Y<307 && Math.Abs(X-1137)<118) {
      float q=(X-1137)/118;
      if(Y<303-11*q*q)c=Tint(0xe7dce1,0xc6b8c7,S(304,280,Y));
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
      c=Eye(c,Math.Abs(fx)-76,fy-22,p.blink);
    } else if(y>0&&Y>263&&Y<337){
     c=Tint(c,0x406799,.38f*Bell((X-1137)/130,(Y-p.y-90)/21));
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
    if(Y>250){c=Paw(c,X-p.lx,Y-p.ly);c=Paw(c,X-p.rx,Y-p.ry);}
    return c;
 }
 static int Clean(int bg,float x,float y){
  float mask=S(942,954,x)*S(1348,1331,x)*S(363,339,y);
  if(mask<=0)return bg;
  float top=218+46*S(932,1340,x);
  float sky=286+18*S(1260,1336,x)+4*S(1015,938,x);
  int white=Tint(0xfbf7f6,0xdbd9e2,S(top-8,sky+1,y));
  int c=Tint(0xf2eef7,white,S(top-1,top+1,y));
  c=Tint(c,Tint(0xaed6f8,0xbfe1ff,S(286,367,y)),S(sky-1,sky+1,y));
  mask*=1-S(1283,1302,x)*S(311,334,y); mask=L(mask,S(910,1013,x)*S(1370,1266,x)*S(369,337,y)*(1-S(1283,1302,x)*S(311,334,y)),S(278,304,y));
  return Tint(bg,c,mask);
 }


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
    
 }
}}
