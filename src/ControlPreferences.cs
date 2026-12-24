using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace JiGe {
    internal sealed class ControlPreferences {
        public int Schema { get; set; }
        public int Theme { get; set; }
        public bool WhiteDefaultSeen { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
        public bool Remember { get; set; }
        public bool Compact { get; set; }
        public bool AudioWidgetHidden { get; set; }
        public int HistoryDays { get; set; }
        public Dictionary<string,ControlDevicePreference> Devices { get; set; }

        static string DirectoryPath { get { return ApplicationPaths.DataDirectory; } }
        static string PathForSettings { get { return Path.Combine(DirectoryPath,"panel-ui-v1.json"); } }
        static string Images { get { return Path.Combine(DirectoryPath,"device-icons"); } }

        public ControlPreferences() {
            Schema=1; Theme=1; WhiteDefaultSeen=true; Remember=true; HistoryDays=90;
            Devices=new Dictionary<string,ControlDevicePreference>(StringComparer.Ordinal);
        }
        static JavaScriptSerializer Serializer() { return new JavaScriptSerializer {MaxJsonLength=256*1024,RecursionLimit=14}; }
        internal static DateTime LastWriteUtc {
            get {
                try { return File.GetLastWriteTimeUtc(PathForSettings); }
                catch(IOException) {} catch(UnauthorizedAccessException) {}
                return DateTime.MinValue;
            }
        }
        internal static ControlPreferences Load() {
            try {
                var info=new FileInfo(PathForSettings);
                if(!info.Exists || info.Length>256*1024) return new ControlPreferences();
                return Decode(File.ReadAllText(info.FullName,Encoding.UTF8))??new ControlPreferences();
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            return new ControlPreferences();
        }
        static ControlPreferences Decode(string json) {
            try {
                var fields=Serializer().DeserializeObject(json) as Dictionary<string,object>;
                var pref=Serializer().Deserialize<ControlPreferences>(json);
                if(pref!=null && fields!=null && !fields.ContainsKey("WhiteDefaultSeen") && pref.Theme==0)
                    pref.Theme=1; // schema 1 before 0.6.4 encoded system-following as its implicit default
                if(pref==null || pref.Schema!=1 || pref.Theme<0 || pref.Theme>2 ||
                    pref.HistoryDays<7 || pref.HistoryDays>90 ||
                    pref.Devices==null || pref.Devices.Count>160) return null;
                foreach(var item in pref.Devices) {
                    if(item.Key==null || !System.Text.RegularExpressions.Regex.IsMatch(item.Key,@"\A[a-f0-9]{64}\z") || item.Value==null)
                        return null;
                    if(!Short(item.Value.Name,120) || !Short(item.Value.Alias,60) || !Short(item.Value.Kind,30)) return null;
                }
                if(pref.W>20000 || pref.H>20000 || Math.Abs((long)pref.X)>100000 || Math.Abs((long)pref.Y)>100000)
                    pref.W=pref.H=0;
                return pref;
            } catch(ArgumentException) {} catch(InvalidOperationException) {}
            return null;
        }
        static bool Short(string value,int len) { return value==null || value.Length<=len && !value.Any(Char.IsControl); }
        internal static string Clean(string value,int len) {
            return new String((value??"").Where(c=>!Char.IsControl(c)).Take(len).ToArray()).Trim();
        }
        internal bool Save() { return Write(PathForSettings,Serializer().Serialize(this)); }
        static bool Write(string path,string payload) {
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temporary,payload,new UTF8Encoding(false));
                if(File.Exists(path)) File.Replace(temporary,path,null);
                else File.Move(temporary,path);
                return true;
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            finally { try { if(File.Exists(temporary)) File.Delete(temporary); } catch(IOException) {} catch(UnauthorizedAccessException) {} }
            return false;
        }
        internal bool Export(string path) { return Write(path,Serializer().Serialize(this)); }
        internal static ControlPreferences Import(string path) {
            try {
                var f=new FileInfo(path);
                return f.Exists && f.Length<=256*1024?Decode(File.ReadAllText(path,Encoding.UTF8)):null;
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            return null;
        }
        internal static string Key(string id) {
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(id??"")))
                .Replace("-","").ToLowerInvariant();
        }
        internal string NameFor(string id,string original) {
            ControlDevicePreference d;
            return Devices.TryGetValue(Key(id),out d) && !String.IsNullOrWhiteSpace(d.Alias)?d.Alias:original;
        }
        internal bool Hidden(string id) {
            ControlDevicePreference d;
            return Devices.TryGetValue(Key(id),out d) && d.Hidden;
        }
        internal bool AudioWidgetShown {get{return !AudioWidgetHidden&&!Hidden(WidgetDevice.AudioId);}}
        internal void SetAudioWidgetShown(bool shown) {
            AudioWidgetHidden=!shown;
            ControlDevicePreference existing;
            if(Devices.TryGetValue(Key(WidgetDevice.AudioId),out existing))existing.Hidden=false;
        }
        internal bool RememberDevice(ControlDevice d) {
            if(String.IsNullOrWhiteSpace(d.Id)) return false;
            string key=Key(d.Id), name=Clean(d.Name,120), kind=Clean(d.Kind,30);
            ControlDevicePreference saved;
            if(Devices.TryGetValue(key,out saved)) {
                if(saved.Name==name && saved.Kind==kind) return false;
                saved.Name=name; saved.Kind=kind;
                return true;
            }
            if(Devices.Count>=160) return false;
            Devices[key]=new ControlDevicePreference {Name=name,Kind=kind};
            return true;
        }
        internal void SetAlias(ControlDevice d,string name) {
            RememberDevice(d);
            ControlDevicePreference item;
            if(Devices.TryGetValue(Key(d.Id),out item)) item.Alias=Clean(name,60);
        }
        internal void SetHidden(ControlDevice d,bool hidden) {
            RememberDevice(d);
            ControlDevicePreference item;
            if(Devices.TryGetValue(Key(d.Id),out item)) item.Hidden=hidden;
        }
        internal void Forget(string key) {
            if(!System.Text.RegularExpressions.Regex.IsMatch(key??"", @"\A[a-f0-9]{64}\z")) return;
            Devices.Remove(key);
            DeleteImage(key);
        }
        static void DeleteImage(string key) {
            try { File.Delete(Path.Combine(Images,key+".png")); }
            catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        internal static void ClearThumbnail(string id) { DeleteImage(Key(id)); }
        internal static Image Thumbnail(string id) {
            return ThumbnailByKey(Key(id));
        }
        internal static Image ThumbnailByKey(string key) {
            if(!System.Text.RegularExpressions.Regex.IsMatch(key??"", @"\A[a-f0-9]{64}\z")) return null;
            string name=Path.Combine(Images,key+".png");
            try {
                using(var file=new FileStream(name,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) {
                    if(file.Length>512*1024) return null;
                    using(var image=Image.FromStream(file,false,true)) {
                        return image.Width<=192 && image.Height<=192?new Bitmap(image):null;
                    }
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(ArgumentException) {}
            return null;
        }
        internal static bool ImportThumbnail(string id,string path) {
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(ext!=".png" && ext!=".jpg" && ext!=".jpeg") return false;
            string temporary=null;
            try {
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                    if(file.Length<16 || file.Length>8*1024*1024) return false;
                    using(var picture=Image.FromStream(file,false,true)) {
                        if((picture.RawFormat.Guid!=ImageFormat.Png.Guid && picture.RawFormat.Guid!=ImageFormat.Jpeg.Guid) ||
                            picture.Width>4096 || picture.Height>4096) return false;
                        Directory.CreateDirectory(Images);
                        var name=Path.Combine(Images,Key(id)+".png");
                        temporary=name+"."+Guid.NewGuid().ToString("N")+".tmp";
                        using(var thumb=new Bitmap(192,192,PixelFormat.Format32bppPArgb))
                        using(var g=Graphics.FromImage(thumb)) {
                            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                            double scale=Math.Min(192d/picture.Width,192d/picture.Height);
                            int w=(int)Math.Max(1,Math.Round(picture.Width*scale)), h=(int)Math.Max(1,Math.Round(picture.Height*scale));
                            g.DrawImage(picture,(192-w)/2,(192-h)/2,w,h);
                            thumb.Save(temporary,ImageFormat.Png);
                        }
                        if(File.Exists(name)) File.Replace(temporary,name,null); else File.Move(temporary,name);
                        return true;
                    }
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(ArgumentException) {} catch(System.Runtime.InteropServices.ExternalException) {}
            finally { try { if(temporary!=null) File.Delete(temporary); } catch(IOException) {} catch(UnauthorizedAccessException) {} }
            return false;
        }
    }

    internal sealed class ControlDevicePreference {
        public string Name { get; set; }
        public string Kind { get; set; }
        public string Alias { get; set; }
        public bool Hidden { get; set; }
    }
}


