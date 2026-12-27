using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        void AddAboutReleaseAndFeedback(int top) {
            var release=Card(top,110);
            CardText(release,"更新日志与反馈","查看本机版本记录；反馈不会自动发送。");
            var changes=Button("更新日志",false);Place(release,changes,18,68,98,31);
            changes.Click+=delegate {
                MessageBox.Show(this,"当前版本："+Program.Version+"\r\n\r\n"+
                    "1.0.5 国内 Gitee 与 GitHub 双更新源，启动及首次打开面板自动弹出几格原生更新提醒。\r\n"+"1.0.4 合并有效放电记录并显示续航区间，DPI 专用进程空闲 40 秒后回收，支持拖入和预览组件主题包。\r\n"+
                    "1.0.3 新增主题中心、离线导入和收藏，改进星旅像素交互和低电提醒。\r\n"+
                    "1.0.2：改用官方发布页及 SHA-256 校验文件检查更新，不再依赖匿名 REST 查询额度。\r\n"+"1.0.1：修复旧版 .NET Framework 默认 TLS 导致更新查询失败，增加 GitHub 查询限额提示与手动下载入口。\r\n"+
                    "1.0.0：界面边缘与字体优化，设备卡片、玻璃与迷你面板动效改进，七步新手引导，新增 GitHub 更新支持。\r\n"+
                    "0.9.1：新手教程、组件布局及设备分页，安装包支持。\r\n"+
                    "0.6.2：A+E 显示与交互、F1 本机适配、有线 Rainy75 单次读取。\r\n"+
                    "0.6.1 UI 开发：按原设计重做桌面组件，并扩展控制面板。\r\n"+
                    "0.6.0 UI 试用：设备概览、主题、音频输出、历史和提醒。\r\n"+
                    "0.5.7：优化已支持鼠标的 DPI 确认流程。\r\n\r\n"+
                    "更新安装前需要你确认。","几格 · 更新记录",MessageBoxButtons.OK,MessageBoxIcon.Information);
            };
            var feedback=Button("复制反馈模板",false);Place(release,feedback,131,68,123,31);
            feedback.Click+=delegate {
                try {
                    Clipboard.SetText("几格 "+Program.Version+"\r\n问题：\r\n预期：\r\n复现步骤：\r\n可选：我自行检查并附上脱敏报告。");
                    message.Text="反馈模板已复制；没有发送。";
                } catch(System.Runtime.InteropServices.ExternalException) {message.Text="剪贴板暂不可用，请重试。";}
            };
        }
        void ShowTutorialReview(){
            var preferences=testMode?new WidgetUiPreferences():WidgetUiPreferences.Load();if(preferences.WidgetTheme==13){preferences.WidgetTheme=0;preferences.Accent=ThemeCatalog.Accent(0);}
            Func<WidgetUiDevice[]> source=testMode?(Func<WidgetUiDevice[]>)(()=>new WidgetUiDevice[0]):()=>WidgetUiSnapshot.Read().ToArray();
            using(var dialog=new FirstRunDialog(preferences,source,dark,true))dialog.ShowDialog(this);
        }
        void AddAboutLogoMotion(PictureBox mark){AttachBrandLogoMotion(mark);tips.SetToolTip(mark,"点击点亮标志");}
        internal static void AttachBrandLogoMotion(PictureBox mark) {
            int phase=0;
            var pulse=new Timer {Interval=34};
            pulse.Tick+=delegate {if(++phase>14){pulse.Stop();phase=0;}mark.Invalidate();};
            mark.Click+=delegate {
                if(!SystemInformation.IsMenuAnimationEnabled || SystemInformation.HighContrast)return;
                phase=1;pulse.Start();mark.Invalidate();
            };
            mark.Paint+=delegate(object sender,PaintEventArgs e) {
                if(phase==0)return;
                float t=phase/15f;
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var ink=new Pen(Color.FromArgb((int)(145*(1-t)),76,226,165),2)){
                    float inset=(1-t)*6+1;
                    e.Graphics.DrawEllipse(ink,inset,inset,mark.ClientSize.Width-2*inset,mark.ClientSize.Height-2*inset);
                }
            };
            mark.Disposed+=delegate {pulse.Dispose();};

        }
    }
}

