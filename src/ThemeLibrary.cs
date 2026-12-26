using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace JiGe {
 internal sealed partial class ThemeCenterM1Page {
    readonly HashSet<string> savedIds=new HashSet<string>(StringComparer.Ordinal);
    bool confirmUpdate;
    Item transferItem;
    static string FavoritesFile {get{return Path.Combine(ApplicationPaths.DataDirectory,"theme-favorites.txt");}}
    void LoadLibrary(){
        try{
            var path=FavoritesFile;
            if(File.Exists(path)){
                LocalThemes.Regular(path);
                if(new FileInfo(path).Length>65536)throw new InvalidDataException();
                foreach(string id in File.ReadAllLines(path))
                    if(LocalThemes.IdOk(id)||items.Any(x=>x.Id==id))savedIds.Add(id);
            }
        }catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException||e is InvalidDataException))throw;toast="收藏读取失败，请检查本地文件。";saveBlocked=true;}
        if(HasFeed)foreach(var d in CatalogClient.SavedEntries())
            if(savedIds.Contains(d.Id)||items.Any(x=>x.Id==d.Id))Remember(d);
        MatchLibrary();
    }
    bool saveBlocked;
    void Remember(CatalogEntry d){
        if(!online.ContainsKey(d.Id))online[d.Id]=new Item{Id=d.Id,Remote=d,Favorite=savedIds.Contains(d.Id),Name=d.Name,Version=d.Version,Author="几格",Min=d.Minimum,Size=d.Size+" 字节",Group="个性化",Desc=CatalogClient.Bundled?"随几格提供的配色主题，可离线安装和使用。":"本机模拟服务提供的测试主题，安装后可离线使用。"};
    }
    void MatchLibrary(){
        foreach(var i in items){
            i.Favorite=savedIds.Contains(i.Id);
            Item remote;
            if(i.Installed&&i.Skin!=null&&online.TryGetValue(i.Id,out remote)){
                i.Remote=remote.Remote;
                if(new Version(remote.Version)>new Version(i.Local)){
                    i.Version=remote.Version;i.Min=remote.Min;i.Size=remote.Size;
                }
            }
        }
    }
    void ToggleSaved(Item item){
        bool add=!item.Favorite;
        if(!fixture){
            if(saveBlocked){Problem("收藏文件暂不可用，请检查后重启。");return;}
            var next=new HashSet<string>(savedIds);
            if(add)next.Add(item.Id);else next.Remove(item.Id);
            var path=FavoritesFile;var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(ApplicationPaths.DataDirectory);
                File.WriteAllLines(tmp,next.OrderBy(id=>id,StringComparer.Ordinal));
                if(File.Exists(path)){LocalThemes.Regular(path);File.Replace(tmp,path,null);}else File.Move(tmp,path);
            }catch(Exception e){
                if(!(e is IOException||e is UnauthorizedAccessException||e is InvalidDataException))throw;
                Problem("收藏保存失败，原记录已保留。");return;
            }finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
            if(add)savedIds.Add(item.Id);else savedIds.Remove(item.Id);
        }
        item.Favorite=add;
        foreach(var other in items.Concat(online.Values).Where(x=>x.Id==item.Id))other.Favorite=add;
        buttons["favorite-detail"].Text=add?"取消收藏":"收藏";
    }
    void RequestDownload(Item i){
        if(i.Remote==null){Begin(i);return;}
        if(!i.Remote.Compatible||busyId!=null)return;
        if(!i.Update){DownloadClick(i);return;}
        confirmDelete=false;confirmUpdate=true;Render();designOwner.ReviewM1ScrollTop();
    }
 }
}
