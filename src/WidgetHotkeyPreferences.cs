using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace JiGe {
    internal sealed class WidgetHotkeyPreferences {
        internal static readonly string PathName=Path.Combine(WidgetUiPreferences.DataDirectory,"widget-hotkeys.ini");
        internal static readonly string[] Names={"显示/隐藏组件","控制面板","迷你控制中心","刷新电量","音频页面","鼠标 DPI 面板","勿扰模式","游戏模式"};
        internal readonly Keys[] KeysForAction={Keys.Alt|Keys.Shift|Keys.B,Keys.Alt|Keys.Shift|Keys.G,
            Keys.Alt|Keys.Shift|Keys.Space,Keys.None,Keys.None,Keys.None,Keys.None,Keys.None};
        internal static WidgetHotkeyPreferences Load() {
            try {return Decode(File.ReadAllLines(PathName));}
            catch(IOException) {return new WidgetHotkeyPreferences();} catch(UnauthorizedAccessException) {return new WidgetHotkeyPreferences();}
        }
        internal static DateTime Revision() {try{return File.GetLastWriteTimeUtc(PathName);}catch(IOException){return DateTime.MinValue;}catch(UnauthorizedAccessException){return DateTime.MinValue;}}
        internal static bool Valid(Keys value) {
            if(value==Keys.None)return true;
            var key=value&Keys.KeyCode;
            var mod=value&Keys.Modifiers;
            return (mod&(Keys.Alt|Keys.Control))!=0 && (mod&~(Keys.Alt|Keys.Control|Keys.Shift))==0 &&
                ((key>=Keys.A && key<=Keys.Z)||(key>=Keys.D0 && key<=Keys.D9)||(key>=Keys.F1 && key<=Keys.F12)||key==Keys.Space);
        }
        internal static WidgetHotkeyPreferences Decode(IEnumerable<string> lines) {
            var result=new WidgetHotkeyPreferences();
            foreach(var line in lines) {
                var pair=line.Split('='); int index,value;
                if(pair.Length==2 && Int32.TryParse(pair[0],out index) && Int32.TryParse(pair[1],out value) &&
                    index>=0 && index<Names.Length && Valid((Keys)value)) result.KeysForAction[index]=(Keys)value;
            }
            var seen=new HashSet<Keys>();
            for(int i=0;i<Names.Length;i++)if(result.KeysForAction[i]!=Keys.None && !seen.Add(result.KeysForAction[i]))result.KeysForAction[i]=Keys.None;
            return result;
        }
        internal bool Save() {
            return WidgetUiPreferences.Write(PathName,String.Join("\r\n",
                KeysForAction.Select((key,i)=>i+"="+(int)key).ToArray()));
        }
        internal static uint Modifiers(Keys value) {
            uint result=0x4000;
            if((value&Keys.Alt)!=0)result|=1;
            if((value&Keys.Control)!=0)result|=2;
            if((value&Keys.Shift)!=0)result|=4;
            return result;
        }
    }


    internal sealed partial class ControlPanelWindow {
        sealed class ShortcutCaptureForm:Form {
            internal Func<Keys,bool> ReceiveKey;
            protected override bool ProcessCmdKey(ref Message m,Keys keyData) {
                if(ReceiveKey!=null&&ReceiveKey(keyData))return true;
                return base.ProcessCmdKey(ref m,keyData);
            }
            protected override void OnKeyDown(KeyEventArgs e){
                if(ReceiveKey!=null&&ReceiveKey(e.KeyData)){e.Handled=true;e.SuppressKeyPress=true;return;}
                base.OnKeyDown(e);
            }
        }
        static string HotkeyDisplay(Keys keys) {
            if(keys==Keys.None)return "未设置";
            var parts=new List<string>();
            if((keys&Keys.Control)!=0)parts.Add("Ctrl");
            if((keys&Keys.Alt)!=0)parts.Add("Alt");
            if((keys&Keys.Shift)!=0)parts.Add("Shift");
            var key=keys&Keys.KeyCode;
            parts.Add(key>=Keys.D0&&key<=Keys.D9?((int)key-(int)Keys.D0).ToString():key.ToString());
            return String.Join(" + ",parts.ToArray());
        }
        Form BuildWidgetHotkeyDialog(WidgetHotkeyPreferences initial,Func<WidgetHotkeyPreferences,bool> saveSettings){
            // A physical 1080p display at 200% cannot fit the nominal
            // 1200px dialog. Fit only when needed, before WinForms constrains
            // the client area, so the save/restore controls remain reachable.
            var work=Screen.FromControl(this).WorkingArea;
            float fit=Math.Min(1f,Math.Min(Math.Max(1,work.Width-32)/(float)P(560),Math.Max(1,work.Height-32)/(float)P(600)));
            Func<int,int> px=n=>Math.Max(1,(int)Math.Round(P(n)*fit));
            Action<Control,Control,int,int,int,int> place=(parent,control,x,y,w,h)=>{
                if(control.Parent!=parent)parent.Controls.Add(control);
                control.SetBounds(px(x),px(y),px(w),px(h));
            };
            var dialog=new ShortcutCaptureForm{Text="全局快捷键",StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,ClientSize=new Size(px(560),px(600)),
                MinimizeBox=false,MaximizeBox=false,KeyPreview=true,Font=normal,BackColor=paper,ForeColor=ink,AutoScaleMode=AutoScaleMode.None};
            RoundedControl(dialog,px(20));
            place(dialog,Label("全局快捷键",heading),24,16,440,40);
            place(dialog,Label("点击快捷键按钮，直接按下组合键，设置立即生效。",small,true),24,60,512,24);
            var shell=new SmoothPanel{BackColor=surface};
            place(dialog,shell,24,96,512,386);
            shell.Paint+=delegate(object o,PaintEventArgs e){
                var g=e.Graphics;g.Clear(paper);g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var shape=Round(new Rectangle(1,1,shell.Width-3,shell.Height-3),px(20)))
                using(var b=new SolidBrush(surface))using(var pen=new Pen(border,Math.Max(.85f,scale))){
                    g.FillPath(b,shape);g.DrawPath(pen,shape);
                }
                using(var pen=new Pen(border,Math.Max(.85f,scale)))
                    for(int i=1;i<8;i++)g.DrawLine(pen,px(20),px(8+46*i),shell.Width-px(20),px(8+46*i));
            };
            var current=initial; var fields=new Button[WidgetHotkeyPreferences.Names.Length];var clear=new Button[fields.Length];
            var tip=Label("使用 Ctrl 或 Alt，搭配字母、数字、空格或 F1–F12。",small,true);
            tip.AutoEllipsis=false;place(dialog,tip,24,494,512,44);
            int active=-1;
            Action<string,bool> status=(s,error)=>{tip.Text=s;tip.ForeColor=error?(dark?Color.FromArgb(255,170,159):Color.FromArgb(161,47,43)):muted;};
            Action refresh=delegate{
                for(int i=0;i<fields.Length;i++){
                    bool armed=i==active;fields[i].Text=armed?"请按组合键…":HotkeyDisplay(current.KeysForAction[i]);
                    fields[i].Tag=armed;StyleButton(fields[i],armed,false);fields[i].Invalidate();
                    clear[i].Enabled=current.KeysForAction[i]!=Keys.None;
                    fields[i].AccessibleName=WidgetHotkeyPreferences.Names[i]+" · "+fields[i].Text;
                }
            };
            Action<int,Keys> commit=(index,entry)=>{
                if(entry!=Keys.None&&current.KeysForAction.Where((key,j)=>j!=index&&key==entry).Any()){
                    status("该组合键已用于几格的其他操作，请换一个。",true);return;}
                Keys previous=current.KeysForAction[index];current.KeysForAction[index]=entry;
                if(!saveSettings(current)){current.KeysForAction[index]=previous;status("未能保存快捷键，请重试。",true);return;}
                active=-1;refresh();status(entry==Keys.None?"已清除快捷键。":"已保存，快捷键立即生效。",false);
            };
            for(int i=0;i<fields.Length;i++){
                int index=i,y=8+46*i;
                place(shell,Label(WidgetHotkeyPreferences.Names[i],normal),20,y+6,220,34);
                var field=fields[i]=Button("",false);field.Font=bold;place(shell,field,240,y+6,194,34);
                field.Click+=delegate{if(active==index){active=-1;refresh();status("已取消录入。",false);return;}
                    active=index;refresh();status("等待按键…  按 Esc 取消录入，按 Delete 清除。",false);};
                var reset=clear[i]=Button("清除",false);reset.Font=small;reset.AccessibleName="清除"+WidgetHotkeyPreferences.Names[i];
                place(shell,reset,442,y+6,54,34);reset.Click+=delegate{commit(index,Keys.None);};
            }
            dialog.ReceiveKey=entry=>{
                if(active<0)return false;
                var key=entry&Keys.KeyCode;
                if(key==Keys.Escape){active=-1;refresh();status("已取消录入。",false);return true;}
                if(key==Keys.ShiftKey||key==Keys.Menu||key==Keys.ControlKey||key==Keys.LShiftKey||key==Keys.RShiftKey||key==Keys.LControlKey||key==Keys.RControlKey||key==Keys.LMenu||key==Keys.RMenu)return true;
                if(key==Keys.Delete||key==Keys.Back){commit(active,Keys.None);return true;}
                if(!WidgetHotkeyPreferences.Valid(entry)||entry==Keys.None){status("请按 Ctrl 或 Alt 与一个字母、数字、空格或 F1–F12 的组合。",true);return true;}
                commit(active,entry);return true;
            };
            var defaults=Button("恢复默认",false);place(dialog,defaults,24,548,112,36);
            defaults.Click+=delegate{var next=new WidgetHotkeyPreferences();if(!saveSettings(next)){status("未能保存快捷键，请重试。",true);return;}current=next;active=-1;refresh();status("已恢复默认快捷键。",false);};
            var done=Button("完成",true);place(dialog,done,416,548,120,36);
            done.Click+=delegate{dialog.Close();};
            // Escape first cancels capture; otherwise closes the editor. A close button
            // never rolls back changes already saved, unlike the old staged text input.
            dialog.CancelButton=done;
            if(fit<.999f){
                var ownedFonts=new List<Font>();
                Action<Control> fitFonts=null;
                fitFonts=control=>{
                    var font=control.Font;
                    var resized=new Font(font.FontFamily,font.Size*fit,font.Style,font.Unit);
                    ownedFonts.Add(resized);control.Font=resized;
                    foreach(Control child in control.Controls)fitFonts(child);
                };
                fitFonts(dialog);dialog.Disposed+=delegate{foreach(var font in ownedFonts)font.Dispose();};
            }
            refresh();return dialog;
        }
        void EditWidgetHotkeys() {
            var current=testMode?new WidgetHotkeyPreferences():WidgetHotkeyPreferences.Load();
            using(var dialog=BuildWidgetHotkeyDialog(current,p=>testMode||p.Save()))dialog.ShowDialog(this);
            if(!testMode)Result(true,"快捷键即时保存，系统级冲突将在组件内提示。");
        }
        internal void ShowAudioPage() {Navigate(1);}
    }
}
