using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
namespace JiGe{
 internal sealed class NoticeVisualContext{
  internal Rectangle Work,Dock;
  internal DockSide Side=DockSide.None;
  internal WidgetUiPreferences Ui;
  internal DockV2Device[] Selected=new DockV2Device[0];
  internal string Id,Kind="mouse";
  internal float Scale=1;
  internal bool Attach,Animate=true,FallbackDark=true;
  internal Func<bool> StillAttached;
 }
 internal sealed class NoticePlacement{
  internal Rectangle Frame,Final,Dock;
  internal RectangleF LogicalFinal,LogicalDock;
  internal float Scale;
  internal bool Attached;
  internal static DockSide Inferred(Rectangle work,Rectangle a){
   if(a.IsEmpty)return DockSide.None;
   int[] dist={a.Left-work.Left,work.Right-a.Right,a.Top-work.Top,work.Bottom-a.Bottom};
   // When diagonally near a corner, favor the lateral inward/upward placement.
   if(dist[1]<=dist[3]+24 && dist[1]<work.Width/4 && dist[3]<work.Height/3)return DockSide.Right;
   if(dist[0]<=dist[3]+24 && dist[0]<work.Width/4 && dist[3]<work.Height/3)return DockSide.Left;
   int k=0;for(int i=1;i<4;i++)if(dist[i]<dist[k])k=i;return (DockSide)k;
  }
  static int Clamp(int x,int lo,int hi){return Math.Max(lo,Math.Min(hi,x));}
  static Rectangle Candidate(Rectangle safe,Rectangle a,DockSide side,int w,int h,int pad){
   int cx=a.Left+a.Width/2,cy=a.Top+a.Height/2;
   int x=side==DockSide.Right?a.Left-w-pad:side==DockSide.Left?a.Right+pad:cx-w/2;
   int y=side==DockSide.Top?a.Bottom+pad:side==DockSide.Bottom?a.Top-h-pad:cy-h-(pad/2);
   return new Rectangle(Clamp(x,safe.Left,safe.Right-w),Clamp(y,safe.Top,safe.Bottom-h),w,h);
  }
  internal static Rectangle AutoPosition(Rectangle work,Rectangle anchor,DockSide side,int w,int h,int pad,out DockSide chosen){
   int inset=Math.Max(0,Math.Min(pad,Math.Min((work.Width-w)/2,(work.Height-h)/2)));
   var safe=Rectangle.Inflate(work,-inset,-inset);w=Math.Max(1,Math.Min(w,safe.Width));h=Math.Max(1,Math.Min(h,safe.Height));
   var a=Rectangle.Intersect(work,anchor);chosen=DockSide.None;
   if(a.IsEmpty)return new Rectangle(safe.Right-w,safe.Top,w,h);
   if(side==DockSide.None)side=Inferred(work,a);
   var dirs=new[]{side,DockSide.Right,DockSide.Left,DockSide.Bottom,DockSide.Top}.Distinct();
   Rectangle best=Rectangle.Empty;long minOverlap=long.MaxValue;
   foreach(var d in dirs){var r=Candidate(safe,a,d,w,h,pad);var ov=Rectangle.Intersect(r,a);long area=(long)ov.Width*ov.Height;if(area<minOverlap){minOverlap=area;best=r;chosen=d;}if(area==0)return r;}
   return best;
  }
  internal static NoticePlacement Build(Rectangle work,Rectangle dock,float requested,DockSide side,bool attach){
   if(work.Width<10||work.Height<10)throw new ArgumentException("invalid notice work area");
   float z=Math.Max(.35f,Math.Min(2f,requested));z=Math.Max(.025f,Math.Min(z,Math.Min((work.Width-4)/334f,(work.Height-4)/86f)));
   var a=Rectangle.Intersect(work,dock);Rectangle final=Rectangle.Empty;DockSide chosen=DockSide.None;
   // First preserve requested scale and preferred side, then search alternatives, then shrink only when needed.
   for(int trial=0;trial<20;trial++){
    int w=Math.Max(1,(int)Math.Round(334*z)),h=Math.Max(1,(int)Math.Round(86*z)),pad=Math.Max(2,(int)Math.Round(12*z));
    final=AutoPosition(work,a,side,w,h,pad,out chosen);
    if(a.IsEmpty||!final.IntersectsWith(a)||z<=.08f)break;
    z=Math.Max(.025f,z*.84f);
   }
   bool fit=attach&&!a.IsEmpty&&work.Contains(dock)&&Math.Abs(z-requested)<.015f&&!final.IntersectsWith(a)&&side!=DockSide.None;
   Rectangle frame=fit?Rectangle.Union(final,dock):final;
   int margin=Math.Max(3,(int)Math.Ceiling(6*z));frame.Inflate(margin,margin);frame=Rectangle.Intersect(frame,work);
   var local=new RectangleF((final.X-frame.X)/z,(final.Y-frame.Y)/z,334,86);
   var localDock=fit?new RectangleF((dock.X-frame.X)/z,(dock.Y-frame.Y)/z,dock.Width/z,dock.Height/z):new RectangleF(local.Right+12,local.Bottom+12,48,50);
   return new NoticePlacement{Frame=frame,Final=final,Dock=fit?dock:Rectangle.Empty,LogicalFinal=local,LogicalDock=localDock,Scale=z,Attached=fit};
  }
 }
 internal sealed class LowBatteryNoticeWindow:Form{
  readonly UiBatteryNotice notice;
  readonly NoticeVisualContext context;
  readonly NoticePlacement layout;
  readonly DockDib dib=new DockDib();
  readonly Timer timer=new Timer{Interval=100};
  readonly DockFramePump framePump;
  readonly Stopwatch clock=new Stopwatch();
  readonly Action<int> snooze;
  Bitmap backdrop,gardenCard; readonly int hold;
  readonly bool animate,dark;
  bool settled,disposing;int frames,intervals;long lastFrame,totalInterval,maxInterval,totalDraw,maxDraw;
  double Ms(long ticks){return ticks*1000.0/Stopwatch.Frequency;}
  internal string FrameReport {get{return String.Format("draws={0} mean interval={1:F2}ms max={2:F2}ms mean draw/present={3:F2}ms max={4:F2}ms",frames,Ms(totalInterval/Math.Max(1,intervals)),Ms(maxInterval),Ms(totalDraw/Math.Max(1,frames)),Ms(maxDraw));}}
  internal int DrawCount{get{return frames;}}
  internal int SurfaceAllocations{get{return dib.Allocations;}}
  internal bool Settled{get{return settled;}}
  internal NoticePlacement Placement{get{return layout;}}
  internal bool Dark{get{return dark;}}
  internal LowBatteryNoticeWindow(UiBatteryNotice notice,NoticeVisualContext context,Rectangle work,int corner,int seconds,bool game,Action<int> snooze,
      Func<Rectangle,Rectangle,Size,Bitmap> capture=null){
   this.notice=notice;this.context=context??new NoticeVisualContext();this.snooze=snooze;
   if(this.context.Ui==null)this.context.Ui=new WidgetUiPreferences();
   if(this.context.Selected==null)this.context.Selected=new DockV2Device[0];
   if(this.context.Work.Width>0&&this.context.Work.Height>0)work=this.context.Work;
   animate=!game&&this.context.Animate&&SystemInformation.IsMenuAnimationEnabled&&!SystemInformation.HighContrast;
   layout=NoticePlacement.Build(work,this.context.Dock,this.context.Scale,this.context.Side,animate&&this.context.Attach);
   hold=Math.Max(2,Math.Min(30,seconds))*1000;
   StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;AutoScaleMode=AutoScaleMode.None;
   Bounds=layout.Frame;AccessibleName=notice.Sample.Name+" "+notice.Sample.Percent+"% 电量提醒";
   var size=new Size(Math.Max(1,(int)Math.Ceiling(layout.Frame.Width/layout.Scale)),Math.Max(1,(int)Math.Ceiling(layout.Frame.Height/layout.Scale)));
   if(GardenLowBatterySkin.Applies(this.context.Ui))gardenCard=GardenLowBatterySkin.Card(this.context.Ui,this.context.Kind,notice.Sample.Name,notice.Sample.Percent,notice.Level);
   if(gardenCard==null&&!game&&!SystemInformation.HighContrast&&(ThemeCatalog.Adaptive(this.context.Ui.WidgetTheme)||this.context.Ui.BlurStrength>0))
     backdrop=(capture??GlassSourceCapture.CaptureNoticeBackdrop)(layout.Frame,layout.Dock,size);
   dark=this.context.FallbackDark;
   if(backdrop!=null){
    var r=layout.LogicalFinal;double sum=0;int n=0;
    for(int yy=1;yy<=4;yy++)for(int xx=1;xx<=6;xx++){int x=Math.Max(0,Math.Min(backdrop.Width-1,(int)(r.X+r.Width*xx/7))),y=Math.Max(0,Math.Min(backdrop.Height-1,(int)(r.Y+r.Height*yy/5)));var c=backdrop.GetPixel(x,y);sum+=c.R*.2126+c.G*.7152+c.B*.0722;n++;}
    dark=!DesktopGlass.DarkGlyph(sum/Math.Max(1,n),false);
   }
   framePump=new DockFramePump(this,TickFrame);timer.Tick+=delegate{TickFrame();};
   // Preserve the existing snooze action without adding buttons to the approved B layout.
   var menu=new ContextMenuStrip();
   foreach(int m in new[]{10,30,60}){int value=m;menu.Items.Add("暂停 "+m+" 分钟",null,delegate{if(this.snooze!=null)this.snooze(value);Close();});}
   menu.Items.Add("关闭提醒",null,delegate{Close();});ContextMenuStrip=menu;
  }
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x80000|0x08000000|0x80;return c;}}
  protected override void WndProc(ref Message m){
   if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
   if(m.Msg==0x84){long n=m.LParam.ToInt64();var p=new Point((short)(n&65535),(short)((n>>16)&65535));m.Result=new IntPtr(settled&&layout.Final.Contains(p)?1:-1);return;}
   base.WndProc(ref m);
  }
  protected override void OnShown(EventArgs e){
   base.OnShown(e);clock.Start();TickFrame();if(!IsDisposed&&!settled)framePump.Start();
  }
  internal void PaintFrame(Graphics g,float t){
      g.CompositingMode=CompositingMode.SourceCopy;g.Clear(Color.Transparent);g.CompositingMode=CompositingMode.SourceOver;
      g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
      g.ScaleTransform(layout.Scale,layout.Scale);
      WidgetArt.DrawNoticeModeB(g,backdrop,layout.LogicalFinal,layout.LogicalDock,context.Selected,context.Id,t,context.Ui,dark,context.Kind,notice.Sample.Name,notice.Sample.Percent,notice.Level,gardenCard,context.Side==DockSide.None?DockSide.Right:context.Side);
      g.Flush(FlushIntention.Sync);
  }
  void TickFrame(){
   if(disposing||IsDisposed)return;
   // If the desktop marker moves or is revealed during the short attachment,
   // stop rather than draw an orphaned link to its old location.
   if(layout.Attached&&!settled&&context.StillAttached!=null&&!context.StillAttached()){Close();return;}
   float t=layout.Attached&&animate?Math.Min(1,(float)clock.Elapsed.TotalMilliseconds/768f):1;
   if(!settled){
    try{
     long stamp=Stopwatch.GetTimestamp();if(lastFrame!=0){long delta=stamp-lastFrame;intervals++;totalInterval+=delta;maxInterval=Math.Max(maxInterval,delta);}lastFrame=stamp;
     var image=dib.Ensure(layout.Frame.Width,layout.Frame.Height);
     using(var g=Graphics.FromImage(image)){
      PaintFrame(g,t);
     }
     if(!dib.Present(Handle,layout.Frame)){Close();return;}frames++;long draw=Stopwatch.GetTimestamp()-stamp;totalDraw+=draw;maxDraw=Math.Max(maxDraw,draw);
    }catch(System.ComponentModel.Win32Exception){Close();return;}catch(ArgumentException){Close();return;}catch(System.Runtime.InteropServices.ExternalException){Close();return;}
    if(t>=1){settled=true;framePump.Stop();clock.Restart();timer.Start();}
   }else if(clock.ElapsedMilliseconds>=hold)Close();
  }
  protected override void OnFormClosed(FormClosedEventArgs e){timer.Stop();framePump.Stop();base.OnFormClosed(e);}
  protected override void Dispose(bool disposing){
   if(disposing&&!this.disposing){this.disposing=true;timer.Stop();timer.Dispose();framePump.Dispose();dib.Dispose();if(gardenCard!=null){gardenCard.Dispose();gardenCard=null;}if(backdrop!=null){backdrop.Dispose();backdrop=null;}if(ContextMenuStrip!=null)ContextMenuStrip.Dispose();}
   base.Dispose(disposing);
  }
 }
 partial class Widget{
  DockV2Device[] noticePresentedDock=new DockV2Device[0];
  int noticePresentedTheme=-1,noticePresentedStyle=-1;
  Rectangle noticePresentedRect;
  void RememberNoticeDock(DockV2Device[] chosen,Rectangle rect){
   if(!dockCollapsed||dockMotion.Running){noticePresentedRect=Rectangle.Empty;return;}
   noticePresentedDock=chosen.Select(d=>new DockV2Device{Id=d.Id,Kind=d.Kind,Percent=d.Percent,Audio=d.Audio,Cached=d.Cached,GlobalIndex=d.GlobalIndex}).ToArray();
   noticePresentedTheme=ui.WidgetTheme;noticePresentedStyle=ui.EffectiveDockStyle;noticePresentedRect=rect;
  }
  NoticeVisualContext NoticePosition(){
   var work=UiWorkingArea();Rectangle mark=dockCollapsed&&!dockFrame.IsEmpty?dockFrame:Bounds;
   // Use the actual window's monitor including negative-origin secondary displays.
   if(!mark.IsEmpty)work=Screen.FromRectangle(mark).WorkingArea;
   return new NoticeVisualContext{Work=work,Dock=Rectangle.Intersect(work,mark),Side=dockCollapsed?dockSide:DockSide.None,Scale=Zoom,Animate=MotionAllowed};
  }
  NoticeVisualContext NoticeVisual(UiBatteryNotice notice){
   var actual=devices.FirstOrDefault(d=>UiBatterySample.KeyFor(d.Id)==notice.Sample.DeviceKey);
   var latest=actual==null?null:UiBatterySample.From(actual,DateTime.UtcNow);
   if(latest==null||latest.Charging==true||latest.Percent!=notice.Sample.Percent)return null;
   var r=NoticePosition();r.Ui=WidgetUiPreferences.Decode(ui.Encode());r.Kind=actual==null?"mouse":actual.Kind;
   r.Id=actual==null?"":actual.Id;r.FallbackDark=desktopGlass.Foreground.IsEmpty||desktopGlass.Foreground.R>128;
   if(gameActive||actual==null||!Visible||!DockEligible()||dockSide==DockSide.None||!dockCollapsed||dockMotion.Running||dockDPrevious!=null||noticePresentedRect!=dockFrame||noticePresentedRect.IsEmpty||
      noticePresentedTheme!=ui.WidgetTheme||noticePresentedStyle!=ui.EffectiveDockStyle)return r;
   int style=ui.EffectiveDockStyle;bool found=noticePresentedDock.Any(d=>d.Id==actual.Id);
   // An unshown device may emit from an aggregate emblem/light trace, never
   // from some other device's specific battery ring/dot or pinned low-priority slot.
   if(!found&&style!=0&&style!=4&&style!=5&&!(style>=6&&style<=8))return r;
   r.Attach=true;r.Dock=noticePresentedRect;r.Work=Screen.FromRectangle(r.Dock).WorkingArea;r.Selected=noticePresentedDock;
   var original=r.Dock;var theme=ui.WidgetTheme;var originalSide=dockSide;r.Side=originalSide;
   r.StillAttached=()=>!closing&&!gameActive&&Visible&&dockCollapsed&&!dockMotion.Running&&dockSide==originalSide&&dockFrame==original&&ui.WidgetTheme==theme&&ui.EffectiveDockStyle==style;
   return r;
  }
 }
}
