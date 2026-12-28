using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
namespace JiGe {
    // A .current file is the only publication point. Its contents are a generated
    // directory key, never a path from a manifest. The widget owns the writer mutex.
    internal static class ThemeStore {
        static string Root {get{return LocalThemes.Root;}}
        static readonly object Gate=new object();
        static string Pointer(string id){return Path.Combine(Root,id+".current");}
        static void Check(bool ok,string text){if(!ok)throw new InvalidDataException(text);}
        static bool Key(string name){Guid g;return name.Length==37&&name.StartsWith("pack-",StringComparison.Ordinal)&&Guid.TryParseExact(name.Substring(5),"N",out g);}
        static string Folder(string pointer){
            LocalThemes.Regular(Root);LocalThemes.Regular(pointer);
            Check(new FileInfo(pointer).Length==37,"安装记录损坏");
            string key=File.ReadAllText(pointer);Check(Key(key),"安装记录无效");
            return Path.Combine(Root,key);
        }
        internal static LocalTheme Read(string id,string version,out string why){
            lock(Gate){
                why="本地主题未安装";
                if(!LocalThemes.IdOk(id))return null;
                try{return LocalThemes.ReadFolder(Folder(Pointer(id)),id,version,out why);}
                catch(InvalidDataException e){why=e.Message;}
                catch(IOException){}catch(UnauthorizedAccessException){why="主题目录不可访问";}
                return null;
            }
        }
        static void Discard(string dir){
            // Never recurse or remove unrecognized content.
            try{
                if(!Key(Path.GetFileName(dir))||Path.GetDirectoryName(dir)!=Root)return;
                LocalThemes.Regular(Root);LocalThemes.Regular(dir);
                foreach(string name in new[]{"theme.ini","pattern.tile","garden.resources.zip"}){
                    var p=Path.Combine(dir,name);if(File.Exists(p)){LocalThemes.Regular(p);File.Delete(p);}
                }
                Directory.Delete(dir,false);
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
        }
        static void Forget(string path){try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}
        static void WritablePackage(string dir){
            LocalThemes.Regular(dir);
            foreach(string file in Directory.GetFiles(dir)){
                LocalThemes.Regular(file);
                using(File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None)){}
            }
        }
        static void Restore(string path){
            if(File.Exists(path))File.Replace(path+".old",path,null);
            else File.Move(path+".old",path);
        }
        internal static void Recover(){
            lock(Gate)try{
                if(!Directory.Exists(Root))return;
                LocalThemes.Regular(Root);
                string saved=File.Exists(WidgetUiPreferences.FilePath)?File.ReadLines(WidgetUiPreferences.FilePath).FirstOrDefault(s=>s.StartsWith("localSkin=",StringComparison.Ordinal)):null;
                foreach(var old in Directory.GetFiles(Root,"*.current.old")){
                    string path=old.Substring(0,old.Length-4),id=Path.GetFileNameWithoutExtension(path);
                    if(!LocalThemes.IdOk(id))continue;
                    string why;
                    var prev=LocalThemes.ReadFolder(Folder(old),id,null,out why);
                    var now=Read(id,null,out why);
                    // A pending update/deletion of the active skin is committed only
                    // when the preferences file has switched as well.
                    if(prev!=null&&(saved=="localSkin="+prev.Token||(File.Exists(path)&&now==null)))Restore(path);
                    else Forget(old);
                }
                var keep=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var p in Directory.GetFiles(Root,"*.current*")){
                    if(p.EndsWith(".current")||p.EndsWith(".current.old"))keep.Add(Folder(p));
                    else if(p.EndsWith(".current.new")&&LocalThemes.IdOk(Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(p))))Forget(p);
                }
                foreach(var dir in Directory.GetDirectories(Root,"pack-*"))if(!keep.Contains(dir))Discard(dir);
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
        }
        // Framework ZipArchive doesn't verify CRC on read. Only single-disk,
        // non-ZIP64 archives with the two fixed ASCII file names are supported.
        static uint[] Checksums(FileStream input){
            const string bad="压缩包目录不完整或格式不支持";
            byte[] b=new byte[(int)input.Length];
            using(var r=new BinaryReader(input,System.Text.Encoding.UTF8,true))b=r.ReadBytes(b.Length);
            int end=b.Length-22;
            while(end>=0&&(BitConverter.ToUInt32(b,end)!=0x06054b50||end+22+BitConverter.ToUInt16(b,end+20)!=b.Length))end--;
            Check(end>=0&&BitConverter.ToUInt32(b,end+4)==0,bad);
            int count=BitConverter.ToUInt16(b,end+10),pos=BitConverter.ToInt32(b,end+16);
            Check(count>=1&&count<=2&&pos>=0&&pos<end&&end-pos==BitConverter.ToInt32(b,end+12),bad);
            var sums=new uint[count];
            for(int j=0;j<count;j++){
                Check(pos<=end-46&&BitConverter.ToUInt32(b,pos)==0x02014b50&&(b[pos+8]&1)==0,bad);
                sums[j]=BitConverter.ToUInt32(b,pos+16);
                pos+=46+BitConverter.ToUInt16(b,pos+28)+BitConverter.ToUInt16(b,pos+30)+BitConverter.ToUInt16(b,pos+32);
            }
            Check(pos==end,bad);input.Position=0;return sums;
        }
        static uint Crc(uint value,byte[] data,int n){
            for(int j=0;j<n;j++){
                value^=data[j];
                for(int i=0;i<8;i++)value=(value>>1)^((value&1)==0?0u:0xedb88320u);
            }
            return value;
        }
        static void Unpack(string source,string dir){
            using(var input=File.Open(source,FileMode.Open,FileAccess.Read,FileShare.Read)){
                Check(input.Length>0,"主题包为空");
                if(input.Length>65536){
                    var resources=GardenResources.Read(input);
                    Directory.CreateDirectory(dir);LocalThemes.Regular(dir);
                    using(var cfg=new FileStream(Path.Combine(dir,"theme.ini"),FileMode.CreateNew,FileAccess.Write,FileShare.None)){var b=resources["theme.ini"];cfg.Write(b,0,b.Length);cfg.Flush(true);}
                    input.Position=0;using(var output=new FileStream(Path.Combine(dir,"garden.resources.zip"),FileMode.CreateNew,FileAccess.Write,FileShare.None)){input.CopyTo(output);output.Flush(true);}
                    return;
                }
                var sums=Checksums(input);int index=0;
                using(var zip=new ZipArchive(input,ZipArchiveMode.Read)){
                    Check(zip.Entries.Count==sums.Length,"只允许主题配置与可选纹理");
                    var names=new HashSet<string>(StringComparer.Ordinal);
                    foreach(var e in zip.Entries){
                        Check((e.FullName=="theme.ini"||e.FullName=="pattern.tile")&&names.Add(e.FullName),"包内路径无效或文件重复");
                        Check(e.Length>0&&e.Length<=(e.FullName=="theme.ini"?4096:512),"主题文件大小超限");
                    }
                    Check(names.Contains("theme.ini"),"缺少 theme.ini");
                    Directory.CreateDirectory(dir);LocalThemes.Regular(dir);
                    foreach(var e in zip.Entries){
                        using(var from=e.Open())using(var to=new FileStream(Path.Combine(dir,e.FullName),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            var buf=new byte[1024];int n;uint crc=0xffffffffu;
                            while((n=from.Read(buf,0,buf.Length))>0){
                                Check(to.Length+n<=e.Length,"解包长度异常");crc=Crc(crc,buf,n);to.Write(buf,0,n);
                            }
                            Check(to.Length==e.Length&&~crc==sums[index++],"主题包校验失败，请重新获取文件");to.Flush(true);
                        }
                    }
                }
            }
        }
#if M3_TEST || M6_TEST
        internal static Action<string> Fault;
        static void Point(string name){if(Fault!=null)Fault(name);}
#else
        static void Point(string name){}
#endif
        internal static string Install(string source,Func<LocalTheme,LocalTheme,bool> confirm,System.Threading.CancellationToken token=default(System.Threading.CancellationToken)){
            lock(Gate){
                Directory.CreateDirectory(Root);LocalThemes.Regular(Root);
                Point("space");
                Check(new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Root))).AvailableFreeSpace>=Math.Max(262144,new FileInfo(source).Length*2),"主题安装所需空间不足");
                string key="pack-"+Guid.NewGuid().ToString("N"),dir=Path.Combine(Root,key);
                bool published=false;
                try{
                    Unpack(source,dir);string why;
                    var d=LocalThemes.ReadFolder(dir,null,null,out why);Check(d!=null,why);
                    Check((d.Pattern!=null)==File.Exists(Path.Combine(dir,"pattern.tile")),"纹理与配置不符");
                    Check(d.IsGarden==File.Exists(Path.Combine(dir,"garden.resources.zip")),"资源与配置不符");
                    string path=Pointer(d.Id),backup=path+".old",next=path+".new";
                    Check(!File.Exists(backup)&&!File.Exists(next),"存在未完成的安装，请重启几格恢复");
                    bool update=File.Exists(path);
                    var prev=Read(d.Id,null,out why);
                    Check(update||Directory.GetFiles(Root,"*.current").Length<64,"本地主题已达 64 个");
                    if(prev!=null){
                        int cmp=new Version(d.Version).CompareTo(new Version(prev.Version));
                        if(cmp==0)return "已安装相同版本，无需重复导入";
                        Check(cmp>0,"已安装更新版本，未降级");
                    }
                    if(!confirm(d,prev))return "已取消导入";
                    string old=update?Folder(path):null;
                    if(update)WritablePackage(old);
                    var prefs=WidgetUiPreferences.Load();
                    using(var f=new FileStream(next,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        var bytes=System.Text.Encoding.ASCII.GetBytes(key);f.Write(bytes,0,bytes.Length);f.Flush(true);
                    }
                    try{
                        Point("staged");
                        token.ThrowIfCancellationRequested();
                        if(update)File.Replace(next,path,backup);else File.Move(next,path);
                        published=true;
                        Point("published");
                        var loaded=Read(d.Id,d.Version,out why);Check(loaded!=null,why);
                        if(prefs.SkinKey==d.Id){
                            bool custom=prefs.Accent!=prefs.DefaultAccent;int accent=prefs.Accent;
                            prefs.UseLocal(loaded);if(custom)prefs.Accent=accent;
                            Check(prefs.Save(),"无法保存设置，已撤销更新");
                        }
                    }catch{
                        if(published){if(update)Restore(path);else File.Delete(path);published=false;}
                        throw;
                    }finally{Forget(next);}
                    if(update){Forget(backup);if(!File.Exists(backup))Discard(old);}
                    return (update?"已更新 ":"已安装 ")+d.Name;
                }finally{if(!published)Discard(dir);}
            }
        }
        internal static string Remove(string id){
            lock(Gate){
                Check(LocalThemes.IdOk(id),"只能卸载本地主题");
                var path=Pointer(id);var old=Folder(path);WritablePackage(old);
                var prefs=WidgetUiPreferences.Load();bool active=prefs.SkinKey==id;
                File.Move(path,path+".old");
                try{
                    if(active){prefs.UseNative(prefs.LastBuiltin);Check(prefs.Save(),"无法保存设置，已撤销卸载");}
                }catch{Restore(path);throw;}
                Forget(path+".old");if(!File.Exists(path+".old"))Discard(old);
                return active?"已卸载，已切回「"+prefs.SkinName+"」":"主题已卸载";
            }
        }
    }
}
