using System;
using System.Diagnostics;
using System.IO;
namespace JiGe {
    // Candidate binaries use an explicit build flag. A future normal release
    // retains the original installed profile and updater behavior.
    internal static class ApplicationPaths {
        internal static bool Isolated {
            get {
#if JIGE_CANDIDATE_BUILD
                return true;
#else
                return false;
#endif
            }
        }
        internal static bool Smoke {get;set;}
        internal static string DataDirectory {
            get {return Isolated?Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Smoke?"test-profile-smoke":"test-profile"):
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JiGe");}
        }
        internal static void PreserveExistingWelcome() {
            if(!Isolated||Smoke)return;
            try {
                string existing=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JiGe","welcome-v1.txt");
                string current=Path.Combine(DataDirectory,"welcome-v1.txt");
                if(!File.Exists(current)&&File.Exists(existing)&&File.ReadAllText(existing).Trim()=="welcome=1"){
                    Directory.CreateDirectory(DataDirectory);File.Copy(existing,current,false);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
        }
        // Don't run both widget generations against the same real peripherals.
        internal static bool OtherWidgetRunning(){
            if(!Isolated)return false;
            string expected=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"几格桌面组件.exe"));
            var processes=Process.GetProcessesByName("几格桌面组件");
            try{foreach(var process in processes){
                try{if(!String.Equals(Path.GetFullPath(process.MainModule.FileName),expected,StringComparison.OrdinalIgnoreCase))return true;}
                catch(System.ComponentModel.Win32Exception){return true;}catch(InvalidOperationException){}
            }}finally{foreach(var process in processes)process.Dispose();}
            return false;
        }
        internal static void RecordSmoke(string component){
            if(!Isolated||!Smoke)return;
            Directory.CreateDirectory(DataDirectory);
            File.WriteAllText(Path.Combine(DataDirectory,component+"-startup.txt"),"version="+Program.Version+"\r\nprofile="+DataDirectory+"\r\nupdateConfigured="+new ReleaseUpdater().Configured+"\r\n");
        }
    }
}
