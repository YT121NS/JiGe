using System.IO;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace JiGe {
    internal static class WidgetEdge {
        internal static Rectangle Capsule(Rectangle normal,Rectangle area,int shortSide,int longSide) {
            if(normal.Width<1 || normal.Height<1 || area.Width<1 || area.Height<1)return Rectangle.Empty;
            int[] distances={Math.Abs(normal.Left-area.Left),Math.Abs(area.Right-normal.Right),
                Math.Abs(normal.Top-area.Top),Math.Abs(area.Bottom-normal.Bottom)};
            int side=0;
            for(int i=1;i<distances.Length;i++)if(distances[i]<distances[side])side=i;
            if(distances[side]>Math.Max(14,shortSide+6))return Rectangle.Empty;
            int cx=normal.Left+normal.Width/2,cy=normal.Top+normal.Height/2;
            if(side<2) {
                int y=Math.Max(area.Top,Math.Min(cy-longSide/2,area.Bottom-longSide));
                return new Rectangle(side==0?area.Left:area.Right-shortSide,y,shortSide,longSide);
            }
            int x=Math.Max(area.Left,Math.Min(cx-longSide/2,area.Right-longSide));
            return new Rectangle(x,side==2?area.Top:area.Bottom-shortSide,longSide,shortSide);
        }
    }

    internal sealed partial class Widget {
        bool dockCollapsed,dockLift;
        readonly Timer dockTimer=new Timer{Interval=35};
        readonly DockDib dockBuffer=new DockDib();
        DockFramePump dockPump;
        Bitmap dockOpenImage;
        readonly System.Diagnostics.Stopwatch dockClock=System.Diagnostics.Stopwatch.StartNew();
        readonly DockV2Motion dockMotion=new DockV2Motion();
        DockSide dockSide=DockSide.None;
        Rectangle dockFrame,dockWork,dockScreen,normalDockBounds;
        PointF dockPin;
        float dockFrameZoom=0;
        long leaveSince=-1,nearSince=-1,swapSince;
        DockV2Device dockDCurrent,dockDPrevious;
        bool dockPressed,dockSuppressed;
        Point dockDragPointer; PointF dockDragPin;
        MiniHitTarget[] dockHitTargets=new MiniHitTarget[0];
        Rectangle dockHitFrame;
        float dockHitZoom=1;
        string DockMiniHit(Point pointer) {
            if(dockHitTargets.Length==0 || dockHitFrame.IsEmpty)return null;
            return MiniHitRouting.Nearest(dockHitTargets,new PointF((pointer.X-dockHitFrame.Left)/dockHitZoom,(pointer.Y-dockHitFrame.Top)/dockHitZoom));
        }
        float correctionW,correctionH; long correctionAt;
        SizeF lastDockSize;
        ToolStripMenuItem dockChoice,dockOff;

        void WireDockV2() {
            dockPump=new DockFramePump(this,TickDock);
            dockTimer.Tick+=delegate {if(!dockPump.Active)TickDock();};
            dockChoice=Add("收起样式",null);
            RebuildDockChoices(false);
            dockOff=Add("关闭边缘隐藏",delegate {
                var live=WidgetUiPreferences.Load();live.EdgeAutoHide=false;
                if(live.Save())LoadWidgetUi(true);
            });
            menu.Opening+=delegate {
                dockChoice.Visible=dockOff.Visible=ui.EdgeAutoHide;
                RebuildDockChoices(WidgetUiPreferences.HasSpecialDockStyles(ui.WidgetTheme));CheckOptions(dockChoice,ui.EffectiveDockStyle);
                nearSince=-1;leaveSince=-1;
            };
        }
        void RebuildDockChoices(bool special){
            if(ui.LayoutTheme==14){
                if(dockChoice.DropDownItems.Count==3)return;
                var previous=dockChoice.DropDownItems.Cast<ToolStripItem>().ToArray();dockChoice.DropDownItems.Clear();foreach(var item in previous)item.Dispose();
                for(int i=6;i<=8;i++)AddOption(dockChoice,DockV2.StyleName(i),i,n=>{var live=WidgetUiPreferences.Load();live.SetEffectiveDockStyle(n);if(live.Save())LoadWidgetUi(true);});
                return;
            }
            int count=special?6:4;if(dockChoice.DropDownItems.Count==count){if(count==6&&ui.WidgetTheme==13){dockChoice.DropDownItems[4].Text="星环专属";dockChoice.DropDownItems[5].Text="火箭·星门跃迁";}else if(count==6){dockChoice.DropDownItems[4].Text=DockV2.StyleName(4);dockChoice.DropDownItems[5].Text=DockV2.StyleName(5);}return;}
            var old=dockChoice.DropDownItems.Cast<ToolStripItem>().ToArray();
            dockChoice.DropDownItems.Clear();foreach(var item in old)item.Dispose();
            for(int i=0;i<count;i++)AddOption(dockChoice,ui.WidgetTheme==13&&i>=4?(i==4?"星环专属":"火箭·星门跃迁"):DockV2.StyleName(i),i,n=>{
                var live=WidgetUiPreferences.Load();live.SetEffectiveDockStyle(n);
                if(live.Save())LoadWidgetUi(true);
            });
        }
        void StopDockV2() {
            dockTimer.Stop();dockTimer.Dispose();
            if(dockPump!=null)dockPump.Dispose();
            dockBuffer.Dispose();ReleaseDockOpenImage();
        }
        void ReleaseDockOpenImage() {if(dockOpenImage!=null){dockOpenImage.Dispose();dockOpenImage=null;}}
        void CaptureDockOpenImage() {
            ReleaseDockOpenImage();
            ApplyPowerFrames();
            dockOpenImage=WidgetArt.Render(width,height,Zoom,ui.Opacity,leaving.Concat(tiles),emptyAlpha,"",null,ui,uiPage,uiPages,
                feedback,1,0,0,false,ui.BlurStrength==0 && ui.WidgetTheme!=3 && ui.WidgetTheme!=5?null:desktopGlass.Frame,
                null,0,true,SystemInformation.HighContrast?Color.Empty:desktopGlass.Foreground,deviceForeground:DeviceGlassInk);
        }
        DockV2Device[] DockPool() {
            return OrderedTiles().Select((d,i)=>{
                var item=DockV2Device.From(d,UiThumbnail(d.Id));
                if(item!=null){item.PowerFrame=DevicePowerFrame(d);item.GlobalIndex=i;}
                return item;
            }).Where(d=>d!=null).ToArray();
        }
        bool DockHasData() {return OrderedTiles().Any(d=>DockV2Device.From(d,null)!=null);}
        bool DockEligible() {return !closing && Visible && ui!=null && ui.EdgeAutoHide && !dockSuppressed &&
            !WidgetInteraction.HideForGame(gameActive,ui.AutoHideGame) && DockHasData();}
        bool DockBlocked() {if(candidateLiveCheck&&candidateEdgeOpening)return true;
            return DedicatedPanelActive || PendingDedicatedDock || dragging || sortDragging!=null || dockPressed || menu.Visible ||
                (quickCenter!=null && !quickCenter.IsDisposed && quickCenter.Visible) ||
                (controlPanel!=null && !controlPanel.IsDisposed && controlPanel.Visible && controlPanel.DockBlocksCollapse) ||
                (gameActive && ui.AutoHideGame && !Visible);
        }
        Rectangle NormalDock() {return new Rectangle(Position(),new Size(Pixels(width),Pixels(height)));}
        void SyncDock(bool reposition) {
            if(!DockEligible() || dragging || dockPressed)return;
            var normal=NormalDock();var screen=Screen.FromRectangle(normal);var work=screen.WorkingArea;dockScreen=screen.Bounds;
            var side=DockV2.Edge(normal,work,Pixels(24),dockSide);
            if(side==DockSide.None) {
                dockSide=DockSide.None;dockMotion.Reset();dockCollapsed=false;dockFrame=Rectangle.Empty;
                leaveSince=nearSince=-1;dockTimer.Stop();SetDockLift(false);return;
            }
            if(side!=dockSide || dockWork!=work || Math.Abs(dockFrameZoom-Zoom)>.001f || normal!=normalDockBounds) {
                bool monitor=work!=dockWork || Math.Abs(dockFrameZoom-Zoom)>.001f;
                dockSide=side;dockWork=work;dockFrameZoom=Zoom;
                dockPin=new PointF(normal.Left+normal.Width/2f,normal.Top+normal.Height/2f);
                if(reposition && (dockMotion.Q==0 || monitor))PlaceDockOpen();
                normalDockBounds=NormalDock();
            }
            if(!dockTimer.Enabled)dockTimer.Start();
        }
        void PlaceDockOpen() {
            if(dockSide==DockSide.None || dockWork.IsEmpty)return;
            var r=DockOrbit.Place(dockWork,dockPin,new SizeF(width,height),dockSide,0,Zoom);
            SetAnchor(r.Location,dockWork);
            normalDockBounds=NormalDock();
        }
        void SetDockLift(bool top) {
            if(dockLift==top)return;
            dockLift=top;ApplyWidgetLayer();
        }
        void ResetDockDraw() {
            bool hadPocket=dockCollapsed || dockMotion.Q>0;
            dockMotion.Reset();dockCollapsed=false;dockFrame=Rectangle.Empty;dockSide=DockSide.None;
            dockHitTargets=new MiniHitTarget[0];dockHitFrame=Rectangle.Empty;
            SetDockLift(false);if(hadPocket)ApplyWidgetLayer();
            leaveSince=nearSince=-1;dockTimer.Stop();dockDPrevious=null;
            if(dockPump!=null && dockPump.Active)dockPump.Stop();
            ReleaseDockOpenImage();
        }
        void DockMoveTo(bool open) {
            // Remain above the foreground app while the user opens a visible capsule.
            if(!open || dockMotion.Q>0)SetDockLift(true);
            bool portal=ui.WidgetTheme==13&&ui.EffectiveDockStyle==5;int maxAdvance=portal?24:0;long now=dockClock.ElapsedMilliseconds;bool reversing=dockMotion.Running && dockMotion.Open!=open;
            if(reversing) {
                dockMotion.Tick(now,maxAdvance);
                var pool=DockPool();var choice=DockV2.Select(pool,ui.EffectiveDockStyle,ui.DockCount,ui.EffectiveDockStyle==3?new[]{ui.DockFocus}:ui.DockPins,dockDCurrent==null?null:dockDCurrent.Id);
                var closed=DockV2.ClosedSize(ui.EffectiveDockStyle,choice.Length,dockSide,ui.LayoutTheme);
                var page=tiles.Select(t=>pool.FirstOrDefault(d=>d.Id==t.Device.Id)).Where(d=>d!=null).ToArray();
                var layout=page.Select(d=>{var tile=tiles.First(x=>x.Device.Id==d.Id);return new PointF(tile.X-width/2,tile.Y+60-height/2);}).ToArray();
                var baseline=DockV2.TransitSize(new SizeF(width,height),closed,dockMotion.Q,0,open,ui.Motion,ui.EffectiveDockStyle,ui.LayoutTheme,dockSide,page,choice,layout);
                correctionW=lastDockSize.Width-baseline.Width;correctionH=lastDockSize.Height-baseline.Height;correctionAt=now;
            } else correctionW=correctionH=0;
            if(!reversing || dockOpenImage==null)CaptureDockOpenImage();
            if(ui.LayoutTheme==14)GardenDockNative.PrepareTransition(ui);
            if(portal||ui.LayoutTheme==14)now=dockClock.ElapsedMilliseconds; // Start the clock only after source snapshot and PNG preparation.
            dockMotion.Reverse(open,now,MotionAllowed?ui.Motion:0,ui.LayoutTheme!=14&&DockV2.Special(ui.EffectiveDockStyle,ui.LayoutTheme)?560:0,maxAdvance);
            if(dockMotion.Running)dockPump.Start();
            if(open && !(ui.WidgetTheme==13&&ui.EffectiveDockStyle==5))PlaceDockOpen();
            dockCollapsed=dockMotion.Q>.99f && !dockMotion.Running;
            if(!dockTimer.Enabled)dockTimer.Start();
            Render();
        }
        void TickDock() {
            if(!DockEligible()) {
                bool was=dockMotion.Q>0 || dockMotion.Running;
                ResetDockDraw();
                if(was && Visible)Render();
                return;
            }
            if(DedicatedPanelActive){leaveSince=nearSince=-1;return;}
            SyncDock(true);
            if(dockSide==DockSide.None)return;
            long now=dockClock.ElapsedMilliseconds;
            bool wasAnimating=dockMotion.Running;
            bool redraw=dockMotion.Tick(now,ui.WidgetTheme==13&&ui.EffectiveDockStyle==5?24:0);
            if(!dockMotion.Running && dockPump.Active)dockPump.Stop();
            int interval=dockMotion.Running || dockDPrevious!=null?16:dockCollapsed?30:50;
            if(dockTimer.Interval!=interval)dockTimer.Interval=interval;
            dockCollapsed=dockMotion.Q>.99f && !dockMotion.Running;
            if(dockCollapsed && !TopMost)ApplyWidgetLayer();
            if(redraw || dockDPrevious!=null)Render();
            if(wasAnimating&&!dockMotion.Running && !dockCollapsed)RefreshSettledGlass();
            if(DockBlocked()) {leaveSince=nearSince=-1;return;}
            if(dockMotion.Q>0 || dockMotion.Running && !dockMotion.Open) {
                var hit=dockFrame.IsEmpty?Bounds:dockFrame;
                bool near=DockV2.EdgeHoverArea(hit,dockScreen,dockSide,Zoom).Contains(Cursor.Position);
                if(!near){bool was=nearSince>=0;nearSince=-1;if(was&&dockCollapsed&&DockV2.Special(ui.EffectiveDockStyle,ui.LayoutTheme))Render();}
                else if(ui.DockTrigger==0) {
                    if(nearSince<0)nearSince=now;
                    if(dockCollapsed&&DockV2.Special(ui.EffectiveDockStyle,ui.LayoutTheme)&&now-nearSince<240)Render();
                    if(now-nearSince>=ui.DockApproach && !dockMotion.Open)DockMoveTo(true);
                }
                if(dockMotion.Running && dockMotion.Open && !near && !NormalDock().Contains(Cursor.Position)) {
                    if(leaveSince<0)leaveSince=now;
                    if(now-leaveSince>=Math.Max(45,Math.Min(ui.DockDelay,120)))DockMoveTo(false);
                } else leaveSince=-1;
            } else {
                if(DockV2.EdgeHoverArea(NormalDock(),dockScreen,dockSide,Zoom).Contains(Cursor.Position)){leaveSince=-1;nearSince=-1;return;}
                if(leaveSince<0)leaveSince=now;
                if(now-leaveSince>=ui.DockDelay){leaveSince=-1;DockMoveTo(false);}
            }
        }
        void OpenDock() { if(!dockTimer.Enabled && DockEligible())SyncDock(true); }
        bool DockPress(MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left)return false;
            dockSuppressed=(ModifierKeys&Keys.Shift)!=0;
            if(dockMotion.Q<.1f || ui.WindowClickThrough)return false;
            dockPressed=true;dockDragPin=dockPin;dockDragPointer=PointToScreen(e.Location);
            Capture=true;return true;
        }
        bool DockDrag(MouseEventArgs e) {
            if(!dockPressed)return false;
            var p=Cursor.Position;
            int dx=p.X-dockDragPointer.X,dy=p.Y-dockDragPointer.Y;
            int threshold=Math.Max(4,Pixels(4));
            if(Math.Abs(dx)<=threshold && Math.Abs(dy)<=threshold)return true;
            dragMoved=true;
            if(settings.Locked)return true;
            bool horizontal=DockV2.Across(dockSide);
            int cross=horizontal?dy:dx;
            if(dockSuppressed || Math.Abs(cross)>Pixels(34) || !Screen.FromPoint(p).WorkingArea.Equals(dockWork)) {
                dockPressed=false;Capture=false;
                ResetDockDraw();dockSuppressed=(ModifierKeys&Keys.Shift)!=0;
                var nextArea=Screen.FromPoint(p).WorkingArea;
                var next=Clamp(new Point(p.X-Pixels(width)/2,p.Y-Pixels(height)/2),nextArea);
                SetAnchor(next,nextArea);dragging=true;windowStart=next;dragStart=p;dragMoved=true;Capture=true;
                Render();return true;
            }
            dockPin=new PointF(dockDragPin.X+(horizontal?dx:0),dockDragPin.Y+(horizontal?0:dy));
            var planned=DockV2.Place(dockWork,dockPin,new SizeF(width,height),dockSide,0,Zoom);
            dockPin=new PointF(planned.Left+planned.Width/2f,planned.Top+planned.Height/2f);
            PlaceDockOpen();Render();return true;
        }
        void DockRelease(MouseEventArgs e) {
            if(!dockPressed || e.Button!=MouseButtons.Left)return;
            dockPressed=false;Capture=false;
            var pointer=PointToScreen(e.Location);
            int threshold=Math.Max(4,Pixels(4));
            if(!dragMoved && Math.Abs(pointer.X-dockDragPointer.X)<=threshold && Math.Abs(pointer.Y-dockDragPointer.Y)<=threshold) {
                leaveSince=-1;DockMoveTo(true);
            } else {PlaceDockOpen();SaveSettings();}
        }
        internal static Rectangle PortalFrame(Rectangle open,Rectangle shut,float q){
            // DockV2Motion has already eased q. Interpolate the actual physical edges once.
            return Rectangle.FromLTRB((int)Math.Round(open.Left+(shut.Left-open.Left)*(double)q),
                (int)Math.Round(open.Top+(shut.Top-open.Top)*(double)q),
                (int)Math.Round(open.Right+(shut.Right-open.Right)*(double)q),
                (int)Math.Round(open.Bottom+(shut.Bottom-open.Bottom)*(double)q));
        }
        bool RenderDock() {
            if(!DockEligible()) {ResetDockDraw();return false;}
            SyncDock(true);
            if(dockSide==DockSide.None || (dockMotion.Q==0&&!dockMotion.Running)) {
                ReleaseDockOpenImage();if(ui.LayoutTheme==14)GardenDockNative.Release();dockHitTargets=new MiniHitTarget[0];dockHitFrame=Rectangle.Empty;return false;
            }
            var pool=DockPool(); if(pool.Length==0){ResetDockDraw();return false;}
            string oldId=dockDCurrent==null?null:dockDCurrent.Id;
            var chosen=DockV2.Select(pool,ui.EffectiveDockStyle,ui.DockCount,ui.EffectiveDockStyle==3?new[]{ui.DockFocus}:ui.DockPins,oldId);
            long now=dockClock.ElapsedMilliseconds;
            if(ui.EffectiveDockStyle==3 && chosen.Length>0) {
                if(dockCollapsed && dockDCurrent!=null && dockDCurrent.Id!=chosen[0].Id && MotionAllowed) {dockDPrevious=dockDCurrent;swapSince=now;}
                dockDCurrent=chosen[0];
            } else dockDPrevious=dockDCurrent=null;
            float cross=dockDPrevious==null?1:DockV2.Smooth((now-swapSince)/180f);
            if(cross>=1)dockDPrevious=null;
            float q=dockMotion.Q,t=dockMotion.Phase;
            var closed=DockV2.ClosedSize(ui.EffectiveDockStyle,chosen.Length,dockSide,ui.LayoutTheme);

            var page=tiles.Select(tile=>{
                var d=pool.FirstOrDefault(x=>x.Id==tile.Device.Id);
                if(d!=null)d.SourceTile=tile;
                return d;
            }).Where(d=>d!=null).ToArray();
            var layout=page.Select(d=>{
                var tile=tiles.First(x=>x.Device.Id==d.Id);
                return new PointF(tile.X-width/2,tile.Y+60-height/2);
            }).ToArray();
            var size=DockV2.TransitSize(new SizeF(width,height),closed,q,t,dockMotion.Open,ui.Motion,ui.EffectiveDockStyle,ui.LayoutTheme,dockSide,page,chosen,layout);
            float finish=DockV2.EndpointBlend(q);
            float correction=(1-DockV2.Smooth((now-correctionAt)/100f))*(1-finish);
            size.Width=Math.Max(2,size.Width+correctionW*correction);size.Height=Math.Max(2,size.Height+correctionH*correction);
            var before=normalDockBounds;
            bool special=DockV2.Special(ui.EffectiveDockStyle,ui.LayoutTheme);
            lastDockSize=size;
            bool portal=ui.WidgetTheme==13&&ui.EffectiveDockStyle==5;
            if(portal){
                var shut=DockOrbit.PlaceLive(dockWork,dockScreen,dockPin,closed,dockSide,1,Zoom);
                dockFrame=PortalFrame(before,shut,q);
                lastDockSize=new SizeF(dockFrame.Width/Zoom,dockFrame.Height/Zoom);
            }else dockFrame=DockV2.EndpointFrame(DockOrbit.PlaceLive(dockWork,dockScreen,dockPin,size,dockSide,q,Zoom),before,finish);
            // Paint one live shape for the entire moving segment. Refresh the
            // exact ordinary bitmap only after geometry/content have both settled.
            if(portal ? dockOpenImage==null : DockV2.VisualProgress(q)<=.000001f)CaptureDockOpenImage();
            var logical=new SizeF(dockFrame.Width/Zoom,dockFrame.Height/Zoom);
            float visual=DockV2.VisualProgress(q);
            var nextHits=special?new MiniHitTarget[0]:(ui.WidgetTheme==13&&q>=.78f?StarEdgePreview.HiddenHits(logical,ui.EffectiveDockStyle,dockSide,chosen):MiniHitRouting.DockTargets(logical,ui.EffectiveDockStyle,dockSide,visual,page,chosen,layout,ui.WidgetTheme));
            try {
                var bitmap=dockBuffer.Ensure(Math.Max(Pixels(width)+Pixels(16),dockFrame.Width),Math.Max(Pixels(height)+Pixels(12),dockFrame.Height));
                using(var g=Graphics.FromImage(bitmap)) {
                    DrawDockFrame(g,dockFrame,logical,q,page,chosen,cross,layout,finish,before);
                    g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                }
                if(!dockBuffer.Present(Handle,dockFrame,!dockMotion.Running))throw new System.ComponentModel.Win32Exception();
            } catch(System.ComponentModel.Win32Exception) {
                using(var image=new Bitmap(dockFrame.Width,dockFrame.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) {
                    using(var g=Graphics.FromImage(image))DrawDockFrame(g,dockFrame,logical,q,page,chosen,cross,layout,finish,before);
                    WidgetArt.Present(Handle,image,dockFrame.Location);
                }
            }
            dockHitTargets=nextHits;dockHitFrame=dockFrame;dockHitZoom=Zoom;RememberNoticeDock(chosen,dockFrame);
            if(candidateEdgeOnly)CandidateRecordPortal(dockFrame);
            if(candidateLiveCheck&&ui.WidgetTheme==13&&dockMotion.Running&&((candidateDockFrameNo++%3==0)||(candidateEdgeOnly&&ui.Layout==3&&dockSide==DockSide.Right))){string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"实际程序回归");Directory.CreateDirectory(path);
             int n=candidateDockFrameNo;if(!candidateEdgeOnly)CaptureCandidateDesktop(dockFrame,Path.Combine(path,"桌面实机-边缘-"+dockSide+"-"+n.ToString("D3")+".png"));
             var img=dockBuffer.Ensure(Math.Max(2,dockFrame.Width),Math.Max(2,dockFrame.Height)).Clone(new Rectangle(0,0,dockFrame.Width,dockFrame.Height),System.Drawing.Imaging.PixelFormat.Format32bppPArgb);if(candidateEdgeOnly){string name="L"+ui.Layout+"-"+dockSide+"-"+(dockMotion.Open?"open":"close")+"-"+n.ToString("D3")+".png";candidatePortalFrames.Add(Tuple.Create(name,img));}else using(img)img.Save(Path.Combine(path,"透明原帧-边缘-"+dockSide+"-"+n.ToString("D3")+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            return true;
        }
        int candidateDockFrameNo;
        float SpecialDockPulse(){
            if(!MotionAllowed||!DockV2.Special(ui.EffectiveDockStyle,ui.LayoutTheme))return 0;
            if(dockMotion.Open&&dockMotion.Running)return (float)Math.Sin(Math.PI*DockV2.Clamp(dockMotion.Phase/.34f));
            if(nearSince<0||!dockCollapsed)return 0;
            return (float)Math.Sin(Math.PI*DockV2.Clamp((dockClock.ElapsedMilliseconds-nearSince)/210f));
        }
        void DrawDockFrame(Graphics g,Rectangle frame,SizeF logical,float q,DockV2Device[] page,DockV2Device[] chosen,
                float cross,PointF[] layout,float finish,Rectangle normal) {
            DrawDockComposition(g,frame,logical,Zoom,ui,dockSide,q,page,chosen,dockDPrevious,cross,layout,finish,normal,dockOpenImage,
                ui.BlurStrength==0&&ui.WidgetTheme!=3&&ui.WidgetTheme!=5?null:desktopGlass.Frame,SystemInformation.HighContrast?Color.Empty:desktopGlass.Foreground,SpecialDockPulse(),new SizeF(width,height),uiPage,uiPages,feedback,DeviceGlassInk,ui.WidgetTheme==13?(Rectangle?)DockOrbit.PlaceLive(dockWork,dockScreen,dockPin,DockV2.ClosedSize(ui.EffectiveDockStyle,chosen.Length,dockSide,ui.LayoutTheme),dockSide,1,Zoom):null,dockMotion.Open);
        }
        // Shared by the real desktop widget and the hardware-free native acceptance host.
        // Tests present these exact bytes using the same DockDib, rather than redrawing a mock.
        internal static void DrawDockComposition(Graphics g,Rectangle frame,SizeF logical,float zoom,WidgetUiPreferences ui,DockSide side,float q,DockV2Device[] page,DockV2Device[] chosen,DockV2Device old,
                float cross,PointF[] layout,float finish,Rectangle normal,Image openImage,Image background,Color ink,float pulse=0,SizeF exactOpenLogical=default(SizeF),int pageIndex=0,int pages=1,string info=null,Func<string,Color> deviceForeground=null,Rectangle? starShut=null,bool opening=true) {
            var saved=g.Save();
            g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            using(var clear=new SolidBrush(Color.Transparent))g.FillRectangle(clear,0,0,frame.Width,frame.Height);
            g.Restore(saved);
            if(ui.WidgetTheme==13){var cs=DockV2.ClosedSize(ui.EffectiveDockStyle,chosen.Length,side,13);var sr=starShut??new Rectangle(side==DockSide.Left?frame.Left:side==DockSide.Right?frame.Right-(int)Math.Round(cs.Width*zoom):frame.Left+(frame.Width-(int)Math.Round(cs.Width*zoom))/2,side==DockSide.Top?frame.Top:side==DockSide.Bottom?frame.Bottom-(int)Math.Round(cs.Height*zoom):frame.Top+(frame.Height-(int)Math.Round(cs.Height*zoom))/2,(int)Math.Round(cs.Width*zoom),(int)Math.Round(cs.Height*zoom));StarEdgePreview.DrawIntegrated(g,frame,zoom,ui.EffectiveDockStyle,side,q,opening,normal,sr,openImage,chosen);return;}
            float visual=DockV2.VisualProgress(q);
            if(ui.LayoutTheme==14){
                if(visual<=.000001f&&frame==normal&&openImage!=null&&openImage.Size==frame.Size){g.DrawImageUnscaled(openImage,0,0);return;}
                if(exactOpenLogical.IsEmpty)exactOpenLogical=new SizeF(normal.Width/zoom,normal.Height/zoom);
                GardenDockNative.Draw(g,logical,zoom,ui,side,visual,page,chosen,layout,exactOpenLogical,openImage);return;
            }
            GardenDockNative.Release();
            // The only static image is the one-to-one ordinary renderer after
            // the entire moving shape and its tile geometry have converged.
            if(visual<=.000001f&&frame==normal&&openImage!=null&&openImage.Size==frame.Size){
                g.DrawImageUnscaled(openImage,0,0);return;
            }
            if(exactOpenLogical.IsEmpty)exactOpenLogical=new SizeF(normal.Width/zoom,normal.Height/zoom);
            if(!exactOpenLogical.IsEmpty)logical=new SizeF(DockV2.Mix(logical.Width,exactOpenLogical.Width,finish),DockV2.Mix(logical.Height,exactOpenLogical.Height,finish));
            WidgetArt.DrawDockV2(g,logical,zoom,ui,side,visual,page,chosen,old,cross,background,layout,
                1,true,ink,true,specialPulse:pulse,liveSpecial:true,openLogical:exactOpenLogical,pageIndex:pageIndex,pages:pages,information:info,deviceForeground:deviceForeground);
        }
    }
}

