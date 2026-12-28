using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        // Used only with mock-audio test mode; actual settings use Save() unchanged.
        internal string DockPreferencesFixturePath = null;
        Action refreshDockTheme;
        internal static void SetOrderedDockPin(WidgetUiPreferences settings,int slot,string key) {
            if(slot<0 || slot>=3)return;
            key=key??"";
            var prior=settings.DockPins[slot]??"";
            if(key.Length>0) {
                // Choosing a device already in another position swaps it with
                // the prior selection. No hidden duplicates consume display slots.
                for(int i=0;i<3;i++) if(i!=slot && settings.DockPins[i]==key) {
                    settings.DockPins[i]=prior;
                    prior="";
                }
            }
            settings.DockPins[slot]=key;
        }
        int RenderDockSettings(int y,WidgetUiPreferences settings) {
            var card=Card(y,625);
            CardText(card,"边缘隐藏","贴边收起，悬停或点击展开；通用样式全主题共享，专属样式单独记忆。");
            string[] modeNames={"光痕","双环","微点","低电优先","完整贴边","黑框收纳","Kitty 探头","Kitty 趴边","彩虹"};
            // Device identity comes from the same snapshot as the widget, even
            // when a connected receiver's battery percentage is unverified.
            var known=Snapshot().Where(d=>d!=null && !String.IsNullOrEmpty(d.Id) && !prefs.Hidden(d.Id))
                .GroupBy(d=>d.Id).Select(g=>g.First()).Take(32).ToArray();
            var namesList=new List<string>{"自动选择"};
            var keysList=new List<string>{""};
            foreach(var d in known) {
                keysList.Add(ControlPreferences.Key(d.Id));
                string type=d.Kind=="audio"?"（音频）":"";
                namesList.Add(DeviceName(d)+type);
            }
            // Keep an existing fixed setting visible even while its device is
            // temporarily absent; do not silently display it as "automatic".
            foreach(string key in settings.DockPins.Concat(new[]{settings.DockFocus})) {
                if(String.IsNullOrEmpty(key)||keysList.Contains(key))continue;
                keysList.Add(key);
                ControlDevicePreference saved;
                string name=prefs.Devices.TryGetValue(key,out saved)?(String.IsNullOrEmpty(saved.Alias)?saved.Name:saved.Alias):"已固定设备";
                namesList.Add(name+"（暂未连接）");
            }
            var names=namesList.ToArray();
            var keys=keysList.ToArray();
            var samples=known.Select((d,i)=>new DockV2Device{Id=d.Id,Kind=d.Kind,Audio=d.Kind=="audio",Percent=i%2==0?86:18}).ToList();
            // A setting preview is illustrative: always have three examples so
            // selecting three rings/dots never silently renders only two.
            var fixtures=new[]{new DockV2Device{Id="mouse-preview",Kind="mouse",Percent=86},
                new DockV2Device{Id="keyboard-preview",Kind="keyboard",Percent=52},
                new DockV2Device{Id="audio-preview",Kind="audio",Audio=true,Percent=-1}};
            foreach(var fixture in fixtures)if(samples.Count<3&&!samples.Any(d=>d.Id==fixture.Id||d.Kind==fixture.Kind))samples.Add(fixture);
            foreach(var fixture in fixtures)if(samples.Count<3&&!samples.Any(d=>d.Id==fixture.Id))samples.Add(fixture);
            var samplePool=samples.ToArray();
            string sampleKey=String.Join("|",samplePool.Select(d=>d.Id+":"+d.Kind+":"+d.Percent));
            var buttons=new PanelButton[modeNames.Length];
            ControlDockPreview previewRenderer=null;
            var clock=new System.Diagnostics.Stopwatch();
            var timer=new Timer{Interval=20};
            var canvas=new SmoothPanel{BackColor=Color.FromArgb(26,41,58),AccessibleName="边缘隐藏实时动效预览"};
            Place(card,canvas,20,186,596,132);
            timer.Tick+=delegate {canvas.Invalidate();if(clock.ElapsedMilliseconds>=2600)timer.Stop();};
            card.Disposed+=delegate {timer.Dispose();};
            canvas.Paint+=delegate(object sender,PaintEventArgs e) {
                float ms=timer.Enabled?clock.ElapsedMilliseconds:0;
                bool closing=ms>=1600;
                float t=Math.Max(0,Math.Min(1,closing?(ms-1600)/1000f:ms/1000f));
                float q=closing?DockV2.EaseLive(t,false):1-DockV2.EaseLive(t,true);
                var opts=WidgetUiPreferences.Decode(settings.Encode());
                if(previewRenderer==null)previewRenderer=new ControlDockPreview(opts,samplePool,DockSide.Right);
                var viewport=Rectangle.FromLTRB(P(9),P(31),Math.Max(P(10),canvas.ClientSize.Width-P(9)),Math.Max(P(32),canvas.ClientSize.Height-P(9)));
                if(timer.Enabled)previewRenderer.DrawFrame(e.Graphics,viewport,q,t,!closing,.84f*P(100)/100f);
                else PaintCachedPreview(e.Graphics,canvas.ClientSize,"dock-frame|"+sampleKey+"|"+String.Join("|",opts.Encode()),g=>previewRenderer.DrawFrame(g,viewport,q,t,!closing,.84f*P(100)/100f));
                using(var font=new Font("Microsoft YaHei UI",10,FontStyle.Regular))
                    TextRenderer.DrawText(e.Graphics,"动效预览 · 电量为示例，仅预览设备顺序",font,new Point(P(12),P(10)),Color.FromArgb(210,230,233));
            };
            Action<Action<WidgetUiPreferences>> save=action=>{
                action(settings);
                if(!testMode) {
                    var live=WidgetUiPreferences.Load();
                    action(live);
                    Result(live.Save());
                } else if(DockPreferencesFixturePath!=null) {
                    var live=WidgetUiPreferences.Load(DockPreferencesFixturePath);
                    action(live);
                    Result(live.Save(DockPreferencesFixturePath));
                }
            };
            Action show=delegate {
                for(int i=0;i<buttons.Length;i++) {
                    buttons[i].Tag=i==settings.EffectiveDockStyle;buttons[i].Text=settings.WidgetTheme==13&&i>=4?(i==4?"星环专属":"火箭·星门跃迁"):modeNames[i];
                    buttons[i].AccessibleDescription=i==settings.EffectiveDockStyle?"当前边缘样式":"点击应用";
                    StyleButton(buttons[i],i==settings.EffectiveDockStyle,false);buttons[i].Invalidate();
                }
                previewRenderer=null;timer.Stop();clock.Reset();
                canvas.Invalidate();
            };
            Toggle(card,"靠边收起",settings.EdgeAutoHide,b=>{save(v=>v.EdgeAutoHide=b);},18,62,124);
            var reset=Button("重置本组",false);Place(card,reset,151,61,97,31);
            var play=Button("播放 / 重播",false);Place(card,play,258,61,110,31);
            play.Click+=delegate {clock.Restart();timer.Start();canvas.Invalidate();};
            for(int i=0;i<buttons.Length;i++) {
                int mode=i;
                buttons[i]=(PanelButton)Button(settings.WidgetTheme==13&&i>=4?(i==4?"星环专属":"火箭·星门跃迁"):modeNames[i],i==settings.EffectiveDockStyle);
                var button=buttons[i];button.TextAlign=ContentAlignment.BottomCenter;button.AccessibleName=modeNames[i];
                button.Padding=new Padding(P(4),P(60),P(4),P(4));
                button.ExtraPaint=delegate(Graphics g) {
                    var opts=WidgetUiPreferences.Decode(settings.Encode());opts.SetEffectiveDockStyle(mode);
                    if(mode>=6?opts.LayoutTheme!=14:mode>3&&!WidgetUiPreferences.HasSpecialDockStyles(opts.WidgetTheme))return;
                    var viewport=Rectangle.FromLTRB(P(8),P(5),Math.Max(P(9),button.ClientSize.Width-P(8)),Math.Max(P(6),button.ClientSize.Height-P(25)));
                    PaintCachedPreview(g,button.ClientSize,"dock-thumb|"+sampleKey+"|"+String.Join("|",opts.Encode()),gg=>new ControlDockPreview(opts,samplePool,DockSide.Right,false).DrawThumbnail(gg,viewport));
                };
                button.Click+=delegate {save(v=>v.SetEffectiveDockStyle(mode));show();};
                Place(card,button,18+i*140,98,133,81);
            }
            Action fit=delegate {
                int span=Math.Max(P(240),card.ClientSize.Width-P(39));
                bool garden=settings.LayoutTheme==14;int countModes=garden?3:WidgetUiPreferences.HasSpecialDockStyles(settings.WidgetTheme)?6:4;
                int step=span/countModes;
                for(int i=0;i<buttons.Length;i++){bool visible=garden?i>=6:i<countModes;buttons[i].Visible=visible;if(visible){buttons[i].Left=P(18)+step*(garden?i-6:i);buttons[i].Width=Math.Max(P(50),step-P(6));}}
                canvas.Width=span;
            };
            card.Resize+=delegate {fit();};fit();
            refreshDockTheme=delegate {if(card.IsDisposed)return;fit();show();};
            Place(card,Label("双环/微点显示数量",small),18,328,140,32);
            var count=Choice(card,new[]{"1 台","2 台","3 台"},settings.DockCount-1,k=>{save(v=>v.DockCount=k+1);show();},164,329,88);
            count.FieldName=count.AccessibleName="双环/微点显示数量";
            Place(card,Label("展开方式",small),270,328,76,32);
            var trigger=Choice(card,new[]{"悬停或点击","仅点击"},settings.DockTrigger,k=>save(v=>v.DockTrigger=k),350,329,132);
            trigger.FieldName=trigger.AccessibleName="展开方式";
            Place(card,Label("低电优先指定设备",small),18,367,140,32);
            var focus=Choice(card,names,Array.IndexOf(keys,settings.DockFocus??""),k=>{save(v=>v.DockFocus=keys[k]);show();},164,368,300);
            focus.FieldName=focus.AccessibleName="低电优先指定设备";
            Place(card,Label("双环/微点显示顺序",cardTitle),18,407,200,28);
            Place(card,Label("按第 1、2、3 优先位排列，未连接时其余设备自动补位。",small,true),18,435,462,22);
            var priority=new PanelChoice[3];
            for(int i=0;i<3;i++) {
                int slot=i;
                Place(card,Label("第 "+(i+1)+" 优先设备",small),18,462+i*36,140,32);
                var choice=priority[i]=Choice(card,names,Array.IndexOf(keys,settings.DockPins[i]??""),n=>{
                    string key=keys[n];save(v=>SetOrderedDockPin(v,slot,key));
                    for(int j=0;j<priority.Length;j++) if(priority[j]!=null)
                        priority[j].ReplaceChoices(names,Array.IndexOf(keys,settings.DockPins[j]??""));
                    show();
                },164,463+i*36,300);
                choice.FieldName=choice.AccessibleName="第 "+(i+1)+" 优先设备";
                tips.SetToolTip(choice,choice.Text);
                choice.TextChanged+=delegate {tips.SetToolTip(choice,choice.Text);};
            }
            Action fitOptions=delegate {
                focus.Width=Math.Max(P(175),card.Width-P(182));
                foreach(var item in priority)if(item!=null)item.Width=focus.Width;
            };
            card.Resize+=delegate {fitOptions();};fitOptions();
            Place(card,Label("收起等待 ms",small),18,580,110,34);
            var delay=Number(card,settings.DockDelay,0,3000,n=>save(v=>v.DockDelay=n/50*50),130,580,96);
            delay.Increment=50;delay.AccessibleName="收起等待毫秒";
            Place(card,Label("靠近等待 ms",small),252,580,110,34);
            var approach=Number(card,settings.DockApproach,0,500,n=>save(v=>v.DockApproach=n/50*50),364,580,96);
            approach.Increment=50;approach.AccessibleName="靠近等待毫秒";
            reset.Click+=delegate {
                save(v=>{v.EdgeAutoHide=false;v.ResetEffectiveDockStyle();v.DockCount=3;v.DockTrigger=0;v.DockDelay=300;v.DockApproach=100;
                    v.DockPins=new string[3];v.DockFocus="";});
                PaintPage(true);
            };
            show();
            return y+639;
        }
    }
}
