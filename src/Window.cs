using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JiGe {
    internal sealed class Window : Form {
        static readonly Color Ink=Color.FromArgb(23,45,61), Muted=Color.FromArgb(84,106,121),
            Green=Color.FromArgb(0,112,90), Mint=Color.FromArgb(127,255,201), Paper=Color.FromArgb(244,248,250);
        readonly List<Sample> log=new List<Sample>();
        readonly ListBox list=new ListBox();
        readonly ComboBox scene=new ComboBox();
        readonly Button query,refresh,export;
        readonly Label footer,help;
        readonly Panel card=new Card();
        readonly TextBox details=new TextBox();
        readonly TabControl tabs=new TabControl();
        readonly float scale;
        bool busy;
        Sample current { get { return log.LastOrDefault(); } }
        Device selected { get { return list.SelectedItem as Device; } }
        sealed class Card : Panel { internal Card() { DoubleBuffered=true; } }
        int Px(int n) { return (int)Math.Round(n*scale); }
        Rectangle Box(int x,int y,int w,int h) { return new Rectangle(Px(x),Px(y),Px(w),Px(h)); }
        Font Face(float size,bool bold) {
            return new Font("Microsoft YaHei UI",scale*size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        }
        Label Caption(string text,int x,int y,int w,int h,int size,bool bold=false) {
            var c=new Label { Text=text,Bounds=Box(x,y,w,h),AutoSize=false,TextAlign=ContentAlignment.MiddleLeft,
                Font=Face(size,bold),ForeColor=bold?Ink:Muted };
            Controls.Add(c);
            return c;
        }
        Button ActionButton(string text,int x,int y,int w,bool primary,EventHandler handler) {
            var b=new Button { Text=text,Bounds=Box(x,y,w,38),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                BackColor=primary?Green:Color.White,ForeColor=primary?Color.White:Ink,Font=Face(14,true) };
            b.FlatAppearance.BorderColor=Color.FromArgb(209,222,228);
            b.FlatAppearance.BorderSize=primary?0:1;
            b.Click+=handler;
            Controls.Add(b);
            return b;
        }

        internal Window(bool embedded=false) {
            Text="几格 · 电量探测";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode=AutoScaleMode.None;
            using (var g=CreateGraphics()) scale=g.DpiX/96f;
            var area=Screen.FromControl(this).WorkingArea;
            ClientSize=new Size(Math.Min(Px(900),area.Width-24),Math.Min(Px(612),area.Height-Px(52)));
            AutoScroll=true; AutoScrollMinSize=new Size(Px(896),Px(608));
            StartPosition=FormStartPosition.CenterScreen; MaximizeBox=false;
            FormBorderStyle=FormBorderStyle.FixedSingle;
            BackColor=Paper; ForeColor=Ink; Font=Face(14,false);

            Controls.Add(new PictureBox { Image=new Icon(Icon,Px(48),Px(48)).ToBitmap(),Bounds=Box(23,17,48,48),
                SizeMode=PictureBoxSizeMode.Zoom });
            Caption("几格",82,12,70,34,24,true);
            Caption("无线外设电量探测    /    "+Program.Version,83,44,295,22,13);
            refresh=ActionButton("重新扫描",618,24,112,false,delegate { Run(null); });
            export=ActionButton("导出脱敏报告",742,24,132,false,Save);
            Caption("设备与接收器",26,87,265,30,16,true);
            list.Bounds=Box(26,126,274,372);
            list.DrawMode=DrawMode.OwnerDrawFixed; list.IntegralHeight=false;
            list.ItemHeight=Px(62); list.BorderStyle=BorderStyle.None;
            list.DrawItem+=DrawRow; list.SelectedIndexChanged+=delegate { UpdateView(); };
            list.DisplayMember="Id"; list.AccessibleName="设备与接收器";
            Controls.Add(list);
            Caption("接收器插着，外设也可能已关机。\n列表保留三款待测设备，方便对照。",26,509,284,50,13);
            card.Bounds=Box(320,90,554,202);
            card.Paint+=DrawCard;
            Controls.Add(card);

            Caption("测试场景",320,310,76,38,14,true);
            scene.DropDownStyle=ComboBoxStyle.DropDownList; scene.Font=Face(16,false);
            scene.Items.AddRange(new object[]{"日常使用","已关机","重新开机","静置休眠","唤醒后","接上充电线","拔掉充电线","拔掉接收器","插回接收器"});
            scene.SelectedIndex=0;
            scene.Bounds=Box(400,314,172,32);
            scene.AccessibleName="测试场景";
            Controls.Add(scene);
            query=ActionButton("查询所选设备",719,308,155,true,Query);
            help=Caption("",320,350,558,29,13);
            tabs.Bounds=Box(320,390,554,166);
            tabs.TabPages.Add("本次记录"); tabs.TabPages.Add("接口详情");
            details.Multiline=true; details.ReadOnly=true; details.BorderStyle=BorderStyle.None;
            details.BackColor=Color.White; details.ForeColor=Ink; details.ScrollBars=ScrollBars.Vertical;
            details.Font=Face(13,false); details.Dock=DockStyle.Fill;
            foreach(TabPage t in tabs.TabPages) { t.BackColor=Color.White; t.Padding=new Padding(Px(10)); }
            tabs.SelectedIndexChanged+=delegate { UpdateView(); };
            Controls.Add(tabs);
            footer=Caption("准备扫描…",26,565,848,31,13);
            if (!embedded) Shown+=delegate { Run(null); };
            UpdateView();
        }
        internal void ScanFromPanel() { Run(null); }
        void Query(object sender,EventArgs e) {
            if (selected==null || busy) return;
            string id=selected.Id;
            if (id==Battery.Keyboard) {
                MessageBox.Show(this,"该无线键盘的电量读取已暂停，以排查输入异常。设备信息仍可通过重新扫描查看。","几格",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            Run(id);
        }
        async void Run(string target) {
            if (busy) return;
            busy=true;
            var label=scene.Text;
            string previous=selected==null?null:selected.Id;
            footer.Text=target==null?"正在读取 Windows 设备信息…":"正在核对接口并查询电量…";
            UpdateView();
            try {
                var sample=await Task.Run(delegate {
                    var s=WindowsProbe.Scan();
                    var reading=target==null?null:Battery.Query(s,target);
                    return new Sample(s,target,label,reading);
                });
                if (IsDisposed) return;
                Present(sample,previous);
            } catch (Exception ex) {
                if (IsDisposed) return;
                var native=ex as Win32Exception;
                footer.Text="本次检测失败，未新增记录。请重新扫描。错误代码 "+(native==null?ex.HResult:native.NativeErrorCode);
                list.Items.Clear();
            } finally {
                busy=false;
                if (!IsDisposed) UpdateView();
            }
        }
        internal void Present(Sample sample,string previous) {
            log.Add(sample);
            list.BeginUpdate();
            list.Items.Clear();
            var rows=sample.Rows;
            list.Items.AddRange(rows.Cast<object>().ToArray());
            list.SelectedIndex=Math.Max(0,rows.FindIndex(d=>d.Id==previous));
            list.EndUpdate();
            footer.Text=String.Format("{0:HH:mm:ss}   ·   已记录 {1} 次   ·   {2}",
                sample.Scan.Time,log.Count,sample.Scan.Skipped+sample.Scan.PropertyErrors==0?
                "仅保留在本次窗口中，关闭前可导出。全程离线。":"部分信息无法读取，详见报告。");
            UpdateView();
        }
        void UpdateView() {
            var d=selected;
            card.Invalidate();
            refresh.Enabled=scene.Enabled=list.Enabled=!busy;
            export.Enabled=!busy && log.Count>0;
            query.Enabled=!busy && d!=null && d.Id!=Battery.Keyboard && current.Scan.Skipped==0 && Battery.SelectPort(d)!=null;
            help.Text=d==null?"":current.Scan.Skipped>0?"枚举不完整，已暂停查询。请重新扫描。":
                query.Enabled?"查询会发送电量请求，可能唤醒设备。只想记录当前状态请点“重新扫描”。":CompatibilityReport.FriendlyReadingText(Battery.Reason(d));
            if (tabs.SelectedTab==null) return;
            tabs.SelectedTab.Controls.Add(details);
            if (d==null) { details.Text=""; return; }
            if (tabs.SelectedIndex==1) {
                details.Text="用途页与用途  /  字节数 [报告 ID]  /  ? 表示格式未确认\r\n"+Sample.Details(d);
                return;
            }
            var b=new StringBuilder();
            foreach(var s in log.AsEnumerable().Reverse()) {
                Device old;
                if (!s.Scan.Devices.TryGetValue(d.Id,out old)) continue;
                var r=s.Show(old);
                b.AppendFormat("{0:HH:mm:ss}    {1}    {2}    {3}    {4}\r\n",
                    s.Scan.Time,s.Scene,s.Target==d.Id?"查询":"扫描",s.Status(old),r.Level);
                if (s.Target==d.Id) b.AppendLine("    "+r.Note+"  ·  "+r.Charge);
            }
            details.Text=CompatibilityReport.FriendlyReadingText(b.ToString());
        }
        void Save(object sender,EventArgs e) {
            using(var dialog=new SaveFileDialog { Title="保存本次全部记录",Filter="文本文件 (*.txt)|*.txt",
                FileName="几格-诊断-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt" }) {
                if (dialog.ShowDialog(this)!=DialogResult.OK) return;
                try {
                    File.WriteAllText(dialog.FileName,Sample.Report(log),new UTF8Encoding(true));
                    footer.Text="已导出 "+log.Count+" 次记录。报告不含设备路径、序列号、蓝牙地址或用户名。";
                } catch (Exception) { footer.Text="未能保存报告，请重新导出到可写的文件夹。"; }
            }
        }
        void Write(Graphics g,string text,Color color,int x,int y,int w,int h,int size,bool bold=false,bool center=false) {
            using(var f=Face(size,bold)) TextRenderer.DrawText(g,text,f,Box(x,y,w,h),color,
                TextFormatFlags.PreserveGraphicsTranslateTransform|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|
                (center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        void DrawRow(object sender,DrawItemEventArgs e) {
            if (e.Index<0 || e.Index>=list.Items.Count) return;
            var d=(Device)list.Items[e.Index];
            bool active=(e.State&DrawItemState.Selected)!=0;
            var g=e.Graphics;
            var saved=g.Save();
            g.TranslateTransform(0,e.Bounds.Y);
            using (var brush=new SolidBrush(active?Color.FromArgb(216,246,236):Color.White))
                g.FillRectangle(brush,0,0,e.Bounds.Width,e.Bounds.Height);
            if (active) using (var brush=new SolidBrush(Green)) g.FillRectangle(brush,Box(0,0,4,62));
            Write(g,Battery.Name(d.Id),active?Green:Ink,16,6,170,26,15,true);
            Write(g,d.Id,Muted,16,31,166,23,13);
            Write(g,current.Status(d),d.Present?Green:Muted,186,18,72,25,12);
            g.Restore(saved);
        }
        void DrawCard(object sender,PaintEventArgs e) {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var fill=new LinearGradientBrush(card.ClientRectangle,Color.FromArgb(24,53,84),Color.FromArgb(32,77,87),28f))
                g.FillRectangle(fill,card.ClientRectangle);
            var d=selected;
            if (d==null) { Write(g,busy?"正在扫描设备…":"等待扫描",Color.White,0,80,554,40,18,false,true); return; }
            var r=current.Show(d);
            var pale=Color.FromArgb(188,215,224);
            int percent;
            bool known=Int32.TryParse(r.Level.Split('%')[0],out percent);
            Color accent=known && percent<=20 && r.Charge!="充电中"?Color.FromArgb(255,151,150):Mint;
            var ring=Box(33,39,124,124);
            using(var pen=new Pen(Color.FromArgb(53,255,255,255),Px(10))) g.DrawEllipse(pen,ring);
            if (known && percent>0) using(var pen=new Pen(accent,Px(10))) {
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawArc(pen,ring,-90,percent*3.6f);
            }
            Write(g,known?percent+"%":r.Level,known?accent:Color.White,40,68,110,44,known?30:20,true,true);
            Write(g,r.Level.Contains("缓存")?"系统缓存":"电量",pale,40,113,110,24,13,false,true);
            Write(g,Battery.Name(d.Id),Color.White,190,21,345,36,22,true);
            Write(g,d.Id+"    ·    "+current.Scan.Time.ToString("HH:mm:ss"),pale,190,57,345,24,14);
            string[] keys={"接收器 / USB","外设在线","充电状态"}, values={current.Status(d),r.Online,r.Charge};
            for (int i=0;i<3;i++) {
                Write(g,keys[i],pale,190+i*114,94,110,23,13);
                Write(g,values[i],Color.White,190+i*114,117,110,29,16,true);
            }
            Write(g,CompatibilityReport.FriendlyReadingText(r.Note),pale,190,157,348,26,13);
        }
    }
}
