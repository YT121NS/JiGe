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
            SeedLocalDeviceProfiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JiGe"),DataDirectory);
        }
        // Isolated builds inherit only existing, local receiver approvals. Never bypass the
        // exact hardware fingerprint checks, import an approval from another PC, or overwrite
        // an approval already recorded in the independent profile.
        internal static void SeedLocalDeviceProfiles(string source,string destination) {
            foreach(var name in new[]{"rainy75-0102-auto.txt","rainy75.receiver","f1-1ea7.receiver"}) {
                try {
                    var file=new FileInfo(Path.Combine(source,name));
                    var target=Path.Combine(destination,name);
                    if(!file.Exists || file.Length>96 || File.Exists(target))continue;
                    string value=File.ReadAllText(file.FullName).Trim();
                    if(value.Length!=44 || Convert.FromBase64String(value).Length!=32)continue;
                    Directory.CreateDirectory(destination);
                    File.Copy(file.FullName,target,false);
                }catch(FormatException){}catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
            }
            // Historical wired measurement remains a cache; its existing parser validates
            // age, numeric range and timestamp, and the device route still requires identity.
            try {
                var sourceFile=new FileInfo(Path.Combine(source,"rainy75-last-wired.txt"));
                var target=Path.Combine(destination,"rainy75-last-wired.txt");
                if(File.Exists(Path.Combine(destination,"rainy75.receiver")) && sourceFile.Exists && sourceFile.Length<=128 && !File.Exists(target)){
                    Directory.CreateDirectory(destination);File.Copy(sourceFile.FullName,target,false);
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
