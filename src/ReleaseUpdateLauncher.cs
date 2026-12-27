using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
namespace JiGe {
 internal static class ReleaseUpdateLauncher {
  internal static void Launch(string package){
   string launcher=Path.Combine(Path.GetDirectoryName(package),"JiGe-update-launcher.exe");
   string program=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"几格电量探测.exe");
   File.Copy(program,launcher,false);
   Process.Start(new ProcessStartInfo(launcher,"--finish-update \""+package+"\""){UseShellExecute=false});
  }
  internal static void LaunchSilent(string package,string target){
   if(!ReleaseUpdater.Installed(target))throw new InvalidDataException("安装目录不可信");
   string launcher=Path.Combine(Path.GetDirectoryName(package),"JiGe-update-launcher.exe");string program=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"几格电量探测.exe");File.Copy(program,launcher,false);
   var process=Process.Start(BuildSilentStartInfo(launcher,package,target));if(process==null)throw new IOException("更新助手未启动");process.Dispose();
  }
  internal static ProcessStartInfo BuildSilentStartInfo(string launcher,string package,string target){
   return new ProcessStartInfo(launcher,"--finish-update-silent "+SilentUpdateEngine.Quote(Path.GetFullPath(package))+" "+SilentUpdateEngine.Quote(Path.GetFullPath(target))){UseShellExecute=false};
  }
  internal static bool ValidateHandoff(string package,string target,Func<string,bool> installed){
   try{return SafePackagePath(package)&&installed(Path.GetFullPath(target));}catch(ArgumentException){return false;}catch(NotSupportedException){return false;}
  }
  internal static void FinishSilent(string package,string target){if(!ValidateHandoff(package,target,ReleaseUpdater.Installed)){MessageBox.Show("安装包或安装目录不可信，已停止更新。","几格");return;}Application.Run(new SilentUpdateWindow(package,Path.GetFullPath(target)));}
  internal static bool SafePackagePath(string path){
   try{string p=Path.GetFullPath(path);string root=Path.Combine(Path.GetTempPath(),"JiGe-Updates")+Path.DirectorySeparatorChar;
    return p.StartsWith(root,StringComparison.OrdinalIgnoreCase) && String.Equals(Path.GetDirectoryName(p),Path.GetDirectoryName(Application.ExecutablePath),StringComparison.OrdinalIgnoreCase);
   }catch{return false;}
  }
  internal static bool AppsExited(){
   foreach(string name in new[]{"几格桌面组件","几格电量探测"}) {
    var found=Process.GetProcessesByName(name);try {if(found.Length>0)return false;}finally{foreach(var p in found)p.Dispose();}
   }
   try{using(var mutex=Mutex.OpenExisting(@"Local\JiGe.DesktopWidget")){return false;}}catch(WaitHandleCannotBeOpenedException){return true;}
  }
  internal static void Finish(string package){
   try{
    if(!SafePackagePath(package))throw new InvalidDataException("安装包路径不可信");
    var release=new ReleaseUpdater().Check();
    if(release==null || !String.Equals(Path.GetFileName(package),release.Name,StringComparison.Ordinal))throw new InvalidDataException("发行信息已变化，请重新检查更新");
    ReleaseUpdater.Verify(release,package);
    var timer=Stopwatch.StartNew();
    while(!AppsExited()&&timer.ElapsedMilliseconds<30000)Thread.Sleep(300);
    if(!AppsExited()){MessageBox.Show("请正常退出托盘及其他几格窗口，再手动运行已校验的安装包：\r\n"+package,"几格 · 等待退出",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
    ReleaseUpdater.Verify(release,package);Process.Start(package);
   }catch(Exception){MessageBox.Show("更新未启动。请重新打开几格并检查更新。","几格 · 安装已暂停",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  }
 }
}
