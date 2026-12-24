using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
namespace JiGe {
 internal sealed class AdaptationCenter : UtilityPanelForm {
  readonly Func<WidgetUiDevice[]> read;readonly Action request;
  readonly Timer wait=new Timer {Interval=900};
  readonly Label summary,count;readonly Panel rows;string last=null;
  internal AdaptationCenter(Func<WidgetUiDevice[]> read=null,Action request=null,bool? dark=null):base("设备适配中心",648,432,dark) {
   this.read=read??(()=>WidgetUiSnapshot.Read().ToArray());this.request=request;
   Header("设备适配中心","连接设备即可检测，几格会优先使用已支持的读取方式。");
   var card=Card(this,24,88,600,184);Caption(card,"设备检测",16,8,210,32,1);
   count=Caption(card,"",360,12,224,24,-1);count.TextAlign=ContentAlignment.MiddleRight;
   summary=Caption(card,"",16,40,568,28,-1);
   rows=new Panel{Bounds=new Rectangle(16,72,568,96),BackColor=Surface};card.Controls.Add(rows);
   var flow=Card(this,24,284,600,96);
   Caption(flow,"找不到设备，或读数不正确？",16,8,350,32,1);
   Caption(flow,"跟着提示完成验证，可自愿导出脱敏报告。",16,40,350,40,-1);
   Action(flow,"引导验证",416,28,168,40,true,delegate{using(var dialog=new DeviceWizard(Dark))dialog.ShowDialog(this);});
   Caption(this,"仅在本机检测，不会自动上传报告。",24,388,380,32,-1);
   Action(this,"重新检测",504,384,120,36,false,delegate{if(this.request!=null)this.request();RefreshStatus();});
   Shown+=delegate{RefreshStatus();if(!PreviewMode)wait.Start();};wait.Tick+=delegate{RefreshStatus();};RefreshStatus();
  }
  void RefreshStatus(){
   var items=(read()??new WidgetUiDevice[0]).Where(x=>x!=null&&x.Kind!="audio").ToArray();
   var shown=items.Take(2).ToArray();
   string signature=items.Length+"|"+String.Join("|",shown.Select(x=>x.Name+"|"+x.Level+"|"+x.Stale+"|"+x.Transport));
   if(signature==last)return;last=signature;
   count.Text="已显示 "+items.Length+" 台设备";summary.Text=request==null?"桌面组件最近一次的本机读数":"桌面组件当前的本机读数";
   while(rows.Controls.Count>0)rows.Controls[0].Dispose();
   if(shown.Length==0){var card=Card(rows,0,0,568,96,true);Caption(card,"暂未发现可显示的外设",12,12,540,28,1);Caption(card,"先连接设备并启动桌面组件，再重新检测。",12,44,540,36,-1);return;}
   for(int i=0;i<shown.Length;i++){
    var v=shown[i];var tile=Card(rows,i*288,0,280,92,true);Caption(tile,String.IsNullOrWhiteSpace(v.Name)?"未命名设备":v.Name,12,8,170,32,1);
    Caption(tile,v.Stale?"当前读数未确认":String.IsNullOrWhiteSpace(v.Transport)?"连接方式未知":v.Transport,12,40,170,36,-1);
    var value=Caption(tile,v.Stale||String.IsNullOrEmpty(v.Level)?"—":v.Level,184,12,84,56,3);value.TextAlign=ContentAlignment.MiddleRight;value.ForeColor=Green;
   }
   if(items.Length>2)summary.Text+=" · 前 2 台";
  }
  protected override void Dispose(bool disposing){if(disposing)wait.Dispose();base.Dispose(disposing);}
 }
}