using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        Func<bool> manualGameState;
        Action<bool> setManualGame;
        CheckBox manualGameToggle;
        bool syncingManualGame;
        internal void SetManualGameMode(Func<bool> read,Action<bool> set) {
            manualGameState=read;setManualGame=set;
            UpdateManualGameControl();
        }
        void UpdateManualGameControl() {
            if(manualGameToggle==null || manualGameToggle.IsDisposed)return;
            syncingManualGame=true;
            try {
                manualGameToggle.Enabled=setManualGame!=null;
                manualGameToggle.Checked=manualGameState!=null && manualGameState();
            } finally {syncingManualGame=false;}
        }
        void RenderGeneralGameSettings(int topY) {
            var card=Card(topY,380);
            CardText(card,"游戏模式","暂停部分动效、减少弹窗，可按需隐藏组件；免打扰只暂停通知。");
            manualGameToggle=Toggle(card,"手动开启游戏模式",manualGameState!=null && manualGameState(),b=>{
                if(!syncingManualGame && setManualGame!=null)setManualGame(b);
            },18,70,340);
            UpdateManualGameControl();
            string manual=manualGameState==null?"从桌面组件打开控制面板，才能手动切换。":"立即进入游戏模式；关闭后恢复自动识别。";
            GameHelp(card,manual,101);
            var options=testMode?new UiNotificationOptions():UiNotificationOptions.Load();
            Toggle(card,"自动识别游戏",options.AutoGame,b=>{
                if(testMode)return;
                var fresh=UiNotificationOptions.Load();fresh.AutoGame=b;Result(fresh.Save());
            },18,130,340);
            GameHelp(card,"游戏在前台时自动进入，离开时退出；隐藏名单仍有效。",161);
            var ws=WidgetUiPreferences.Load();
            Toggle(card,"游戏模式时隐藏组件",ws.AutoHideGame,b=>{
                if(testMode)return;
                var fresh=WidgetUiPreferences.Load();fresh.AutoHideGame=b;Result(fresh.Save());
            },18,190,340);
            GameHelp(card,"开启：进入手动或自动游戏模式后隐藏组件。关闭：保留组件。",221);
            Toggle(card,"游戏中播放低电量提示音",options.GameSound,b=>{
                if(testMode)return;
                var fresh=UiNotificationOptions.Load();fresh.GameSound=b;Result(fresh.Save());
            },18,250,340);
            GameHelp(card,"关闭后仅游戏中的低电提示音静音；平时不受影响。",281);
            Toggle(card,"紧急低电量允许弹窗",options.UrgentPopupInGame,b=>{
                if(testMode)return;
                var fresh=UiNotificationOptions.Load();fresh.UrgentPopupInGame=b;Result(fresh.Save());
            },18,310,340);
            GameHelp(card,"开启后仅紧急低电量可弹窗；与声音设置独立。",341);
        }
        void GameHelp(Panel card,string text,int y) {
            var help=Label(text,small,true);
            Place(card,help,19,y,470,26);
            help.AutoEllipsis=false;
            Action fit=()=>help.Width=Math.Max(1,card.ClientSize.Width-P(38));
            card.Resize+=delegate {fit();}; fit();
        }
        void RenderNotificationGameExtras(UiNotificationOptions options,int topY) {
            var card=Card(topY,146);
            CardText(card,"游戏隐藏名单","在名单内的程序进入前台也会触发游戏模式，不把全屏网页当游戏。");

            var edit=Button("管理隐藏名单",false); Place(card,edit,18,69,125,32);
            var summary=Label(GameProcessSummary(options),small);
            Place(card,summary,18,106,350,28);
            edit.Click+=delegate {
                using(var dialog=new Form {
                    Text="游戏模式 · 隐藏名单",StartPosition=FormStartPosition.CenterParent,
                    FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
                    ShowInTaskbar=false,ClientSize=new Size(P(494),P(324)),Font=normal,BackColor=paper
                }) {
                    Place(dialog,Label("选中游戏或应用的 .exe。只保存程序名，不会启动应用。",small),18,12,455,28);
                    var listShell=new SmoothPanel {BackColor=surface};
                    Place(dialog,listShell,18,48,458,184);
                    var list=new ListBox {SelectionMode=SelectionMode.MultiExtended,IntegralHeight=false,
                        BackColor=surface,ForeColor=ink,BorderStyle=BorderStyle.None,HorizontalScrollbar=true,AccessibleName="隐藏名单"};
                    list.Items.AddRange(options.GameProcesses.Select(n=>(object)(n+".exe")).ToArray());
                    Place(listShell,list,11,9,436,164);
                    var browse=Button("浏览添加…",false);
                    var remove=Button("移除所选",false);
                    var save=Button("保存",true);
                    var cancel=Button("取消",false);cancel.DialogResult=DialogResult.Cancel;
                    Place(dialog,browse,18,247,106,32);Place(dialog,remove,133,247,97,32);
                    Place(dialog,save,293,247,83,32);Place(dialog,cancel,389,247,87,32);
                    dialog.AcceptButton=save;dialog.CancelButton=cancel;
                    Func<string[]> entries=()=>GameModeDetector.ParseGameProcesses(String.Join(";",list.Items.Cast<string>()));
                    browse.Click+=delegate {
                        using(var picker=new OpenFileDialog {Title="选择游戏或应用程序",Filter="应用程序 (*.exe)|*.exe",
                            CheckFileExists=true,CheckPathExists=true,Multiselect=true,RestoreDirectory=true}) {
                            if(picker.ShowDialog(dialog)!=DialogResult.OK)return;
                            var previous=entries();
                            var next=GameModeDetector.BrowseGameProcesses(previous,picker.FileNames);
                            if(next.Length==previous.Length) {
                                MessageBox.Show(dialog,previous.Length>=32?"最多可添加 32 个程序，请先移除一项。":"所选程序已在名单里，或者文件名不受支持。",
                                    dialog.Text,MessageBoxButtons.OK,MessageBoxIcon.Information);
                                return;
                            }
                            list.Items.Clear();list.Items.AddRange(next.Select(n=>(object)(n+".exe")).ToArray());
                            list.SelectedIndex=next.Length-1;
                        }
                    };
                    remove.Click+=delegate {
                        foreach(var i in list.SelectedIndices.Cast<int>().OrderByDescending(i=>i).ToArray())list.Items.RemoveAt(i);
                    };
                    save.Click+=delegate {
                        var next=entries(); var fresh=testMode?options:UiNotificationOptions.Load(); fresh.GameProcesses=next;
                        if(!testMode&&!fresh.Save()){Result(false);return;}
                        options.GameProcesses=next;
                        dialog.DialogResult=DialogResult.OK;
                    };
                    if(dialog.ShowDialog(this)==DialogResult.OK) {
                        summary.Text=GameProcessSummary(options);
                        Result(true,"隐藏名单已保存。");
                    }
                }
            };
        }
        static string GameProcessSummary(UiNotificationOptions options) {
            return options.GameProcesses.Length==0?"还没有手动添加的程序":options.GameProcesses.Length+" 个手动添加的程序";
        }
    }
}

