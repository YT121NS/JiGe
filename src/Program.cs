using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Reflection;
#if WIDGET
[assembly: AssemblyTitle("几格 · 桌面组件")]
[assembly: AssemblyVersion("1.0.7.0")]
#else
[assembly: AssemblyTitle("几格 · 电量探测")]
[assembly: AssemblyVersion("1.0.7.0")]
#endif
namespace JiGe {
    internal static class Program {
        internal const string Version="1.0.7";
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [STAThread] static void Main(string[] args) {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string mode=args.Length==0?"":args[0];
            if(mode=="--update-healthcheck"&&args.Length==2){Environment.ExitCode=SilentUpdateEngine.HealthCheck(args[1]);return;}
            if(mode=="--finish-update-silent"&&args.Length==3){ReleaseUpdateLauncher.FinishSilent(args[1],args[2]);return;}
#if JIGE_CANDIDATE_BUILD
            if(mode=="--candidate-update-popup"){Application.Run(UpdatePopupFixture.Create());return;}
#endif
            ApplicationPaths.Smoke=ApplicationPaths.Isolated&&mode=="--candidate-smoke";ApplicationPaths.PreserveExistingWelcome();
            if(ApplicationPaths.Isolated&&!ApplicationPaths.Smoke&&ApplicationPaths.OtherWidgetRunning()){
                MessageBox.Show("请先从托盘正常退出当前正式版几格，再打开候选测试版。两个桌面组件不能同时读取设备。","几格 · 独立候选测试");return;
            }
            if(mode=="--finish-update"&&args.Length==2){ReleaseUpdateLauncher.Finish(args[1]);return;}
            Form form=mode=="--add-device"?(Form)new AdaptationCenter() : mode=="--diagnostics"?(Form)new Window():new ControlPanelWindow();
            if(ApplicationPaths.Smoke){
                form.Shown+=delegate{
                    ApplicationPaths.RecordSmoke("control");
                    var timer=new System.Windows.Forms.Timer{Interval=650};timer.Tick+=delegate{timer.Stop();timer.Dispose();form.Close();};timer.Start();
                };
            }
            Application.Run(form);
        }
    }
}


