using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Media;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        // V4 is a pure material/geometry renderer. This surface owns only a
        // synthetic desktop and synthetic device labels, never an alarm engine.
        internal sealed class NoticeReviewScene:IDisposable {
            readonly Bitmap background,dock,gardenCard;
            readonly WidgetUiPreferences ui; readonly bool dark;
            readonly DockV2Device[] page,selected;
            readonly RectangleF final,dockRect;
            readonly int percent,severity;
            internal RectangleF Final {get{return final;}}
            internal int Mode {get{return ui.EffectiveDockStyle;}}
            internal int Percent {get{return percent;}}
            internal NoticeReviewScene(WidgetUiPreferences prefs,int corner,int pct,int severity){
                this.ui=WidgetUiPreferences.Decode(prefs.Encode());
                this.severity=Math.Max(1,Math.Min(3,severity));percent=Math.Max(0,Math.Min(100,pct));
                int theme=ui.WidgetTheme;dark=theme!=4&&theme!=5&&theme!=7&&theme!=8&&theme!=9&&theme!=11;
                background=new Bitmap(470,184,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(background)){
                    using(var grad=new LinearGradientBrush(new Rectangle(0,0,background.Width,background.Height),dark?Color.FromArgb(37,61,81):Color.FromArgb(229,238,246),dark?Color.FromArgb(17,31,48):Color.FromArgb(185,218,226),25))g.FillRectangle(grad,0,0,background.Width,background.Height);
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    for(int i=0;i<9;i++)using(var p=new Pen(dark?Color.FromArgb(28,145,210,210):Color.FromArgb(38,255,255,255),13+i*2))g.DrawBezier(p,-120,35+i*29,230,-30+i*31,340,180+i*15,620,32+i*32);
                }
                page=new[]{
                    new DockV2Device{Id="notice-device",Kind="mouse",Percent=percent,GlobalIndex=0},
                    new DockV2Device{Id="preview-keyboard",Kind="keyboard",Percent=67,GlobalIndex=1},
                    new DockV2Device{Id="preview-audio",Kind="audio",Audio=true,Percent=-1,GlobalIndex=2}};
                int mode=ui.EffectiveDockStyle;
                // Synthetic identities deliberately cannot match a real user's saved
                // priority IDs; the actual same mode/count fallback fills slots.
                selected=DockV2.Select(page,mode,ui.DockCount,ui.DockPins,null);
                bool garden=GardenLowBatterySkin.Applies(ui);
                if(garden)gardenCard=GardenLowBatterySkin.Card(ui,"mouse","无线鼠标",percent,this.severity);
                var size=DockV2.ClosedSize(mode,selected.Length,DockSide.Right,garden?ui.LayoutTheme:theme);
                var loc=new Rectangle(background.Width-(int)size.Width,(background.Height-(int)size.Height)/2,(int)size.Width,(int)size.Height);
                dockRect=loc;dock=new Bitmap(loc.Width,loc.Height,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(dock))using(var cropped=background.Clone(loc,PixelFormat.Format32bppPArgb)){
                    if(garden){var l=new WidgetUiLayout(page.Length,ui.Layout,ui.Dense,ui.ShowPercent,ui.ItemGap,ui.LayoutTheme);GardenDockNative.Draw(g,size,1,ui,DockSide.Right,1,page,selected,new PointF[0],new SizeF(l.Width,l.PanelHeight),null);}
                    else if(theme==13)StarEdgePreview.DrawIntegrated(g,loc,1,mode,DockSide.Right,1,true,loc,loc,null,selected);
                    else WidgetArt.DrawDockV2(g,size,1,ui,DockSide.Right,1,page,selected,null,1,cropped,foreground:dark?Color.White:Color.FromArgb(29,47,65));
                }
                // The original V4 right-edge peel remains unchanged; the end card uses
                // the selected notification corner within the sandbox desktop.
                float rx=Math.Max(10,loc.Left-14-334);
                final=new RectangleF((corner==1||corner==3)?10:rx,(corner==2||corner==3)?background.Height-86-10:10,334,86);
            }
            internal Bitmap Frame(float progress){
                var frame=(Bitmap)background.Clone();try{using(var g=Graphics.FromImage(frame)){
                    g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    WidgetArt.DrawNoticeModeB(g,background,final,dockRect,selected,"notice-device",progress,ui,dark,"mouse","无线鼠标",percent,severity,gardenCard);
                    g.DrawImageUnscaled(dock,(int)dockRect.X,(int)dockRect.Y);
                }return frame;}catch{frame.Dispose();throw;}
            }
            public void Dispose(){dock.Dispose();background.Dispose();if(gardenCard!=null)gardenCard.Dispose();}
        }
        internal Action<int,byte[]> NoticeAudioFixture=null;
        internal sealed class NoticePreviewController:IDisposable {
            readonly ControlPanelWindow owner;readonly UiNotificationOptions options;
            readonly SmoothPanel wrapper,canvas;
            readonly Label heading;
            readonly Button replay;
            readonly PanelChoice severityChoice;
            readonly Timer animation=new Timer{Interval=33},hold=new Timer();
            readonly Stopwatch clock=new Stopwatch();
            NoticeReviewScene scene;
            Bitmap frame;
            SoundPlayer sound; MemoryStream wave;
            bool disposed;
            internal int RenderCount{get;private set;}
            internal bool Running{get{return animation.Enabled||hold.Enabled;}}
            internal Control View{get{return wrapper;}}
            internal int Mode{get{return scene==null?-1:scene.Mode;}}
            internal int Percent{get{return scene==null?-1:scene.Percent;}}
            internal RectangleF Final{get{return scene==null?RectangleF.Empty:scene.Final;}}
            internal NoticePreviewController(ControlPanelWindow owner,UiNotificationOptions options){
                this.owner=owner;this.options=options;
                wrapper=new SmoothPanel{BackColor=owner.surface,AccessibleName="提醒动效预览区域",Tag=this};
                heading=owner.Label("提醒动效预览",owner.bold);
                replay=owner.Button("播放/重播",false);replay.AccessibleName="播放提醒动效预览";
                severityChoice=new PanelChoice(owner,new[]{"低电量","电量警告","电量紧急"},0,n=>Refresh());severityChoice.FieldName=severityChoice.AccessibleName="预览提醒级别";
                canvas=new SmoothPanel{BackColor=owner.surface,AccessibleName="V4真实提醒动效画布"};
                wrapper.Controls.AddRange(new Control[]{heading,severityChoice,replay,canvas});
                canvas.Paint+=delegate(object sender,PaintEventArgs e){
                    e.Graphics.Clear(owner.surface);if(frame==null||canvas.Width<3||canvas.Height<3)return;
                    e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    float s=Math.Min((canvas.Width-2f)/frame.Width,(canvas.Height-2f)/frame.Height);
                    int w=Math.Max(1,(int)Math.Round(frame.Width*s)),h=Math.Max(1,(int)Math.Round(frame.Height*s));
                    var r=new Rectangle((canvas.Width-w)/2,(canvas.Height-h)/2,w,h);
                    using(var shape=Round(r,owner.P(10)))FillMaskedBitmap(e.Graphics,frame,r,shape);
                };
                wrapper.Resize+=delegate{Arrange();};
                replay.Click+=delegate{Play();};
                animation.Tick+=delegate{
                    if(disposed||!canvas.Visible){Stop();return;}
                    float t=Math.Min(1,clock.ElapsedMilliseconds/950f);
                    Render(t);
                    if(t>=1){animation.Stop();clock.Stop();hold.Interval=Math.Max(2,Math.Min(15,options.Seconds))*1000;hold.Start();}
                };
                hold.Tick+=delegate{hold.Stop();if(disposed)return;Render(0);};
                wrapper.Disposed+=delegate{Dispose();};
                Refresh();
            }
            void Arrange(){
                int w=wrapper.Width,h=wrapper.Height;
                int button=owner.P(88),selector=Math.Min(owner.P(96),Math.Max(owner.P(72),w-owner.P(216)));
                heading.SetBounds(0,0,Math.Max(owner.P(64),w-button-selector-owner.P(12)),owner.P(28));
                replay.SetBounds(w-button,0,button,owner.P(28));
                severityChoice.SetBounds(replay.Left-selector-owner.P(4),0,selector,owner.P(28));
                canvas.SetBounds(0,owner.P(32),Math.Max(1,w),Math.Max(1,h-owner.P(32)));
            }
            WidgetUiPreferences Current(){
                return owner.testMode?(owner.DockPreferencesFixturePath==null?new WidgetUiPreferences():WidgetUiPreferences.Load(owner.DockPreferencesFixturePath)):WidgetUiPreferences.Load();
            }
            void Rebuild(){
                if(scene!=null)scene.Dispose();
                int level=severityChoice.SelectedIndex+1;
                int pct=level==2?options.Warning:level==3?options.Critical:options.Low;
                scene=new NoticeReviewScene(Current(),options.Corner,pct,level);
            }
            internal void Refresh(){if(disposed)return;Stop();StopSound();Rebuild();Render(1);}
            internal void Play(){if(disposed)return;Stop();Rebuild();Render(0);clock.Restart();animation.Start();PreviewSound();}
            internal void PreviewSound(){
                StopSound();
                if(disposed||!options.Sound||options.Volume<=0)return;
                // All three low-battery levels share the chosen D sound; preview will never
                // schedule a real notification, change system volume or select an endpoint.
                using(var sample=LowBatteryNoticeSound.CreateWave(options.Volume,1)){
                    if(owner.testMode){if(owner.NoticeAudioFixture!=null)owner.NoticeAudioFixture(options.Volume,sample.ToArray());return;}
                    if(SystemInformation.TerminalServerSession)return;
                    wave=new MemoryStream(sample.ToArray(),false);sound=new SoundPlayer(wave);
                    try{sound.Play();}catch(InvalidOperationException){StopSound();}catch(TimeoutException){StopSound();}catch(IOException){StopSound();}
                }
            }
            void StopSound(){if(sound!=null){sound.Stop();sound.Dispose();sound=null;}if(wave!=null){wave.Dispose();wave=null;}}
            void Render(float q){if(frame!=null)frame.Dispose();frame=scene.Frame(q);RenderCount++;canvas.Invalidate();}
            void Stop(){animation.Stop();hold.Stop();clock.Stop();}
            public void Dispose(){if(disposed)return;disposed=true;Stop();StopSound();animation.Dispose();hold.Dispose();if(frame!=null){frame.Dispose();frame=null;}if(scene!=null){scene.Dispose();scene=null;}}
        }
    }
}