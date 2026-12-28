using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
namespace JiGe {
 internal struct GardenFrame {
   internal int Mode;internal float Time,LookX,LookY;internal bool CodexPreview,Settled;
   internal static readonly float[] Ends={0,2.72f,3.76f,3.24f,5.32f,0,0,0,3.08f};
   internal static readonly float[] Starts={0,0,0,0,0,0,0,0,0};
   internal bool Active {get{return CodexPreview||(Mode>0&&Mode<Ends.Length&&Time<Ends[Mode])||Math.Abs(LookX)>.001f||Math.Abs(LookY)>.001f;}}
 }
 internal static class GardenInteractionInput {
   internal static bool IsClickMode(int mode){return mode==1||mode==2||mode==3||mode==4||mode==8;}
   internal static int ModeForBucket(int bucket){
     if(bucket<0||bucket>=40)throw new ArgumentOutOfRangeException("bucket");
     // Rainbow is exactly 10%; the other four approved actions are 22.5% each.
     if(bucket<4)return 4;
     if(bucket<13)return 1;
     if(bucket<22)return 2;
     if(bucket<31)return 3;
     return 8;
   }
   internal static int ChooseClickMode(Random rng){return ModeForBucket(rng.Next(40));}
   internal static float Clamp(float x,float a,float b){return Math.Max(a,Math.Min(b,x));}
   static bool Ellipse(float x,float y,float cx,float cy,float rx,float ry) {
     float dx=(x-cx)/rx,dy=(y-cy)/ry;return dx*dx+dy*dy<=1;
   }
   internal static int Hit(float x,float y) {
     // The exact approved asset locations (1536 x 1024), not overlay/control bounds.
     if(Ellipse(x,y,.806f,.132f,.068f,.086f))return 1; // ribbon
     if(Ellipse(x,y,.676f,.299f,.035f,.043f)||Ellipse(x,y,.802f,.299f,.036f,.043f)||
        (x>=.636f&&x<=.845f&&y>=.273f&&y<=.325f))return 2; // paws
     if(Ellipse(x,y,.738f,.214f,.111f,.095f)||Ellipse(x,y,.666f,.119f,.042f,.047f))return 3; // face
     if(Ellipse(x,y,.184f,.354f,.116f,.078f))return 4; // rainbow/clouds
     return 0;
   }
   internal static bool DeviceWins(WidgetTile tile,PointF point,float width) {
     return tile!=null&&point.Y>=tile.Y+60-34*GardenRuntime.GardenScale(width)*tile.Size;
   }
   internal static PointF Look(float x,float y) {
     // Calibrate independently of physical size, DPI, zoom, orientation, or device count.
     float dx=(x-.741f)/(x<.741f?.741f:.259f);
     float dy=(y-.222f)/(y<.222f?.222f:.778f);
     return new PointF(Clamp(dx,-1,1),Clamp(dy,-1,1));
   }
 }
 internal struct GardenPose {
   internal float X,Y,Angle,Scale,Hide,Bow,PawLX,PawLY,PawRX,PawRY;
   internal GardenPose(float x,float y,float angle,float scale,float hide,float bow){
     X=x;Y=y;Angle=angle;Scale=scale;Hide=hide;Bow=bow;PawLX=PawLY=PawRX=PawRY=0;
   }
   internal static GardenPose Neutral {get{return new GardenPose(0,0,0,1,0,0);}}
 }
 internal static class GardenInteractionArt {
   // Two immutable surfaces for the visible theme plus, only when needed, one mutable scene.
   // Every idle baseline and every action uses the same approved Codex Face and Paw functions.
   static Bitmap clean,baseline,scene;
   static string path;
   static int currentMode=-1,currentFrame=-1,currentX,currentY;
   internal static bool Allocated{get{return clean!=null||baseline!=null||scene!=null||GardenCodexSource.Allocated;}}
   internal static bool WorkingAllocated{get{return scene!=null||GardenCodexSource.Allocated;}}
   internal static bool TransientAllocated{get{return GardenCodexSource.Allocated;}}
   internal static void ReleaseWorking(bool keepSettledPose=false){
     GardenCodexSource.Release();
     if(!keepSettledPose){
       if(scene!=null)scene.Dispose();
       scene=null;currentMode=currentFrame=-1;currentX=currentY=0;
     }
   }
   internal static void Release(){
     ReleaseWorking();
     if(clean!=null)clean.Dispose();if(baseline!=null)baseline.Dispose();
     clean=baseline=null;path=null;
   }
   static Bitmap Read(LocalTheme skin,string name,int w,int h) {
     var result=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
     using(var input=new MemoryStream(skin.GardenData[name],false))
     using(var img=Image.FromStream(input,true,true))
     using(var g=Graphics.FromImage(result)){
       g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
       g.DrawImage(img,new Rectangle(0,0,w,h));
     }return result;
   }
   static float Smooth(float v){return DockV2.Smooth(GardenInteractionInput.Clamp(v,0,1));}
   static float Blend(float lo,float hi,float x){return Smooth((x-lo)/(hi-lo));}
   static int J(float v){return (int)GardenInteractionInput.Clamp(v+.5f,0,255);}
   static float Mix(float a,float b,float t){return a+(b-a)*t;}
   static Color MixColor(Color a,Color b,float t){
     float aa=Mix(a.A,b.A,t),den=Math.Max(1,aa);
     return Color.FromArgb(J(aa),J(Mix(a.R*a.A,b.R*b.A,t)/den),J(Mix(a.G*a.A,b.G*b.A,t)/den),J(Mix(a.B*a.A,b.B*b.A,t)/den));
   }
   static float CloudLip(float x){return 141+2*Smooth((x-490)/120f)+29*Smooth((x-654)/46f);}
   static Color CloudUnder(Bitmap sky,int x,int y){
     Color a=sky.GetPixel(x,y);
     // The original approved sky extraction has two straight seams under the occluded
     // Kitty silhouette. Continue the adjacent original cloud surface without seams.
     float k=Blend(443,482,x)*(1-Blend(655,699,x));
     if(k<.001f)return a;
     float top=109+26*Smooth((x-465)/155f)-7*Smooth((x-620)/43f)+13*Smooth((x-660)/42f);
     float lip=CloudLip(x),edge=Blend(top-1.1f,top+.9f,y);
     float depth=Blend(top+1,Math.Max(top+4,lip+2),y);
     Color cloud=Color.FromArgb(J(edge*253),J(Mix(250,215,depth)),J(Mix(245,226,depth)),J(Mix(244,243,depth)));
     float blue=Blend(lip-7,lip+5,y);
     float mid=Blend(lip+6,195,y),r=Mix(197,187,mid),g=Mix(228,222,mid),b=Mix(252,253,mid);
     Color fill=Color.FromArgb(J(edge*253),J(r),J(g),J(b));
     return MixColor(a,MixColor(cloud,fill,blue),k);
   }
   static void Prepare(LocalTheme skin,Bitmap original){
     if(path==skin.GardenArchive&&baseline!=null)return;
     Release();
     clean=new Bitmap(768,512,PixelFormat.Format32bppPArgb);
     using(var g=Graphics.FromImage(clean)){
       g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
       g.DrawImage(original,new Rectangle(0,0,768,512));
     }
     using(var sky=Read(skin,"layer-01-sky.png",768,512)){
       for(int y=0;y<205;y++)for(int x=430;x<721;x++){
         Color old=clean.GetPixel(x,y),under=CloudUnder(sky,x,y);
         float a=Smooth((x-430)/35f)*Smooth((721-x)/37f)*Smooth((205-y)/30f);
         float gx=(x-666.5f)/22f,gy=(y-184f)/21f;
         a*=Blend(.55f,1.3f,gx*gx+gy*gy)*(1-Blend(170,204,y));
         int alpha=(int)(old.A+(under.A-old.A)*a+.5f);
         float den=Math.Max(1,alpha);
         int r=(int)((old.R*old.A*(1-a)+under.R*under.A*a)/den+.5f);
         int g=(int)((old.G*old.A*(1-a)+under.G*under.A*a)/den+.5f);
         int b=(int)((old.B*old.A*(1-a)+under.B*under.A*a)/den+.5f);
         clean.SetPixel(x,y,Color.FromArgb(alpha,Math.Min(255,r),Math.Min(255,g),Math.Min(255,b)));
       }
     }
     baseline=(Bitmap)clean.Clone();
     using(var g=Graphics.FromImage(baseline)){
       g.ScaleTransform(.5f,.5f);GardenCodexSource.Paint(g,skin,0,0);
     }
     GardenCodexSource.Release();
     path=skin.GardenArchive;
   }
   // Production never keeps the full 1536x1024 decode after the two smaller
   // immutable native surfaces have been built. Explicit-source QA overload keeps
   // ownership with its caller and never disposes that supplied bitmap.
   internal static Bitmap Frame(LocalTheme skin,GardenFrame f) {
     if(path!=skin.GardenArchive||baseline==null){
       try{Prepare(skin,GardenRuntime.Main(skin));}
       finally{GardenRuntime.Release();}
     }
     return FramePrepared(skin,f);
   }
   internal static Bitmap Frame(LocalTheme skin,Bitmap source,GardenFrame f) {
     Prepare(skin,source);
     return FramePrepared(skin,f);
   }
   static Bitmap FramePrepared(LocalTheme skin,GardenFrame f) {
     if(!f.Active){
       if(WorkingAllocated)ReleaseWorking();
       return baseline;
     }
     int mode=f.Mode;
     // The approved GIF was sampled at 25fps, not authored as discrete keyframes.
     // Its exact original Codex equations are continuous. Live rendering uses the
     // monotonic elapsed time instead of quantising an already jittery UI timer.
     // Keep the original 25fps sample points only for explicit proof exports.
     float t=mode>0?Math.Max(0,f.Time):0;
     if(f.CodexPreview&&mode>0)t=(float)Math.Floor(t*25+.0001f)*.04f;
     int index=mode>0?(int)Math.Round(t*1000):0;
     int px=(int)Math.Round(f.LookX*128),py=(int)Math.Round(f.LookY*128);
     if(mode==0&&px==0&&py==0){
       if(WorkingAllocated)ReleaseWorking();
       return baseline;
     }
     if(scene!=null&&currentMode==mode&&currentFrame==index&&currentX==px&&currentY==py){
       if(f.Settled&&GardenCodexSource.Allocated)ReleaseWorking(true);
       return scene;
     }
     if(scene==null)scene=new Bitmap(768,512,PixelFormat.Format32bppPArgb);
     using(var g=Graphics.FromImage(scene)){
       g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(clean,0,0);
       g.CompositingMode=CompositingMode.SourceOver;g.ScaleTransform(.5f,.5f);
       GardenCodexSource.Paint(g,skin,mode,t,px/128f,py/128f);
     }
     currentMode=mode;currentFrame=index;currentX=px;currentY=py;
     // A stationary pointer pose is a cached still image; no moving timer or decoded bow.
     if(f.Settled&&GardenCodexSource.Allocated)ReleaseWorking(true);
     return scene;
   }
 }
 internal sealed partial class Widget {
   readonly Stopwatch gardenActionClock=new Stopwatch();
   readonly Random gardenRandom=new Random();
   readonly Stopwatch gardenPointerClock=Stopwatch.StartNew();
   int gardenActionMode,gardenPressed,gardenQueued;
   Point gardenPressScreen;
   float gardenLookX,gardenLookY,gardenTargetX,gardenTargetY,gardenActionLookX,gardenActionLookY;
   double gardenPointerAt;
   bool GardenCanInteract {get{return initialized&&!closing&&Visible&&ui!=null&&ui.LayoutTheme==14&&!ui.WindowClickThrough&&ui.Motion>0&&MotionAllowed&&!gameActive&&!DedicatedPanelActive&&dockMotion.Q<.001f&&!dockMotion.Running;}}
   bool GardenNeedsFrame {get{return gardenActionClock.IsRunning||Math.Abs(gardenLookX-gardenTargetX)>.002f||Math.Abs(gardenLookY-gardenTargetY)>.002f;}}
   PointF GardenNormalized(Point p){return new PointF(p.X/Zoom/Math.Max(1,width),GardenRuntime.SceneY(p.Y/Zoom,width,height));}
   int GardenDecoration(Point p){var n=GardenNormalized(p);return GardenInteractionInput.Hit(n.X,n.Y);}
   bool GardenBeginPress(MouseEventArgs e){
     gardenPressed=0;
     if(!GardenCanInteract||e.Button!=MouseButtons.Left)return false;
     // A real visible ring gets priority, but its legacy oversize rectangular hit target
     // extends upward into Kitty paws at one device. Keep all decorative clicks reachable.
     var tile=VisualTileHit(e.Location);
     var point=VisualClientPoint(e.Location);
     if(GardenInteractionInput.DeviceWins(tile,point,width))return false;
     gardenPressed=GardenDecoration(e.Location);
     if(gardenPressed==0)return false;
     gardenPressScreen=PointToScreen(e.Location);return true;
   }
   void GardenFinishPress(MouseEventArgs e){
     int mode=gardenPressed;gardenPressed=0;
     if(mode==0||dragMoved||!GardenCanInteract||e.Clicks>1||e.Button!=MouseButtons.Left)return;
     Point now=PointToScreen(e.Location);
     if(Math.Abs(now.X-gardenPressScreen.X)>Math.Max(4,Pixels(4))||Math.Abs(now.Y-gardenPressScreen.Y)>Math.Max(4,Pixels(4)))return;
     // Every genuine decoration click uses the same approved weighted five-action pool.
     // Device rings and drag gestures never reach this random selector.
     var tile=VisualTileHit(e.Location);
     var point=VisualClientPoint(e.Location);
     if(!GardenInteractionInput.DeviceWins(tile,point,width)&&GardenDecoration(e.Location)!=0)
       GardenStart(GardenInteractionInput.ChooseClickMode(gardenRandom));
   }
   void GardenHover(MouseEventArgs e) {
     if(!GardenCanInteract||dragging||gardenActionClock.IsRunning)return;
     var n=GardenNormalized(e.Location);
     var p=GardenInteractionInput.Look(n.X,n.Y);
     if(Math.Abs(gardenTargetX-p.X)<.002f&&Math.Abs(gardenTargetY-p.Y)<.002f)return;
     if(!GardenNeedsFrame)gardenPointerAt=gardenPointerClock.Elapsed.TotalSeconds;
     gardenTargetX=p.X;gardenTargetY=p.Y;
     uiFrames.Start();
   }
   void GardenLeave() {
     if(!GardenNeedsFrame)gardenPointerAt=gardenPointerClock.Elapsed.TotalSeconds;
     gardenTargetX=gardenTargetY=0;
     if(GardenNeedsFrame&&GardenCanInteract)uiFrames.Start();
     else if(!GardenCanInteract)ResetGardenMotion(false);
   }
   void GardenStart(int mode){
     if(!GardenInteractionInput.IsClickMode(mode))return;
     if(gardenActionClock.IsRunning){gardenQueued=mode;return;}
     gardenActionLookX=gardenLookX;gardenActionLookY=gardenLookY;
     gardenLookX=gardenLookY=gardenTargetX=gardenTargetY=0;
     gardenActionMode=mode;gardenActionClock.Restart();uiFrames.Start();Render();
   }
   void GardenStop(){ResetGardenMotion(true);}
   void ResetGardenMotion(bool releaseAll){
     gardenActionMode=gardenPressed=gardenQueued=0;gardenActionClock.Reset();
     gardenLookX=gardenLookY=gardenTargetX=gardenTargetY=gardenActionLookX=gardenActionLookY=0;
     gardenPointerAt=gardenPointerClock.Elapsed.TotalSeconds;
     if(releaseAll)GardenInteractionArt.Release();else if(GardenInteractionArt.WorkingAllocated)GardenInteractionArt.ReleaseWorking();
   }
   static float GardenFollow(float value,float target,float blend){
     float r=value+(target-value)*blend;return Math.Abs(r-target)<.002f?target:r;
   }
   GardenFrame GardenCurrent(){
     if(!GardenCanInteract){
       if(GardenNeedsFrame||GardenInteractionArt.WorkingAllocated)ResetGardenMotion(false);
       return default(GardenFrame);
     }
     double now=gardenPointerClock.Elapsed.TotalSeconds;
     double dt=Math.Max(0,Math.Min(.09,now-gardenPointerAt));gardenPointerAt=now;
     if(gardenActionClock.IsRunning){
       float elapsed=(float)gardenActionClock.Elapsed.TotalSeconds;
       if(elapsed< GardenFrame.Ends[gardenActionMode])
         return new GardenFrame{Mode=gardenActionMode,Time=elapsed,LookX=gardenActionLookX,LookY=gardenActionLookY};
       gardenActionClock.Reset();gardenActionMode=0;gardenActionLookX=gardenActionLookY=0;
       if(gardenQueued>0){gardenActionMode=gardenQueued;gardenQueued=0;gardenActionClock.Restart();return new GardenFrame{Mode=gardenActionMode};}
       // A completed click stays at the same neutral pose. A new physical mouse move can
       // start real tracking again; no fixed hover motion and no deferred synthetic move.
       GardenInteractionArt.ReleaseWorking();
     }
     float blend=(float)(1-Math.Exp(-dt*15));
     gardenLookX=GardenFollow(gardenLookX,gardenTargetX,blend);
     gardenLookY=GardenFollow(gardenLookY,gardenTargetY,blend);
     return new GardenFrame{LookX=gardenLookX,LookY=gardenLookY,Settled=!GardenNeedsFrame};
   }
 }
}