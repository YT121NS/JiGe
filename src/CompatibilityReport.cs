using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
namespace JiGe {
 internal sealed class CompatibilityReport : UtilityPanelForm {
  readonly Func<string> snapshot;
  readonly TextBox output;readonly Label count,stamp;string observed="";
  readonly List<string> records=new List<string>();
  DateTime lastRefresh=DateTime.MinValue;
  internal CompatibilityReport(IEnumerable<string> choices,Func<string> current,bool? dark=null):base("设备诊断",696,528,dark) {
   snapshot=current;
   Header("设备诊断","查看设备状态和本机读取结果；报告仅在你选择导出时保存。");
   var status=Card(this,24,88,648,80);
   Caption(status,"当前检测范围",16,4,270,28,-1);
   count=Caption(status,(choices??Enumerable.Empty<string>()).Distinct().Count()+" 台设备 / 接口",16,32,300,36,1);
   var indicator=Card(status,440,24,192,32,true);
   var health=Caption(indicator,"本机 · 未自动上传",8,0,176,32);health.TextAlign=ContentAlignment.MiddleCenter;health.ForeColor=Green;
   var report=Card(this,24,180,648,288);
   Caption(report,"检测报告",16,8,270,36,1);stamp=Caption(report,"",360,12,224,24,-1);stamp.TextAlign=ContentAlignment.MiddleRight;
   var scroll=Card(report,16,48,616,224,true);
   output=new TextBox{Bounds=new Rectangle(12,12,592,200),ReadOnly=true,Multiline=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=Soft,ForeColor=Ink,Font=Font};
   scroll.Controls.Add(output);
   Caption(this,"如需核对设备变化，可使用引导验证。",24,480,316,32,-1);
   Action(this,"引导验证",356,480,124,36,false,delegate{using(var dialog=new DeviceWizard(Dark))dialog.ShowDialog(this);});
   Action(this,"导出脱敏报告",488,480,184,36,true,Save);
   UpdateReport();
  }
  // Only text rendered on this screen is simplified; export keeps the original snapshot.
  internal static string FriendlyReadingText(string text){
   text=text??"";
   text=Regex.Replace(text,@"(?i)\b(?:battery\s*hub|my\s*finder|better\s*hub)\b","兼容读取");
   text=Regex.Replace(text,@"百分之\s*(\d+(?:\.\d+)?)","$1%");
   text=Regex.Replace(text,@"(?i)(\d+(?:\.\d+)?)\s*(?:个百分点|百分比|percent|%)","$1%");
   text=Regex.Replace(text,@"(?<prefix>电量\s*[:：]?\s*)(?<amount>\d+(?:\.\d+)?)(?:\s*%)?(?![\d.])",m=>m.Groups["prefix"].Value+m.Groups["amount"].Value+"%");
   return text;
  }
  static string ReportPart(string[] fields,string key){var f=fields.FirstOrDefault(p=>p.StartsWith(key,StringComparison.Ordinal));return f==null?"":f.Substring(key.Length).Trim();}
  static string FriendlyState(string raw){
   switch((raw??"").Trim().ToLowerInvariant()){
    case "online":case "connected":case "present":case "active": return "已连接";
    case "offline":case "disconnected":case "absent":return "未连接";
    case "verified":case "fresh":case "live":case "current":case "valid":return "已确认";
    case "stale":case "cached":case "cache":return "上次读数";
    case "unknown":case "unconfirmed":case "unverified":return "未知";
    default:return FriendlyReadingText(raw);
   }
  }
  internal static string FriendlySnapshot(string raw){
   if(String.IsNullOrWhiteSpace(raw))return "暂无本机检测结果。";
   var lines=new List<string>();
   foreach(string original in raw.Split(new[]{"\r\n","\n","\r"},StringSplitOptions.RemoveEmptyEntries)){
    string line=original.Trim();
    if(line.StartsWith("兼容引擎")||line.StartsWith("BatteryHub 状态",StringComparison.OrdinalIgnoreCase)||
       line.StartsWith("MyFinder 状态",StringComparison.OrdinalIgnoreCase)||line.StartsWith("BetterHub 状态",StringComparison.OrdinalIgnoreCase)||
       line.StartsWith("F1 MyFinder 对照",StringComparison.OrdinalIgnoreCase)||line.StartsWith("BatteryHub 诊断",StringComparison.OrdinalIgnoreCase)||
       line.StartsWith("备用协议")||line.StartsWith("原始连接读数")||line.StartsWith("读取器 ")||line.StartsWith("系统接口 ")||
       line.StartsWith("HID 用途页")||Regex.IsMatch(line,@"^(?:MI_\S+\s+|\S*\s*[0-9A-F]{4}:[0-9A-F]{4}\s+)输入\s",RegexOptions.IgnoreCase))
     continue; // Technical protocol and interface details remain available in the exported raw report.
    if(line.StartsWith("品牌 ")&&line.Contains(" / 型号 ")){
     var parts=line.Split(new[]{" / "},StringSplitOptions.None);string name=FriendlyReadingText(ReportPart(parts,"型号 "));
     string battery=FriendlyReadingText("电量 "+ReportPart(parts,"电量 ")).Trim();
     if(battery=="电量")battery="电量未知";
     string charge=ReportPart(parts,"充电 ");charge=charge=="是"?"充电中":charge=="否"?"未充电":String.IsNullOrEmpty(charge)?"充电状态未知":"充电："+FriendlyState(charge);
     string transport=FriendlyReadingText(ReportPart(parts,"连接 "));string state=FriendlyState(ReportPart(parts,"识别 "));string freshness=FriendlyState(ReportPart(parts,"读数 "));
     string details=String.Join("  ·  ",new[]{transport,state,charge,String.IsNullOrEmpty(freshness)?"":"读数："+freshness}.Where(x=>!String.IsNullOrWhiteSpace(x)));
     lines.Add((String.IsNullOrWhiteSpace(name)?"未知设备":name)+"  ·  "+battery+"\r\n"+details);continue;
    }
    if(line.StartsWith("未适配 / 型号 ")){
     var parts=line.Split(new[]{" / "},StringSplitOptions.None);string name=FriendlyReadingText(ReportPart(parts,"型号 "));
     lines.Add((String.IsNullOrWhiteSpace(name)?"未知设备":name)+"  ·  电量未知\r\n尚未读取到可靠电量。");continue;
    }
    if(line.StartsWith("说明："))continue;
    lines.Add(FriendlyReadingText(line));
   }
   return lines.Count==0?"暂无可显示的设备读数。\r\n技术明细仍可通过导出报告查看。":String.Join("\r\n\r\n",lines);
  }

