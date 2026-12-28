using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
namespace JiGe {
    // Only bounded text and a fixed-size opacity map. No paths supplied by the theme.
    internal sealed class LocalTheme {
        internal string Id,Version,Name,Author,Minimum;
        internal int Top,Bottom,Ink,Accent,Charge,Bytes;
        internal string[] Pattern;
        internal string GardenArchive;
        internal Dictionary<string,byte[]> GardenData;
        internal bool IsGarden {get{return GardenArchive!=null;}}
        internal string Token {get{return Id+"@"+Version;}}
        internal void Paint(Graphics g,GraphicsPath path,RectangleF bounds,int opacity) {
            int alpha=Math.Max(1,Math.Min(255,(int)Math.Round(opacity*2.55)));
            using(var brush=new LinearGradientBrush(bounds,Color.FromArgb(alpha,ThemeCatalog.C(Top)),Color.FromArgb(alpha,ThemeCatalog.C(Bottom)),72f))
                g.FillPath(brush,path);
            if(Pattern!=null) {
                using(var tile=new Bitmap(16,16)){
                    for(int y=0;y<16;y++)for(int x=0;x<16;x++)
                        tile.SetPixel(x,y,Color.FromArgb((Pattern[y][x]-'0')*alpha/24,ThemeCatalog.C(Ink)));
                    using(var texture=new TextureBrush(tile,WrapMode.Tile))g.FillPath(texture,path);
                }
            }
            using(var line=new Pen(Color.FromArgb(alpha/3,ThemeCatalog.C(Ink)),1))g.DrawPath(line,path);
        }
    }
    internal static class LocalThemes {
        internal static string Root {get{return Path.Combine(ApplicationPaths.DataDirectory,"themes");}}
        internal static bool IdOk(string s){
            return s!=null&&!Regex.IsMatch(s,@"^(?:aux|con|nul|prn|com[0-9]|lpt[0-9])\.")&&Regex.IsMatch(s,@"\A[a-z][a-z0-9-]{0,22}(?:\.[a-z][a-z0-9-]{0,22}){1,2}\z");
        }
        static bool Release(string s){return s!=null&&Regex.IsMatch(s,@"\A[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}\z");}
        internal static bool ValidToken(string token){
            var p=(token??"").Split('@');return p.Length==2&&IdOk(p[0])&&Release(p[1]);
        }
        static void Require(bool b,string reason="主题文件损坏"){if(!b)throw new InvalidDataException(reason);}
        internal static void Regular(string path){Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"主题路径不能是链接");}
        static string[] Lines(string file,int limit,LocalTheme d){
            Regular(file);
            using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                Require(stream.Length>0&&stream.Length<=limit);
                d.Bytes+=(int)stream.Length;
                using(var r=new StreamReader(stream,new UTF8Encoding(false,true),false)){
                    return r.ReadToEnd().TrimStart('\ufeff').TrimEnd('\r','\n').Replace("\r","").Split('\n');
                }
            }
        }
        static int ColorValue(string hex){
            Require(Regex.IsMatch(hex,@"\A[0-9a-fA-F]{6}\z"));
            return int.Parse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
        }
        internal static LocalTheme Read(string id,string version,out string reason){
            return ThemeStore.Read(id,version,out reason);
        }
        internal static LocalTheme ReadFolder(string dir,string id,string version,out string reason){
            reason="";
            try{
                Regular(Root);Regular(dir);
                var d=new LocalTheme();
                var data=new Dictionary<string,string>(StringComparer.Ordinal);
                foreach(var line in Lines(Path.Combine(dir,"theme.ini"),4096,d)){
                    var parts=line.Split('=');
                    Require(parts.Length==2&&parts[1].Length>0&&parts[1].Length<=48&&!parts[1].Any(Char.IsControl));
                    data.Add(parts[0],parts[1]);
                }
                Require(data.Count==12&&IdOk(data["id"])&&(id==null||data["id"]==id)&&Release(data["version"])&&Release(data["minimum"]));
                Require((data["format"]=="1"||data["format"]=="2")&&new Version(data["minimum"])<=new Version(Program.Version),"主题要求更高版本的几格");
                if(data["format"]=="2"){
                    Require(data["id"]==GardenResources.ThemeId,"未认可的资源主题");
                    string archive=Path.Combine(dir,"garden.resources.zip");Regular(archive);
                    var content=GardenResources.ReadStored(archive);Require(GardenResources.Digest(content["theme.ini"])==GardenResources.IniDigest,"资源配置未认可");d.GardenData=content;d.Bytes+=(int)new FileInfo(archive).Length;
                    Require(GardenResources.Digest(File.ReadAllBytes(Path.Combine(dir,"theme.ini")))==GardenResources.IniDigest,"主题配置被修改");
                    d.GardenArchive=archive;
                }else Require(data["id"]!=GardenResources.ThemeId,"不能用传统格式替换资源主题");
                Require(version==null||version==data["version"],"本地主题版本与保存的版本不一致");
                d.Id=data["id"];d.Version=data["version"];d.Minimum=data["minimum"];d.Name=data["name"];d.Author=data["author"];
                d.Top=ColorValue(data["top"]);d.Bottom=ColorValue(data["bottom"]);d.Ink=ColorValue(data["ink"]);
                d.Accent=ColorValue(data["accent"]);d.Charge=ColorValue(data["charge"]);
                Require(data["texture"]=="none"||data["texture"]=="tile");
                if(data["texture"]=="tile"){
                    d.Pattern=Lines(Path.Combine(dir,"pattern.tile"),512,d);
                    Require(d.Pattern.Length==16&&d.Pattern.All(row=>Regex.IsMatch(row,@"\A[0-3]{16}\z")),"主题纹理损坏");
                }
                return d;
            }catch(InvalidDataException ex){reason=ex.Message;}
            catch(FileNotFoundException){reason="主题缺少必要文件";}
            catch(DirectoryNotFoundException){reason="找不到本地主题包";}
            catch(UnauthorizedAccessException){reason="无法访问本地主题";}
            catch(IOException){reason="读取主题失败";}
            catch(ArgumentException){reason="主题格式错误";}
            catch(KeyNotFoundException){reason="主题字段不完整";}
            return null;
        }
        internal static List<LocalTheme> List(){
            var result=new List<LocalTheme>();
            try{
                if(!Directory.Exists(Root))return result;
                Regular(Root);
                foreach(var path in Directory.EnumerateFiles(Root,"*.current").Take(64).OrderBy(x=>x,StringComparer.Ordinal)){
                    string why;var d=Read(Path.GetFileNameWithoutExtension(path),null,out why);if(d!=null)result.Add(d);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
            return result;
        }
    }
}
