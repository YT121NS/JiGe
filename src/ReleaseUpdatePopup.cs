using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace JiGe {
 internal sealed class ReleaseUpdatePopup:Form {
    readonly UpdateRelease release;readonly ReleaseUpdater source;readonly bool fixture,dark;readonly Func<bool> installed,game;readonly Action<string> install;readonly Color paper,ink,muted,line,accent=Color.FromArgb(24,130,111);
    readonly Label headline,phase,version,step;readonly UpdateNotesView notes;readonly Button primary,later,details;readonly UpdateProgressGauge bar;CancellationTokenSource cancel;bool busy,handoff,done;string downloaded;
    internal string PhaseText{get{return phase.Text;}}internal string NotesText{get{return notes.Text;}}internal bool IsBusy{get{return busy;}}internal Button PrimaryAction{get{return primary;}}internal Button LaterAction{get{return later;}}
    internal ReleaseUpdatePopup(UpdateRelease release,string current,ReleaseUpdater source,bool dark,bool fixture,Func<bool> installed,Func<bool> game,Action<string> install){
      this.release=release;this.source=source;this.dark=dark;this.fixture=fixture;this.installed=installed;this.game=game;this.install=install;
      paper=dark?Color.FromArgb(35,43,51):Color.FromArgb(242,248,251);ink=dark?Color.FromArgb(233,244,248):Color.FromArgb(24,42,51);muted=dark?Color.FromArgb(168,187,195):Color.FromArgb(85,110,125);line=dark?Color.FromArgb(68,86,95):Color.FromArgb(210,226,231);
      Text="几格 · 软件更新";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;BackColor=paper;ForeColor=ink;Font=UpdatePopupLook.Font(13);AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(400,336);DoubleBuffered=true;UpdatePopupLook.RoundWindow(this,21);
      headline=L("发现新版本  "+release.Version,22,15,356,34,22,true,ink);
      version=L("当前 "+current+"    →    最新 "+release.Version,23,51,354,21,12,false,muted);
      L("本次更新",22,83,120,23,15,true,ink);
      var noteCard=new UpdateRoundCard(dark?Color.FromArgb(44,53,61):Color.FromArgb(255,255,255),line){Left=22,Top=113,Width=356,Height=114};Controls.Add(noteCard);
      notes=new UpdateNotesView{Left=12,Top=8,Width=332,Height=98,BackColor=noteCard.BackColor,ForeColor=ink,Font=UpdatePopupLook.Font(13),Text=release.Notes??ReleaseNotes.Missing};noteCard.Controls.Add(notes);
      phase=L(fixture?"独立实测 · 不执行安装":"由你决定何时更新，保留设置与历史。",22,231,356,21,12,false,muted);
      bar=new UpdateProgressGauge(line){Left=22,Top=255,Width=356,Height=7,Visible=false};Controls.Add(bar);
      step=L("",22,263,356,17,11,false,muted);
      primary=Btn("立即更新",22,287,241,34,true);later=Btn("稍后",275,287,103,34,false);
      details=Btn("官方发布页",286,83,92,24,false);
      L("滚动查看全部",143,85,132,20,11,false,muted);
details.Click+=delegate{try{Process.Start(new ProcessStartInfo((release.Asset.Host=="gitee.com"?"https://gitee.com/"+GiteeReleaseTransport.Repository:"https://github.com/"+ReleaseUpdater.ReleaseRepository)+"/releases/tag/v"+release.Version){UseShellExecute=true});}catch{}};
      primary.Click+=async delegate{if(done){if(fixture){Close();return;}if(downloaded!=null){try{Process.Start(new ProcessStartInfo(Path.GetDirectoryName(downloaded)){UseShellExecute=true});}catch{}}return;}await RunUpdate();};
      later.Click+=delegate{if(busy){if(cancel!=null){cancel.Cancel();phase.Text="正在取消下载…";later.Enabled=false;}return;}Close();};
      FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy&&!handoff){if(cancel!=null)cancel.Cancel();e.Cancel=true;phase.Text="正在取消下载…";}};
    }
    Label L(string value,int x,int y,int w,int h,float size,bool bold,Color color){var l=new Label{Text=value,Left=x,Top=y,Width=w,Height=h,ForeColor=color,BackColor=Color.Transparent,Font=UpdatePopupLook.Font(size,bold),AutoEllipsis=false,TextAlign=ContentAlignment.MiddleLeft};Controls.Add(l);return l;}
    Button Btn(string label,int x,int y,int w,int h,bool solid){var b=new UpdatePillButton(label,solid?accent:(dark?Color.FromArgb(54,67,76):Color.FromArgb(234,242,245)),solid?Color.White:ink,solid?accent:line,solid){Left=x,Top=y,Width=w,Height=h};Controls.Add(b);return b;}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);using(var p=new Pen(line,1)){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.DrawLine(p,22,77,378,77);using(var outline=UpdatePopupLook.Round(new RectangleF(1,1,ClientSize.Width-3,ClientSize.Height-3),20))e.Graphics.DrawPath(p,outline);}}
    internal async Task RunUpdate(){
      if(busy||done)return;if(!fixture&&ApplicationPaths.Isolated){phase.Text="独立体验版不能执行正式安装。";return;}if(game!=null&&game()){phase.Text="游戏模式中暂缓更新，退出游戏后可继续。";return;}
      busy=true;cancel=new CancellationTokenSource();var token=cancel.Token;primary.Enabled=false;later.Text="取消";later.Enabled=true;bar.Visible=true;bar.Value=0;phase.Text="正在下载更新…";step.Text="下载  ·  校验  ·  安装";
      try{
        string folder=Path.Combine(Path.GetTempPath(),"JiGe-Updates",Guid.NewGuid().ToString("N"));int last=-1;IProgress<long> progress=new Progress<long>(n=>{if(IsDisposed||token.IsCancellationRequested)return;int v=(int)Math.Max(0,Math.Min(100,n*100L/Math.Max(1,release.Size)));if(v!=last){last=v;bar.Value=v;phase.Text="正在下载  "+v+"%";}});
        downloaded=await Task.Run(()=>source.Fetch(release,folder,progress,token));token.ThrowIfCancellationRequested();bar.Value=100;phase.Text="安装包校验通过";step.Text="下载完成  ·  SHA-256 已核验  ·  正在准备安装";await Task.Yield();token.ThrowIfCancellationRequested();later.Enabled=false;
        if(game!=null&&game()){phase.Text="游戏模式中，安装已暂缓。稍后重新检查更新。";return;}
        if(fixture){phase.Text="模拟安装进行中…";await Task.Delay(350);if(install!=null)install(downloaded);phase.Text="模拟安装完成，重启并完成更新";step.Text="独立实测 · 未启动安装器";primary.Text="重启并完成更新";primary.Enabled=true;later.Text="关闭";done=true;return;}
        if(installed==null||!installed()){phase.Text="解压版仅下载已校验的安装包。";primary.Text="打开安装包位置";primary.Enabled=true;done=true;return;}
        if(install==null)throw new InvalidOperationException("No installer handoff");handoff=true;phase.Text="正在交接安装程序…";later.Enabled=false;install(downloaded);
      }catch(OperationCanceledException){phase.Text="已取消，原版本未修改。";step.Text="可重新开始";}
      catch(Exception){phase.Text="下载、校验或安装交接失败。原版本未退出。";step.Text="请重试或查看官方发布页";handoff=false;}
      finally{busy=false;if(cancel!=null){cancel.Dispose();cancel=null;}if(!IsDisposed&&!handoff&&!done){primary.Enabled=true;primary.Text="立即更新";later.Text="稍后";later.Enabled=true;}else if(!IsDisposed&&done){later.Enabled=true;}}
    }
 }
}