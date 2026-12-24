using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace JiGe {
    internal sealed class Sample {
        internal Snapshot Scan;
        internal string Target, Scene;
        internal Reading Result;
        internal Sample(Snapshot snapshot,string target,string scene,Reading result) {
            Scan=snapshot; Target=target; Scene=scene; Result=result;
            Scan.Get(Battery.Mouse); Scan.Get(Battery.Keyboard); Scan.Get(Battery.Headset);
        }
        internal List<Device> Rows {
            get {
                return Scan.Devices.Values.Where(d=>d.Id==Battery.Mouse || d.Id==Battery.Keyboard ||
                    d.Id==Battery.Headset || d.Ports.Count!=0 || d.Levels.Count!=0 || d.Id==Battery.Logitech)
                    .OrderByDescending(d=>d.Present).ThenByDescending(d=>Battery.SelectPort(d)!=null)
                    .ThenBy(d=>d.Id==Battery.Mouse?0:d.Id==Battery.Keyboard?1:d.Id==Battery.Headset?2:3).ToList();
            }
        }
        internal Reading Show(Device d) {
            if (Target==d.Id && Result!=null) return Result;
            return new Reading(Battery.Reason(d)) { Level=d.WindowsBattery };
        }
        internal string Status(Device d) {
            if (!d.Present) return Scan.Skipped>0?"未确认":"未检测到";
            if (d.UsbCount>0) return d.UsbCount==1?"已识别":"已识别 × "+d.UsbCount;
            return d.Ports.Count>0?"仅 HID":"系统节点";
        }
        internal static string Details(Device d) {
            var text=new StringBuilder();
            if (d.Ports.Count==0) text.AppendLine("没有匹配的 HID 接口。");
            foreach (var p in d.Ports.OrderBy(p=>p.Summary)) text.AppendLine(p.Summary);
            return text.ToString();
        }
        internal static string Report(IEnumerable<Sample> samples) {
            var text=new StringBuilder();
            text.AppendLine("几格 · 本地电量探测 "+Program.Version+"　|　脱敏诊断");
            text.AppendLine("场景由测试者选择。USB 在场不代表外设在线。系统缓存可能过期。");
            text.AppendLine("接口依次为接口号、用途页与用途、字节数及十六进制报告 ID，? 表示格式未确认。");
            foreach(var s in samples) {
                text.AppendLine();
                text.AppendFormat("【{0:yyyy-MM-dd HH:mm:ss}】{1}　{2}　枚举跳过 {3}，属性异常 {4}\r\n",
                    s.Scan.Time,s.Scene,s.Target==null?"只读扫描":"手动查询 "+s.Target,s.Scan.Skipped,s.Scan.PropertyErrors);
                foreach(var d in s.Rows) {
                    text.AppendFormat("{0}  {1}  USB × {2}  {3}  系统电量 {4}\r\n",d.Id,Battery.Name(d.Id),d.UsbCount,s.Status(d),d.WindowsBattery);
                    if (s.Target==d.Id) text.AppendLine("  "+s.Result.Summary);
                    else if (d.Present) text.AppendLine("  "+Battery.Reason(d));
                    if (d.Ports.Count>0) text.Append(Details(d));
                }
            }
            return text.ToString();
        }
    }
}
