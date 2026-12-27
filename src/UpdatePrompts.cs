using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JiGe {
 // All state belongs to the WinForms UI thread. The widget can be hidden,
 // so a desktop prompt never uses it as a window owner.
 internal sealed class UpdatePrompts : IDisposable {
  static UpdatePrompts session;
  static ReleaseUpdatePopup current;
  readonly ReleaseUpdater source;
  readonly Func<bool> defer;
  readonly Form root;
  readonly Timer timer=new Timer();
  internal readonly Func<UpdateRelease> Check;
  Form panel;
  UpdateRelease pending;
  bool checking,disposed,panelRequested,panelShown,desktopShown;
  int attempts;
  internal UpdatePrompts(Form root,Func<bool> defer,ReleaseUpdater source,Func<UpdateRelease> check){
   this.root=root;this.defer=defer;this.source=source;Check=check;
   root.Disposed+=RootDisposed;
   timer.Tick+=Tick;
  }
  void RootDisposed(object sender,EventArgs e){Dispose();}
  public void Dispose(){
   if(disposed)return;
   disposed=true;timer.Dispose();root.Disposed-=RootDisposed;
   if(session==this)session=null;
  }
  internal static void Start(Form root,Func<bool> defer){
   if(session!=null||ApplicationPaths.Isolated||ApplicationPaths.Smoke)return;
   var updater=new ReleaseUpdater();
   if(!updater.Configured)return;
   session=new UpdatePrompts(root,defer,updater,updater.Check);
   session.Schedule(5000);
  }
  internal static void PanelOpened(ControlPanelWindow owner){
   if(session==null)Start(owner,owner.GameDefersUpdate);
   if(session!=null)session.RequestPanel(owner);
  }
  internal void RequestPanel(Form owner){
   panel=owner;
   if(panelShown)return;
   panelRequested=true;
   if(FocusExisting()){Presented();return;}
   if(!checking){attempts=0;Schedule(1);}
  }
  internal static bool FocusExisting(){
   if(current==null||current.IsDisposed)return false;
   current.BringToFront();current.Activate();return true;
  }
  internal static void Show(ReleaseUpdatePopup popup,Form owner){
   if(FocusExisting()){popup.Dispose();return;}
   current=popup;
   popup.FormClosed+=delegate{if(current==popup)current=null;};
   if(owner!=null){UpdatePopupLook.CenterOn(popup,owner);popup.Show(owner);}
   else{
    popup.StartPosition=FormStartPosition.CenterScreen;
    popup.ShowInTaskbar=true;
    popup.TopMost=true;
    try{popup.Show();popup.Activate();}finally{popup.TopMost=false;}
   }
   if(session!=null)session.Presented();
  }
  void Presented(){
   desktopShown=true;
   if(panelRequested||panel!=null)panelShown=true;
   timer.Stop();
  }
  internal void Schedule(int delay){
   if(disposed)return;
   timer.Stop();timer.Interval=delay;timer.Start();
  }
  bool Finished{get{return disposed||root.IsDisposed||(panelRequested?panelShown:desktopShown);}}
  async void Tick(object sender,EventArgs e){
   timer.Stop();
   if(Finished||checking)return;
   if(pending==null){
    checking=true;attempts++;
    try{pending=await Task.Run(Check);}
    catch(ReleaseRateLimitException){return;}
    catch(Exception ex){
     System.Diagnostics.Trace.WriteLine("Update check: "+ex.GetType().Name);
     if(!Finished&&attempts<3)Schedule(attempts==1?15000:60000);
     return;
    }finally{checking=false;}
   }
   if(Finished||pending==null)return;
   if(defer()){Schedule(5000);return;}
   if(FocusExisting()){Presented();return;}
   var owner=panel!=null&&!panel.IsDisposed&&panel.Visible&&panel.WindowState!=FormWindowState.Minimized?panel:null;
   if(panelRequested&&owner==null&&desktopShown){panelRequested=false;return;}
   var release=pending;
   var popup=new ReleaseUpdatePopup(release,Program.Version,source,ControlPanelWindow.UpdateDark(),false,
    ()=>ReleaseUpdater.Installed(AppDomain.CurrentDomain.BaseDirectory),defer,
    file=>{ReleaseUpdater.Verify(release,file);ReleaseUpdateLauncher.LaunchSilent(file,AppDomain.CurrentDomain.BaseDirectory);Application.Exit();});
   // Keep the update alive if the user closes the settings window.
   if(owner!=null){
    popup.Shown+=delegate{UpdatePopupLook.CenterOn(popup,owner);};
   }
   Show(popup,null);Presented();
  }
 }
}
