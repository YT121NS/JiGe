using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        internal bool DockBlocksCollapse { get { return !String.IsNullOrEmpty(detailId); } }
        ControlDevice[] Snapshot() {
            if(readDevices!=null) return readDevices()??new ControlDevice[0];
            if(testMode) return new ControlDevice[0];
            return WidgetUiSnapshot.Read().Select(d=>new ControlDevice {
                Id=d.Id,Name=d.Name,Kind=d.Kind,Level=d.Level,Measurement=d.Charge,
                State=d.Level=="未知"?"电量未知":d.Stale?"最近读数 · 缓存":"已读取",Transport=d.Transport,Provider=d.Source,
                Stale=d.Stale,Charging=d.Charging,MeasuredUtc=d.MeasuredUtc
            }).ToArray();
        }
        void UpdateDevices(bool force) {
            if(!force && summaryMotionActive) return;
            currentDevices=Snapshot().Where(d=>d!=null && !String.IsNullOrWhiteSpace(d.Id))
                .GroupBy(d=>d.Id,StringComparer.Ordinal).Select(g=>g.First()).ToArray();
            bool remembered=false;
            if(!testMode) foreach(var device in currentDevices) remembered|=prefs.RememberDevice(device);
            if(remembered) Save();
            var signature=String.Join("\n",currentDevices.Select(d=>String.Join("|",d.Id,d.Name,d.Kind,d.State,d.Level,
                d.Transport,detailId==null?"":d.Measurement,d.Provider,d.Stale.ToString(),d.Charging.ToString(),d.DesktopOverflow.ToString(),detailId==null?"":d.MeasuredUtc.Ticks.ToString())));
            if(force || signature!=deviceSignature) {
                deviceSignature=signature;
                PaintPage(!force);
            }
        }
        string DeviceName(ControlDevice d) {
            return prefs.NameFor(d.Id,String.IsNullOrWhiteSpace(d.Name)?"未命名设备":d.Name);
        }
        static bool Percent(string value,out int n) {
            return Int32.TryParse((value??"").Trim().TrimEnd('%'),out n) && n>=0 && n<=100;
        }
        void RenderDevices() {
            if(detailId!=null) { RenderDetail(); return; }
            deviceListIcons.Clear();
            deviceSummaryGlyphs.Clear();
            int y=OverviewSummary();
            int over=currentDevices.Count(d=>d.DesktopOverflow);if(over>0){var cap=Card(y,96);CardText(cap,"桌面设备已达上限","有 "+over+" 台未纳入桌面，仍保留在设备概览与历史中。隐藏或调整优先显示的设备即可改变桌面展示。");y+=108;}
            if(currentDevices.Length==0) {
                EmptyDeviceIllustration(Card(y,228));
                y+=242;
            } else {
                foreach(var d in currentDevices) {
                    AddDeviceCard(d,y);
                    y+=92;
                }
            }
            y=RenderOverviewAudio(y);
            var present=new HashSet<string>(currentDevices.Select(d=>ControlPreferences.Key(d.Id)),StringComparer.Ordinal);
            var previous=prefs.Devices.Where(x=>!present.Contains(x.Key)).OrderBy(x=>x.Value.Name).Take(35).ToArray();
            var formerCard=Card(y,48);
            var expander=Button((former?"⌄":"›")+"   曾连接的设备  ·  "+previous.Length,false);
            expander.TextAlign=ContentAlignment.MiddleLeft;
            expander.AccessibleName="曾连接的设备展开收起";
            expander.Click+=delegate {
                int before=-list.AutoScrollPosition.Y;
                bool keyboard=expander.Focused;
                former=!former; PaintPage(true);
                var next=list.Controls.Cast<Control>().SelectMany(c=>c.Controls.Cast<Control>()).FirstOrDefault(c=>c.AccessibleName=="曾连接的设备展开收起");
                if(keyboard && next!=null && next.CanFocus) next.Focus();
                SetContentScroll(before);
            };
            Place(formerCard,expander,12,8,240,32);
            y+=60;
            if(former) {
                if(previous.Length==0){CardText(Card(y,72),"没有本地记录","使用过的设备会在这里显示。");y+=84;}
                foreach(var pair in previous) {
                    string key=pair.Key;
                    var data=pair.Value;
                    var p=Card(y,66); y+=76;
                    var name=Label(String.IsNullOrWhiteSpace(data.Alias)?data.Name:data.Alias,cardTitle);
                    Place(p,name,20,8,320,28);
                    Place(p,Label("当前未观察到 · 保留原设置",small,true),20,32,320,25);
                    var forget=Button("移除记录",false);
                    PlaceRight(p,forget,16,96);
                    forget.Click+=delegate {
                        if(MessageBox.Show(this,"移除此设备的面板记录及自定义图标？已有历史不受影响。",Text,
                            MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes) return;
                        prefs.Forget(key); Save(); PaintPage(true);
                    };
                }
            }

        }
        // One quiet blue focussing zone. Counts derive from actual device state,
        // rather than fabricated battery averages or estimates.
        Color SummaryTileFill() {return dark?Color.FromArgb(44,57,56):Color.FromArgb(242,249,247);}
        void RefreshSummaryGlyphTheme() {
            foreach(var anchor in deviceSummaryGlyphs.Values) {
                if(anchor==null||anchor.IsDisposed)continue;
                anchor.BackColor=SummaryTileFill();
                anchor.ForeColor=ink;
                anchor.Invalidate();
                if(anchor.Parent!=null)anchor.Parent.Invalidate();
            }
        }
        int OverviewSummary() {
            var hero=Card(0,160);
            var headingText=Label("电量一览",cardTitle);Place(hero,headingText,20,8,156,32);
            int live=currentDevices.Count(d=>{int amount;return !d.Stale && Percent(d.Level,out amount);});
            int charging=currentDevices.Count(d=>d.Charging&&!d.Stale);
            var stats=Label("已识别 "+currentDevices.Length+" 台  ·  有效电量 "+live+" 台  ·  充电 "+charging+" 台",small,true);stats.TextAlign=ContentAlignment.MiddleRight;
            Place(hero,stats,220,12,440,24);
            var tiles=new List<Panel>();
            foreach(var d in currentDevices.Take(3)){
                var device=d;var tile=new SmoothPanel{BackColor=hero.BackColor,Cursor=Cursors.Hand,AccessibleName=DeviceName(d)+" · 电量摘要"};
                hero.Controls.Add(tile);tiles.Add(tile);
                var anchor=new SmoothPanel {BackColor=SummaryTileFill(),ForeColor=ink,Cursor=Cursors.Hand,TabStop=false};
                tile.Controls.Add(anchor);deviceSummaryGlyphs[device.Id]=anchor;
                Action alignGlyph=delegate {int extent=2*(P(26)+P(3));anchor.SetBounds(P(39)-extent/2,(tile.Height-extent)/2,extent,extent);};
                tile.Resize+=delegate {alignGlyph();};alignGlyph();
                anchor.Paint+=delegate(object sender,PaintEventArgs e) {
                    var g=e.Graphics;g.Clear(SummaryTileFill());g.SmoothingMode=SmoothingMode.AntiAlias;
                    float cx=anchor.Width*.5f,cy=anchor.Height*.5f,radius=P(26);
                    Color ring=muted;int n;bool valid=Percent(device.Level,out n);
                    if(valid&&!device.Stale)ring=BatteryColor(n,device.Charging);
                    var circle=new RectangleF(cx-radius,cy-radius,radius*2,radius*2);
                    using(var rail=new Pen(Color.FromArgb(85,border),Math.Max(2,P(4))))g.DrawEllipse(rail,circle);
                    if(valid&&n>0)using(var pen=new Pen(ring,Math.Max(2,P(4)))){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,circle,-90,Math.Min(359.9f,n*3.6f));}
                    int icon=P(23);IconLine(g,device.Kind,(int)(cx-icon/2),(int)(cy-icon/2),icon,ink);
                };
                tile.Paint+=delegate(object sender,PaintEventArgs e){
                    var g=e.Graphics;g.Clear(hero.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                    var box=new Rectangle(2,2,Math.Max(1,tile.Width-5),Math.Max(1,tile.Height-5));
                    using(var shape=Round(box,P(21)))using(var fill=new SolidBrush(SummaryTileFill()))g.FillPath(fill,shape);
                    int n;bool valid=Percent(device.Level,out n);
                    string value=valid?device.Level+(device.Stale&&!device.Level.EndsWith("*")?"*":""):"—";
                    int tx=P(80);int bodyWidth=Math.Max(1,tile.Width-tx-P(8));
                    using(var f=new Font("Segoe UI Variable Text",P(28),FontStyle.Bold,GraphicsUnit.Pixel))TextRenderer.DrawText(g,value,f,new Rectangle(tx,P(16),bodyWidth,P(34)),valid?ink:muted,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g,DeviceName(device),small,new Rectangle(tx,P(56),bodyWidth,P(23)),ink,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g,device.Charging&&!device.Stale&&valid?"正在充电":!valid?"电量未知":device.Stale?"上次读数":"已连接",small,new Rectangle(tx,P(80),bodyWidth,P(20)),device.Charging?green:muted,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                };
                tile.Click+=delegate {EnterDeviceDetail(device.Id,anchor);};anchor.Click+=delegate {EnterDeviceDetail(device.Id,anchor);};tips.SetToolTip(tile,DeviceName(device));tips.SetToolTip(anchor,DeviceName(device));
            }
            if(tiles.Count==0){var none=Label("暂无外设电量。连接设备后会在这里显示。",normal,true);Place(hero,none,24,62,350,46);}
            Action fit=delegate{
                stats.Left=Math.Max(P(175),hero.Width-P(414));stats.Width=Math.Max(P(120),hero.Width-stats.Left-P(18));
                int step=(hero.Width-P(36))/Math.Max(1,tiles.Count);
                for(int i=0;i<tiles.Count;i++)tiles[i].SetBounds(P(17)+i*step,P(43),Math.Max(1,step-P(7)),P(106));
            };
            hero.Resize+=delegate{fit();};fit();return 174;
        }
        void AddDeviceCard(ControlDevice d,int y) {
            var card=Card(y,80);
            Control glyph=AddDeviceIcon(card,d.Kind,d.Id);
            deviceListIcons[d.Id]=glyph;
            var name=Label(DeviceName(d),cardTitle);
            bool storedRainy=d.Id==Widget.RainyDisplayId && d.Stale && d.MeasuredUtc!=default(DateTime) &&
                d.Provider=="Rainy75 上次有线读取";
            string state=prefs.Hidden(d.Id)?"已在桌面隐藏":d.DesktopOverflow?"桌面已满 · 暂未显示":storedRainy?"上次有线读数":d.Level=="未知"?"电量未知":d.Stale?"最近读数 · 缓存":
                d.Charging?"充电中":String.IsNullOrWhiteSpace(d.Level) || String.IsNullOrWhiteSpace(d.State)?"已识别":d.State;
            var sub=Label(String.Join("  ·  ",new[]{d.Transport,state}.Where(s=>!String.IsNullOrWhiteSpace(s))),small,true);
            Place(card,name,68,9,260,33); Place(card,sub,69,40,240,24);
            var more=Button("···",false);
            StyleButton(more,false,true);
            more.AccessibleName=DeviceName(d)+" 的操作";
            PlaceRight(card,more,22,34);
            var level=Label(String.IsNullOrWhiteSpace(d.Level)?"—":d.Level,panelNumber,d.Stale && !storedRainy);
            level.AccessibleName=DeviceName(d)+" 的电量："+(String.IsNullOrWhiteSpace(d.Level)?"未知":d.Level);
            level.TextAlign=ContentAlignment.MiddleRight;
            Place(card,level,0,18,68,42);
            var bar=new SmoothPanel { BackColor=surface };
            Place(card,bar,0,31,120,17);
            bar.Paint+=delegate(object sender,PaintEventArgs e) {
                var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
                var track=new Rectangle(0,P(5),bar.Width,P(6));
                int n;
                using(var b=new SolidBrush(border)) using(var p=Round(track,P(3))) g.FillPath(b,p);
                if(Percent(d.Level,out n) && bar.Width*n/100>1) {
                    int width=bar.Width*n/100;
                    using(var b=new SolidBrush(d.Stale && !storedRainy?muted:BatteryColor(n,d.Charging)))
                    using(var p=Round(new Rectangle(0,track.Y,width,track.Height),P(3))) g.FillPath(b,p);
                }
            };
            Action size=delegate {
                level.Left=more.Left-P(75);
                // Protect actual names and transport text; decorative progress
                // is the flexible column on compact layouts.
                int labelNeeded=Math.Max(P(188),Math.Min(P(270),TextRenderer.MeasureText(sub.Text,sub.Font).Width+P(12)));
                int barWidth=Math.Min(P(220),Math.Max(0,level.Left-P(16)-P(80)-labelNeeded));
                bar.Left=level.Left-P(16)-barWidth;
                bar.Width=Math.Max(1,barWidth); bar.Visible=barWidth>=P(35);
                name.Width=sub.Width=Math.Max(P(80),(bar.Visible?bar.Left:level.Left)-P(80));
                tips.SetToolTip(name,name.Text);tips.SetToolTip(sub,sub.Text);
            };
            card.Resize+=delegate { size(); }; size();
            Action show=delegate { EnterDeviceDetail(d.Id,glyph); };
            foreach(Control c in new Control[]{card,name,sub,bar,level,glyph}) {
                c.Cursor=Cursors.Hand; c.Click+=delegate { show(); };
            }
            more.Click+=delegate {
                var menu=DeviceCardMenu(d,show);
                menu.Closed+=delegate { DisposePanelMenuLater(menu); };
                menu.Show(more,0,more.Height);
            };
        }
        ContextMenuStrip DeviceCardMenu(ControlDevice d,Action show) {
            var menu=PanelMenu();
            menu.Items.Add("查看详情",null,delegate { show(); });
            menu.Items.Add("重命名",null,delegate { Rename(d); });
            menu.Items.Add(prefs.Hidden(d.Id)?"在桌面显示":"在桌面隐藏",null,delegate {
                prefs.SetHidden(d,!prefs.Hidden(d.Id)); Save(); PaintPage();
            });
            return menu;
        }
        internal static Color BatteryColor(int n,bool charging) {
            if(charging) return Color.FromArgb(40,201,130);
            if(n<=5) return Color.FromArgb(255,98,108);
            if(n<=10) return Color.FromArgb(255,159,67);
            if(n<=20) return Color.FromArgb(238,179,57);
            return Color.FromArgb(0,155,116);
        }
        Control AddDeviceIcon(Panel parent,string kind,string id=null,bool hero=false) {
            var visual=new SmoothPanel { BackColor=parent.BackColor };
            Place(parent,visual,hero?16:15,hero?18:17,hero?54:42,hero?54:42);
            var image=String.IsNullOrEmpty(id)?null:ControlPreferences.Thumbnail(id);
            visual.Paint+=delegate(object sender,PaintEventArgs e) {
                var g=e.Graphics;g.Clear(parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                var bounds=new Rectangle(1,1,Math.Max(1,visual.Width-3),Math.Max(1,visual.Height-3));
                using(var path=Round(bounds,P(12))) {
                    using(var brush=new SolidBrush(DeviceGlyphBackground()))g.FillPath(brush,path);
                    if(image!=null) {
                        var state=g.Save();g.SetClip(path);
                        g.DrawImage(image,P(3),P(3),Math.Max(1,visual.Width-P(6)),Math.Max(1,visual.Height-P(6)));
                        g.Restore(state);
                    } else {
                        int size=Math.Max(P(15),Math.Min(visual.Width,visual.Height)*5/9);
                        IconLine(g,kind,(visual.Width-size)/2,(visual.Height-size)/2,size,ink);
                    }
                }
            };
            if(image!=null) visual.Disposed+=delegate { image.Dispose(); };
            visual.Resize+=delegate { visual.Invalidate(); };
            return visual;
        }
        void Rename(ControlDevice d) {
            using(var dialog=new Form { Text="重命名设备", StartPosition=FormStartPosition.CenterParent, FormBorderStyle=FormBorderStyle.FixedDialog,
                MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,ClientSize=new Size(P(360),P(128)),BackColor=paper,ForeColor=ink }) {
                var box=new TextBox { Text=DeviceName(d),MaxLength=60,Font=normal,BackColor=surface,ForeColor=ink };
                var done=Button("保存",true); done.DialogResult=DialogResult.OK;
                var cancel=Button("取消",false); cancel.DialogResult=DialogResult.Cancel;
                Place(dialog,box,16,18,325,31); Place(dialog,done,152,70,88,32); Place(dialog,cancel,253,70,88,32);
                dialog.AcceptButton=done; dialog.CancelButton=cancel; box.SelectAll();
                if(dialog.ShowDialog(this)==DialogResult.OK) { prefs.SetAlias(d,box.Text); Save(); PaintPage(); }
            }
        }
        void PickImage(ControlDevice d) {
            using(var select=new OpenFileDialog { CheckFileExists=true,Multiselect=false,Filter="PNG/JPEG 图片|*.png;*.jpg;*.jpeg" }) {
                if(select.ShowDialog(this)!=DialogResult.OK) return;
                if(!ControlPreferences.ImportThumbnail(d.Id,select.FileName)) {
                    MessageBox.Show(this,"请选择 8 MB 以内、边长不超过 4096px 的 PNG 或 JPEG。",Text);
                    return;
                }
                Save(); PaintPage();
            }
        }
        void RenderDetail() {
            var d=currentDevices.FirstOrDefault(x=>x.Id==detailId);
            if(d==null) { CardText(Card(0,85),"当前未观察到这台设备","返回列表后可重新检测。"); return; }
            var hero=Card(0,148);
            detailGlyph=AddDeviceIcon(hero,d.Kind,d.Id,true);
            var name=Label(DeviceName(d),heading);
            Place(hero,name,85,8,420,40);
            bool unknown=String.IsNullOrWhiteSpace(d.Level)||d.Level=="未知"||d.Level=="—";
            var level=Label(unknown?"电量未知":d.Level+(d.Stale?"  ·  上次已知读数":""),bold);
            Place(hero,level,
                87,53,385,28);
            var rename=Button("重命名",false); PlaceRight(hero,rename,62,94); rename.Click+=delegate { Rename(d); };
            var ring=new SmoothPanel {BackColor=surface,AccessibleName="当前电量环"};
            Place(hero,ring,0,24,96,96);
            Action ringFit=delegate {ring.Left=Math.Max(P(220),hero.Width-P(222));};
            hero.Resize+=delegate {ringFit();}; ringFit();
            ring.Paint+=delegate(object sender,PaintEventArgs e) {
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                var oval=new Rectangle(P(8),P(8),P(77),P(77));
                using(var background=new Pen(border,P(5)))e.Graphics.DrawEllipse(background,oval);
                int val;
                if(Int32.TryParse((d.Level??"").TrimEnd('%'),out val) && val>=0 && val<=100) {
                    using(var fill=new Pen(d.Stale?muted:BatteryColor(val,d.Charging),P(5))) {
                        fill.StartCap=fill.EndCap=LineCap.Round;
                        if(val>0)e.Graphics.DrawArc(fill,oval,-90,3.6f*val);
                    }
                    TextRenderer.DrawText(e.Graphics,val+"%",cardTitle,ring.ClientRectangle,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                } else TextRenderer.DrawText(e.Graphics,"—",cardTitle,ring.ClientRectangle,muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
            Action fitTitle=delegate {name.Width=level.Width=Math.Max(P(80),ring.Left-P(94));};
            hero.Resize+=delegate {fitTitle();}; fitTitle();
            var info=Card(160,116);
            CardText(info,"设备信息",String.Join("  ·  ",new[]{d.Transport,d.State,d.Measurement}.Where(s=>!String.IsNullOrWhiteSpace(s))));
            string stamp=d.MeasuredUtc==default(DateTime)?"没有读取时间":d.MeasuredUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
            Place(info,Label("读数时间："+stamp,small,true),18,76,460,25);
            var personalize=Card(288,80);
            bool shown=!prefs.Hidden(d.Id);
            var hide=Toggle(personalize,shown?"显示":"隐藏",shown,visible=>{
                prefs.SetHidden(d,!visible); Save();
            },0,24,104);
            hide.AccessibleName="桌面展示";
            hide.CheckedChanged+=delegate {hide.Text=hide.Checked?"显示":"隐藏";};
            PlaceRight(personalize,hide,24,104);
            DetailActionText(personalize,"桌面展示","隐藏不会影响原有设备读取。",hide);
            var action=Card(380,80);
            var control=Button(d.CanDpi && openDpi!=null?"DPI 档位":"设备诊断",false); PlaceRight(action,control,24,110);
            DetailActionText(action,"设备操作",d.CanDpi && openDpi!=null?"仅支持确认过的 DPI 功能和有效目标。":"这里不提供未经核验的硬件控制。",control);
            control.Click+=delegate { if(d.CanDpi && openDpi!=null) openDpi(d.Id); else RunDiagnostics(); };
            var history=Card(472,79);
            var h=Button("查看历史",false); PlaceRight(history,h,23,110);
            DetailActionText(history,"电量历史","电量历史只收录已确认的新鲜读数。",h);
            h.Click+=delegate { historySelection=UiBatterySample.KeyFor(d.Id); Navigate(4); };
            AddDetailReminder(d,563);
        }
        // The generic CardText spans the full row, covering sibling buttons in
        // native WinForms z-order. Detail cards reserve the real action column.
        void DetailActionText(Panel card,string title,string help,Control action) {
            var headingLabel=Label(title,cardTitle);
            var detailLabel=Label(help,small,true);
            Place(card,headingLabel,18,5,160,30);
            Place(card,detailLabel,18,36,160,39);
            Action fit=delegate {
                headingLabel.Width=detailLabel.Width=Math.Max(1,action.Left-P(30));
                action.BringToFront();
            };
            card.Resize+=delegate {fit();};fit();
        }
        internal static void IconLine(Graphics g,string kind,int x,int y,int size,Color color) {
            var save=g.Save();
            g.TranslateTransform(x,y);
            g.ScaleTransform(size/24f,size/24f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(color,1.65f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}) {
                switch((kind??"").ToLowerInvariant()) {
                    case "mouse":
                        using(var path=Round(new Rectangle(5,2,14,20),6)) g.DrawPath(p,path);
                        g.DrawLine(p,12,6,12,10); break;
                    case "keyboard":
                        using(var path=Round(new Rectangle(2,5,20,14),3)) g.DrawPath(p,path);
                        for(int a=0;a<3;a++) for(int b=0;b<4;b++) g.DrawLine(p,6+b*4,8+a*3,7+b*4,8+a*3);
                        break;
                    case "speaker":
                        g.DrawPolygon(p,new[]{new Point(3,9),new Point(7,9),new Point(12,5),new Point(12,19),new Point(7,15),new Point(3,15)});
                        g.DrawArc(p,9,6,11,12,-58,116); break;
                    case "headset":
                        g.DrawArc(p,3,2,18,18,180,180);
                        g.DrawRectangle(p,3,11,4,8); g.DrawRectangle(p,17,11,4,8); break;
                    case "gamepad":
                        WidgetArt.DrawControllerOutline(g,new PointF(12,12),.66f,color,1.65f/.66f);
                        // gamepad outline includes sticks and buttons.
                        break;
                    case "layers":
                        for(int i=0;i<3;i++) g.DrawPolygon(p,new[]{new Point(2,7+i*4),new Point(12,3+i*4),
                            new Point(22,7+i*4),new Point(12,11+i*4)}); break;
                    case "bell":
                        g.DrawArc(p,6,4,12,13,180,180); g.DrawLines(p,new[]{new Point(6,10),new Point(6,14),
                            new Point(3,17),new Point(21,17),new Point(18,14),new Point(18,10)});
                        g.DrawArc(p,10,17,4,5,0,180); break;
                    case "chart":
                        g.DrawRectangle(p,3,12,4,8); g.DrawRectangle(p,10,8,4,12); g.DrawRectangle(p,17,3,4,17); break;
                    case "settings":
                        g.DrawEllipse(p,3,3,18,18); g.DrawEllipse(p,8,8,8,8);
                        g.DrawLine(p,12,1,12,4); g.DrawLine(p,12,20,12,23);
                        g.DrawLine(p,1,12,4,12); g.DrawLine(p,20,12,23,12); break;
                    case "info":
                        g.DrawEllipse(p,3,3,18,18); g.DrawLine(p,12,11,12,17); g.DrawEllipse(p,11.6f,6.9f,.7f,.7f); break;
                    default:
                        for(int a=0;a<2;a++) for(int b=0;b<2;b++) g.DrawRectangle(p,3+a*10,3+b*10,7,7);
                        break;
                }
            }
            g.Restore(save);
        }
    }
}


