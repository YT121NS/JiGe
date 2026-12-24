using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace JiGe {
    internal static class GameModeDetector {
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { internal int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Rect rect);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder name,int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window,int attr,out Rect box,int size);
        internal static bool WindowOverlaps(IntPtr hwnd,Rectangle target) {
            Rect frame;
            return hwnd!=IntPtr.Zero && IsWindowVisible(hwnd) && !IsIconic(hwnd) &&
                GetWindowRect(hwnd,out frame) &&
                Rectangle.FromLTRB(frame.Left,frame.Top,frame.Right,frame.Bottom).IntersectsWith(target);
        }
        internal static bool WindowFullyCovers(IntPtr hwnd,Rectangle target) {
            Rect frame;return hwnd!=IntPtr.Zero && IsWindowVisible(hwnd) && !IsIconic(hwnd) && GetWindowRect(hwnd,out frame) && Rectangle.FromLTRB(frame.Left,frame.Top,frame.Right,frame.Bottom).Contains(target);
        }
        internal static bool Covers(Rectangle frame, Rectangle screen) {
            return frame.Width>0 && frame.Height>0 && screen.Width>0 && screen.Height>0
                && Math.Abs(frame.Left-screen.Left)<=3 && Math.Abs(frame.Top-screen.Top)<=3
                && Math.Abs(frame.Right-screen.Right)<=3 && Math.Abs(frame.Bottom-screen.Bottom)<=3;
        }
        internal static string[] ParseGameProcesses(string input) {
            if(String.IsNullOrWhiteSpace(input) || input.Length>8192) return new string[0];
            return input.Split(new[]{'\r','\n',',',';'},StringSplitOptions.RemoveEmptyEntries)
                .Select(NormalizeProcess).Where(n=>n!=null).Distinct(StringComparer.OrdinalIgnoreCase).Take(32).ToArray();
        }
        static string NormalizeProcess(string value) {
            if(String.IsNullOrWhiteSpace(value)) return null;
            string n=value.Trim();
            if(n.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) n=n.Substring(0,n.Length-4).TrimEnd();
            if(n.Length<1 || n.Length>96 || !Char.IsLetterOrDigit(n[0]) ||
                n.Any(c=>!Char.IsLetterOrDigit(c) && c!=' ' && c!='_' && c!='-' && c!='.')) return null;
            return n;
        }
        internal static bool ProcessMatches(string process,IEnumerable<string> list) {
            string normalized=NormalizeProcess(process);
            return normalized!=null && list!=null &&
                list.Any(s=>String.Equals(normalized,NormalizeProcess(s),StringComparison.OrdinalIgnoreCase));
        }
        // Exact game executable names; deliberately omit browsers, players and launchers.
        static readonly string[] KnownGames={
            "cs2","dota2","hl2","left4dead2","FortniteClient-Win64-Shipping","VALORANT-Win64-Shipping",
            "League of Legends","Overwatch","Overwatch2","r5apex","RainbowSix","RainbowSix_Vulkan","TslGame",
            "GTA5","GTA5_Enhanced","RDR2","Cyberpunk2077","eldenring","MonsterHunterWilds",
            "DeltaForceClient-Win64-Shipping","Stardew Valley","Minecraft.Windows",
            "PathOfExile","PathOfExile_x64","PathOfExileSteam","PathOfExile_x64Steam","PathOfExile2","PathOfExile2Steam","NBA2K27"
        };
        internal static bool EngineClass(string cls) {
            return cls=="UnrealWindow" || cls=="UnityWndClass" || cls=="SDL_app";
        }
        internal static bool IsRecognized(string process,string imagePath,string cls,bool coversMonitor,
                IEnumerable<string> manuallyIncluded,bool auto) {
            if(ProcessMatches(process,manuallyIncluded))return true;
            if(!auto || InstalledGameCatalog.IsNonGame(process))return false;
            if(ProcessMatches(process,KnownGames))return true;
            return InstalledGameCatalog.Matches(process,imagePath,cls,coversMonitor);
        }
        internal static string[] BrowseGameProcesses(string[] current,IEnumerable<string> files) {
            var next=new List<string>(current??new string[0]);
            foreach(var file in files) {
                if(next.Count>=32)break;
                if(!String.Equals(Path.GetExtension(file),".exe",StringComparison.OrdinalIgnoreCase))continue;
                var name=NormalizeProcess(Path.GetFileName(file));
                if(name!=null&&!ProcessMatches(name,next))next.Add(name);
            }
            return next.ToArray();
        }
        [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr OpenProcess(uint rights,bool inherit,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool QueryFullProcessImageName(IntPtr handle,int flags,StringBuilder path,ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        static uint lastImagePid;
        static string lastImagePath;
        static DateTime lastImageExpires;
        static string ImagePath(uint pid) {
            var now=DateTime.UtcNow;
            if(lastImagePid==pid && now<lastImageExpires)return lastImagePath;
            lastImagePid=pid;lastImageExpires=now.AddSeconds(2);lastImagePath=null;
            // Ask the OS for the executable path only, with limited query rights.
            var h=OpenProcess(0x1000,false,pid);
            if(h==IntPtr.Zero)return null;
            try {
                var b=new StringBuilder(2048);int n=b.Capacity;
                if(QueryFullProcessImageName(h,0,b,ref n))lastImagePath=b.ToString();
            } finally { CloseHandle(h); }
            return lastImagePath;
        }
        internal static bool IsGameForeground(IntPtr ownWindow,IEnumerable<string> includedProcesses,bool detectKnownGames=true) {
            var h=GetForegroundWindow();
            if(h==IntPtr.Zero || h==ownWindow || h==GetDesktopWindow() || h==GetShellWindow() ||
                !IsWindowVisible(h) || IsIconic(h)) return false;
            var buffer=new StringBuilder(80);
            GetClassName(h,buffer,buffer.Capacity);
            string cls=buffer.ToString();
            if(cls=="Progman" || cls=="WorkerW" || cls=="Shell_TrayWnd" || cls=="Shell_SecondaryTrayWnd") return false;
            uint pid; GetWindowThreadProcessId(h,out pid);
            using(var me=Process.GetCurrentProcess()) if(pid==me.Id) return false;
            if(pid==0 || pid>Int32.MaxValue)return false;
            string imagePath=null,process;
            try {
                using(var p=Process.GetProcessById((int)pid)) {
                    process=p.ProcessName;
                    if(IsRecognized(process,null,cls,false,includedProcesses,detectKnownGames))return true;
                    if(!detectKnownGames || InstalledGameCatalog.IsNonGame(process))return false;
                }
            } catch(ArgumentException) {return false;}
              catch(InvalidOperationException) {return false;}
              catch(System.ComponentModel.Win32Exception) {return false;}
            imagePath=ImagePath(pid);
            if(String.IsNullOrEmpty(imagePath))return false;
            Rect visible;
            bool got=false;
            try { got=DwmGetWindowAttribute(h,9,out visible,Marshal.SizeOf(typeof(Rect)))==0; }
            catch(DllNotFoundException) { visible=new Rect(); }
            catch(EntryPointNotFoundException) { visible=new Rect(); }
            if(!got && !GetWindowRect(h,out visible)) return false;
            var frame=Rectangle.FromLTRB(visible.Left,visible.Top,visible.Right,visible.Bottom);
            return IsRecognized(process,imagePath,cls,Covers(frame,Screen.FromHandle(h).Bounds),includedProcesses,detectKnownGames);
        }
    }
}

