using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace JiGe {
    internal sealed class WidgetUiPreferences {
        internal static readonly string DataDirectory=ApplicationPaths.DataDirectory;
        internal static readonly string FilePath=Path.Combine(DataDirectory,"widget-ui.ini");
        internal const int ClearGlassTheme=5, ThemeCount=ThemeCatalog.Count, MaxTheme=ThemeCatalog.MaxTheme;
        internal LocalTheme LocalSkin;
        internal int LayoutTheme {get{return LocalSkin!=null&&LocalSkin.IsGarden?14:WidgetTheme;}}
        internal string ThemeWarning="";
        internal int LastBuiltin;
        internal int DefaultAccent {get{return LocalSkin==null?ThemeCatalog.Accent(WidgetTheme):LocalSkin.Accent;}}
        internal string SkinToken {get{return LocalSkin==null?"":LocalSkin.Token;}}
        internal string SkinKey {get{return LocalSkin!=null?LocalSkin.Id:WidgetTheme==13?"star":"builtin-"+WidgetTheme;}}
        internal string SkinName {get{return LocalSkin==null?ThemeCatalog.Name(WidgetTheme):LocalSkin.Name;}}
        internal void UseNative(int id){
            WidgetTheme=ThemeCatalog.Normalize(id);LastBuiltin=WidgetTheme;LocalSkin=null;ThemeWarning="";
            Accent=ThemeCatalog.Accent(WidgetTheme);
        }
        internal void UseLocal(LocalTheme d){
            if(LocalSkin==null)LastBuiltin=WidgetTheme;
            LocalSkin=d;WidgetTheme=0;ThemeWarning="";Accent=d.Accent;
        }
        internal void ResolveSkin(string token,int fallback){
            if(String.IsNullOrEmpty(token))return;
            string why="主题编号无效"; LocalTheme skin=null;
            if(LocalThemes.ValidToken(token)){
                var pair=token.Split('@');skin=LocalThemes.Read(pair[0],pair[1],out why);
            }
            if(skin!=null){UseLocal(skin);LastBuiltin=ThemeCatalog.Normalize(fallback);}
            else{UseNative(fallback);ThemeWarning=why+"，已回退到「"+SkinName+"」。";}
        }
        internal int WidgetTheme=0, Scale=WidgetSettings.DefaultScale, Opacity=WidgetSettings.DefaultOpacity, PageSize=4, Motion=2, HoverDelay=300;
        internal bool ShowPercent=true, HoverEnabled=true, ChargeEffect=true, Dense=false, AlwaysOnTop=false, AutoHideGame=true;
        internal int Monitor=0, Layout=2, Anchor=0;
        internal int Accent=0x80FFCA, FrostTint=-1;
        internal int CornerRadius=34, RingWidth=4, ItemGap=8, IconStyle=0, SortMode=0;
        // Store only explicit values. Unset themes use their own default; the
        // stock renderer and the dedicated Mini remain entirely unchanged.
        internal static int DefaultBlur(int theme){return theme==3||theme==ClearGlassTheme?65:0;}
        readonly int[] blurOverrides=Enumerable.Repeat(-1,ThemeCount+1).ToArray();
        int BlurSlot {get{return LocalSkin==null?ThemeCatalog.Normalize(WidgetTheme):ThemeCount;}}
        internal int BlurStrength {
            get{int slot=BlurSlot;return blurOverrides[slot]>=0?blurOverrides[slot]:DefaultBlur(slot);}
            set{blurOverrides[BlurSlot]=Math.Max(0,Math.Min(100,value));}
        }
        internal void ResetBlurOverrides(){for(int i=0;i<blurOverrides.Length;i++)blurOverrides[i]=-1;}
        internal void CopyBlurOverridesFrom(WidgetUiPreferences from){Array.Copy(from.blurOverrides,blurOverrides,blurOverrides.Length);}
        static string BlurKey(int i){return i==ThemeCount?"blurLocal":"blurTheme"+i;}
        void LoadBlurOverrides(Dictionary<string,int> p){
            if(Parse(p,"blurProfile",0,0,1)==1){
                for(int i=0;i<blurOverrides.Length;i++)blurOverrides[i]=Parse(p,BlurKey(i),-1,0,100);
            }else{
                // Old files save a single value, even zero. Preserve the active
                // theme value as an explicit override; never infer user intent.
                int n=Parse(p,"blur",-1,0,100);if(n>=0)BlurStrength=n;
            }
        }
        IEnumerable<string> EncodeBlurOverrides(){
            yield return "blurProfile=1";
            for(int i=0;i<blurOverrides.Length;i++)if(blurOverrides[i]>=0)yield return BlurKey(i)+"="+blurOverrides[i];
        }
        internal bool UseWarningColors=true;
        // Existing Star users retain the original pixel outline unless explicitly changed.
        internal int StarIconStyle=-1;
        internal int EffectiveStarIconStyle {get{return StarIconStyle<0?2:StarIconStyle;}}
        internal bool RestoreOnExit=false, WindowClickThrough=false;
        internal bool SnapEnabled=true,EdgeAutoHide=true;
        internal int DockStyle=1,DockCount=3,DockTrigger=0,DockDelay=300,DockApproach=100;
        // -1 means this theme follows the shared common setting. Only 4/5
        // are per-theme overrides, never independent copies of common styles.
        internal int BlackGoldDockStyle=-1,CasinoDockStyle=-1,StarDockStyle=-1,GardenDockStyle=6;
        internal static bool HasSpecialDockStyles(int theme) {return theme==10 || theme==12 || theme==13;}
        internal int DockStyleForTheme(int theme) {
            int specific=theme==10?BlackGoldDockStyle:theme==12?CasinoDockStyle:theme==13?StarDockStyle:-1;
            return specific==4||specific==5?specific:DockStyle;
        }
        internal int EffectiveDockStyle {get{return LayoutTheme==14?GardenDockStyle:DockStyleForTheme(WidgetTheme);}}
        internal void SetEffectiveDockStyle(int style) {
            if(LayoutTheme==14){if(style>=6&&style<=8)GardenDockStyle=style;return;}
            if(style<0||style>(HasSpecialDockStyles(WidgetTheme)?5:3))return;
            if(style<=3){DockStyle=style;if(WidgetTheme==10)BlackGoldDockStyle=-1;else if(WidgetTheme==12)CasinoDockStyle=-1;else if(WidgetTheme==13)StarDockStyle=-1;}
            else if(WidgetTheme==10)BlackGoldDockStyle=style;else if(WidgetTheme==12)CasinoDockStyle=style;else if(WidgetTheme==13)StarDockStyle=style;
        }
        internal void ResetEffectiveDockStyle() {SetEffectiveDockStyle(LayoutTheme==14?6:1);}
        internal void ResetAllDockStyles() {GardenDockStyle=6;DockStyle=1;BlackGoldDockStyle=CasinoDockStyle=StarDockStyle=-1;}
        internal string[] DockPins=new string[3];
        internal string DockFocus="";
        static string DockKey(string key) {
            return key!=null && System.Text.RegularExpressions.Regex.IsMatch(key,@"\A[a-f0-9]{64}\z")?key:"";
        }
        static int Parse(Dictionary<string,int> p,string name,int fallback,int min,int max) {
            int n; return p.TryGetValue(name,out n) && n>=min && n<=max?n:fallback;
        }
        internal static DateTime Updated() {
            try { return File.GetLastWriteTimeUtc(FilePath); }
            catch(IOException) { return DateTime.MinValue; } catch(UnauthorizedAccessException) { return DateTime.MinValue; }
        }
        internal static WidgetUiPreferences Load() { return LoadWithFallback(FilePath,WidgetSettings.Load); }
        static WidgetUiPreferences LoadWithFallback(string path,Func<WidgetSettings> legacy) {
            try { return Decode(File.ReadAllLines(path)); }
            catch(FileNotFoundException) {return InitialFromLegacy(legacy());}
            catch(DirectoryNotFoundException) {return InitialFromLegacy(legacy());}
            catch(IOException) {return new WidgetUiPreferences();}
            catch(UnauthorizedAccessException) {return new WidgetUiPreferences();}
        }
        internal static WidgetUiPreferences InitialFromLegacy(WidgetSettings legacy) {
            return new WidgetUiPreferences{Scale=legacy.Scale,Opacity=legacy.Opacity};
        }
        internal static WidgetUiPreferences Load(string path) {
            try { return Decode(File.ReadAllLines(path)); }
            catch(IOException) { return new WidgetUiPreferences(); } catch(UnauthorizedAccessException) { return new WidgetUiPreferences(); }
        }
        // Explicit path overload for isolated migration/first-use tests.
        internal static WidgetUiPreferences LoadInitial(string path,string legacyPath,int width,int height) {
            return LoadWithFallback(path,()=>WidgetSettings.Load(legacyPath,WidgetSettings.DefaultScaleForPixels(width,height)));
        }
        internal static WidgetUiPreferences Decode(IEnumerable<string> lines) {
            var p=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            var local=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string line in lines) {
                var kv=line.Split('='); int n;
                if(kv.Length==2 && (kv[0]=="localSkin" || kv[0]=="dockFocus" || kv[0]=="dockPins")) local[kv[0]]=kv[1];
                if(kv.Length==2 && int.TryParse(kv[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out n))
                    p[kv[0]]=n;
            }
            var s=new WidgetUiPreferences();
            s.WidgetTheme=Parse(p,"theme",0,0,MaxTheme); s.Scale=Parse(p,"scale",WidgetSettings.DefaultScale,50,200);
            s.Opacity=Parse(p,"opacity",100,45,100);
            s.PageSize=Math.Min(WidgetUiLayout.MaxPageDevices,Parse(p,"pageSize",4,1,12));
            s.Motion=Parse(p,"motion",2,0,3); s.HoverDelay=Parse(p,"hoverDelay",300,150,1500);
            s.ShowPercent=Parse(p,"percent",1,0,1)==1; s.HoverEnabled=Parse(p,"hover",1,0,1)==1;
            s.ChargeEffect=Parse(p,"chargeEffect",1,0,1)==1; s.Dense=Parse(p,"dense",0,0,1)==1;
            s.AlwaysOnTop=Parse(p,"topmost",0,0,1)==1; s.AutoHideGame=Parse(p,"hideGame",1,0,1)==1;
            s.Monitor=Parse(p,"monitor",0,0,32); s.Layout=Parse(p,"layout",2,0,3); if(s.Layout==0)s.Layout=2; s.Anchor=Parse(p,"anchor",0,0,3);
            s.FrostTint=Parse(p,"frostTint",-1,-1,0xFFFFFF);
            s.Accent=Parse(p,"accent",0x80FFCA,0,0xFFFFFF);
            s.CornerRadius=Parse(p,"radius",34,4,44);
            s.RingWidth=Parse(p,"ringWidth",4,1,8); s.ItemGap=Parse(p,"itemGap",8,0,24);
            s.IconStyle=Parse(p,"iconStyle",0,0,2);s.StarIconStyle=Parse(p,"starIconStyle",-1,-1,2); s.SortMode=Parse(p,"sort",0,0,2);
            s.UseWarningColors=Parse(p,"warningColors",1,0,1)==1;
            s.RestoreOnExit=Parse(p,"restoreOnExit",0,0,1)==1;
            s.WindowClickThrough=Parse(p,"clickThrough",0,0,1)==1;
            s.SnapEnabled=Parse(p,"snap",1,0,1)==1;s.EdgeAutoHide=Parse(p,"edgeHide",1,0,1)==1;
            s.DockStyle=Parse(p,"dockStyle",1,0,3);
            int oldGold=Parse(p,"blackGoldDockStyle",-1,-1,5),oldCasino=Parse(p,"casinoDockStyle",-1,-1,5);
            s.BlackGoldDockStyle=oldGold>=4?oldGold:-1;s.CasinoDockStyle=oldCasino>=4?oldCasino:-1;s.StarDockStyle=Parse(p,"starDockStyle",-1,-1,5);s.GardenDockStyle=Parse(p,"gardenDockStyle",6,6,8);
            // Migrate legacy common-style fields without discarding the active
            // theme's visible selection. Inactive common fields cease overriding.
            if(Parse(p,"format",1,1,2)==1){int visible=s.WidgetTheme==10?oldGold:s.WidgetTheme==12?oldCasino:-1;if(visible>=0&&visible<=3)s.DockStyle=visible;}
            s.DockCount=Parse(p,"dockCount",3,1,3);
            s.DockTrigger=Parse(p,"dockTrigger",0,0,1);s.DockDelay=Parse(p,"dockDelay",300,0,3000)/50*50;
            s.DockApproach=Parse(p,"dockApproach",100,0,500)/50*50;
            string raw;
            if(local.TryGetValue("dockFocus",out raw))s.DockFocus=DockKey(raw);
            if(local.TryGetValue("dockPins",out raw)) {
                var ids=raw.Split(',');
                for(int i=0;i<3&&i<ids.Length;i++)s.DockPins[i]=DockKey(ids[i]);
            }
            s.LastBuiltin=s.WidgetTheme;
            if(local.TryGetValue("localSkin",out raw))s.ResolveSkin(raw,Parse(p,"lastBuiltin",0,0,MaxTheme));
            if(s.LocalSkin!=null&&Parse(p,"customRing",0,0,1)==1)s.Accent=Parse(p,"accent",s.LocalSkin.Accent,0,0xffffff);
            s.LoadBlurOverrides(p);
            return s;
        }
        internal string[] Encode() {
            return new[]{"format=2","theme="+WidgetTheme,"scale="+Scale,"opacity="+Opacity,"pageSize="+PageSize,"motion="+Motion,
                "hoverDelay="+HoverDelay,"percent="+(ShowPercent?1:0),"hover="+(HoverEnabled?1:0),
                "chargeEffect="+(ChargeEffect?1:0),"dense="+(Dense?1:0),"topmost="+(AlwaysOnTop?1:0),
                "hideGame="+(AutoHideGame?1:0),"monitor="+Monitor,"layout="+Layout,"anchor="+Anchor,"accent="+Accent,"frostTint="+FrostTint,
                "restoreOnExit="+(RestoreOnExit?1:0),"clickThrough="+(WindowClickThrough?1:0),"snap="+(SnapEnabled?1:0),"edgeHide="+(EdgeAutoHide?1:0),
                "radius="+CornerRadius,"blur="+BlurStrength,"ringWidth="+RingWidth,"itemGap="+ItemGap,
                "iconStyle="+IconStyle,"starIconStyle="+StarIconStyle,"sort="+SortMode,"warningColors="+(UseWarningColors?1:0),
                "dockStyle="+DockStyle,"blackGoldDockStyle="+BlackGoldDockStyle,"casinoDockStyle="+CasinoDockStyle,"starDockStyle="+StarDockStyle,"gardenDockStyle="+GardenDockStyle,"dockCount="+DockCount,"dockTrigger="+DockTrigger,"dockDelay="+DockDelay,
                "dockApproach="+DockApproach,"dockPins="+String.Join(",",DockPins),"dockFocus="+DockFocus,"customRing="+(LocalSkin!=null&&Accent!=DefaultAccent?1:0),"localSkin="+SkinToken,"lastBuiltin="+(LocalSkin==null?WidgetTheme:LastBuiltin )}.Concat(EncodeBlurOverrides()).ToArray();
        }
        internal static event Action Changed;
        internal bool Save() {
            if(!Save(FilePath)) return false;
            var handler=Changed;
            if(handler!=null) handler();
            return true;
        }
        internal bool Save(string path) { return Write(path,String.Join("\r\n",Encode())); }
        internal static bool Write(string path,string body) {
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temp,body,new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
                return true;
            } catch(IOException) { return false; } catch(UnauthorizedAccessException) { return false; }
            finally {
                try { if(File.Exists(temp)) File.Delete(temp); } catch(IOException) { } catch(UnauthorizedAccessException) { }
            }
        }
    }

    internal sealed class WidgetUiDevice {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        public string Level { get; set; }
        public string Charge { get; set; }
        public string Transport { get; set; }
        public string Source { get; set; }
        public bool Stale { get; set; }
        public bool Charging { get; set; }
        public DateTime MeasuredUtc { get; set; }
    }

    internal static class WidgetUiSnapshot {
        static readonly string FilePath=Path.Combine(WidgetUiPreferences.DataDirectory,"ui-snapshot.json");
        internal static List<WidgetUiDevice> Read() {
            try {
                var info=new FileInfo(FilePath);
                if (!info.Exists || info.Length>262144 || DateTime.UtcNow-info.LastWriteTimeUtc>TimeSpan.FromSeconds(95))
                    return new List<WidgetUiDevice>();
                return new JavaScriptSerializer().Deserialize<List<WidgetUiDevice>>(File.ReadAllText(FilePath))??new List<WidgetUiDevice>();
            } catch(IOException) { } catch(UnauthorizedAccessException) { } catch(ArgumentException) { } catch(InvalidOperationException) { }
            return new List<WidgetUiDevice>();
        }
        internal static void Write(IEnumerable<WidgetUiDevice> devices) {
            WidgetUiPreferences.Write(FilePath,new JavaScriptSerializer().Serialize(devices.ToArray()));
        }
    }
}