  void UpdateReport(){
   var value=snapshot()??"暂无本机检测结果。";
   if(value==observed)return;observed=value;output.Text=FriendlySnapshot(value);stamp.Text="最近更新 "+DateTime.Now.ToString("HH:mm");lastRefresh=DateTime.UtcNow;
  }
  internal void Record(string message){
   if(IsDisposed)return;
   if(records.Count>=600)records.RemoveAt(0);
   records.Add(DateTime.Now.ToString("HH:mm:ss.fff")+" "+message);
   if(DateTime.UtcNow-lastRefresh>=TimeSpan.FromSeconds(1))UpdateReport();
  }
  internal static string ExportBody(string raw,string deliveryIdentity){return "几格 "+Program.Version+" · 脱敏设备诊断报告\r\n"+deliveryIdentity+"导出时状态\r\n"+raw;}
  void Save(){
   using(var dialog=new SaveFileDialog{Filter="文本报告|*.txt",FileName="几格-设备诊断-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt"}){
    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
    try{
     string deliveryIdentity="";string identityFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"交付标识.txt");
     if(File.Exists(identityFile)){string identity=File.ReadAllText(identityFile).Trim();if(Regex.IsMatch(identity,@"\A[0-9a-fA-F]{32}\z"))deliveryIdentity="交付标识："+identity+"\r\n";}
     var content=ExportBody(snapshot(),deliveryIdentity);
     File.WriteAllText(dialog.FileName,content,new UTF8Encoding(true));
     MessageBox.Show(this,"报告已保存，可由你自行决定是否分享。","几格");
    }catch(IOException){MessageBox.Show(this,"无法保存报告，请选择其他目录。","几格");}catch(UnauthorizedAccessException){MessageBox.Show(this,"没有写入权限，请选择其他目录。","几格");}
   }
  }

        internal static string Safe(string value) {
            if (String.IsNullOrEmpty(value)) return "未知";
            foreach(var secret in new[]{Environment.UserName,Environment.MachineName,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}) {
                if (!String.IsNullOrEmpty(secret)) value=Regex.Replace(value,Regex.Escape(secret),"[已脱敏]",RegexOptions.IgnoreCase);
            }
            value=Regex.Replace(value,@"(?i)(?:[a-z]:\\|\\\\|(?:hid|usb|bthenum|bthledevice)[\\#])[^\s]+","[路径]");
            value=Regex.Replace(value,@"(?i)(?:\b(?:serial(?:[_ -]?number)?|s/n|sn)|序列号)\s*[:=#：]?\s*[^\s]+","[序列号]");
            value=Regex.Replace(value,@"(?i)\b(?:[0-9a-f]{2}[:-]){5}[0-9a-f]{2}\b|\b[0-9a-f]{12,}\b","[编号]");
            value=Regex.Replace(value,@"[\r\n\t\x00-\x1f]"," ");
            return value.Length>120?value.Substring(0,120):value;
        }
    }
}
