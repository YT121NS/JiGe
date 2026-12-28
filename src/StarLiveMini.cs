using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;using System.Runtime.InteropServices;using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace JiGe {
 partial class QuickCenter {
  Form starView; V7Mini starDevice; V74AudioPanel starAudio;
  readonly Timer starSync=new Timer{Interval=33}; StarLiveLayer starLayer; DockDib starDib;
  bool starSyncing;
  bool StarLive {get{return starView!=null;}}

  void AttachStarLive(bool hidden,bool game,bool dnd,Action visibility,Action gameToggle,Action dndToggle,Action refresh,Action open,Action restoreInput){
   Action<int> action=i=>{switch(i){case 0:CloseWhenReady();visibility();break;case 1:refresh();break;case 2:restoreInput();break;case 3:CloseWhenReady();open();break;}};
   if(context.Audio){
    starAudio=new V74AudioPanel();starView=starAudio;starAudio.SetDeviceIconStyle(context.IconStyle);
    starAudio.Game.Active=game;starAudio.Dnd.Active=dnd;
    starAudio.LiveGame=()=>{CloseWhenReady();gameToggle();};starAudio.LiveDnd=()=>{dndToggle();};
    starAudio.LiveAction=action;starAudio.RequestMorphClose=CloseWhenReady;
    starAudio.Outputs.AccessibleName="真实播放设备";starAudio.Inputs.AccessibleName="真实录音设备";
    starAudio.Outputs.Items=new string[0];starAudio.Inputs.Items=new string[0];starAudio.SetUnavailable();
    starAudio.Outputs.SelectedIndexChanged+=delegate{if(starSyncing||starAudio.Outputs.SelectedIndex<0)return;outputs.SelectedIndex=starAudio.Outputs.SelectedIndex;ApplyAudio(this,EventArgs.Empty);};
    starAudio.Inputs.SelectedIndexChanged+=delegate{if(starSyncing||starAudio.Inputs.SelectedIndex<0)return;inputs.SelectedIndex=starAudio.Inputs.SelectedIndex;ApplyInput(this,EventArgs.Empty);};
    starAudio.Out.LiveInput=(n,finish)=>SubmitVolume(false,n,finish);starAudio.In.LiveInput=(n,finish)=>SubmitVolume(true,n,finish);
    starAudio.LiveOutMute=async ()=>{await CommitLevel(null,!mutedLevel);SyncStarAudio();};
    starAudio.LiveInMute=async ()=>{await CommitInputLevel(null,!inputMuted);SyncStarAudio();};
   }else{
    starDevice=new V7Mini(context.Mouse?0:context.Controller?3:1,context.FullName??context.Name,context.InitialDpi??QuickDpiState.Empty("暂未读到 DPI"),-1);starView=starDevice;
    starDevice.GameOn=game;starDevice.Game.Active=game;starDevice.DndOn=dnd;starDevice.Dnd.Active=dnd;starDevice.WidgetHidden=hidden;
    starDevice.LiveDpi=async i=>{await CommitDpi(i);};starDevice.LiveAction=action;
    starDevice.LiveGame=()=>{CloseWhenReady();gameToggle();};starDevice.LiveDnd=()=>{dndToggle();};
    starDevice.LiveScan=refresh;starDevice.RequestMorphClose=CloseWhenReady;SyncStarDevice();
   }
   foreach(Control c in Controls)c.Visible=false;
   starView.TopLevel=false;starView.FormBorderStyle=FormBorderStyle.None;starView.Location=Point.Empty;Controls.Add(starView);
   dedicatedExpected=starView.ClientSize;ClientSize=dedicatedExpected;starView.BringToFront();starView.Show();
   starSync.Tick+=delegate{if(Visible&&dedicatedReady){SyncStarAudio();PresentStarLive();}};starSync.Start();
  }
  internal void SyncStarDisconnected(){if(starDevice!=null&&!starDevice.IsDisposed){starDevice.SetState(false,-1,false);DedicatedVisualRevision++;}}void SyncStarDevice(){
   if(starDevice==null||starDevice.IsDisposed)return;
   int lv;if(!context.HasDisplayPercent||!Int32.TryParse(context.Level.TrimEnd('%'),out lv))lv=-1;
   starDevice.SetDeviceIconStyle(context.IconStyle);starDevice.WarningColors=context.WarningColors&&!context.Cached;starDevice.Model=context.FullName??context.Name;starDevice.SetState(true,lv,!context.Cached&&context.Charge=="充电中");
  }
  void SyncStarAudio(){
   if(starAudio==null||starAudio.IsDisposed||starSyncing)return;
   starSyncing=true;
   try{
    var outNames=snapshot==null?new string[0]:snapshot.Devices.Select(d=>d.Name).ToArray();var inNames=inputSnapshot==null?new string[0]:inputSnapshot.Devices.Select(d=>d.Name).ToArray();
    if(!starAudio.Outputs.Items.SequenceEqual(outNames)){starAudio.Outputs.Items=outNames;starAudio.Outputs.Invalidate();}
    if(!starAudio.Inputs.Items.SequenceEqual(inNames)){starAudio.Inputs.Items=inNames;starAudio.Inputs.Invalidate();}
    int o=snapshot==null?-1:Array.FindIndex(snapshot.Devices,d=>snapshot.IsCurrent(d.Id));int i=inputSnapshot==null?-1:Array.FindIndex(inputSnapshot.Devices,d=>inputSnapshot.IsCurrent(d.Id));
    starAudio.Outputs.SelectedIndex=o;starAudio.Inputs.SelectedIndex=i;
    starAudio.Outputs.Enabled=outputs.Enabled;starAudio.Inputs.Enabled=inputs.Enabled;
    starAudio.Out.Enabled=level.Enabled;starAudio.In.Enabled=inputLevel.Enabled;
    starAudio.OutMute.Enabled=mute.Enabled;starAudio.InMute.Enabled=inputMute.Enabled;
    if(!starAudio.Out.Capture&&(outputDrag==null||!outputDrag.Busy)&&starAudio.Out.Value!=level.Value)starAudio.Out.Value=level.Value;
    if(!starAudio.In.Capture&&(inputDrag==null||!inputDrag.Busy)&&starAudio.In.Value!=inputLevel.Value)starAudio.In.Value=inputLevel.Value;
    if(starAudio.OutputMuted!=mutedLevel){starAudio.OutputMuted=mutedLevel;starAudio.OutMute.Active=mutedLevel;starAudio.OutMute.Text=mutedLevel?"解除":"静音";}
    if(starAudio.InputMuted!=inputMuted){starAudio.InputMuted=inputMuted;starAudio.InMute.Active=inputMuted;starAudio.InMute.Text=inputMuted?"解除":"静音";}
   }finally{starSyncing=false;}
  }
  Bitmap StarLiveSnapshot(){
   var b=new Bitmap(starView.ClientSize.Width,starView.ClientSize.Height,PixelFormat.Format32bppArgb);starView.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));using(b)return StarSkin.AlphaMini(b);
  }
    static Bitmap StarAlpha(Bitmap raw){
    int w=raw.Width,h=raw.Height;using(var reference=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
      using(var g=Graphics.FromImage(reference))StarSkin.Frame(g,new Rectangle(0,0,w,h),true);
      var result=new Bitmap(w,h,PixelFormat.Format32bppArgb);var rect=new Rectangle(0,0,w,h);
      var a=raw.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);var b=reference.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);var c=result.LockBits(rect,ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
      try{byte[] x=new byte[w*4],y=new byte[w*4];for(int row=0;row<h;row++){Marshal.Copy(IntPtr.Add(a.Scan0,row*a.Stride),x,0,x.Length);Marshal.Copy(IntPtr.Add(b.Scan0,row*b.Stride),y,0,y.Length);for(int col=0;col<w;col++){int j=col*4;bool middle=col>=12&&col<w-12&&row>=12&&row<h-12;bool same=Math.Abs(x[j]-y[j])<=2&&Math.Abs(x[j+1]-y[j+1])<=2&&Math.Abs(x[j+2]-y[j+2])<=2;x[j+3]=same&&middle?(byte)216:(byte)255;}Marshal.Copy(x,0,IntPtr.Add(c.Scan0,row*c.Stride),x.Length);}}finally{raw.UnlockBits(a);reference.UnlockBits(b);result.UnlockBits(c);}return result;
    }
  }
  sealed class StarLiveLayer:Form{
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x80000|0x08000000|0x80|0x20;return p;}}
    internal StarLiveLayer(Form owner){StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=owner.TopMost;Owner=owner;}
    internal bool Present(DockDib dib,Rectangle bounds){if(!dib.Present(Handle,bounds))return false;if(!Visible)Show();return true;}
  }
  void PresentStarLive(){
    if(!StarLive||IsDisposed||Disposing||!Visible||!dedicatedReady)return;
    if(starLayer==null){starLayer=new StarLiveLayer(this);starDib=new DockDib();}
    using(var raw=StarLiveSnapshot()){
       var buffer=starDib.Ensure(raw.Width,raw.Height);using(var g=Graphics.FromImage(buffer)){g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(raw,0,0);}
       if(starLayer.Present(starDib,Bounds)){if(Opacity!=.025)Opacity=.025;}else {starLayer.Hide();Opacity=1;}
    }
  }
  void ConcealStarLive(){if(starLayer!=null&&!starLayer.IsDisposed)starLayer.Hide();}
  void DisposeStarLive(){starSync.Stop();starSync.Dispose();if(starLayer!=null)starLayer.Dispose();if(starDib!=null)starDib.Dispose();}
 }
}