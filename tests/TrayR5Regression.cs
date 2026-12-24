using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class Widget {
        internal void TrayR5Fixture() {
            // Exercise the production constructor and actual callback wiring; prevent
            // the ordinary hardware readers, timers and startup integration from starting.
            tray.Visible=false;
            initialized=true; receivedSample=true; userHidden=true;
            ui.WidgetTheme=0; ui.Motion=0; ui.AutoHideGame=true; ui.EdgeAutoHide=false;
            ui.AlwaysOnTop=true; ui.BlurStrength=0; ui.WindowClickThrough=false;
            notificationOptions=new UiNotificationOptions{AutoGame=false};
            notificationOptionsTime=UiNotificationOptions.Updated();
            var d=new WidgetDevice("fixture-tray-keyboard","Simulated Keyboard"){Kind="keyboard",Transport="Fixture"};
            d.Apply(true,new Reading("fixture"){Level="62%",Charge="未充电",Online="已响应",Source="fixture"},DateTime.UtcNow);
            devices.Add(d);ChangeLayout(); ResetPosition();userHidden=false;UpdateWidgetVisibility();Render();
        }
        internal void TrayR5Collapse(bool enabled){
            CloseQuickCenter();ResetDockDraw();
            ui.Motion=0;ui.EdgeAutoHide=enabled;
            if(enabled){
                var area=Screen.PrimaryScreen.WorkingArea;
                anchorFraction=1;anchorX=area.Right-5;anchorY=area.Top+Math.Max(80,(area.Height-Pixels(height))/2);
                Render();SyncDock(true);DockMoveTo(false);
            }else{ResetPosition();Render();}
        }
        internal void TrayR5Motion(int m){ui.Motion=m;}
        internal bool TrayR5Collapsed{get{return dockMotion.Q>.99f;}}
        internal bool TrayR5Hosted{get{return dedicatedPanel!=null;}}
        internal bool TrayR5Game{get{return gameActive;}}
        internal void TrayR5EnterGame(){forceGame=true;ApplyGameModeState(true);}
        internal QuickCenter TrayR5Panel{get{return quickCenter;}}
        internal void TrayR5Click(){
            typeof(NotifyIcon).GetMethod("OnMouseClick", BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Left,1,0,0,0)});
        }
        internal void TrayR5DoubleClick(){
            typeof(NotifyIcon).GetMethod("OnMouseDoubleClick", BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(tray,new object[]{new MouseEventArgs(MouseButtons.Left,2,0,0,0)});
        }
        internal void TrayR5ThemePage(){
            if(controlPanel==null||controlPanel.IsDisposed){
                controlPanel=new ControlPanelWindow(PanelDevices,()=>{throw new InvalidOperationException("No hardware audio access");},new OutputSnapshot(new OutputDevice[0],null,null),1);
                controlPanel.Show();controlPanel.Navigate(2);
            }
        }
        internal bool TrayR5ThemePageOpen{get{return controlPanel!=null&&!controlPanel.IsDisposed&&controlPanel.Visible;}}
        internal ContextMenuStrip TrayR5Menu{get{return menu;}}
    }
    internal sealed partial class QuickCenter {
        internal void TrayR5TransientDeactivate(){OnDeactivate(EventArgs.Empty);}
    }
    internal static class TrayR5Regression {
        static int checks;
        static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
        static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(3);}}
        static void Wait(Func<bool> f,string label,int ms=3500){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){Application.DoEvents();if(f())return;Thread.Sleep(3);}throw new Exception("Timeout: "+label);}
        static void Ready(Widget w,string label){Wait(()=>w.TrayR5Panel!=null&&!w.TrayR5Panel.IsDisposed&&w.TrayR5Panel.Visible&&w.TrayR5Panel.Opacity>.99,label);}
        static void Cooldown(){Pump(SystemInformation.DoubleClickTime+275);}
        static void Outside(Widget w){
            var p=w.TrayR5Panel;var pt=new Point(p.Left-1000,p.Top-1000);
            Check(p.DismissOutside(pt),"outside press dismisses tray mini");
            Wait(()=>p.IsDisposed,"outside dismissal");
            Cooldown();
        }
        [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(uint t);
        [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformation(IntPtr h,int n,System.Text.StringBuilder s,int bytes,out int needed);
        [STAThread] static int Main(string[] a){
            Directory.CreateDirectory(a[0]);Console.SetOut(new StreamWriter(Path.Combine(a[0],"tray-r5.log")){AutoFlush=true});
            try{
                var desk=new System.Text.StringBuilder(256);int bytes;
                if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,desk,512,out bytes)||!desk.ToString().StartsWith("JiGeCornerProof-"))throw new Exception("not private desktop");
                Console.WriteLine("PRIVATE DESKTOP "+desk+"; no physical input; production NotifyIcon.MouseClick invocation");
                ApplicationPaths.Smoke=true;Program.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                using(var w=new Widget()){
                    w.TrayR5Fixture();Pump(100);
                    Check(w.Visible,"fixture normal widget visible");
                    // Native production route in the ordinary desktop state, left click,
                    // duplicate native double-click, then explicit second left click.
                    w.TrayR5Click();Ready(w,"ordinary tray left");
                    Check(w.TrayR5Hosted,"ordinary tray left retains real-device morph");
                    var normal=w.TrayR5Panel;w.TrayR5DoubleClick();Pump(100);
                    Check(ReferenceEquals(normal,w.TrayR5Panel)&&!normal.IsDisposed,"double-click companion still suppressed");
                    Cooldown();w.TrayR5Click();Wait(()=>normal.IsDisposed,"second tray click closes");
                    Cooldown();
                    w.TrayR5Collapse(true);Pump(150);
                    Check(w.TrayR5Collapsed,"genuine dock collapsed state");
                    foreach(int motion in new[]{0,1}){
                        w.TrayR5Motion(motion);w.TrayR5Click();Ready(w,"collapsed left motion="+motion);
                        var panel=w.TrayR5Panel;
                        Check(!w.TrayR5Hosted&&panel.IsDedicated,"collapsed tray uses same dedicated native panel standalone");
                        panel.TrayR5TransientDeactivate();Pump(420);
                        Check(!panel.IsDisposed&&panel.Visible&&ReferenceEquals(w.TrayR5Panel,panel),"collapsed tray survives Explorer/dock deactivation motion="+motion);
                        Check(w.TrayR5Collapsed,"opening standalone mini preserves collapsed dock");
                        Outside(w);
                    }
                    w.TrayR5EnterGame();Pump(100);
                    Check(w.TrayR5Game&&!w.Visible,"manual game mode really conceals widget");
                    for(int i=0;i<3;i++){
                        w.TrayR5Click();Ready(w,"game-mode tray left "+i);
                        var pane=w.TrayR5Panel;pane.TrayR5TransientDeactivate();Pump(220);
                        Check(!pane.IsDisposed&&pane.Visible&&!w.TrayR5Hosted,"game-mode tray pane stays open "+i);
                        if(i<2)Outside(w);
                        else{
                            var toggle=pane.Controls.OfType<Button>().Single(b=>b.Text=="关闭游戏模式");
                            toggle.PerformClick();Wait(()=>!w.TrayR5Game&&pane.IsDisposed,"exit game action");
                            Check(!w.TrayR5Game&&w.Visible&&pane.IsDisposed,"mini game toggle exits game and returns widget, no disposed-object exception");
                        }
                    }
                    Cooldown();
                    w.TrayR5ThemePage();Pump(100);
                    Check(w.TrayR5ThemePageOpen,"real control panel appearance page open, isolated fixture");
                    for(int run=0;run<3;run++){
                        w.TrayR5EnterGame();Pump(300);
                        Check(!w.Visible&&w.TrayR5Game&&w.TrayR5Panel==null&&!w.TrayR5Hosted,"passive game conceal remains hidden "+run);
                        w.TrayR5Click();Ready(w,"game-mode opened with appearance page "+run);
                        var inGame=w.TrayR5Panel;inGame.TrayR5TransientDeactivate();Pump(110);
                        Check(!inGame.IsDisposed&&inGame.Visible&&w.TrayR5ThemePageOpen,"theme page game-mode tray panel retained "+run);
                        inGame.Controls.OfType<Button>().Single(b=>b.Text=="关闭游戏模式").PerformClick();
                        Wait(()=>!w.TrayR5Game&&inGame.IsDisposed,"exit game with appearance page");
                        Check(w.Visible&&w.TrayR5ThemePageOpen,"exit game restores widget and preserves theme page "+run);
                        Cooldown();
                        w.TrayR5Collapse(true);Pump(80);Check(w.TrayR5Collapsed,"edge hide after game exit "+run);
                        w.TrayR5Click();Ready(w,"collapsed tray after game exit "+run);
                        var onEdge=w.TrayR5Panel;onEdge.TrayR5TransientDeactivate();Pump(200);
                        Check(!onEdge.IsDisposed&&onEdge.Visible,"edge tray remains after transient deactivate "+run);
                        Outside(w);
                        w.TrayR5Click();Ready(w,"reopened edge tray "+run);
                        Check(w.TrayR5Panel!=null&&!w.TrayR5Panel.IsDisposed&&w.TrayR5ThemePageOpen,"edge tray reopens with theme page "+run);
                        Outside(w);
                    }
                    var menu=w.TrayR5Menu;
                    var labels=menu.Items.OfType<ToolStripItem>().Select(x=>x.Text).ToArray();
                    Check(!labels.Contains("鼠标 DPI 设置"),"legacy tray mouse DPI entry removed");
                    Check(labels.Contains("打开控制面板")&&labels.Contains("游戏模式")&&labels.Contains("退出几格")&&labels.Contains("切换 DPI"),"nonlegacy menu and per-widget context DPI retained");
                    menu.Show(new Point(20,20));Pump(80);
                    Check(menu.Visible&&menu.Items.OfType<ToolStripItem>().All(x=>x.Text!="鼠标 DPI 设置"),"actual tray-style popup opens without legacy mouse DPI");
                    menu.Close();w.Close();Pump(100);
                }
                Console.WriteLine("TOTAL PASS "+checks);return 0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
        }
    }
}
