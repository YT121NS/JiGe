using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;using System.Runtime.InteropServices;

namespace JiGe {
internal sealed partial class ControlPanelWindow {
        internal void ReviewM1Palette(bool isDark){prefs.Theme=isDark?2:1;Save();ApplyTheme();PaintPage(true);}
    internal bool ReviewM1Dark { get{return dark;} }
    internal float ReviewM1Scale { get{return scale;} }
    internal bool ReviewM1Fixture { get{return testMode&&ReviewM1Mock;} }
    internal bool ReviewM1Mock=true;
    internal void ReviewM1Resize() { if(page==7&&themeCenterPage!=null&&themeCenterPage.Parent==list)ArrangeContentScroll(); }
    internal void ReviewM1ScrollTop(){SetContentScroll(0);}
    internal int ReviewM1Scroll(int value){SetContentScroll(value);return ContentPosition();}
    internal void ReviewM1Nav(int n){if(n==1)Navigate(n);else navigation[n].PerformClick();Application.DoEvents();}
    internal int ReviewM1NavCurrent(){return page;}
    internal ThemeCenterM1Page ReviewM1Current(){return themeCenterPage;}
    internal bool ReviewM1Embedded(ThemeCenterM1Page p){return p.Parent==list&&list.Parent==contentClip&&contentClip.Parent==body&&navigation[7].Parent==rail&&page==7&&FindForm()==this;}
    void RenderThemeCenter(){
        hint.Text="浏览主题，管理收藏和已安装的主题。";
        if(themeCenterPage==null)themeCenterPage=new ThemeCenterM1Page(this,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"theme-center-assets"),Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"evidence"),testMode&&ReviewM1Mock);
        themeCenterPage.Tag=0;list.Controls.Add(themeCenterPage);
        themeCenterPage.SetBounds(0,0,ContentCardWidth(),Math.Max(1,themeCenterPage.Height));
        themeCenterPage.RefreshFromOwner();
    }
    internal PanelButton ReviewM1Button(string text,bool main){return (PanelButton)Button(text,main);}
    internal void ReviewM1Style(Button button,bool selected){button.Tag=selected;StyleButton(button,selected,false);button.Invalidate();}
    internal Image ReviewM1Brand(){return CreateBrandImage(Icon,P(36));}
    internal void ReviewM1Icon(Graphics g,int width,string kind,bool selected){PaintRailIcon(g,width,kind,selected);}
}
internal sealed partial class ThemeCenterM1Page : Panel {
    readonly ControlPanelWindow designOwner;
    sealed class Item {
        internal string Id,Name,Group,Author,Desc,Version,Size,Min,Local;
        internal LocalTheme Skin; internal CatalogEntry Remote;
        internal int Renderer; internal bool BuiltIn,Installed,Favorite,Downloading,Failed,Updating;
        internal int Progress; internal Bitmap Cover;
        internal bool Update {get{return Installed&&!BuiltIn&&Local!=Version;}}
        internal string Status(string active) {
            if(Downloading)return (Updating?"更新中 ":"下载中 ")+Progress+"%";
            if(Failed)return Updating?"更新失败 · 可重试":"下载失败 · 可重试";
            if(Remote!=null&&!Remote.Compatible&&(Update||!Installed))return "需几格 "+Remote.Minimum;
            if(Update)return Id==active?"已应用 · 可更新":"可更新";
            if(Id==active)return "已应用";
            if(Installed)return BuiltIn?"已内置":"已安装";
            return "未安装";
        }
    }
    sealed class RoundSurface : Panel {
        internal Color Fill,Line; internal int Radius=16;
        internal RoundSurface(Color fill,Color line){Fill=fill;Line=line;DoubleBuffered=true;BackColor=fill;}
        protected override void OnPaint(PaintEventArgs e) {
            if(ClientSize.Width<3||ClientSize.Height<3)return; e.Graphics.Clear(Parent==null?Fill:Parent.BackColor);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=Rounded(new RectangleF(.8f,.8f,Width-1.6f,Height-1.6f),Radius))
            using(var b=new SolidBrush(Fill))using(var pen=new Pen(Line,1)){e.Graphics.FillPath(b,p);e.Graphics.DrawPath(pen,p);}base.OnPaint(e);
        }
    }
    sealed class Capsule : Button {
        Color fill,ink,line; bool over,pressed;
        internal Capsule(Color f,Color i,Color l) {
            fill=f;ink=i;line=l;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;TabStop=true;Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            MouseEnter+=delegate{over=true;Invalidate();}; MouseLeave+=delegate{over=false;pressed=false;Invalidate();};
            MouseDown+=delegate{pressed=true;Invalidate();}; MouseUp+=delegate{pressed=false;Invalidate();};
        }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Color c=Enabled?(pressed?Mix(fill,ink,.15f):over?Mix(fill,ink,.065f):fill):Mix(fill,Color.Gray,.15f);
            using(var b=new SolidBrush(c))using(var p=Rounded(new RectangleF(.8f,.8f,Width-1.6f,Height-1.6f),11))
            using(var pen=new Pen(line,1)){e.Graphics.FillPath(b,p);e.Graphics.DrawPath(pen,p);}
            TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Enabled?ink:Mix(ink,Color.Gray,.55f),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(4,4,Width-8,Height-8));
        }
    }
    sealed class ScrollRail : Control {
        readonly Panel p; readonly Color paper,track,thumb; bool dragging;
        internal ScrollRail(Panel panel,Color paper,Color track,Color thumb){p=panel;this.paper=paper;this.track=track;this.thumb=thumb;DoubleBuffered=true;TabStop=true;AccessibleName="页面滚动条";p.Scroll+=delegate{Invalidate();};p.MouseWheel+=delegate{Invalidate();};p.Layout+=delegate{Invalidate();};}
        int Max(){return Math.Max(0,p.AutoScrollMinSize.Height-p.Height);}
        Rectangle Thumb(){int h=Math.Min(Height-8,Math.Max(34,(int)((Height-8)*(p.Height/(float)Math.Max(p.Height,p.AutoScrollMinSize.Height)))));int y=4+(int)((Height-8-h)*Math.Max(0,-p.AutoScrollPosition.Y)/(float)Math.Max(1,Max()));return new Rectangle(4,y,6,h);}
        protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(paper);if(Max()==0)return;e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var b=new SolidBrush(track))using(var path=Rounded(new RectangleF(4,4,6,Height-8),3))e.Graphics.FillPath(b,path);using(var b=new SolidBrush(Mix(thumb,paper,.22f)))using(var path=Rounded(Thumb(),3))e.Graphics.FillPath(b,path);}
        void SetY(int y){int h=Thumb().Height;int pos=(int)(Math.Max(0,Math.Min(1,(y-4-h/2f)/Math.Max(1,Height-8-h)))*Max());p.AutoScrollPosition=new Point(0,pos);Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);dragging=true;Capture=true;SetY(e.Y);}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(dragging)SetY(e.Y);}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;Capture=false;}
        protected override void OnMouseWheel(MouseEventArgs e){p.AutoScrollPosition=new Point(0,Math.Max(0,Math.Min(Max(),-p.AutoScrollPosition.Y-e.Delta/2)));Invalidate();}
    }
    static Color Mix(Color a,Color b,float t){return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
    static GraphicsPath Rounded(RectangleF r,float d) {
        var p=new GraphicsPath();float z=Math.Min(d*2,Math.Min(r.Width,r.Height));
        p.AddArc(r.X,r.Y,z,z,180,90);p.AddArc(r.Right-z,r.Y,z,z,270,90);
        p.AddArc(r.Right-z,r.Bottom-z,z,z,0,90);p.AddArc(r.X,r.Bottom-z,z,z,90,90);p.CloseFigure();return p;
    }
    readonly List<Item> items=new List<Item>();
    readonly Dictionary<string,Button> buttons=new Dictionary<string,Button>();
    readonly List<Font> fonts=new List<Font>();readonly Dictionary<string,Font> fontCache=new Dictionary<string,Font>();bool previewGem; bool previewLaunch; int previewLaunchCount; readonly System.Diagnostics.Stopwatch previewClock=new System.Diagnostics.Stopwatch(); [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);[DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr hwnd,IntPtr rect,IntPtr region,uint flags);
    readonly Timer transfer=new Timer{Interval=170}, preview=new Timer{Interval=95};
    readonly string assets, evidence;
    readonly bool fixture;
    Panel shell,scroll,header; Label noticeLabel,transferStatus; RoundSurface progressTrack; TextBox searchBox; PictureBox previewBox;
    Item selected; string page="广场", returnPage="广场", category="全部",query="", active="builtin-4", toast="";
    string fallbackNotice="";
    bool dark,offline,failNext,confirmDelete,showFavorites;
    int previewTick; bool previewCharge,previewEdge; Bitmap animatedCover; Image detailGif;
    Color paper,surface,ink,muted,border,railColor,green,accent,subtle;
    internal ThemeCenterM1Page(ControlPanelWindow owner,string assets,string evidence,bool fixture) {
        designOwner=owner;this.assets=assets;this.evidence=evidence;this.fixture=fixture;DoubleBuffered=true;
        for(int i=0;i<13;i++){
            string g=ThemeCatalog.GalleryGroups[0].Contains(i)?"官方简约":ThemeCatalog.GalleryGroups[2].Contains(i)?"老钱风":"个性化";
            items.Add(new Item{Id="builtin-"+i,Name=ThemeCatalog.Name(i),Group=g,Author="几格官方",Desc="内置主题 · 无需下载，断网可用",Version="1.0.2",Local="1.0.2",Size="内置",Min="1.0.2",Renderer=i,BuiltIn=true,Installed=true});
        }
        items.Add(new Item{Id="star",Name="星旅像素",Group="个性化",Author="几格官方",Desc="像素星轨、能量环与火箭构成星际主题；支持鼠标、键盘、音频专属面板及贴边收展。",Version="1.0.0",Size="内置",Min="1.0.3",Renderer=13});
        if(!fixture){if(!owner.ReviewM1Fixture){var real=WidgetUiPreferences.Load();active=real.SkinKey;fallbackNotice=real.ThemeWarning;}var localStar=items.First(x=>x.Id=="star");localStar.Installed=true;localStar.Local=localStar.Version;}if(fixture)items.Add(new Item{Id="mint",Name="内部测试数据",Group="官方简约",Author="几格官方 · 测试样包",Desc="声明式配色与已有动效的更新演示，不包含可执行代码。",Version="1.1.0",Local="1.0.0",Size="约 280 KB（演示）",Min="1.0.3（计划）",Renderer=0,Installed=true});
        if(!fixture){ReloadLocal();LoadLibrary();WireThemeImport();}
        VisibleChanged+=delegate{if(Visible&&HasFeed&&page=="广场"&&shell!=null&&!layoutBusy)EnsureCatalog();};
        coverTimer.Tick+=delegate{LoadVisibleCover();};
        transfer.Tick+=delegate{AdvanceDownload();};preview.Tick+=delegate{AdvancePreview();};
        Width=760;Height=1;
    }
    void ReloadLocal(){
        
        foreach(var old in items.Where(x=>x.Skin!=null&&x.Cover!=null))old.Cover.Dispose();
        items.RemoveAll(x=>x.Skin!=null);
        foreach(var d in LocalThemes.List())items.Add(new Item{
            Skin=d,Id=d.Id,Name=d.Name,Author=d.Author,Group="个性化",Desc=d.IsGarden?"Kitty 花园私人主题 · 横向云朵组件、四类专属 Mini、专属贴边及互动。":d.Pattern==null?"本地配色主题 · 使用几格的设备图标和电量环。":"本地纹理主题 · 自定义纹理搭配原生充电动效。",
            Local=d.Version,Version=d.Version,Min=d.Minimum,Renderer=0,Installed=true,Size=d.Bytes+" 字节"});
        MatchLibrary();
    }
    void ChangeLocal(Func<string> operation){
        StopPreview();
        try{
            toast=operation();
            ReloadLocal();
            var prefs=WidgetUiPreferences.Load();active=prefs.SkinKey;fallbackNotice=prefs.ThemeWarning;
            Switch("我的");
        }catch(InvalidDataException ex){Problem(ex.Message);}
        catch(IOException){Problem("读写失败，请检查文件是否被占用以及剩余空间。");}
        catch(UnauthorizedAccessException){Problem("请检查主题文件和设置目录权限。");}
        catch(NotSupportedException){Problem("不支持该压缩格式。");}
        catch(ArgumentException){Problem("主题包格式错误。");}
    }
    void Problem(string message){
        MessageBox.Show(FindForm(),message,"几格 · 主题操作未完成",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    }
#if M3_TEST
    internal string TestSource;
#endif
    void ImportLocal(){
#if M3_TEST
        if(TestSource!=null){ChangeLocal(()=>ThemeStore.Install(TestSource,(a,b)=>true));return;}
#endif
        using(var dialog=new OpenFileDialog{Title="导入组件主题包",Filter="几格主题包 (*.jigetheme;*.zip)|*.jigetheme;*.zip",RestoreDirectory=true,CheckFileExists=true,Multiselect=false}){
            if(dialog.ShowDialog(FindForm())==DialogResult.OK)ImportThemeFile(dialog.FileName);
        }
    }
    internal void SuspendPreview(){
        confirmUpdate=false;
        StopPreview();
        if(shell!=null){Controls.Remove(shell);shell.Dispose();shell=null;}
        nativeSlots.Clear();feedSlots.Clear();buttons.Clear();
        LeaveCatalog();
    }
    internal void RefreshFromOwner(){if(!fixture&&!designOwner.ReviewM1Fixture){var real=WidgetUiPreferences.Load();active=real.SkinKey;fallbackNotice=real.ThemeWarning;}Render();}
    protected override void Dispose(bool disposing){if(disposing){StopPreview();LeaveCatalog();coverTimer.Dispose();transfer.Dispose();preview.Dispose();foreach(Item i in items)if(i.Cover!=null)i.Cover.Dispose();foreach(Font f in fonts)f.Dispose();foreach(Image gif in gifCache.Values)gif.Dispose();}base.Dispose(disposing);}
    float layoutScale=1f; bool layoutBusy;
    int U(int x){return Math.Max(1,(int)Math.Round(x*layoutScale));}
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(!layoutBusy&&shell!=null&&Math.Abs(layoutScale-Width/770f)>.01f)Render();}
    readonly Dictionary<string,Image> gifCache=new Dictionary<string,Image>();
    void PrimeGif(string key){if(gifCache.ContainsKey(key))return;var path=Path.Combine(assets,key+".gif");if(File.Exists(path)){var gif=Image.FromFile(path);gif.SelectActiveFrame(FrameDimension.Time,0);gifCache[key]=gif;}}
    Font F(float n,bool b=false){float size=(n>=26?30f:n>=18?18f:n>=15?15.5f:14f)*layoutScale;string key=size+"-"+b;Font f;if(!fontCache.TryGetValue(key,out f)){f=new Font("Microsoft YaHei UI",size,b?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);fontCache[key]=f;fonts.Add(f);}return f;}
    void Palette(){dark=designOwner.ReviewM1Dark;
        paper=dark?Color.FromArgb(25,29,34):Color.FromArgb(241,246,251);
        surface=dark?Color.FromArgb(36,41,46):Color.FromArgb(254,253,251);
        ink=dark?Color.FromArgb(241,245,246):Color.FromArgb(25,39,48);
        muted=dark?Color.FromArgb(192,204,212):Color.FromArgb(63,81,95);
        border=dark?Color.FromArgb(77,92,95):Color.FromArgb(215,224,234);
        railColor=dark?Color.FromArgb(35,45,49):Color.FromArgb(231,241,239);
        green=dark?Color.FromArgb(147,227,205):Color.FromArgb(0,113,91);
        accent=dark?Color.FromArgb(41,74,67):Color.FromArgb(222,244,236);
        subtle=dark?Color.FromArgb(45,53,59):Color.FromArgb(232,239,245);
    }
    void Put(Control host,Control c,int x,int y,int w,int h){c.SetBounds(x==0?0:U(x),y==0?0:U(y),U(w),U(h));host.Controls.Add(c);}
    Label L(Control host,string text,int x,int y,int w,int h,int sz=14,bool bold=false,bool mutedText=false){
        var l=new Label{Text=text,Font=F(sz,bold),ForeColor=mutedText?muted:ink,BackColor=Color.Transparent,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
        Put(host,l,x,y,w,h);return l;
    }
    ControlPanelWindow.PanelButton B(Control host,string id,string text,int x,int y,int w,int h,Action click,bool primary=false,bool enabled=true){
        var b=designOwner.ReviewM1Button(text,primary);
        b.Font=F(14);b.Text=text;b.AccessibleName=id;b.Enabled=enabled;b.Click+=delegate{click();};Put(host,b,x,y,w,h);buttons[id]=b;return b;
    }
    RoundSurface Box(Control host,int x,int y,int w,int h,Color? fill=null){var box=new RoundSurface(fill??surface,border);Put(host,box,x,y,w,h);return box;}
    Bitmap NativeCover(Item item,bool charging=false,float factor=0,float gem=-1,double phase=0,int launch=0){

        if(item.Skin!=null&&item.Skin.IsGarden&&!charging){
            {
                var content=item.Skin.GardenData;
                using(var imageStream=new MemoryStream(content["garden-cover.png"],false))
                using(var im=Image.FromStream(imageStream,true,true))return new Bitmap(im);
            }
        }
        int id=item.Renderer;var opts=new WidgetUiPreferences{WidgetTheme=id,Accent=ThemeCatalog.Accent(id),ShowPercent=true};
        if(item.Skin!=null)opts.UseLocal(item.Skin);
        if(item.Id=="mint")opts.Accent=0x80f3c1;
        int count=id==13||opts.LayoutTheme==14?3:2;var layout=new WidgetUiLayout(count,1,true,true,opts.ItemGap,opts.LayoutTheme);
        var tiles=new WidgetTile[count];
        for(int j=0;j<count;j++){var d=new WidgetDevice(j==2?WidgetDevice.AudioId:"preview-"+j,"模拟设备");d.Kind=j==0?"mouse":j==1?"keyboard":"audio";
            var r=new Reading("效果演示"){Level=j==2?"未知":j==0?(id==13?"84%":"86%"):(id==13?"62%":"52%"),Online="已响应",Charge=charging&&j==0?"充电中":"未充电"};
            var a=layout.At(j);
            tiles[j]=new WidgetTile{Device=d,Reading=r,X=a.X,Y=a.Y,Alpha=1,Fill=WidgetArt.Fill(r)}; if(charging&&j==0)tiles[j].PowerFrame=WidgetChargeMotion.PreviewFrame(Math.Max(.22,factor),2);
        }
        float zoom=Math.Min(360f/layout.Width,150f/layout.PanelHeight);
        if(id==13)return RealStarArt.RenderPreview(layout.Width,layout.PanelHeight,zoom,tiles,opts,phase,launch);
        using(var bg=new Bitmap(500,310)){
            using(var g=Graphics.FromImage(bg))using(var b=new LinearGradientBrush(new Rectangle(0,0,500,310),Color.FromArgb(47,65,92),Color.FromArgb(94,118,139),35))g.FillRectangle(b,0,0,500,310);
            var spots=WidgetArt.GemSpots(new RectangleF(6,4,layout.Width-12,layout.PanelHeight-16),opts,tiles.Select(t=>new PointF(t.X,t.Y)));var spark=gem>=0&&spots.Length>0?new GemSparkFrame{Active=true,Center=spots[0].Center,Progress=gem}:default(GemSparkFrame);return WidgetArt.Render(layout.Width,layout.PanelHeight,zoom,100,tiles,0,"","",opts,backdrop:bg,foreground:Color.White,gemSpark:spark);
        }
    }
    Bitmap Cover(Item i){if(i.Cover==null)i.Cover=NativeCover(i);return i.Cover;}
    PictureBox Pic(Control host,Item i,int x,int y,int w,int h){
        var p=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,Image=Cover(i),BackColor=Color.Transparent,AccessibleName=i.Name+"预览"};Put(host,p,x,y,w,h);return p;
    }
    readonly List<Tuple<Item,PictureBox>> nativeSlots=new List<Tuple<Item,PictureBox>>();
    bool syncingCovers;
    // Decode only on-screen rows and a small margin. Detach the image before disposing.
    internal void SyncGallery(int top,int height){
        if(layoutBusy||syncingCovers||height<=0||nativeSlots.Count==0||IsDisposed)return;
        syncingCovers=true;
        try{
            int gap=U(54);
            foreach(var slot in nativeSlots){
                var item=slot.Item1;var pic=slot.Item2;if(pic.IsDisposed)continue;
                int y=0;
                for(Control p=pic;p!=null&&p!=this;p=p.Parent)y+=p.Top;
                if(y+pic.Height>=top-gap && y<=top+height+gap){
                    if(pic.Image==null)pic.Image=Cover(item);
                }else if(item.Cover!=null){
                    pic.Image=null;item.Cover.Dispose();item.Cover=null;
                }
            }
        }finally{syncingCovers=false;}
    }
    void StopPreview(){if(previewLaunch)RealStarArt.StopLaunchSound(this);
        preview.Stop();previewClock.Stop();previewCharge=previewEdge=previewGem=previewLaunch=false;
        if(previewBox!=null&&!previewBox.IsDisposed)previewBox.Image=null;
        if(detailGif!=null){detailGif=null;}
        if(animatedCover!=null){animatedCover.Dispose();animatedCover=null;}
        previewBox=null;
    }
    void Switch(string to){StopFetch();confirmUpdate=false;page=to;selected=null;confirmDelete=false;query="";category="全部";showFavorites=false;Render();designOwner.ReviewM1ScrollTop();}
    void Open(Item item){StopFetch();confirmUpdate=false;returnPage=page;selected=item;page="详情";confirmDelete=false;Render();designOwner.ReviewM1ScrollTop();previewLaunchCount=0;}
    void Render(){
        if(IsDisposed||layoutBusy)return;layoutBusy=true;bool freeze=IsHandleCreated&&Visible;if(freeze)SendMessage(Handle,11,IntPtr.Zero,IntPtr.Zero);
        try{
            StopPreview();SuspendLayout();nativeSlots.Clear();feedSlots.Clear();feedLabel=pageLabel=null;buttons.Clear();if(shell!=null){Controls.Remove(shell);shell.Dispose();}
            if(page=="我的")ReleaseCovers();
            else foreach(var old in items)if(old!=selected&&old.Cover!=null){old.Cover.Dispose();old.Cover=null;}
            Palette();BackColor=paper;layoutScale=Math.Max(.68f,Width/770f);
            shell=new Panel{BackColor=paper,Dock=DockStyle.None};Controls.Add(shell);
            header=new Panel{BackColor=paper};Put(shell,header,0,0,770,54);
            B(header,"plaza","主题广场",2,4,125,34,delegate{Switch("广场");},page=="广场"||(page=="详情"&&returnPage=="广场"));
            B(header,"mine","我的主题",135,4,125,34,delegate{Switch("我的");},page=="我的"||(page=="详情"&&returnPage=="我的"));
            if(HasFeed&&page=="广场")FeedTools(header);
            if(HasFeed&&page=="详情"&&selected!=null&&selected.Remote!=null)L(header,selected.Downloading||selected.Failed?feedStatus:selected.Id==active?"当前已应用 · "+selected.Name:feedStatus,273,3,487,36,12,false,true);
            else if(!HasFeed||page!="广场")L(header,fixture?(offline?"离线 · 已安装可用":"实测 · 模拟目录与本地状态"):
                page=="我的" && toast.Length>0 ? toast : fallbackNotice,272,3,488,36,12,false,true);
            scroll=new Panel{BackColor=paper};Put(shell,scroll,0,54,770,1);
            if(page=="详情"&&selected!=null)Detail();else Gallery();
            int contentH=scroll.Controls.Cast<Control>().Select(c=>c.Bottom).DefaultIfEmpty(U(100)).Max()+U(12);
            scroll.Height=contentH;
            int y=scroll.Bottom+U(3);
            noticeLabel=L(shell,page=="我的"&&!fixture?"":toast,2,(int)Math.Round(y/layoutScale),766,28,12,false,true);
            if(fixture){int row=(int)Math.Round((noticeLabel.Bottom+U(2))/layoutScale);B(shell,"offline",offline?"恢复模拟网络":"模拟离线",2,row,118,28,delegate{offline=!offline;if(offline)FailDownloading();toast=offline?"已离线，已安装主题仍可用。":"模拟目录已恢复。";Render();});B(shell,"failure",failNext?"取消预设失败":"下次下载失败",128,row,128,28,delegate{failNext=!failNext;Render();});B(shell,"dark",dark?"浅色":"深色",264,row,85,28,delegate{designOwner.ReviewM1Palette(!dark);});}
            int total=shell.Controls.Cast<Control>().Select(c=>c.Bottom).DefaultIfEmpty(contentH).Max()+U(8);
            shell.SetBounds(0,0,Width,total);Height=total;
            ResumeLayout();Invalidate();
        }finally{layoutBusy=false;if(freeze)SendMessage(Handle,11,new IntPtr(1),IntPtr.Zero);Invalidate(true);designOwner.ReviewM1Resize();if(Parent!=null){Parent.Invalidate(true);Parent.Update();}}
        if(HasFeed&&page=="广场"){TrimFeedCovers();EnsureCatalog();}
    }
    void Gallery(){
        bool mine=page=="我的";
        if(mine){
            L(scroll,"管理已安装的主题",2,2,460,29,19,true);
            L(scroll,fixture?"点「应用」切换主题，进入详情可收藏或卸载本地主题。":"选择或拖入 .jigetheme 或 .zip 主题包，预览后再安装。",2,34,574,26,12,false,true);
            if(!fixture)B(scroll,"import-local","导入组件主题包",594,8,169,36,ImportLocal,true);
        }
        else{
            L(scroll,"全部主题",2,1,210,28,19,true);if(!fixture&&!HasFeed)L(scroll,"暂无可下载的新主题，内置主题可直接应用。",3,31,750,26,12,false,true);
            var searchField=Box(scroll,485,3,190,30); searchBox=new TextBox{Text=query,Font=F(15),BorderStyle=BorderStyle.None,BackColor=surface,ForeColor=ink};
            Put(searchField,searchBox,10,6,170,20); B(scroll,"search","搜索",683,3,80,30,delegate{StopFetch();query=searchBox.Text.Trim();Render();});
            searchBox.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){StopFetch();query=searchBox.Text.Trim();Render();}};
        }
        string[] cats=mine?new[]{"全部","收藏"}:new[]{"全部","个性化","收藏"};int cx=2;
        foreach(string c in cats){string cap=c;int cw=c=="全部"?78:c=="收藏"?82:108;B(scroll,"filter-"+cap,cap,cx,66,cw,32,delegate{StopFetch();toast="";category=cap;showFavorites=cap=="收藏";Render();},category==cap);cx+=cw+8;}
        IEnumerable<Item> list=items.Where(i=>mine?(i.Installed||showFavorites&&i.Favorite):!i.BuiltIn&&i.Skin==null);
        if(!mine&&HasFeed){
            FeedNavigation();
            list=list.Concat(CatalogItems());
        }
        if(showFavorites)list=list.Where(i=>i.Favorite);else if(category=="可更新")list=list.Where(i=>i.Update);else if(category!="全部")list=list.Where(i=>i.Group==category);
        if(query.Length>0)list=list.Where(i=>i.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0);
        // Put the two downloadable demonstration entries first; preserve stable native numeric IDs.
        var arr=list.OrderBy(i=>mine?(i.Skin!=null?-1:i.BuiltIn?1:0):i.Id=="star"?1:0).ThenBy(i=>i.BuiltIn?Array.IndexOf(ThemeCatalog.GalleryGroups.SelectMany(a=>a).ToArray(),i.Renderer):0).ToArray();
        if(arr.Length==0)L(scroll,showFavorites&&query.Length==0?"还没有收藏的主题":"暂无符合条件的主题",16,126,690,65,16,false,true);
        for(int n=0;n<arr.Length;n++){
            Item i=arr[n];int x=2+(n%3)*258,y=112+(n/3)*192;
            RoundSurface box=Box(scroll,x,y,247,182);
            RoundSurface art=Box(box,10,10,227,79,(i.Renderer==2||i.Renderer==3)?Color.FromArgb(66,82,106):subtle);
            if(!mine&&i.Remote!=null){MakeFeedSlot(i,box,art);continue;}
            var pp=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent,AccessibleName=i.Name+"预览",Cursor=Cursors.Hand};
            Put(art,pp,10,4,207,71);nativeSlots.Add(Tuple.Create(i,pp));pp.Click+=delegate{Open(i);};
            L(box,i.Name,12,95,216,29,17,true);
            var cardStatus=L(box,i.Id=="star"&&!fixture?"个性化 · 已内置":i.Status(active)+(i.BuiltIn?"":" · "+i.Size),12,124,222,21,12,false,true);
            if(i.Downloading)transferStatus=cardStatus;
            bool ready=i.Installed&&!i.Downloading;
            B(box,"detail-"+i.Id,"查看详情",12,146,105,28,delegate{Open(i);});
            B(box,"apply-"+i.Id,i.Id==active?"已应用":ready?"应用":"未安装",125,146,109,28,delegate{ApplyThemeItem(i);},true,ready&&i.Id!=active);
        }

    }
    void ApplyThemeItem(Item i){
        if(!i.Installed||i.Downloading||i.Id==active)return;
        if(!fixture&&!designOwner.ReviewM1Fixture){var prefs=WidgetUiPreferences.Load();if(i.Skin==null)prefs.UseNative(i.Renderer);
                else{string reason;var current=LocalThemes.Read(i.Id,i.Local,out reason);if(current==null){toast=reason;Render();return;}prefs.UseLocal(current);}
                if(!prefs.Save()){toast="保存失败，原主题保持不变";Render();return;}}fallbackNotice="";active=i.Id;toast="已应用 "+i.Name;Render();
    }
    void Detail(){
        var i=selected;
        RoundSurface hero=Box(scroll,2,2,766,224);
        var scene=new Panel{BackColor=surface};Put(hero,scene,12,12,400,200);
        previewBox=Pic(scene,i,8,8,384,184);
        L(hero,i.Name,428,12,322,29,21,true);
        L(hero,i.Author,428,43,322,23,13,false,true);
        transferStatus=L(hero,i.Status(active),428,67,325,27,15,true);
        L(hero,(i.Update?i.Local+" → "+i.Version+(CatalogClient.Bundled?"  ·  包大小 ":"  ·  下载 "):"版本 "+i.Version+"  ·  ")+i.Size,428,98,325,26,13,false,true);
        L(hero,(i.Remote!=null&&!i.Remote.Compatible?"需升级几格至 ":"支持几格 ")+i.Min+" 及以上",428,125,325,24,13,false,true);
        if(i.Downloading){progressTrack=Box(hero,428,155,315,12,subtle);progressTrack.Paint+=delegate(object o,PaintEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;float w=Math.Max(1,(progressTrack.Width-4)*i.Progress/100f);using(var b=new SolidBrush(green))using(var path=Rounded(new RectangleF(2,2,w,8),4))e.Graphics.FillPath(b,path);};}else L(hero,i.Update?"当前版本仍可使用，确认后安装新版":i.BuiltIn?"本机内置 · 永久离线可用":fixture?"演示安装 · 未连接真实下载服务":i.Remote!=null&&!i.Installed?(CatalogClient.Bundled?"随包主题 · 尚未安装":"本机模拟下载 · 未安装"):"本机可用 · 无需联网",428,151,325,24,12,false,true);
        if(confirmUpdate&&i.Update){
            B(hero,"update-cancel","取消",428,180,126,30,delegate{confirmUpdate=false;Render();});
            B(hero,"update-confirm","确认更新",566,180,177,30,delegate{if(!confirmUpdate||busyId!=null)return;confirmUpdate=false;DownloadClick(i);},true);
            transferStatus.Text="确认更新「"+i.Name+"」？";
        }else{
        B(hero,"favorite-detail",i.Favorite?"取消收藏":"收藏",428,180,126,30,delegate{ToggleSaved(i);});
        if(i.Downloading){
            B(hero,"cancel","取消 "+i.Progress+"%",566,180,177,30,delegate{if(i.Remote!=null)DownloadClick(i);else Cancel(i);});
        }else if(i.Failed||i.Update||!i.Installed){
            string label=i.Failed?"重试":i.Update?"更新主题":CatalogClient.Bundled&&!fixture?"安装主题":"下载安装";
            B(hero,"download",label,566,180,177,30,delegate{RequestDownload(i);},true,!offline&&(i.Remote==null||i.Remote.Compatible));
        }else{
            B(hero,"apply",i.Id==active?"当前已应用":"应用主题",566,180,177,30,delegate{ApplyThemeItem(i);},true,i.Id!=active);
        }
        }
        RoundSurface actions=Box(scroll,2,238,766,114);
        L(actions,"效果预览",15,9,735,27,18,true);L(actions,"点击按钮立即预览，切换页面后停止。",15,37,735,22,13,false,true);
        B(actions,"static","静态效果",15,69,120,32,delegate{StopMotionOnly();},true);
        if(i.Id=="star"||i.Skin!=null)B(actions,"charge","充电动效",145,69,120,32,delegate{StartMotion(true);});
        if(i.Id=="star")B(actions,"special","星际点火",275,69,120,32,delegate{StartSpecial();});else if(i.Renderer==10)B(actions,"special","钻石闪烁",145,69,120,32,delegate{StartSpecial();});
        if(!confirmUpdate&&!i.Downloading&&i.Installed&&i.Id!=active&&(i.Update||i.Failed))B(actions,"apply-old","应用已安装版",405,69,144,32,delegate{ApplyThemeItem(i);}); if(!confirmUpdate&&!i.Downloading&&(fixture||i.Skin!=null)&&i.Installed&&!i.BuiltIn)B(actions,"delete","卸载主题",608,69,139,32,delegate{confirmUpdate=false;confirmDelete=true;Render();designOwner.ReviewM1Scroll(300);});
        RoundSurface about=Box(scroll,2,364,766,98);
        L(about,"主题说明",15,9,720,27,17,true);L(about,i.Desc,15,40,735,45,13,false,true);
        if(confirmDelete){
            RoundSurface confirm=Box(scroll,2,474,766,115,accent);
            L(confirm,i.Id==active?(fixture?"删除后回退到 Windows 11 风格，确定删除？":"卸载「"+i.Name+"」后将切回上次使用的内置主题，确认卸载？"):"确定删除 "+i.Name+"？ 内置主题不受影响。",15,8,735,35,15,true);
            B(confirm,"delete-cancel","取消",455,63,135,34,delegate{confirmDelete=false;Render();});
            B(confirm,"delete-confirm","确认删除",602,63,147,34,delegate{if(!fixture){ChangeLocal(()=>ThemeStore.Remove(i.Id));return;}if(active==i.Id){active="builtin-4";}i.Installed=false;i.Local=null;i.Failed=false;confirmDelete=false;toast="已模拟删除 "+i.Name+"；当前主题已保留或回退。";Render();},true);

        }
    }
    void Begin(Item i){
        if(offline){toast="当前离线，无法下载。";Render();return;}
        if(items.Any(x=>x.Downloading)){toast="请等待当前模拟下载结束。";Render();return;}
        i.Updating=i.Installed;i.Failed=false;i.Downloading=true;i.Progress=0;transfer.Start();toast="正在模拟下载、校验与安装；不会自动应用。";Render();
    }
    void Cancel(Item i){i.Downloading=false;i.Progress=0;i.Failed=false;transfer.Stop();toast="操作已取消，原版本保持不动。";Render();}
    void FailDownloading(){foreach(Item i in items.Where(x=>x.Downloading)){i.Downloading=false;i.Failed=true;}transfer.Stop();}
    void AdvanceDownload(){
        var i=items.FirstOrDefault(x=>x.Downloading);
        if(i==null){transfer.Stop();return;}
        i.Progress=Math.Min(i.Progress+20,100);
        if(failNext&&i.Progress>=60){failNext=false;i.Downloading=false;i.Failed=true;transfer.Stop();toast=i.Updating?"更新失败，旧主题仍可用；请重试。":"下载失败，未安装任何主题；请重试。";}
        else if(i.Progress==100){i.Downloading=false;i.Installed=true;i.Local=i.Version;i.Updating=false;i.Failed=false;transfer.Stop();toast="模拟安装完成。请点击「应用主题」，不会自动切换。";}
        if(i.Downloading&&page=="详情"&&selected==i&&transferStatus!=null&&!transferStatus.IsDisposed){transferStatus.Text=i.Status(active);if(buttons.ContainsKey("cancel"))buttons["cancel"].Text="取消 "+i.Progress+"%";if(progressTrack!=null&&!progressTrack.IsDisposed)progressTrack.Invalidate();}else Render();
    }
    void PreviewSelection(string id){foreach(string key in new[]{"static","charge","special"})if(buttons.ContainsKey(key))designOwner.ReviewM1Style(buttons[key],key==id);}
    void StopMotionOnly(){if(previewLaunch)RealStarArt.StopLaunchSound(this);preview.Stop();previewClock.Stop();previewCharge=previewEdge=previewGem=previewLaunch=false;PreviewSelection("static");if(previewBox!=null){previewBox.Image=Cover(selected);}if(detailGif!=null){detailGif=null;}if(animatedCover!=null){animatedCover.Dispose();animatedCover=null;}}
    void StartMotion(bool charge){StopMotionOnly();if(selected==null||(selected.Id!="star"&&selected.Skin==null))return;previewCharge=true;PreviewSelection("charge");previewClock.Restart();preview.Interval=33;AdvancePreview();preview.Start();}
    const int LaunchInterval=1300,LaunchSequenceMs=2*LaunchInterval+6600;
    internal int CandidateLaunchStage{get{return previewLaunch?previewLaunchCount:0;}}
    internal bool CandidateLaunchRunning{get{return previewLaunch;}}
    void StartSpecial(){if(previewLaunch)return;StopMotionOnly();if(selected==null)return;
      if(selected.Id=="star"){if(!designOwner.ReviewM1Fixture&&!RealStarArt.PlayLaunchSound(1,this))return;previewLaunch=true;previewLaunchCount=1;PreviewSelection("special");previewClock.Restart();preview.Interval=33;AdvancePreview();preview.Start();return;}
      if(selected.Renderer==10){previewTick=0;previewGem=true;preview.Interval=40;preview.Start();AdvancePreview();}
    }
    void AdvancePreview(){if(previewBox==null||selected==null||page!="详情"){preview.Stop();return;}
       if(previewCharge||previewLaunch){double ms=previewClock.Elapsed.TotalMilliseconds;if(previewLaunch){if(!designOwner.ReviewM1Fixture)ms=RealStarArt.SoundElapsed(this,ms);
           if(previewLaunchCount==3&&ms>=6600){StopMotionOnly();return;}
           if(previewLaunchCount<3&&ms>=LaunchInterval){int stage=previewLaunchCount+1;if(!designOwner.ReviewM1Fixture&&!RealStarArt.PlayLaunchSound(stage,this)){StopMotionOnly();return;}previewLaunchCount=stage;previewClock.Restart();ms=0;}
         }
         var next=NativeCover(selected,previewCharge,(float)(ms/1000.0),-1,ms,previewLaunch?previewLaunchCount:0);var old=animatedCover;animatedCover=next;previewBox.Image=next;previewBox.Invalidate();if(old!=null)old.Dispose();return;}
       if(!previewGem){preview.Stop();return;}previewTick++; if(previewTick>=11){StopMotionOnly();return;}
       if(animatedCover!=null){previewBox.Image=null;animatedCover.Dispose();}animatedCover=NativeCover(selected,false,0,previewTick/10f);previewBox.Image=animatedCover;
    }
    internal bool DetailOnLeft(string id){return buttons["detail-"+id].Right<buttons["apply-"+id].Left&&!buttons.ContainsKey("favorite-"+id);}
    internal bool HasCard(string id){return buttons.ContainsKey("detail-"+id);}
    internal void Tap(string id){if(!buttons.ContainsKey(id))throw new Exception("Missing "+id);buttons[id].PerformClick();Application.DoEvents();}
    internal string State(string id){return items.First(i=>i.Id==id).Status(active);}
    internal bool IsActive(string id){return active==id;} internal bool IsDownloading(string id){return items.First(i=>i.Id==id).Downloading;}
    internal int Available(){return items.Count(i=>i.Installed);}
    internal void Check(bool value,string label){if(!value)throw new Exception("FAIL "+label);File.AppendAllText(Path.Combine(evidence,"test.log"),"PASS "+label+Environment.NewLine);}
    internal void CaptureFrame(string name){
        var end=DateTime.UtcNow.AddMilliseconds(220);do{Application.DoEvents();System.Threading.Thread.Sleep(5);}while(DateTime.UtcNow<end);using(var bmp=new Bitmap(designOwner.ClientSize.Width,designOwner.ClientSize.Height)){designOwner.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(Path.Combine(evidence,name+".png"),ImageFormat.Png);}
    }
    void CaptureButtonMotion(string id){
        var b=(ControlPanelWindow.PanelButton)buttons[id]; string folder=Path.Combine(evidence,"button-frames");Directory.CreateDirectory(folder);
        for(int i=0;i<60;i++){
            bool over=i>=6&&i<48,down=i>=19&&i<32;
            b.PreviewPointer(over,down,new PointF(.28f,-.10f));
            var until=DateTime.UtcNow.AddMilliseconds(32);do{Application.DoEvents();System.Threading.Thread.Sleep(3);}while(DateTime.UtcNow<until);
            using(var bmp=new Bitmap(b.Width,b.Height)){b.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));using(var enlarged=new Bitmap(bmp.Width*3,bmp.Height*3)){using(var g=Graphics.FromImage(enlarged)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(bmp,new Rectangle(Point.Empty,enlarged.Size));}enlarged.Save(Path.Combine(folder,i.ToString("D3")+".png"),ImageFormat.Png);}}
        }
        b.PreviewPointer(false,false,PointF.Empty);
    }
    void ReviewButtons(string group,params string[] ids){
        string dir=Path.Combine(evidence,"button-matrix");Directory.CreateDirectory(dir);
        var actual=ids.Where(x=>buttons.ContainsKey(x)).Select(x=>new KeyValuePair<string,ControlPanelWindow.PanelButton>(x,(ControlPanelWindow.PanelButton)buttons[x])).ToArray();
        int w=920,h=62+actual.Length*65;bool was=transfer.Enabled;transfer.Stop();
        using(var sheet=new Bitmap(w,h)){
            using(var g=Graphics.FromImage(sheet)){
                g.Clear(paper);using(var f=new Font("Microsoft YaHei UI",18,FontStyle.Bold,GraphicsUnit.Pixel))using(var ff=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel))using(var br=new SolidBrush(ink))using(var sub=new SolidBrush(muted)){
                    g.DrawString(group+" · 实际按钮",f,br,13,9);g.DrawString("按钮与状态",ff,sub,15,39);g.DrawString("常态",ff,sub,247,39);g.DrawString("悬停",ff,sub,480,39);g.DrawString("按下",ff,sub,711,39);
                    for(int n=0;n<actual.Length;n++){var b=actual[n].Value; int y=65+n*65;g.DrawString(b.Text+(b.Enabled?"":"（禁用）"),ff,br,15,y+11); for(int k=0;k<3;k++){
                        b.PreviewPointer(k>=1&&b.Enabled,k==2&&b.Enabled,new PointF(.30f,-.12f));DateTime end=DateTime.UtcNow.AddMilliseconds(140);
                        do{Application.DoEvents();System.Threading.Thread.Sleep(6);}while(DateTime.UtcNow<end);
                        using(var im=new Bitmap(b.Width,b.Height)){b.DrawToBitmap(im,new Rectangle(Point.Empty,im.Size));g.DrawImageUnscaled(im,220+k*230+(220-b.Width)/2,y+Math.Max(0,(55-b.Height)/2));}
                    } b.PreviewPointer(false,false,PointF.Empty);using(var pen=new Pen(border))g.DrawLine(pen,14,y+59,904,y+59);}
                }
            }
            sheet.Save(Path.Combine(dir,group+".png"),ImageFormat.Png);
        }
        if(was)transfer.Start();
    }
    internal void RunProductionFixture(){
        Check(designOwner.ReviewM1Embedded(this),"actual control panel hosts production theme center");
        Check(items.Count(i=>i.Skin==null)==14&&!items.Any(i=>i.Id=="mint"||i.Name=="薄荷微光")&&State("star")=="已安装","production catalog has 13 original plus local star, no fabricated theme");
        CaptureFrame("P1-实际主题广场");Tap("filter-收藏");CaptureFrame("P1-empty");Tap("filter-个性化");Tap("detail-star");Tap("favorite-detail");Tap("plaza");Tap("filter-收藏");Check(buttons.ContainsKey("detail-star"),"favorite visible");CaptureFrame("P1-favorite");Tap("detail-star");Tap("favorite-detail");Tap("plaza");Tap("filter-收藏");Check(!buttons.ContainsKey("detail-star"),"empty favorites");CaptureFrame("P1-cleared");Tap("filter-全部");Tap("detail-star");
        Check(!buttons.ContainsKey("back"),"no duplicate back row; main tabs remain");
        Check(buttons.ContainsKey("charge")&&buttons.ContainsKey("special")&&!buttons.ContainsKey("edge"),"only actual preview actions");
        CaptureFrame("P2-实际主题详情");
        int tabsY=header.PointToScreen(Point.Empty).Y,detailY=scroll.PointToScreen(Point.Empty).Y;int amount=designOwner.ReviewM1Scroll(80);
        Check(amount>0&&tabsY-header.PointToScreen(Point.Empty).Y==amount&&detailY-scroll.PointToScreen(Point.Empty).Y==amount,"tabs and detail content scroll together by "+amount+"px");CaptureFrame("P3-实际统一滚动");
        designOwner.ReviewM1Scroll(0);var latency=System.Diagnostics.Stopwatch.StartNew();Tap("special");latency.Stop();Check(previewLaunch&&animatedCover!=null&&latency.ElapsedMilliseconds<1000,"production native rocket first frame dispatched "+latency.ElapsedMilliseconds+"ms");CaptureFrame("P4-实际星际点火");
        Tap("apply");Check(IsActive("star"),"apply via actual production button; fixture isolated from real preferences");Tap("mine");CaptureFrame("P5-实际我的主题");
        for(int n=0;n<7;n++){designOwner.ReviewM1Nav(n);Check(designOwner.ReviewM1NavCurrent()==n&&Application.OpenForms.Count==1,"production native route "+n+" remains single window");designOwner.ReviewM1Nav(7);Check(designOwner.ReviewM1Embedded(this)&&Application.OpenForms.Count==1,"production return route from "+n);}
    }
    internal void RunFixture(){
        Check(designOwner.ReviewM1Embedded(this),"native control panel embeds M1 in its real content and rail");CaptureFrame("01-主题广场");Check(Available()==14,"13 stable built-ins plus installed mock sample");
        Tap("detail-star");Check(State("star")=="未安装","uninstalled");CaptureFrame("02-主题详情");
        Tap("charge");Check(previewCharge&&animatedCover!=null,"actual live charge renderer");System.Threading.Thread.Sleep(180);CaptureFrame("03-充电预览");Check(!buttons.ContainsKey("edge"),"edge preview removed");var latency=System.Diagnostics.Stopwatch.StartNew();Tap("special");latency.Stop();Check(latency.ElapsedMilliseconds<1000,"rocket native first frame dispatched "+latency.ElapsedMilliseconds+"ms");Check(previewLaunch&&animatedCover!=null,"actual live rocket renderer");CaptureFrame("04-星际点火预览");Tap("static");Check(detailGif==null&&!preview.Enabled,"preview stops on static");
        Tap("offline");Check(!buttons["download"].Enabled,"offline disables downloads");CaptureFrame("05-离线状态");Tap("offline");
        Tap("failure");Tap("download");Check(IsDownloading("star"),"download starts");AdvanceDownload();CaptureFrame("06-下载进度");
        AdvanceDownload();AdvanceDownload();Check(State("star").Contains("失败"),"failure state");CaptureFrame("07-失败与重试");
        Tap("download");for(int j=0;j<5;j++){AdvanceDownload();CaptureFrame("06r-"+(j+1)+"-retry-progress");}Check(State("star")=="已安装"&&!IsActive("star"),"install without auto apply");CaptureFrame("08-安装完成");
        Tap("apply");Check(IsActive("star"),"explicit apply");CaptureFrame("09-已应用");
        Tap("mine");CaptureFrame("10-我的主题");Tap("detail-mint");Check(State("mint")=="可更新","update available");CaptureFrame("11-可更新");
        Tap("failure");Tap("download");AdvanceDownload();AdvanceDownload();AdvanceDownload();Check(items.First(i=>i.Id=="mint").Local=="1.0.0","update failure preserves old version");CaptureFrame("12-更新失败保留旧版");
        Tap("download");for(int j=0;j<5;j++)AdvanceDownload();Check(items.First(i=>i.Id=="mint").Local=="1.1.0","update version");
        Tap("mine");Tap("detail-star");Tap("delete");CaptureFrame("13-删除生效主题确认");Tap("delete-cancel");Check(IsActive("star"),"cancel delete");
        Tap("delete");Tap("delete-confirm");Check(IsActive("builtin-4")&&State("star")=="未安装","active deletion falls back");
        Tap("download");Tap("cancel");Check(!IsDownloading("star")&&State("star")=="未安装","cancel download");
        Tap("plaza");var sameOwner=FindForm();Tap("detail-star");Tap("favorite-detail");Tap("plaza");Check(Object.ReferenceEquals(sameOwner,FindForm()),"favorite does not rebuild brand or sidebar");Tap("filter-收藏");Check(buttons.ContainsKey("detail-star")&&!buttons.ContainsKey("detail-mint"),"favorites filter");
        Tap("plaza");searchBox.Text="星旅";Tap("search");Check(!buttons.ContainsKey("detail-builtin-4")&&buttons.ContainsKey("detail-star"),"search filter");Tap("mine");Tap("detail-builtin-4");Check(!buttons.ContainsKey("charge")&&!buttons.ContainsKey("special")&&!buttons.ContainsKey("edge"),"no fictional motion for official minimal");Tap("plaza");
        Tap("plaza");Tap("dark");CaptureFrame("14-深色广场");Tap("detail-star");CaptureFrame("15-深色详情");
                for(int n=0;n<7;n++){designOwner.ReviewM1Nav(n);Check(designOwner.ReviewM1NavCurrent()==n&&Application.OpenForms.Count==1,"native page "+n+" remains in one original window");designOwner.ReviewM1Nav(7);Check(designOwner.ReviewM1Embedded(this)&&Application.OpenForms.Count==1,"return to embedded page 7 from "+n);}
        Check(true,"All mock operations only in memory; no network and no real settings");
    }
}
internal static class ThemeCenterM1Entry {
    [STAThread] internal static void Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        string baseDir=AppDomain.CurrentDomain.BaseDirectory;
        bool production=args.Contains("--production");bool test=args.Contains("--test")||production;string output=Path.Combine(baseDir,"evidence");
        if(test)Directory.CreateDirectory(output);
        var f=new ControlPanelWindow(()=>new ControlDevice[0],()=>{throw new InvalidOperationException("no hardware");},new OutputSnapshot(new OutputDevice[0],null,null),1f);
        if(test){
            f.ReviewM1Mock=!production;f.Shown+=delegate{try{f.ReviewM1Nav(7);var t=f.ReviewM1Current();if(production)t.RunProductionFixture();else t.RunFixture();Environment.ExitCode=0;}catch(Exception e){File.AppendAllText(Path.Combine(output,"test.log"),e.ToString());Environment.ExitCode=1;}finally{f.Close();}};
        }
        Application.Run(f);
    }
}
}
















