using System;using System.Collections.Generic;using System.Drawing;using System.Drawing.Imaging;using System.IO;using System.Linq;using System.Windows.Forms;
namespace JiGe{
 internal sealed partial class ControlPanelWindow{
  internal void AssertF1UnknownUi(string dir){
   ClientSize=new Size(P(1040),P(720));CreateControl();Navigate(0);Arrange();PerformLayout();Application.DoEvents();
   if(AllProof(this).Any(c=>c is Label&&c.Text.Contains("56%")))throw new Exception("uncertain 56 leaked into actual overview label");
   var dev=currentDevices.Single(d=>d.Id=="office-return");if(dev.Level!="未知")throw new Exception("normalized snapshot not unknown");
   ShotProof(Path.Combine(dir,"actual-overview-unknown-and-verified.png"));
   detailId=dev.Id;PaintPage(false);Arrange();PerformLayout();Application.DoEvents();
   var text=AllProof(this).Where(x=>x is Label).Select(x=>x.Text).ToArray();
   if(!text.Any(x=>x=="电量未知") || text.Any(x=>x.Contains("56%")||x.Contains("上次已知读数")))throw new Exception("uncertain value leaked into detail");
   ShotProof(Path.Combine(dir,"actual-detail-unknown.png"));
  }
  static IEnumerable<Control> AllProof(Control c){yield return c;foreach(Control k in c.Controls)foreach(var x in AllProof(k))yield return x;}
  void ShotProof(string file){using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,ClientRectangle);b.Save(file,ImageFormat.Png);}}
 }
 internal static class F1Unknown100Tests{
  static void Check(bool yes,string what){if(!yes)throw new Exception(what);Console.WriteLine("PASS "+what);}
  static Dictionary<string,object> Row(int vid,int pid,string id,int level,bool current,bool fresh,bool unconfirmed=false,string transport="USB / 2.4G"){
   return new Dictionary<string,object>{{"id",id},{"name","2.4G Mouse"},{"kind","mouse"},{"vendorId",vid},{"productId",pid},{"provider","families"},{"engine","MyFinder"},{"transport",transport},{"percent",level},{"measurementState",current?"current":"cached"},{"fresh",fresh},{"unconfirmed",unconfirmed},{"connectionState","connected"},{"chargingKnown",true},{"charging",true},{"measuredAtUtc",DateTime.UtcNow.ToString("o")}};
  }
  static WidgetDevice Device(Dictionary<string,object> row){var d=new WidgetDevice(BackendReader.Str(row,"id"),BackendReader.Str(row,"name")){Kind="mouse",VidPid=BackendReader.VidPid(row),Transport=BackendReader.Str(row,"transport")};d.Apply(true,BackendReader.Read(row),DateTime.UtcNow);return d;}
  static ControlDevice Display(WidgetDevice d){bool known=WidgetDevice.HasReliableDisplayLevel(d,d.Last);return new ControlDevice{Id=d.Id,Kind=d.Kind,Name=d.Name,Level=known?d.Last.Level:"未知",Provider=d.Last.Source,Transport=d.Transport,State=known?"已读取":"电量未知",Measurement=d.Last.Charge,Stale=d.Last.Cached,Charging=d.Charging};}
  sealed class Audio:IAudioOutput{public OutputSnapshot Read(){return new OutputSnapshot(new OutputDevice[0],null,null);}public void SetDefault(string id,OutputRole role){throw new Exception("no hardware");}public void Dispose(){}}
  [STAThread]static int Main(string[] a){try{
   Program.SetProcessDPIAware();Application.EnableVisualStyles();var dir=a[0];Directory.CreateDirectory(dir);
   // Observed candidate snapshot evidence: 2.4G Mouse, 56%, stale, USB/2.4G,
   // MyFinder/families. Raw VID/PID is the existing known office F1 route.
   var raw=Row(0x1ea7,0x0064,"office-return",56,false,false);
   Check(BackendReader.UnverifiedOfficeFamily(raw),"precise 1EA7:0064 cached MyFinder families is not verified battery");
   var reading=BackendReader.Read(raw);Check(reading.Level=="未知"&&reading.UnverifiedReceiverBattery&&reading.Cached&&reading.Charge=="未知"&&BackendReader.Str(raw,"percent")=="56","normalized unknown, raw 56 preserved in diagnostic row only");
   var d=Device(raw);Check(d.Visible&&!d.Charging&&!WidgetDevice.HasDisplayLevel(d.Last)&&!WidgetDevice.HasReliableDisplayLevel(d,d.Last)&&UiBatterySample.From(d,DateTime.UtcNow)==null,"receiver visible unknown; no percent, charge, history or alerts");
   var tile=new WidgetTile{Device=d,Reading=d.Last,Alpha=1,Fill=WidgetArt.Fill(d.Last)};Check(WidgetArt.DisplayLevel(tile)=="鼠标" && tile.Fill==0,"desktop glyph not numeric, no battery progress");
   var ctx=new QuickDeviceContext{Id=d.Id,Name=d.Name,Kind=d.Kind,Level=d.Last.Level,Cached=true,Charge=d.Last.Charge};
   Check(!ctx.HasDisplayLevel&&String.IsNullOrEmpty(ctx.LevelText)&&ctx.StateText.Contains("电量未知"),"mini unknown value has no numeric text");
   var oldKnown=Row(0x1ea7,0x0064,"office-return",80,true,true);
   Check(!BackendReader.UnverifiedOfficeFamily(oldKnown)&&BackendReader.Read(oldKnown).Level=="80%","precise genuinely fresh row is not blocked by cache rule");
   d.Apply(true,BackendReader.Read(oldKnown),DateTime.UtcNow);Check(WidgetDevice.HasReliableDisplayLevel(d,d.Last),"fresh value valid before stale");
   d.Apply(true,BackendReader.Read(raw),DateTime.UtcNow);Check(d.Last.Level=="未知"&&d.Visible&&!WidgetDevice.HasReliableDisplayLevel(d,d.Last),"unverified report replaces old valid value rather than caching numeric fallback");
   var historical=Row(0x1ea7,0x0064,F1Activity.DisplayId,56,true,true);historical["activityVerified"]=true;
   var f=Device(historical);Check(f.Visible&&f.Last.Level=="未知"&&f.Last.Online=="已响应"&&!WidgetDevice.HasReliableDisplayLevel(f,f.Last)&&BackendReader.Str(historical,"percent")=="56","confirmed F1 active, raw value diagnosis-only, no false charge");
   // Recreate old candidate 0.9.1 generic path: family row with no local approval.
   var noProfile=F1Activity.Merge(new Dictionary<string,object>{{"devices",new[]{raw}}},null,false,Battery.F1);
   Check(BackendReader.Rows(noProfile,"devices").Any()&&Device(BackendReader.Rows(noProfile,"devices").Single()).Last.Level=="未知","no-identity generic path is safe before F1 merge");
   var other=Device(Row(0x046d,0xC53f,"other-known",74,true,true));
   Check(other.Last.Level=="74%"&&WidgetDevice.HasReliableDisplayLevel(other,other.Last),"unrelated verified mouse unchanged");
   Check(Device(Row(0x046d,0xC53f,"other-stale",62,false,false)).Last.Level=="62%","unrelated historical cached reading remains preserved");
   Check(Device(Row(0x1ea7,0x0064,"bluetooth-alternate",91,false,false,false,"Bluetooth")).Last.Level=="91%","confirmed alternate transport not blocked");
   foreach(int n in new[]{0,100})Check(Device(Row(0x046d,0xC53f,"known-"+n,n,true,true)).Last.Level==n+"%","real edge level "+n+" preserved");
   raw["approximate"]=true;Check(BackendReader.Read(raw).Level=="未知","approximation cannot resurrect unknown percentage");
   raw["connectionState"]="disconnected";Check(BackendReader.Read(raw)==null,"disconnected row cannot resurrect receiver");
   using(var audio=new Audio())using(var pane=new ControlPanelWindow(()=>new[]{Display(d),Display(other)},()=>audio,audio.Read(),1f))pane.AssertF1UnknownUi(dir);
   Console.WriteLine("PASS actual normalized overview/detail label and screenshots; no hardware query");return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
 }
}