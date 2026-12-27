using System;
using System.IO;
using System.Diagnostics;
namespace JiGe {
 internal static class QuoteRegression {
  static int tests;
  static void Assert(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);tests++;Console.WriteLine("PASS "+label);}
  static int Main(string[] a){if(a.Length>0&&a[0]=="--child"){
   if(a.Length!=3)return 2;
   Console.WriteLine(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(a[1])));
   Console.WriteLine(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(a[2])));return 0;
  }
  try{
   string root=AppDomain.CurrentDomain.BaseDirectory;
   foreach(string dir in new[]{root,root.TrimEnd('\\'),root+"\\",@"D:\",@"D:\几格\更新测试\"}){
    string package=Path.Combine(root,"JiGe-1.0.5-Setup-x64.exe");
    var si=new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,"--child "+SilentUpdateEngine.Quote(package)+" "+SilentUpdateEngine.Quote(dir)){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true};
    using(var p=Process.Start(si)){var lines=p.StandardOutput.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);p.WaitForExit();Assert(p.ExitCode==0&&lines.Length==2&&System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(lines[0]))==package&&System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(lines[1]))==dir,"roundtrip "+dir);Assert(Path.GetFullPath(dir).Length>0,"valid full path");}
   }
   bool invalid=false;try{SilentUpdateEngine.Quote("bad\"dir");}catch(InvalidDataException){invalid=true;}Assert(invalid,"reject embedded quote");
   return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
 }
}

