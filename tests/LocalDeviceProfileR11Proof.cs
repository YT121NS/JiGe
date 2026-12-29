using System;using System.IO;using System.Linq;using System.Text;
namespace JiGe { internal static class LocalDeviceProfileR11Proof {
 static int n;static void Check(bool ok,string text){if(!ok)throw new Exception(text);Console.WriteLine("PASS "+text);n++;}
 static void Main(string[] args){string root=args[0];var s=Path.Combine(root,"source");var d=Path.Combine(root,"destination");Directory.CreateDirectory(s);Directory.CreateDirectory(d);
 var a=Convert.ToBase64String(new byte[32]);var b=Convert.ToBase64String(Enumerable.Repeat((byte)1,32).ToArray());
 File.WriteAllText(Path.Combine(s,"rainy75-0102-auto.txt"),a);File.WriteAllText(Path.Combine(s,"rainy75.receiver"),a);File.WriteAllText(Path.Combine(s,"f1-1ea7.receiver"),b);File.WriteAllText(Path.Combine(s,"rainy75-last-wired.txt"),"80%\n2026-12-21T00:00:00.0000000Z");File.WriteAllText(Path.Combine(s,"widget-ui.ini"),"edgeHide=0");
 ApplicationPaths.SeedLocalDeviceProfiles(s,d);
 foreach(var name in new[]{"rainy75-0102-auto.txt","rainy75.receiver","f1-1ea7.receiver","rainy75-last-wired.txt"})Check(File.ReadAllText(Path.Combine(s,name))==File.ReadAllText(Path.Combine(d,name)),"copy "+name);
 Check(!File.Exists(Path.Combine(d,"widget-ui.ini")),"unrelated user profile not copied");
 File.WriteAllText(Path.Combine(d,"rainy75-0102-auto.txt"),b);ApplicationPaths.SeedLocalDeviceProfiles(s,d);Check(File.ReadAllText(Path.Combine(d,"rainy75-0102-auto.txt"))==b,"existing local approval preserved");
 var bad=Path.Combine(root,"malformed");var target=Path.Combine(root,"new");Directory.CreateDirectory(bad);File.WriteAllText(Path.Combine(bad,"rainy75-0102-auto.txt"),"not approved");ApplicationPaths.SeedLocalDeviceProfiles(bad,target);Check(!File.Exists(Path.Combine(target,"rainy75-0102-auto.txt")),"invalid fingerprint not seeded");
 Check(new WidgetUiPreferences().EdgeAutoHide && new WidgetUiPreferences().DockStyle==1,"new profiles default hidden/double ring");Check(WidgetUiPreferences.Decode(new[]{"format=2"}).EdgeAutoHide,"missing option defaults on");Check(!WidgetUiPreferences.Decode(new[]{"format=2","edgeHide=0"}).EdgeAutoHide,"explicit off remains off");Check(WidgetUiPreferences.Decode(new[]{"format=2","dockStyle=3"}).DockStyle==3,"explicit style preserved");
 Console.WriteLine("PASS TOTAL "+n); }
}}