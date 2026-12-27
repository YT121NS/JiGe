using System;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
namespace JiGe {
 internal static class HandoffRegression {
  static void Assert(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);}
  sealed class Reporter:IProgress<string>{public void Report(string v){Console.WriteLine(v);}}
  static bool Same(string x,string y){return String.Equals(Path.GetFullPath(x).TrimEnd('\\'),Path.GetFullPath(y).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);}
  static string Digest(string path){using(var f=File.OpenRead(path))using(var sha=SHA256.Create()){return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}}
  static int Main(string[] a){try{
   if(a.Length==3&&a[0]=="--finish-update-silent"){
    var p=a[1];var t=a[2];var expected=Environment.GetEnvironmentVariable("JIGE_QA_TARGET");
    Assert(Same(t,expected)&&t.EndsWith("\\"),"actual child receives full directory with trailing backslash");
    Assert(ReleaseUpdateLauncher.ValidateHandoff(p,t,x=>Same(x,expected)),"actual helper package directory and isolated fixture registration");
    Assert(!ReleaseUpdateLauncher.ValidateHandoff(p,t,x=>false),"unregistered target rejected");
    Assert(!ReleaseUpdateLauncher.ValidateHandoff(Path.Combine(expected,"bogus.exe"),t,x=>true),"package outside updater temp directory rejected");
    Assert(!ReleaseUpdateLauncher.ValidateHandoff(p,"bad\"path",x=>true),"malformed target rejected");
    var release=new UpdateRelease{Size=new FileInfo(p).Length,Digest=Environment.GetEnvironmentVariable("JIGE_QA_DIGEST"),Version=new Version("1.0.6")};
    ReleaseUpdater.Verify(release,p);Assert(true,"fixture package SHA-256 verified");
    var marker=Path.Combine(t,"qa-user-marker.txt");Assert(File.Exists(marker),"old install user marker exists");
    string backup=Path.Combine(Path.GetDirectoryName(p),"previous-app");
    bool ok=SilentUpdateEngine.WithBackup(t,backup,()=>{ReleaseUpdater.Verify(release,p);return SilentUpdateEngine.RunInstaller(p,t,Path.Combine(Path.GetDirectoryName(p),"update-install.log"));},()=>SilentUpdateEngine.CheckHealth(t,release.Version),new Reporter());
    Assert(ok,"actual silent installer and actual new binary healthcheck");
    Assert(SilentUpdateEngine.CheckHealth(t,new Version("1.0.6")),"both installed component versions and healthcheck");
    Assert(File.ReadAllText(marker)=="original-user-data","user marker preserved");
    Assert(SilentUpdateEngine.VersionMatches(backup,new Version("1.0.5")),"backup retains previous binaries");
    var panel=Path.Combine(t,"几格电量探测.exe");var oldHash=Digest(panel);
    var bad=Path.Combine(Path.GetDirectoryName(p),"rollback-backup");
    Assert(!SilentUpdateEngine.WithBackup(t,bad,()=>{File.WriteAllText(panel,"broken fixture");return true;},()=>false,new Reporter()),"simulated post-install health failure rolls back");
    Assert(Digest(panel)==oldHash&&SilentUpdateEngine.CheckHealth(t,new Version("1.0.6")),"rollback bytes restored and executable health verified");
    var tampered=new UpdateRelease{Size=release.Size,Digest=new string('0',64)};bool rejected=false;try{ReleaseUpdater.Verify(tampered,p);}catch(InvalidDataException){rejected=true;}
    Assert(rejected,"wrong SHA-256 rejected");
    return 0;
   }
   string target=a[0],package=a[1],helper=a[2];var info=ReleaseUpdateLauncher.BuildSilentStartInfo(helper,package,target+"\\");info.RedirectStandardOutput=true;info.RedirectStandardError=true;info.CreateNoWindow=true;info.EnvironmentVariables["JIGE_QA_TARGET"]=target;info.EnvironmentVariables["JIGE_QA_DIGEST"]=Digest(package);
   using(var process=Process.Start(info)){Console.WriteLine(process.StandardOutput.ReadToEnd());Console.WriteLine(process.StandardError.ReadToEnd());process.WaitForExit();return process.ExitCode;}
  }catch(Exception e){Console.WriteLine(e);return 1;}}
 }
}