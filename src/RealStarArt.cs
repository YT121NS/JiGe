using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
namespace JiGe {
 internal static class RealStarArt {
  internal static int Lives=3;internal static double LaunchTime=-1;internal static int LaunchCount;
  static System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew(); [ThreadStatic] static double? previewPhase; internal static double Phase{get{return previewPhase??clock.Elapsed.TotalMilliseconds;}}
  static volatile int audioLevel;static int readingAudio;static double nextAudio;
  static int ReadAudio(){if(previewPhase.HasValue)return 62;double now=Phase;if(now>=nextAudio&&Interlocked.Exchange(ref readingAudio,1)==0){nextAudio=now+1200;ThreadPool.QueueUserWorkItem(delegate{try{var s=AudioShortcuts.ReadOutputs();var l=AudioShortcuts.ReadOutputLevel(s.Multimedia??s.Console);if(l!=null)audioLevel=l.Volume;}catch{}finally{Interlocked.Exchange(ref readingAudio,0);}});}return audioLevel;}
  static int Level(WidgetTile d){int l;string s=d.Reading==null?"":d.Reading.Level??"";return s.EndsWith("%")&&Int32.TryParse(s.TrimEnd('%'),out l)?Math.Max(0,Math.Min(100,l)):-1;}
  static double Ease(double p){p=Math.Max(0,Math.Min(1,p));return p*p*(3-2*p);}
  static void DiagonalStreak(Graphics g,int x,int y,int len,Color c){for(int i=0;i<len;i++)StarSkin.F(g,c,x+i,y-i,2,1);}
  // Original approved StarDecorButton.Thrust body, not a substitute sprite.
  static void Thrust(Graphics g,double ms,bool failure,bool third){double elapsed=failure?ms-1120:ms,q=Math.Max(0,Math.Min(1,elapsed/(failure?1250:1120)));double lift=failure?1:third?Ease(q/.82):Ease(q/.32)*(1-Ease((q-.61)/.39));int x=18+(int)Math.Round(7*lift)+(failure?((int)(elapsed/86)%3-1):0),y=6-(int)Math.Round(6*lift)+(failure?((int)(elapsed/61)%3-1):0);double strength=failure?Math.Max(.07,(1-q)*(.28+.72*Math.Pow(Math.Sin(elapsed*.017),2))):third?Ease(q/.14):Ease(q/.14)*(1-Ease((q-.77)/.23));int flame=Math.Max(0,Math.Min(5,(int)Math.Round(5*strength)));
   // Angular clustered exhaust puffs anchored to the nozzle, always behind the original flame.
   if(strength>.10||failure){int sx=x+12,sy=y+33;int count=2+(int)Math.Round(2*strength);for(int i=count-1;i>=0;i--){int px=sx-i*3,py=sy+i*3;int r=3+i/2;double soot=failure?Math.Min(1,.26+q*.74+i*.045):0;int light=(int)(246*(1-soot)+55*soot),mid=(int)(214*(1-soot)+39*soot);Color body=Color.FromArgb(light,Math.Max(0,light-8),Math.Min(255,light+5)),shade=Color.FromArgb(mid,Math.Max(0,mid-6),Math.Min(255,mid+12));StarSkin.F(g,shade,px-r,py-1,r*2+2,3);StarSkin.F(g,body,px-r+1,py-3,r*2,5);StarSkin.F(g,shade,px-r+1,py+2,r*2,2);StarSkin.F(g,body,px-1,py-4,3,1);}}
   if(strength>.25){DiagonalStreak(g,3,37,9,Color.FromArgb(185,StarSkin.Pale));DiagonalStreak(g,9,28,5,Color.FromArgb(170,StarSkin.Cyan));DiagonalStreak(g,79-16,39,8,Color.FromArgb(165,StarSkin.Pale));}
   StarSkin.Asset(g,"rocket-thrust-"+flame,new Rectangle(x-10,y,65,56));
  }
  static float Danger(double ms){if(ms<1120)return .95f;if(ms<1280)return .08f;if(ms<1420)return .93f;if(ms<1580)return .06f;if(ms<1710)return .82f;if(ms<1900)return .04f;if(ms<2020)return .96f;if(ms<2220)return .05f;if(ms<2300)return .63f;return .02f;}
  static void Decorations(Graphics g,int w,bool numbers){
   double ms=LaunchTime<0?-1:previewPhase.HasValue?Phase-LaunchTime:SoundElapsed(liveSoundOwner,Phase-LaunchTime);bool running=ms>=0,third=LaunchCount==3;
   if(running){AdvanceLaunch(LaunchTime+ms);running=LaunchTime>=0;}
   var st=g.Save();g.TranslateTransform(w-80,0);g.SetClip(new Rectangle(0,0,79,56),CombineMode.Intersect);
   if(running&&third&&ms>=2370&&ms<5750){StarSkin.RocketFragments(g,18,6,ms,79,56);if(ms<2510){StarSkin.Spark(g,45,18,StarSkin.C(0xffefb7),3);StarSkin.F(g,StarSkin.C(0xff9aeb),36,26,7,4);}}
   else if(running&&third&&ms>=1120&&ms<2370)Thrust(g,ms,true,third);else if(running&&(!third||ms<1120))Thrust(g,ms,false,third);
   else StarSkin.Rocket(g,18,6+(running?0:(int)Math.Round(2*Math.Sin(2*Math.PI*Phase/2300))),2);g.Restore(st);
   st=g.Save();g.TranslateTransform(w-144,numbers?25:17);g.SetClip(new Rectangle(0,0,67,21),CombineMode.Intersect);
   int target=3-LaunchCount;
   for(int i=0;i<3;i++){bool lit=i<Lives;double recovery=ms-(5800+i*260);int dy=running&&third&&recovery>=0&&recovery<260?(int)(4*Math.Sin(Math.PI*Math.Min(1,recovery/260))):0;int x=2+i*21,y=3-dy;
    if(running&&third&&i==target&&ms<2370&&lit){StarSkin.Heart(g,x,y,2,false);StarSkin.AssetFade(g,"heart-lit",new Rectangle(x,y,16,14),Danger(ms));}else StarSkin.Heart(g,x,y,2,lit);
    if(running&&i==target){bool flash=!third&&(ms<85||(ms>=155&&ms<235));if(flash&&lit){StarSkin.F(g,StarSkin.C(0xffdef5),x+3,y+2,4,2);StarSkin.Spark(g,x+8,y+4,StarSkin.Pale,1);}double q=(ms-(third?2370:320))/260;if(q>=0&&q<1){for(int j=0;j<7;j++){double a=j*.91;int xx=x+7+(int)(Math.Cos(a)*q*9),yy=y+6+(int)(Math.Sin(a)*q*7);if(xx>=0&&xx<65&&yy>=0&&yy<19)StarSkin.F(g,StarSkin.C(j%2==0?0xffb6ef:0xe251ba),xx,yy,2,2);}}}if(running&&third&&recovery>=0&&recovery<145)StarSkin.Spark(g,x+7,y+3,StarSkin.Pale,1);
   }g.Restore(st);
  }
  static void ChargeBadge(Graphics g,float a){if(a<=0)return;int x=55,y=4;StarSkin.Sprite(g,new[]{"00111100","01000010","10000001","10000001","10000001","10000001","01000010","00111100"},x-2,y-1,2,new[]{Color.FromArgb((int)(155*a),StarSkin.Cyan)});StarSkin.Sprite(g,new[]{"000110","001110","011100","111110","001100","001000","010000"},x,y,2,new[]{Color.FromArgb((int)(255*a),StarSkin.C(0xffd78b))});}
  static void ChargeBar(Graphics g,Rectangle r,int level,Color c,WidgetPowerFrame power){StarSkin.Bar(g,r,level,c);int cw=Math.Max(1,(r.Width-6-6)/4),x=r.X+(r.Width-(4*cw+6))/2;double phase=(power.PhaseSeconds*1000%1800)/1800.0;int travel=(int)Math.Round(phase*(r.Width+10))-5;for(int i=0;i<4;i++){int lit=Math.Max(0,Math.Min(cw,(int)Math.Round((level*4f/100f-i)*cw)));int sx=x+i*(cw+2);for(int j=0;j<lit;j++){double d=Math.Abs((sx+j-r.X)-travel);if(d<6)StarSkin.F(g,Color.FromArgb((int)(100*power.FlowAlpha*(1-d/6)),Color.White),sx+j,r.Y+4,1,r.Height-8);}}}
  static void Tile(Graphics g,WidgetTile d,bool numbers,bool labels,bool glyphs,bool warningColors){
    int level=Level(d);bool audio=d.Device.IsAudio;int kind=audio?2:d.Device.Kind=="keyboard"?1:0;string icon=kind==0?"mouse":kind==1?"keyboard":"headset";
    int x=(int)Math.Round(d.X)-35,y=(int)Math.Round(d.Y)+(numbers?62:57);
    var st=g.Save();g.TranslateTransform(x,y);
    if(glyphs)StarSkin.AssetFit(g,icon,new Rectangle(20,3,30,25));
    if(labels){if(audio&&level<0){StarSkin.Equalizer(g,14,numbers?35:25,StarSkin.Cyan,ReadAudio());}
    else if(level<0){int s=numbers?3:2;StarSkin.Chain(g,35-(9*s)/2,numbers?36:28,s);StarSkin.UnknownBar(g,new Rectangle(10,numbers?62:42,50,12));}
    else{var c=kind==0?StarSkin.Cyan:StarSkin.C(0x90d9ff);bool warn=warningColors&&!audio&&!d.Reading.Cached&&!WidgetDevice.HasExternalPower(d.Reading)&&level<=20;if(warn)c=level<=5?Color.FromArgb(255,98,108):level<=10?Color.FromArgb(255,159,67):Color.FromArgb(255,209,102);if(numbers)StarSkin.Digits(g,level+"%",new Rectangle(0,29,70,28),3,warn?c:StarSkin.Pale);var r=new Rectangle(10,numbers?62:42,50,12);if(d.PowerFrame.FlowAlpha>0)ChargeBar(g,r,level,c,d.PowerFrame);else StarSkin.Bar(g,r,level,c);}
    if(d.PowerFrame.Initialized)ChargeBadge(g,d.PowerFrame.Alpha);else if(WidgetDevice.HasExternalPower(d.Reading))ChargeBadge(g,1);}
    g.Restore(st);
  }
  static void Route(Graphics g,RealModeGeometry m,WidgetTile[] data){if(m.Cols!=1||m.Count<3)return;int low=101;foreach(var d in data){if(d.Device==null||d.Device.IsAudio||d.Alpha<.5f)continue;int l=Level(d);if(l>=0)low=Math.Min(low,l);}
    int top=m.Header+21,bottom=m.RingY-22;if(bottom<=top+25)return;int cx=55,pos=low<=100?bottom-(int)Math.Round((bottom-top)*low/100.0):bottom;
    StarSkin.F(g,StarSkin.C(0x32204f),cx-8,top-3,16,bottom-top+6);StarSkin.F(g,StarSkin.C(0x7446a4),cx-9,top+2,1,bottom-top-4);StarSkin.F(g,StarSkin.C(0x4b2b77),cx+8,top+2,1,bottom-top-4);
    for(int yy=top;yy<=bottom;yy+=7){bool live=low<=100&&yy>=pos;Color c=live?(yy>bottom-(bottom-top)/4?StarSkin.C(0x62bdde):StarSkin.Cyan):StarSkin.C(0x493169);StarSkin.F(g,c,cx-5,yy,10,4);if(live)StarSkin.F(g,StarSkin.C(0xb4ecff),cx-4,yy,8,1);}
    for(int j=0;j<=4;j++){int yy=top+(int)Math.Round((bottom-top)*j/4.0);StarSkin.F(g,StarSkin.C(0x9567ba),cx-16,yy,5,1);StarSkin.F(g,StarSkin.C(0x9567ba),cx+11,yy,5,1);if(j==0||j==4)StarSkin.F(g,StarSkin.C(0xba87ed),cx-4,yy-1,8,2);}
    if(low<=100){StarSkin.Sprite(g,new[]{"0000110000","0001221000","0012332100","0123333210","1233333321","1233333321","0123333210","0012332100","0001221000","0000110000"},cx-10,pos-10,2,new[]{StarSkin.C(0xb76aef),StarSkin.C(0xffa5f4),StarSkin.C(0xf8edff)});StarSkin.F(g,StarSkin.C(0x8f5ee1),cx-17,pos-1,4,2);StarSkin.F(g,StarSkin.C(0x8f5ee1),cx+13,pos-1,4,2);if(m.Numbers){StarSkin.T(g,"最低",StarSkin.Dim,new Rectangle(16,m.Header+3,31,17),10,false,ContentAlignment.MiddleCenter);StarSkin.Digits(g,low+"%",new Rectangle(45,m.Header+3,46,19),2,StarSkin.Pale);}}
    else{StarSkin.Chain(g,cx-9,bottom-4,2);StarSkin.T(g,"电量未知",StarSkin.Dim,new Rectangle(16,bottom+8,80,15),10,false,ContentAlignment.MiddleCenter);}
  }
  internal static Bitmap Render(float width,float height,float zoom,int opacity,WidgetTile[] data,WidgetUiPreferences ui,int page,int pages,bool surface,bool labels,bool glyphs){
   int w=(int)Math.Ceiling(width),h=(int)Math.Ceiling(height);bool numbers=ui.ShowPercent;var logical=new Bitmap(w,h,PixelFormat.Format32bppArgb);
   var layout=new WidgetUiLayout(Math.Max(1,data.Count(d=>d.Alpha>.5f)),ui.Layout,ui.Dense,numbers,ui.ItemGap,13);
   var m=new RealModeGeometry(layout.Columns,layout.Count,numbers,pages>1,w,h);
   bool compact=w<112||h<90;bool original=w==348&&h==(numbers?160:133)&&layout.Columns==3;
   using(var g=Graphics.FromImage(logical)){g.SmoothingMode=SmoothingMode.None;g.Clear(Color.Transparent);
    if(surface&&!compact){if(original)StarSkin.Frame(g,new Rectangle(0,0,w,h),false);else g.DrawImageUnscaled(RealModeSkin.Surface(m),0,0);
     int hy=numbers?10:3;double phase=Phase;int starsShift=(int)Math.Round((348-w)*.55);StarSkin.Planet(g,31,25+hy,phase);
     if(w>=348){StarSkin.AssetFade(g,"main-star-small-1",new Rectangle(109-starsShift,16+hy,11,12),(float)(.72+.28*Math.Sin(phase/530)));StarSkin.AssetFade(g,"main-star-bright",new Rectangle(133-starsShift,20+hy,15,17),(float)(.84+.16*Math.Sin(phase/650+1)));StarSkin.AssetFade(g,"main-star-small-2",new Rectangle(156-starsShift,16+hy,9,12),(float)(.72+.28*Math.Sin(phase/760+2)));}
     else{int x=m.Cols==1?57:68;StarSkin.AssetFade(g,"main-star-small-1",new Rectangle(x,16+hy,7,8),.84f);StarSkin.AssetFade(g,"main-star-bright",new Rectangle(x+12,20+hy,12,14),.92f);if(m.Cols==2)StarSkin.AssetFade(g,"main-star-small-2",new Rectangle(x+30,16+hy,9,12),.9f);}
     Route(g,m,data);int ry=original?(numbers?62:48):m.RingY;StarSkin.Ring(g,16,ry,numbers?82:73);StarSkin.Spark(g,16,original?(numbers?56:47):ry-5,StarSkin.Pale,1);StarSkin.Spark(g,w-18,37,StarSkin.C(0xe5b5ff),1);Decorations(g,w,numbers);
     if(pages>1)StarSkin.T(g,(page+1)+"/"+pages,StarSkin.Dim,new Rectangle(8,h-19,64,14),10,false,ContentAlignment.MiddleCenter);
    }
    if(surface&&compact){StarSkin.Asset(g,"main-frame",new Rectangle(0,0,w,h));StarSkin.Ring(g,Math.Max(0,(w-42)/2),Math.Max(0,(h-42)/2),42);}foreach(var d in data){if(d.Alpha<.01f||d.Device==null||d.Reading==null)continue; if(d.Alpha>.99f)Tile(g,d,numbers,labels,glyphs,ui.UseWarningColors);else{using(var tile=new Bitmap(w,h,PixelFormat.Format32bppArgb)){using(var tg=Graphics.FromImage(tile)){tg.SmoothingMode=SmoothingMode.None;Tile(tg,d,numbers,labels,glyphs,ui.UseWarningColors);}using(var a=new ImageAttributes()){a.SetColorMatrix(new ColorMatrix{Matrix33=d.Alpha});g.DrawImage(tile,new Rectangle(0,0,w,h),0,0,w,h,GraphicsUnit.Pixel,a);}}}}
   }
   if(surface&&!compact){Bitmap alpha=original?StarSkin.AlphaPictureFast(logical):RealModeSkin.Alpha(logical,m);logical.Dispose();logical=alpha;}
   var result=new Bitmap((int)Math.Ceiling(width*zoom),(int)Math.Ceiling(height*zoom),PixelFormat.Format32bppPArgb);using(var g=Graphics.FromImage(result))using(var attr=new ImageAttributes()){g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;attr.SetColorMatrix(new ColorMatrix{Matrix33=Math.Max(.45f,Math.Min(1f,opacity/100f))});g.DrawImage(logical,new Rectangle(0,0,result.Width,result.Height),0,0,w,h,GraphicsUnit.Pixel,attr);}logical.Dispose();return result;
  }
  internal static Bitmap RenderPreview(float width,float height,float zoom,WidgetTile[] data,WidgetUiPreferences ui,double phase,int launch){
   int life=Lives,count=LaunchCount;double start=LaunchTime;double? prev=previewPhase;
   try{previewPhase=Math.Max(0,phase);Lives=launch>0?4-launch:3;LaunchCount=launch;LaunchTime=launch>0?0:-1;return Render(width,height,zoom,100,data,ui,0,1,true,true,true);}
   finally{Lives=life;LaunchCount=count;LaunchTime=start;previewPhase=prev;}
  }
  static readonly byte[][] launchSamples=new byte[3][];
  static readonly object launchSoundLock=new object(), liveSoundOwner=new object();
  static object soundOwner;static StarWaveOutput activeSound;static double soundEnd;
  // Play is submitted synchronously; no stale ThreadPool callback can start a sound after the animation.
  // A different surface cannot interrupt an in-progress sound. No OS volume changes.
  internal static bool PlayLaunchSound(int count,object owner){
   if(count<1||count>3)return false;lock(launchSoundLock){double now=clock.Elapsed.TotalMilliseconds;
    if(soundOwner!=null&&!Object.ReferenceEquals(soundOwner,owner)&&activeSound!=null&&activeSound.Playing)return false;
    try{var pcm=launchSamples[count-1];if(pcm==null){var f=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","approved-launch-quiet-"+count+".wav");pcm=StarWaveOutput.ReadPcm(f);launchSamples[count-1]=pcm;}
     if(activeSound!=null)activeSound.Dispose();activeSound=new StarWaveOutput(pcm);soundOwner=owner;soundEnd=clock.Elapsed.TotalMilliseconds+(count==3?6600:1120);
    }catch{if(activeSound!=null)activeSound.Dispose();activeSound=null;soundOwner=null;soundEnd=0;}return true;
   }
  }
  internal static void StopLaunchSound(object owner){lock(launchSoundLock){if(!Object.ReferenceEquals(soundOwner,owner))return;try{if(activeSound!=null)activeSound.Dispose();}catch{}activeSound=null;soundOwner=null;soundEnd=0;}}
  internal static double SoundElapsed(object owner,double fallback){lock(launchSoundLock){if(activeSound==null||!Object.ReferenceEquals(soundOwner,owner))return fallback;return activeSound.ElapsedMilliseconds;}}
  internal static void AdvanceLaunch(double now){if(LaunchTime<0)return;double ms=now-LaunchTime;bool third=LaunchCount==3;if(ms<0)return;
   if(ms>=(third?2370:320))Lives=Math.Max(0,3-LaunchCount);
   if(third&&ms>=5800)Lives=Math.Min(3,1+(int)((ms-5800)/260));
   if(ms>=(third?6600:1120)){LaunchTime=-1;if(third){Lives=3;LaunchCount=0;}if(!previewPhase.HasValue)StopLaunchSound(liveSoundOwner);}
  }
  // The time sampled after sound submission is the sole accepted launch epoch.
  internal static bool BeginRocket(Func<double> now,Func<int,bool> sound){AdvanceLaunch(now());if(LaunchTime>=0||Lives<=0)return false;int count=3-Lives+1;if(!sound(count))return false;LaunchCount=count;LaunchTime=now();return true;}
  internal static bool RocketHit(float x,float y,float width){return x>=width-76&&x<width&&y>=0&&y<=55;} internal static bool LiveRocketBusy{get{return LaunchTime>=0;}} internal static bool ClickRocket(float x,float y,float width){if(!RocketHit(x,y,width)||LiveRocketBusy)return false;return BeginRocket(()=>Phase,n=>PlayLaunchSound(n,liveSoundOwner));}
 }
  sealed class RealModeGeometry {
  internal readonly bool Vertical,Numbers,Paging;internal readonly int Count,Cols,Rows,W,H,Header,Pitch,Offset;
  internal RealModeGeometry(int cols,int count,bool numbers,bool paging,int width,int height){Vertical=cols==1;Count=count;Numbers=numbers;Paging=paging;Cols=Math.Max(1,cols);Rows=(Count+Cols-1)/Cols;W=width;H=height;Pitch=numbers?91:73;Header=numbers?51:44;Offset=numbers?16:10;}
  internal string Key {get{return Cols+"-"+Count+"-"+W+"x"+H+(Numbers?"p":"h");}}
  internal Rectangle Tile(int i){int row=i/Cols, k=Math.Min(Cols,Count-row*Cols),col=i%Cols;int center=108+(int)Math.Round((W-108-14)*(col+.5)/k)+7;return new Rectangle(center-35,(Numbers?62:57)+row*Pitch,70,Numbers?81:64);}
  internal int RingY{get{return Vertical&&Count>=3?H-18-(Numbers?82:73)-(Paging?15:0):((Header+10)+(H-18)-(Numbers?82:73))/2;}}
  internal Rectangle[] Rules(){var rr=new List<Rectangle>();rr.Add(new Rectangle(17,Header,W-36,2));rr.Add(new Rectangle(108,Numbers?59:52,2,H-(Numbers?18:15)-(Numbers?59:52)));for(int row=0;row<Rows;row++){int count=Math.Min(Cols,Count-row*Cols);if(count>=3)rr.Add(new Rectangle(260,(Numbers?59:52)+row*Pitch,2,Pitch-5));if(count>=2)rr.Add(new Rectangle(185,(Numbers?59:52)+row*Pitch,2,Pitch-5));if(count>=4)rr.Add(new Rectangle(335,(Numbers?59:52)+row*Pitch,2,Pitch-5));if(row>0)rr.Add(new Rectangle(114,(Numbers?59:52)+row*Pitch-3,W-131,2));}return rr.ToArray();}
 }
 static class RealModeSkin {
  sealed class Ref {internal Bitmap Surface;internal byte[] Pixels,Mask;}
  static Dictionary<string,Ref> all=new Dictionary<string,Ref>();static Bitmap original;
  static Point[] Outline(Rectangle r,int s){return new[]{new Point(r.Left+s*2,r.Top),new Point(r.Right-s*2,r.Top),new Point(r.Right-s*2,r.Top+s),new Point(r.Right-s,r.Top+s),new Point(r.Right-s,r.Top+s*2),new Point(r.Right,r.Top+s*2),new Point(r.Right,r.Bottom-s*2),new Point(r.Right-s,r.Bottom-s*2),new Point(r.Right-s,r.Bottom-s),new Point(r.Right-s*2,r.Bottom-s),new Point(r.Right-s*2,r.Bottom),new Point(r.Left+s*2,r.Bottom),new Point(r.Left+s*2,r.Bottom-s),new Point(r.Left+s,r.Bottom-s),new Point(r.Left+s,r.Bottom-s*2),new Point(r.Left,r.Bottom-s*2),new Point(r.Left,r.Top+s*2),new Point(r.Left+s,r.Top+s*2),new Point(r.Left+s,r.Top+s),new Point(r.Left+s*2,r.Top+s)};}
  static byte[] Raster(Bitmap b){var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);try{var a=new byte[b.Width*b.Height*4];for(int y=0;y<b.Height;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),a,y*b.Width*4,b.Width*4);return a;}finally{b.UnlockBits(data);}}
  static Bitmap Frame(RealModeGeometry m){if(original==null){original=new Bitmap(348,144,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(original)){g.Clear(Color.Transparent);g.CompositingMode=CompositingMode.SourceCopy;StarSkin.Asset(g,"main-frame",new Rectangle(0,0,348,144));}}var b=new Bitmap(m.W,m.H,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(b)){g.Clear(Color.Transparent);g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;int[] sx={0,54,294,348},sy={0,18,126,144},dx={0,54,m.W-54,m.W},dy={m.Offset,m.Offset+18,m.H-18,m.H};for(int j=0;j<3;j++)for(int i=0;i<3;i++)g.DrawImage(original,new Rectangle(dx[i],dy[j],dx[i+1]-dx[i],dy[j+1]-dy[j]),sx[i],sy[j],sx[i+1]-sx[i],sy[j+1]-sy[j],GraphicsUnit.Pixel);}return b;}
  static Ref Get(RealModeGeometry m){Ref f;if(all.TryGetValue(m.Key,out f))return f;var s=new Bitmap(m.W,m.H,PixelFormat.Format32bppArgb);using(var frame=Frame(m))using(var inner=new GraphicsPath()){inner.AddPolygon(Outline(new Rectangle(4,m.Offset+4,m.W-9,m.H-m.Offset-9),6));var rules=m.Rules();using(var g=Graphics.FromImage(s)){g.Clear(StarSkin.C(0x0f0928));g.SmoothingMode=SmoothingMode.None;var st=g.Save();g.SetClip(inner);StarSkin.Asset(g,"main-texture",new Rectangle(0,m.Offset,m.W,m.H-m.Offset));g.Restore(st);g.DrawImageUnscaled(frame,0,0);foreach(var r in rules){if(r.Width==2){StarSkin.F(g,StarSkin.C(0x9c63d4),r.X,r.Y,1,r.Height);StarSkin.F(g,StarSkin.C(0x4c2787),r.X+1,r.Y,1,r.Height);}else{StarSkin.F(g,StarSkin.C(0x9c63d4),r.X,r.Y,r.Width,1);StarSkin.F(g,StarSkin.C(0x4c2787),r.X,r.Y+1,r.Width,1);}}StarSkin.Asset(g,"cloud",new Rectangle(m.W-108,m.H-24,99,24));}
    f=new Ref{Surface=s,Pixels=Raster(s),Mask=new byte[m.W*m.H]};var fp=Raster(frame);for(int y=0;y<m.H;y++)for(int x=0;x<m.W;x++){int i=y*m.W+x,j=i*4;bool cloud=(x>=m.W-108&&x<m.W-9&&y>=m.H-24&& (f.Pixels[j+2]>70||f.Pixels[j+1]>55));bool protect=fp[j+3]>0||cloud||rules.Any(r=>r.Contains(x,y));bool inside=inner.IsVisible(x+.5f,y+.5f);if(!protect&&inside)f.Mask[i]=1;else if(!protect&&!inside&&f.Pixels[j+2]==15&&f.Pixels[j+1]==9&&f.Pixels[j]==40)f.Mask[i]=2;}StarSkin.TrimStarCorners(f.Pixels,f.Mask,m.W,m.H,m.Offset);if(all.Count>48){foreach(var old in all.Values)old.Surface.Dispose();all.Clear();}all.Add(m.Key,f);return f;
   }}
  internal static Bitmap Surface(RealModeGeometry m){return Get(m).Surface;}
  internal static Bitmap Alpha(Bitmap raw,RealModeGeometry m){var f=Get(m);var a=Raster(raw);int bg=0,outside=0;for(int i=0;i<f.Mask.Length;i++){int j=i*4;bool same=Math.Abs(a[j]-f.Pixels[j])<=2&&Math.Abs(a[j+1]-f.Pixels[j+1])<=2&&Math.Abs(a[j+2]-f.Pixels[j+2])<=2;a[j+3]=same&&f.Mask[i]==1?(byte)216:same&&f.Mask[i]==2?(byte)0:(byte)255;if(a[j+3]==216)bg++;if(a[j+3]==0)outside++;}var b=new Bitmap(m.W,m.H,PixelFormat.Format32bppArgb);var d=b.LockBits(new Rectangle(0,0,m.W,m.H),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);try{for(int y=0;y<m.H;y++)Marshal.Copy(a,y*m.W*4,IntPtr.Add(d.Scan0,y*d.Stride),m.W*4);}finally{b.UnlockBits(d);}return b;}
  internal static void Release(){foreach(var f in all.Values)f.Surface.Dispose();all.Clear();if(original!=null)original.Dispose();}
 }

}
