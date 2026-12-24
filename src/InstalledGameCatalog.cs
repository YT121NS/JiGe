using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace JiGe {
    // Inspects only metadata next to the foreground program. No drive scan,
    // logins, launcher IPC, or collection of user library contents.
    internal static class InstalledGameCatalog {
        sealed class SteamApp {
            internal string Id, Title, InstallDir;
        }
        sealed class SteamSnapshot {
            internal DateTime Expires;
            internal SteamApp[] Apps;
        }
        static readonly Dictionary<string,SteamSnapshot> steam=new Dictionary<string,SteamSnapshot>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> SteamNonGames=new HashSet<string>(new[]{"431960","3419430","228980","250820"});
        static readonly Regex vdf=new Regex("\"(?<key>appid|name|installdir|StateFlags)\"\\s+\"(?<value>[^\"\\r\\n]+)\"",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex wgDir=new Regex(@"\((?<id>[0-9]{5,10})\)$",RegexOptions.CultureInvariant);
        static readonly Regex wgId=new Regex(@"^\s*game_id\s*=\s*(?<id>[0-9]{5,10})\s*$",RegexOptions.Multiline|RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex helper=new Regex(@"(?:launcher|uninstall|crash|redist|bootstrap|wallpaper|bongocat|updater|setup|webhelper|patcher|benchmark|shippinghelper)|^(?:steam|wegame|start_protected_game|mod|cmd|explorer|chrome|msedge|firefox|obs64)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static string CanonicalName(string value) {
            if(String.IsNullOrEmpty(value))return "";
            var n=Regex.Replace(value,@"(?:[\s_-]*(?:win64[\s_-]*shipping|64bit|x64|win64|steam|client))+$","",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            return new string(n.Where(Char.IsLetterOrDigit).Select(Char.ToLowerInvariant).ToArray());
        }
        static bool MainName(string process,string title) {
            var key=CanonicalName(title);
            return key.Length>=4 && key==CanonicalName(process);
        }
        static string SmallFile(string path,int max) {
            try {
                var info=new FileInfo(path);
                return info.Exists && info.Length<=max?File.ReadAllText(path):"";
            } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {}
            return "";
        }
        static SteamApp DecodeSteam(string path) {
            var fields=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(Match match in vdf.Matches(SmallFile(path,128*1024))) {
                var key=match.Groups["key"].Value;
                if(!fields.ContainsKey(key)) fields[key]=match.Groups["value"].Value;
            }
            string id,title,dir,flags;int state;
            if(!fields.TryGetValue("appid",out id) || SteamNonGames.Contains(id) ||
                !String.Equals(Path.GetFileName(path),"appmanifest_"+id+".acf",StringComparison.OrdinalIgnoreCase) ||
                !fields.TryGetValue("name",out title) || !fields.TryGetValue("installdir",out dir) ||
                !fields.TryGetValue("StateFlags",out flags) || !Int32.TryParse(flags,NumberStyles.None,CultureInfo.InvariantCulture,out state) ||
                (state&4)==0 || dir.IndexOfAny(new[]{'/', '\\', ':'})>=0 || dir=="." || dir=="..")return null;
            return new SteamApp{Id=id,Title=title,InstallDir=dir};
        }
        static SteamApp[] SteamApps(string directory) {
            var now=DateTime.UtcNow;
            SteamSnapshot snapshot;
            if(steam.TryGetValue(directory,out snapshot) && snapshot.Expires>now)return snapshot.Apps;
            SteamApp[] apps=new SteamApp[0];
            try {
                apps=Directory.EnumerateFiles(directory,"appmanifest_*.acf",SearchOption.TopDirectoryOnly).Take(2048)
                    .Select(DecodeSteam).Where(a=>a!=null).ToArray();
            } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {}
            if(steam.Count>=16)steam.Clear();
            steam[directory]=new SteamSnapshot{Expires=now.AddSeconds(45),Apps=apps};
            return apps;
        }
        internal static bool IsNonGame(string process) {return String.IsNullOrEmpty(process)||helper.IsMatch(process);}
        internal static bool Matches(string process,string executable,string cls,bool fullScreen) {
            if(IsNonGame(process) || String.IsNullOrWhiteSpace(executable))return false;
            try {
                if(!String.Equals(Path.GetExtension(executable),".exe",StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(process,Path.GetFileNameWithoutExtension(executable),StringComparison.OrdinalIgnoreCase))return false;
                var dir=new FileInfo(executable).Directory;
                for(int depth=0;dir!=null && dir.Parent!=null && depth<12;depth++,dir=dir.Parent) {
                    var container=dir.Parent;
                    if(container.Name.Equals("common",StringComparison.OrdinalIgnoreCase) &&
                        container.Parent!=null && container.Parent.Name.Equals("steamapps",StringComparison.OrdinalIgnoreCase)) {
                        foreach(var app in SteamApps(container.Parent.FullName)) {
                            if(!String.Equals(app.InstallDir,dir.Name,StringComparison.OrdinalIgnoreCase))continue;
                            if(app.Id=="413150" && process.Equals("StardewModdingAPI",StringComparison.OrdinalIgnoreCase))return true;
                            if(MainName(process,app.Title)||MainName(process,app.InstallDir))
                                return fullScreen || GameModeDetector.EngineClass(cls);
                            return fullScreen && GameModeDetector.EngineClass(cls) &&
                                process.EndsWith("-Win64-Shipping",StringComparison.OrdinalIgnoreCase);
                        }
                        return false;
                    }
                    if(container.Name.Equals("rail_apps",StringComparison.OrdinalIgnoreCase) &&
                        container.Parent!=null && container.Parent.Name.Equals("WeGameApps",StringComparison.OrdinalIgnoreCase)) {
                        var m=wgDir.Match(dir.Name);
                        if(!m.Success)return false;
                        var id=m.Groups["id"].Value;
                        if(id=="2002052" && GameModeDetector.ProcessMatches(process,new[]{"PathOfExile","PathOfExile_x64"}))return true;
                        if(id=="2001918" && process.Equals("DeltaForceClient-Win64-Shipping",StringComparison.OrdinalIgnoreCase))return true;
                        var cfg=wgId.Match(SmallFile(Path.Combine(dir.FullName,"wegame.ini"),64*1024));
                        return cfg.Success && cfg.Groups["id"].Value==id && fullScreen && GameModeDetector.EngineClass(cls) &&
                            (MainName(process,dir.Name.Substring(0,m.Index)) ||
                             process.EndsWith("-Win64-Shipping",StringComparison.OrdinalIgnoreCase));
                    }
                }
            } catch(ArgumentException) {} catch(IOException) {} catch(UnauthorizedAccessException) {}
              catch(NotSupportedException) {} catch(System.Security.SecurityException) {}
            return false;
        }
    }
}

