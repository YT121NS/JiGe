using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace JiGe {
    internal sealed class AudioEndpointAppearance {
        sealed class Entry {
            internal string Alias="";
            internal bool Hidden;
        }
        static readonly string Local=Path.Combine(ApplicationPaths.DataDirectory,"audio-endpoints-v1");
        const int MaxEntries=80;
        static readonly Regex KeyPattern=new Regex(@"\A[0-9a-f]{24}\z",RegexOptions.CultureInvariant);
        readonly string directory;
        readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>(StringComparer.Ordinal);
        AudioEndpointAppearance(string path) { directory=path; }
        static string Key(AudioDirection flow,string id) {
            return String.IsNullOrEmpty(id)?"":UiBatterySample.KeyFor("audio-"+(int)flow+":"+id.ToUpperInvariant());
        }
        static T Lock<T>(string path,Func<T> action,T fallback) {
            try {
                using(var m=new Mutex(false,@"Local\JiGe.AudioAppearance."+UiBatterySample.KeyFor(Path.GetFullPath(path).ToUpperInvariant()))) {
                    bool locked;
                    try {locked=m.WaitOne(1000);} catch(AbandonedMutexException) {locked=true;}
                    if(!locked) return fallback;
                    try {return action();}finally{m.ReleaseMutex();}
                }
            } catch(IOException) { return fallback; }
            catch(UnauthorizedAccessException) { return fallback; }
            catch(System.Security.SecurityException) { return fallback; }
        }
        internal static AudioEndpointAppearance Empty() { return new AudioEndpointAppearance(Local); }
        internal static AudioEndpointAppearance Load(string path=null) {
            string dir=path??Local;
            return Lock(dir,()=>Read(dir),new AudioEndpointAppearance(dir));
        }
        static AudioEndpointAppearance Read(string path) {
            var result=new AudioEndpointAppearance(path);
            string file=Path.Combine(path,"options.tsv");
            if(!File.Exists(file) || new FileInfo(file).Length>32768) return result;
            foreach(string line in File.ReadLines(file,Encoding.UTF8).Take(MaxEntries)) {
                var fields=line.Split('\t');
                if(fields.Length!=3 || !KeyPattern.IsMatch(fields[0]) || !(fields[1]=="0" || fields[1]=="1") || fields[2].Length>1000) continue;
                try {
                    result.entries[fields[0]]=new Entry { Hidden=fields[1]=="1",Alias=Clean(Uri.UnescapeDataString(fields[2]))};
                } catch(UriFormatException) {}
            }
            return result;
        }
        static string Clean(string name) {
            name=new string((name??"").Where(c=>!Char.IsControl(c) && !Char.IsSurrogate(c) &&
                System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).Take(60).ToArray());
            return name.Trim();
        }
        internal string Name(AudioDirection flow,OutputDevice device) {
            Entry entry;
            return device!=null && entries.TryGetValue(Key(flow,device.Id),out entry) && entry.Alias.Length!=0 ? entry.Alias : device==null?"":device.Name;
        }
        internal bool IsHidden(AudioDirection flow,string id) {
            Entry entry;
            return entries.TryGetValue(Key(flow,id),out entry) && entry.Hidden;
        }
        internal bool Set(AudioDirection flow,string id,string alias=null,bool? hidden=null) {
            string key=Key(flow,id);
            if(!KeyPattern.IsMatch(key)) return false;
            return Lock(directory,()=>{
                var latest=Read(directory);
                Entry item;
                if(!latest.entries.TryGetValue(key,out item)) {
                    if(latest.entries.Count>=MaxEntries) return false;
                    latest.entries[key]=item=new Entry();
                }
                if(alias!=null) item.Alias=Clean(alias);
                if(hidden.HasValue) item.Hidden=hidden.Value;
                if(item.Alias.Length==0 && !item.Hidden) latest.entries.Remove(key);
                Directory.CreateDirectory(directory);
                string file=Path.Combine(directory,"options.tsv"), temp=file+".tmp";
                File.WriteAllLines(temp,latest.entries.OrderBy(p=>p.Key).Select(p=>p.Key+"\t"+(p.Value.Hidden?"1":"0")
                                  +"\t"+Uri.EscapeDataString(p.Value.Alias)),new UTF8Encoding(false));
                if(File.Exists(file)) File.Replace(temp,file,null); else File.Move(temp,file);
                entries.Clear();
                foreach(var saved in latest.entries) entries[saved.Key]=saved.Value;
                return true;
            },false);
        }
        string PhotoPath(AudioDirection flow,string id) {
            string key=Key(flow,id);
            return !KeyPattern.IsMatch(key)?null:Path.Combine(directory,key+".png");
        }
        internal Image Photo(AudioDirection flow,string id) {
            string file=PhotoPath(flow,id);
            if(file==null) return null;
            return Lock<Image>(directory,()=>{
                if(!File.Exists(file) || new FileInfo(file).Length>256*1024) return null;
                try { using(var source=Image.FromFile(file)) return new Bitmap(source); }
                catch(ArgumentException) {return null;}
                catch(OutOfMemoryException) {return null;}
            },null);
        }
        internal bool SetPhoto(AudioDirection flow,string id,string file) {
            string target=PhotoPath(flow,id);
            if(target==null) return false;
            return Lock(directory,()=>{
                if(file==null) { if(File.Exists(target)) File.Delete(target); return true; }
                if(!File.Exists(file) || new FileInfo(file).Length>4*1024*1024 || new FileInfo(file).Length<16) return false;
                if(!File.Exists(target) && Directory.Exists(directory) && Directory.EnumerateFiles(directory,"*.png",SearchOption.TopDirectoryOnly).Take(MaxEntries).Count()>=MaxEntries)
                    return false;
                try {
                    using(var data=File.OpenRead(file))
                    using(var image=Image.FromStream(data,false,true)) {
                        if(image.RawFormat.Guid!=ImageFormat.Png.Guid && image.RawFormat.Guid!=ImageFormat.Jpeg.Guid) return false;
                        if(image.Width<1 || image.Height<1 || image.Width>4096 || image.Height>4096) return false;
                        using(var tiny=new Bitmap(128,128,PixelFormat.Format32bppArgb))
                        using(var g=Graphics.FromImage(tiny)) {
                            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                            int side=Math.Min(image.Width,image.Height);
                            g.DrawImage(image,new Rectangle(0,0,128,128),new Rectangle((image.Width-side)/2,(image.Height-side)/2,side,side),GraphicsUnit.Pixel);
                            Directory.CreateDirectory(directory);
                            string temp=target+".tmp";
                            tiny.Save(temp,ImageFormat.Png);
                            if(File.Exists(target)) File.Replace(temp,target,null); else File.Move(temp,target);
                        }
                    }
                    return true;
                } catch(ArgumentException) {return false;}
                catch(OutOfMemoryException) {return false;}
                catch(System.Runtime.InteropServices.ExternalException) {return false;}
            },false);
        }
    }
}


