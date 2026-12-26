using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Forms;
namespace JiGe {
 internal sealed partial class ThemeCenterM1Page {
    readonly System.Windows.Forms.Timer coverTimer=new System.Windows.Forms.Timer{Interval=70};
    readonly Dictionary<string,Item> online=new Dictionary<string,Item>();
    readonly HashSet<string> coverMiss=new HashSet<string>();
    SampleCatalogServer server;
    CatalogClient client;
    CatalogEntry[] entries;
    int pageNumber=1,scenario;
    string busyId,feedStatus=CatalogClient.Bundled?"正在加载本地主题库":"正在连接本机模拟服务";
    bool loading,loadingCover;
    CancellationTokenSource operation;
    bool HasFeed {get{return !fixture&&CatalogPins.Pages.Length>0&&Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sample-feed"));}}
    void FeedTools(Control host){
        if(CatalogClient.Bundled){
            B(host,"reload","刷新",686,4,78,32,delegate{Go(pageNumber,true);},false,busyId==null);
            return;
        }
        L(host,"本机模拟",279,3,84,34,12,false,true);
        string[] modes={"正常","离线","坏包","超时"};
        for(int j=0;j<modes.Length;j++){
            int m=j;
            B(host,"mode-"+j,modes[j],366+j*79,4,73,32,delegate{scenario=m;Go(pageNumber,true);},scenario==j,busyId==null);
        }
        B(host,"reload","刷新",686,4,78,32,delegate{Go(pageNumber,true);},false,busyId==null);
    }
    void FeedNavigation(){
        feedLabel=L(scroll,feedStatus,3,31,750,26,12,false,true);
        if(showFavorites)return;
        B(scroll,"previous","上一页",460,66,99,32,delegate{Go(pageNumber-1,false);},false,pageNumber>1);
        pageLabel=L(scroll,pageNumber+" / "+CatalogPins.Pages.Length,563,66,98,32,14,true);
        pageLabel.TextAlign=ContentAlignment.MiddleCenter;
        B(scroll,"next","下一页",665,66,99,32,delegate{Go(pageNumber+1,false);},false,pageNumber<CatalogPins.Pages.Length);
    }
    IEnumerable<Item> CatalogItems(){
        IEnumerable<Item> view=showFavorites?online.Values.Where(i=>i.Favorite||items.Any(x=>x.Id==i.Id&&x.Favorite)):
            (entries??new CatalogEntry[0]).Select(e=>online[e.Id]);
        foreach(var item in view){
            var local=items.FirstOrDefault(x=>x.Id==item.Id&&x.Skin!=null);
            if(local!=null){yield return local;}
            else yield return item;
        }
    }
    void StopFetch(){
        var old=operation;operation=null;
        if(old!=null){old.Cancel();old.Dispose();}
        loading=loadingCover=false;coverTimer.Stop();
        if(transferItem!=null){transferItem.Downloading=transferItem.Updating=false;transferItem.Progress=0;busyId=null;transferItem=null;feedStatus="已取消下载";}
    }
    void LeaveCatalog(){
        StopFetch();
        ReleaseCovers();
        if(server!=null){server.Dispose();server=null;}
        client=null;
        entries=null;
    }
    void ReleaseCovers(){
        foreach(var item in online.Values.Concat(items)){
            if(item.Cover==null)continue;
            item.Cover.Dispose();item.Cover=null;
        }
    }
    CatalogClient ConnectFeed(){
        if(CatalogClient.Bundled)return client??(client=new CatalogClient(null));
        if(server==null){server=new SampleCatalogServer();client=new CatalogClient(server);}
        server.Mode=scenario;
        return client;
    }
    void Go(int n,bool refresh){
        if(n<1||n>CatalogPins.Pages.Length)return;
        StopFetch();toast="";coverMiss.Clear();
        if(!refresh&&showFavorites)return;
        if(!refresh){category="全部";query="";}
        feedStatus="正在加载主题…";
        if(showFavorites){
            if(server!=null)server.Mode=scenario;
            feedStatus=CatalogClient.Bundled?"已收藏的广场主题":"收藏 · 本机模拟";ChangePageControls();return;
        }
        ChangePageControls();
        FetchPage(n,refresh);
    }
    static string FeedError(Exception e){
        if(e is InvalidDataException)return e.Message;
        if(e is UnauthorizedAccessException)return "没有写入权限，请检查主题目录。";
        if(e is IOException)return e.Message.Contains("超时")?"下载超时，已自动重试一次。":e.Message.Contains("离线")?"当前离线，稍后请刷新。":"读取或保存失败，请重试。";
        return "无法加载，请检查主题库。";
    }
    static void BindPanelThread(){
        if(!(SynchronizationContext.Current is WindowsFormsSynchronizationContext))
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    }
    void EnsureCatalog(){
        BindPanelThread();
        if(IsDisposed||!Visible||loading||busyId!=null)return;
        if(showFavorites){
            if(online.Values.Any(x=>x.Favorite&&x.Skin==null)){
                try{ConnectFeed();}catch(System.Net.Sockets.SocketException){return;}
                if(operation==null)operation=new CancellationTokenSource();
                coverTimer.Start();
            }
            return;
        }
        if(entries!=null&&client!=null){if(operation==null)operation=new CancellationTokenSource();coverTimer.Start();return;}
        if(entries!=null)return;
        FetchPage(pageNumber,false);
    }
    async void FetchPage(int n,bool force){
        BindPanelThread();
        loading=true;
        if(operation==null)operation=new CancellationTokenSource();
        var token=operation.Token;
        try{
            await Task.Yield();if(token.IsCancellationRequested)return;
            var c=ConnectFeed();
            var records=await Task.Run(()=>c.Page(n,force,token),token);
            if(token.IsCancellationRequested||IsDisposed)return;
            var status=c.Status;
            foreach(var d in records)Remember(d);
            MatchLibrary();
            // Only request the current viewport. Keep the old row visible until
            // the new page and its visible covers have both been validated.
            for(int j=0;j<records.Length;j++){
                var d=records[j];var item=online[d.Id];
                if(item.Skin!=null||items.Any(x=>x.Id==d.Id&&x.Installed))continue;
                if(query.Length>0&&item.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                if(j>=feedSlots.Count)continue;
                var card=feedSlots[j].Detail.Parent;
                var visible=card.RectangleToScreen(card.ClientRectangle);
                for(Control parent=card.Parent;parent!=null;parent=parent.Parent)visible.Intersect(parent.RectangleToScreen(parent.ClientRectangle));
                if(visible.Width<=0||visible.Height<=0)continue;
                try{
                    var skin=await Task.Run(()=>c.Preview(d,token),token);
                    if(token.IsCancellationRequested||IsDisposed)return;
                    item.Skin=skin;
                }catch(Exception){if(token.IsCancellationRequested||IsDisposed)return;coverMiss.Add(d.Id);}
            }
            entries=records;pageNumber=n;feedStatus=CatalogClient.Bundled?"随几格提供，可离线安装。安装后点击「应用」切换主题。":status+" · 仅供本机测试，下载后手动应用";
        }catch(Exception e){
            if(token.IsCancellationRequested||IsDisposed)return;
            if(entries==null)entries=new CatalogEntry[0];
            feedStatus=FeedError(e)+" 已保留当前页面。";
        }
        if(token.IsCancellationRequested||IsDisposed)return;
        loading=false;CommitPage();
    }
    async void LoadVisibleCover(){
        BindPanelThread();
        if(loadingCover||busyId!=null||operation==null||IsDisposed||client==null||page!="广场"||!Visible)return;
        var candidates=online.Values.Where(x=>x.Skin==null&&!coverMiss.Contains(x.Id)&&buttons.ContainsKey("get-"+x.Id)).ToList();
        if(candidates.Count==0){coverTimer.Stop();return;}
        var item=candidates.FirstOrDefault(x=>{
            Control card=buttons["get-"+x.Id].Parent;
            Rectangle area=card.RectangleToScreen(card.ClientRectangle);
            for(Control p=card.Parent;p!=null;p=p.Parent)area.Intersect(p.RectangleToScreen(p.ClientRectangle));
            return area.Width>0&&area.Height>0;
        });
        if(item==null)return;
        loadingCover=true;var token=operation.Token;var c=client;
        try{
            var cover=await Task.Run(()=>c.Preview(item.Remote,token),token);
            if(token.IsCancellationRequested||IsDisposed)return;
            item.Skin=cover;
        }catch(Exception){if(token.IsCancellationRequested||IsDisposed)return;coverMiss.Add(item.Id);}
        loadingCover=false;var slot=feedSlots.FirstOrDefault(x=>x.Current==item);if(slot!=null)BindSlot(slot,item);
    }
    async void DownloadClick(Item i){
        BindPanelThread();
        if(busyId!=null){StopFetch();toast=feedStatus;if(page=="广场")CommitPage();else Render();return;}
        StopFetch();
        operation=new CancellationTokenSource();var token=operation.Token;
        var entry=i.Remote;var previous=i.Local;
        i.Updating=i.Update;transferItem=i;
        busyId=i.Id;i.Downloading=true;i.Failed=false;i.Progress=0;feedStatus=(i.Updating?"正在更新「":CatalogClient.Bundled?"正在安装「":"正在下载「")+i.Name+"」";if(page=="广场")CommitPage();else Render();
        IProgress<int> reporter=new Progress<int>(p=>{
            if(token.IsCancellationRequested||IsDisposed||busyId!=i.Id)return;
            i.Progress=p;Button b;
            if(buttons.TryGetValue("get-"+i.Id,out b)||buttons.TryGetValue("cancel",out b))b.Text="取消 "+p+"%";
            if(progressTrack!=null&&!progressTrack.IsDisposed)progressTrack.Invalidate();
            if(transferStatus!=null&&!transferStatus.IsDisposed)transferStatus.Text=i.Status(active);
        });
        try{
            var c=ConnectFeed();
            var result=await Task.Run(()=>{
                var bytes=c.Download(entry,token,reporter.Report);
                return CatalogClient.Install(entry,bytes,token,previous);
            },token);
            if(token.IsCancellationRequested||IsDisposed)return;
            feedStatus=result+(i.Id==active?" · 已生效":" · 点「应用」切换主题");
            StopPreview();ReloadLocal();
            var installed=items.FirstOrDefault(x=>x.Id==i.Id);
            if(installed!=null){installed.Favorite=i.Favorite;installed.Remote=i.Remote;if(selected==i)selected=installed;}
        }catch(Exception e){
            if(token.IsCancellationRequested||IsDisposed)return;
            i.Failed=true;feedStatus=FeedError(e)+" 原主题已保留。";
        }
        if(token.IsCancellationRequested||IsDisposed)return;
        i.Downloading=false;transferItem=null;busyId=null;toast=feedStatus;if(page=="广场")CommitPage();else Render();
    }
 }
}
