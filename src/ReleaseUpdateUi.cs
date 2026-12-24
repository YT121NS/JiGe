using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace JiGe {
 internal sealed partial class ControlPanelWindow {
  internal ReleaseUpdater UpdateSource;
  internal Action<string> InstallApproved {get;set;}
  internal Func<bool> UpdateInstalled {get;set;}
  internal Func<bool> UpdateGame {get;set;}
  internal UpdateRelease PendingUpdate;
  bool updateBusy,manualUpdateFallback;
  string updateStatus;
  Button updateNow,updateLater,updateCheck;
  Label updateState;
  ReleaseUpdater Source {get {return UpdateSource??(UpdateSource=new ReleaseUpdater());}}
  internal bool GameDefersUpdate(){if(UpdateGame!=null)return UpdateGame(); var note=UiNotificationOptions.Load();return (manualGameState!=null&&manualGameState())||GameModeDetector.IsGameForeground(Handle,note.GameProcesses,true);}
  bool IsUpdateInstalled(){return UpdateInstalled!=null?UpdateInstalled():ReleaseUpdater.Installed(AppDomain.CurrentDomain.BaseDirectory);}
  void RefreshUpdateControls(){
   if(updateState==null||updateState.IsDisposed)return;
   updateState.Text=updateStatus??(Source.Configured?"可检查最新正式版本":"未配置更新源");
   updateCheck.Enabled=!updateBusy;
   updateNow.Text=manualUpdateFallback?"打开发布页":"立即更新";
   updateNow.Visible=PendingUpdate!=null||manualUpdateFallback;
   updateLater.Visible=PendingUpdate!=null&&!manualUpdateFallback;
   updateNow.Enabled=updateLater.Enabled=!updateBusy;
  }
  internal void BuildUpdateCard(Panel card){
   CardText(card,"软件更新","发现新版后由你决定何时下载安装；升级保留设置与历史。");
   updateCheck=Button("检查更新",false);Place(card,updateCheck,18,72,104,32);
   updateState=Label("",small,true);Place(card,updateState,136,70,300,34);
   updateNow=Button("立即更新",false);Place(card,updateNow,18,110,104,32);
   updateLater=Button("稍后",false);Place(card,updateLater,136,110,88,32);
   Action fit=()=>updateState.Width=Math.Max(P(120),card.Width-P(152));
   card.Resize+=delegate{fit();};fit();
   updateCheck.Click+=async delegate{await CheckForUpdate();};
   updateLater.Click+=delegate{PendingUpdate=null;manualUpdateFallback=false;updateStatus="已稍后提醒，可手动检查更新";RefreshUpdateControls();};
   updateNow.Click+=async delegate{if(manualUpdateFallback){Launch("https://github.com/YT121NS/JiGe/releases",null);return;}await DownloadApprovedUpdate();};
   RefreshUpdateControls();
  }
  internal async Task CheckForUpdate(){
   if(updateBusy)return;
   if(!Source.Configured){updateStatus="未配置更新源，未联网";RefreshUpdateControls();return;}
   updateBusy=true;PendingUpdate=null;manualUpdateFallback=false;updateStatus="正在检查更新…";RefreshUpdateControls();
   try {PendingUpdate=await Task.Run(()=>Source.Check());updateStatus=PendingUpdate==null?"已是最新正式版本":"发现新版本 "+PendingUpdate.Version+(IsUpdateInstalled()?"":"（解压版：仅下载安装包）");}
   catch(ReleaseRateLimitException ex){manualUpdateFallback=true;updateStatus=ex.UserMessage;}
   catch(Exception){manualUpdateFallback=true;updateStatus="检查失败，请检查网络或稍后重试";}
   finally{updateBusy=false;RefreshUpdateControls();}
  }
  internal async Task DownloadApprovedUpdate(){
   var release=PendingUpdate;if(updateBusy||release==null)return;
   updateBusy=true;updateStatus="正在下载并核验安装包…";RefreshUpdateControls();
   string file=null;
   try{string folder=Path.Combine(Path.GetTempPath(),"JiGe-Updates",Guid.NewGuid().ToString("N"));
    file=await Task.Run(()=>Source.Fetch(release,folder));updateStatus="安装包已下载，SHA-256 校验通过";
    if(InstallApproved!=null){InstallApproved(file);}
    else if(GameDefersUpdate())updateStatus="下载完成；游戏结束后可重新检查更新";
    else if(!IsUpdateInstalled()){MessageBox.Show(this,"解压版不会自动覆盖。已核验的安装包位于：\r\n"+file,"几格 · 下载完成",MessageBoxButtons.OK,MessageBoxIcon.Information);}
    else if(MessageBox.Show(this,"安装包已核验。现在退出几格并打开安装向导吗？如有其他几格窗口，请一并正常退出。安装时会保留配置与电量历史。","几格 · 确认更新",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){
     ReleaseUpdater.Verify(release,file); ReleaseUpdateLauncher.Launch(file); Application.Exit();
    }
    else updateStatus="安装包已核验，稍后可重新检查更新";
   }catch(Exception){updateStatus="下载或校验失败，未运行安装包；请重试";}
   finally{updateBusy=false;RefreshUpdateControls();}
  }
 }
 internal sealed partial class Widget {
  Timer updateScheduler;
  UpdateRelease startupRelease;
  bool startupCheckComplete, startupCheckBusy;
  internal void BeginStartupUpdate(){
   var source=new ReleaseUpdater();if(!source.Configured)return;
   updateScheduler=new Timer{Interval=5000};
   updateScheduler.Tick+=async delegate{
    if(closing||IsDisposed){updateScheduler.Stop();updateScheduler.Dispose();return;}
    if(!startupCheckComplete&&!startupCheckBusy){
     startupCheckBusy=true;
     try{startupRelease=await Task.Run(()=>source.Check());}catch(Exception){}
     finally{startupCheckComplete=true;startupCheckBusy=false;}
    }
    if(!startupCheckComplete)return;
    if(startupRelease==null){updateScheduler.Stop();return;}
    if(forceGame||gameActive||GameModeDetector.IsGameForeground(Handle,notificationOptions.GameProcesses,true))return;
    updateScheduler.Stop();var release=startupRelease;startupRelease=null;
    tray.BalloonTipTitle="几格 · 发现新版本 "+release.Version;
    tray.BalloonTipText="打开控制面板的「关于几格」检查并选择是否更新。";
    tray.BalloonTipIcon=ToolTipIcon.Info;
    tray.BalloonTipClicked+=delegate{OpenControlPanel();controlPanel.Navigate(6);};
    tray.ShowBalloonTip(5000);
   };
   updateScheduler.Start();Disposed+=delegate{updateScheduler.Dispose();};
  }
 }
}


