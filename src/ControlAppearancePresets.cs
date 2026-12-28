using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace JiGe {
    internal sealed class ControlAppearancePreset {
        internal readonly string Id, Name, Skin;
        internal readonly bool Official;
        internal readonly Dictionary<string,int> Values;
        internal ControlAppearancePreset(string id,string name,bool official,Dictionary<string,int> values,string skin="") {
            Skin=skin;
            Id=id; Name=name; Official=official; Values=new Dictionary<string,int>(values,StringComparer.Ordinal);
        }
        internal WidgetUiPreferences ApplyTo(WidgetUiPreferences current) {
            var applied=Values;int target;if(Values.TryGetValue("theme",out target)&&target!=13&&Values.ContainsKey("starIconStyle")){applied=new Dictionary<string,int>(Values);applied.Remove("starIconStyle");}
            var settings=WidgetUiPreferences.Decode(current.Encode()
                .Where(line=>!Values.ContainsKey("theme")||!line.StartsWith("localSkin=",StringComparison.Ordinal))
                .Where(line=>!applied.ContainsKey(line.Split('=')[0]))
                .Concat(applied.Select(pair=>pair.Key+"="+pair.Value.ToString(CultureInfo.InvariantCulture))));
            if(Skin.Length>0)settings.ResolveSkin(Skin,current.LocalSkin==null?current.WidgetTheme:current.LastBuiltin);
            int blur;if(Values.TryGetValue("blur",out blur))settings.BlurStrength=blur;
            if(settings.LocalSkin!=null&&Values.ContainsKey("accent"))settings.Accent=Values["accent"];
            return settings;
        }
    }

    // Only verified appearance fields. The preset format cannot carry device IDs,
    // paths, a startup action, machine geometry, or any hardware control.
    internal sealed class ControlAppearancePresets {
        const int MaxFileBytes=65536, MaxCustom=40;
        const string LibraryKind="jige-appearance-library", PresetKind="jige-appearance-preset";
        readonly string file;
        readonly List<ControlAppearancePreset> custom;
        internal readonly bool CanWrite;
        internal static string[] AppearanceKeys={
            "theme","scale","opacity","pageSize","motion","hoverDelay","percent","hover","chargeEffect","dense",
            "layout","accent","radius","blur","ringWidth","itemGap","iconStyle","starIconStyle","sort","warningColors",
            "edgeHide","dockStyle","dockCount","dockTrigger","dockDelay","dockApproach","frostTint"
        };
        static JavaScriptSerializer Json() {
            return new JavaScriptSerializer {MaxJsonLength=MaxFileBytes,RecursionLimit=8};
        }
        internal ControlAppearancePresets(string file=null) {
            this.file=file??Path.Combine(WidgetUiPreferences.DataDirectory,"appearance-presets-v1.json");
            custom=LoadLibrary(this.file);
            CanWrite=custom!=null;
            if(custom==null) custom=new List<ControlAppearancePreset>();
        }
        internal IEnumerable<ControlAppearancePreset> All() {
            for(int i=0;i<ThemeCatalog.Count;i++) {
                var defaults=new WidgetUiPreferences {WidgetTheme=i,Accent=ThemeCatalog.Accent(i)};
                yield return new ControlAppearancePreset("official-"+i,ThemeCatalog.Name(i),true,Capture(defaults));
            }
            foreach(var item in custom) yield return item;
        }
        internal static Dictionary<string,int> Capture(WidgetUiPreferences source) {
            var result=new Dictionary<string,int>(StringComparer.Ordinal);
            var fields=new HashSet<string>(AppearanceKeys,StringComparer.Ordinal);
            foreach(string line in source.Encode()) {
                var parts=line.Split('='); int value;
                if(parts.Length==2 && fields.Contains(parts[0]) && Int32.TryParse(parts[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out value))
                    result.Add(parts[0],value);
            }
            return result;
        }
        static Dictionary<string,int> ValidateStyle(object value,out bool valid) {
            valid=false;
            var input=value as Dictionary<string,object>;
            if(input==null || input.Keys.Any(k=>!AppearanceKeys.Contains(k))) return null;
            var added=new[]{"edgeHide","dockStyle","dockCount","dockTrigger","dockDelay","dockApproach"};
            var keys=new HashSet<string>(input.Keys,StringComparer.Ordinal);
            keys.Remove("frostTint");keys.Remove("starIconStyle");
            var previous=AppearanceKeys.Where(k=>k!="frostTint"&&k!="starIconStyle");
            bool legacy=keys.SetEquals(previous.Except(added));
            if(!legacy && !keys.SetEquals(previous))return null;
            var defaults=Capture(new WidgetUiPreferences());
            var result=new Dictionary<string,int>(StringComparer.Ordinal);
            foreach(string key in AppearanceKeys) {
                object raw;
                if(!input.TryGetValue(key,out raw) && (key=="frostTint"||key=="starIconStyle" || (legacy && added.Contains(key))))raw=defaults[key];
                if(!(raw is int))return null;
                result.Add(key,(int)raw);
            }
            if(result["layout"]==0)result["layout"]=2;
            if(result["pageSize"]>WidgetUiLayout.MaxPageDevices && result["pageSize"]<=12)result["pageSize"]=WidgetUiLayout.MaxPageDevices;
            var copy=WidgetUiPreferences.Decode(result.Select(pair=>pair.Key+"="+pair.Value.ToString(CultureInfo.InvariantCulture)));
            var normalized=Capture(copy);
            valid=result.All(pair=>normalized[pair.Key]==pair.Value);
            return valid?result:null;
        }
        static bool NameOk(string name) {
            return !String.IsNullOrWhiteSpace(name) && name.Length<=36 && name==name.Trim() &&
                !name.Any(ch=>Char.IsControl(ch) || Char.GetUnicodeCategory(ch)==UnicodeCategory.Format);
        }
        bool Taken(string name,string except=null) {
            return All().Any(p=>p.Id!=except && String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
        }
        static string StringAt(Dictionary<string,object> row,string key) {
            object value; return row.TryGetValue(key,out value)?value as string:null;
        }
        static bool MatchEnvelope(Dictionary<string,object> row,string kind,int count) {
            object schema;
            return row!=null && row.Count==count && row.TryGetValue("schema",out schema) && Object.Equals(schema,1) &&
                StringAt(row,"kind")==kind;
        }
        static Dictionary<string,object> ReadObject(string path) {
            try {
                using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                    if(stream.Length<=0 || stream.Length>MaxFileBytes) return null;
                    var data=new byte[MaxFileBytes+1];
                    int n=0, next;
                    while(n<data.Length && (next=stream.Read(data,n,data.Length-n))>0) n+=next;
                    if(n>MaxFileBytes) return null;
                    int start=n>=3 && data[0]==239&&data[1]==187&&data[2]==191?3:0;
                    return Json().DeserializeObject(new UTF8Encoding(false,true).GetString(data,start,n-start)) as Dictionary<string,object>;
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(ArgumentException) {} catch(InvalidOperationException) {}
            return null;
        }
        static List<ControlAppearancePreset> LoadLibrary(string path) {
            if(!File.Exists(path)) return new List<ControlAppearancePreset>();
            var data=ReadObject(path); object value;
            if(!MatchEnvelope(data,LibraryKind,3) || !data.TryGetValue("presets",out value)) return null;
            var rows=value as object[];
            if(rows==null || rows.Length>MaxCustom) return null;
            var result=new List<ControlAppearancePreset>();
            var ids=new HashSet<string>(StringComparer.Ordinal);
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(object row in rows) {
                var dict=row as Dictionary<string,object>;
                object style; bool valid;
                if(dict==null || !(dict.Count==3||dict.Count==4&&dict.ContainsKey("localSkin")) || !dict.TryGetValue("appearance",out style)) return null;
                string id=StringAt(dict,"id"), name=StringAt(dict,"name");
                if(id==null || !Regex.IsMatch(id,@"\A[a-f0-9]{32}\z") || !NameOk(name) ||
                    !ids.Add(id) || !names.Add(name)) return null;
                var values=ValidateStyle(style,out valid);
                if(!valid) return null;
                string skin=StringAt(dict,"localSkin")??"";
                if(skin.Length>0&&!LocalThemes.ValidToken(skin))return null;
                result.Add(new ControlAppearancePreset(id,name,false,values,skin));
            }
            return result;
        }
        bool Commit(List<ControlAppearancePreset> next) {
            if(!CanWrite || next.Count>MaxCustom) return false;
            var payload=new { schema=1,kind=LibraryKind,presets=next.Select(p=>new {id=p.Id,name=p.Name,appearance=p.Values,localSkin=p.Skin}).ToArray() };
            if(!WidgetUiPreferences.Write(file, Json().Serialize(payload))) return false;
            custom.Clear(); custom.AddRange(next); return true;
        }
        internal ControlAppearancePreset Add(string name,WidgetUiPreferences current) {
            return AddStyle(name,Capture(current),current.SkinToken);
        }
        ControlAppearancePreset AddStyle(string name,Dictionary<string,int> values,string skin) {
            if(!NameOk(name) || Taken(name)) return null;
            var item=new ControlAppearancePreset(Guid.NewGuid().ToString("N"),name,false,values,skin);
            return Commit(custom.Concat(new[]{item}).ToList())?item:null;
        }
        internal ControlAppearancePreset Duplicate(ControlAppearancePreset item,string name) { return AddStyle(name,item.Values,item.Skin); }
        internal bool Rename(ControlAppearancePreset item,string name) {
            return !item.Official && NameOk(name) && !Taken(name,item.Id) && Change(item,name,item.Values,item.Skin);
        }
        internal bool Update(ControlAppearancePreset item,WidgetUiPreferences current) {
            return !item.Official && Change(item,item.Name,Capture(current),current.SkinToken);
        }
        bool Change(ControlAppearancePreset item,string name,Dictionary<string,int> values,string skin) {
            if(!custom.Any(p=>p.Id==item.Id)) return false;
            return Commit(custom.Select(p=>p.Id==item.Id?new ControlAppearancePreset(p.Id,name,false,values,skin):p).ToList());
        }
        internal bool Delete(ControlAppearancePreset item) {
            return !item.Official && custom.Any(p=>p.Id==item.Id) && Commit(custom.Where(p=>p.Id!=item.Id).ToList());
        }
        internal bool Export(ControlAppearancePreset item,string path) {
            var payload=new {schema=1,kind=PresetKind,name=item.Name,appearance=item.Values,localSkin=item.Skin};
            return WidgetUiPreferences.Write(path,Json().Serialize(payload));
        }
        internal bool ReadImport(string path,out string name,out WidgetUiPreferences style) {
            name=null; style=null;
            var data=ReadObject(path); object value;
            if(!(MatchEnvelope(data,PresetKind,4)||MatchEnvelope(data,PresetKind,5)&&data.ContainsKey("localSkin")) || !data.TryGetValue("appearance",out value)) return false;
            name=StringAt(data,"name"); bool valid;
            var fields=ValidateStyle(value,out valid);
            if(!NameOk(name) || !valid) return false;
            string skin=StringAt(data,"localSkin")??"";
            if(skin.Length>0&&!LocalThemes.ValidToken(skin))return false;
            style=WidgetUiPreferences.Decode(fields.Select(f=>f.Key+"="+f.Value.ToString(CultureInfo.InvariantCulture)).Concat(skin.Length>0?new[]{"localSkin="+skin,"lastBuiltin=0"}:new string[0]));

            if(style.LocalSkin!=null)style.Accent=fields["accent"];
            return true;
        }
        internal string FreeName(string name) {
            if(!NameOk(name)) name="新外观预设";
            if(!Taken(name)) return name;
            string shortName=name.Length>28?name.Substring(0,28):name;
            for(int i=2;i<=MaxCustom+10;i++){string v=shortName+" "+i;if(!Taken(v))return v;}
            return "外观预设 "+Guid.NewGuid().ToString("N").Substring(0,8);
        }
    }
}




