using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace JiGe {
 internal sealed class DeviceWizard : UtilityPanelForm {
  internal static readonly string[] Steps={"保持设备开启","关闭设备电源","重新打开设备电源","接上充电线","拔掉充电线","拔掉 USB 接收器","插回 USB 接收器"};
  static readonly string[] Tips={"保持设备正常使用，等待检测。","保持接收器插着；关机状态通常无法自动确认。","开机并移动鼠标或按键，等待检测。","接上充电线；无充电功能可跳过。","拔掉充电线；不支持此操作可跳过。","有备用输入设备时再拔出接收器。","插回原接收器并开启设备。"};
  readonly ComboBox devices;readonly Label stepLabel,titleLabel,hint,status,records;readonly Button begin,skip,confirm,export,select;readonly Panel stage;
  readonly Timer timer=new Timer{Interval=3000};readonly List<Sample> samples=new List<Sample>();
  readonly Func<Snapshot> scan;readonly Func<WidgetUiDevice[]> ui;
  int step=-1,evidenceCount;bool busy,baselinePresent,hasBaseline;DateTime started;
  string id,baselineCharge;Snapshot latest;
  internal DeviceWizard(bool? dark=null,Func<Snapshot> scan=null,Func<WidgetUiDevice[]> ui=null):base("引导验证",648,440,dark){
   this.scan=scan??WindowsProbe.Scan;this.ui=ui??(()=>WidgetUiSnapshot.Read().ToArray());
   Header("引导验证","按提示操作设备，能确认的状态会自动记录并继续。");
   var pick=Card(this,24,88,600,64);Caption(pick,"验证设备",16,8,100,48,1);devices=Choice(pick,120,17,320,34);devices.Visible=false;select=Action(pick,"选择设备  ▾",120,12,320,40,false,OpenChoices);
   var refresh=Action(pick,"重新检测",456,12,128,40,false);refresh.Click+=async delegate{await ScanDevices();};
   stage=Card(this,24,164,600,196);
   stepLabel=Caption(stage,"",16,10,440,24,-1);titleLabel=Caption(stage,"",16,42,568,44,2);hint=Caption(stage,"",16,92,568,32,-1);
   var note=Card(stage,16,132,568,48,true);status=Caption(note,"",12,4,544,40);status.ForeColor=Green;
   records=Caption(this,"已记录 0 步 · 不会发送未知协议",24,368,310,28,-1);
   skip=Action(this,"跳过",24,400,72,32,false,delegate{Complete("用户跳过，本步骤未验证",new Snapshot(),new Reading("不适用或无法验证"));});
   confirm=Action(this,"记录并继续",496,400,128,32,true);confirm.Click+=async delegate{await ManualRecord();};
   export=Action(this,"导出报告",368,400,112,32,false,SaveReport);
   begin=Action(this,"开始验证",496,400,128,32,true,delegate{Begin();});
   devices.SelectedIndexChanged+=delegate{Reset();};
   timer.Tick+=async delegate{await Observe();};
   Shown+=async delegate{if(!PreviewMode)await ScanDevices();};UpdateStep();
  }
  async Task ScanDevices(){
   if(busy||step>=0&&step<Steps.Length)return;busy=true;
   try{var v=await Task.Run(scan);if(IsDisposed)return;LoadDevices(v);}
   catch(Exception ex){if(!IsDisposed)status.Text="检测失败，请重试（"+ex.HResult+"）";}
   finally{busy=false;}
  }
  internal void LoadDevices(Snapshot v){if(choicesMenu!=null&&!choicesMenu.IsDisposed&&choicesMenu.Visible)choicesMenu.Close();latest=v;devices.Items.Clear();foreach(var d in v.Devices.Values.Where(d=>d.Present&&d.Ports.Count>0)){string name=String.IsNullOrWhiteSpace(d.Product)?Battery.Name(d.Id):CompatibilityReport.Safe(d.Product);devices.Items.Add(d.Id+"　"+name);}if(devices.Items.Count>0)devices.SelectedIndex=0;UpdateStep();}
  void Reset(){timer.Stop();step=-1;id=null;samples.Clear();UpdateStep();}
  void Begin(){if(busy||devices.SelectedItem==null)return;id=devices.Text.Split('　')[0];step=0;devices.Enabled=false;StartStep();timer.Start();}
  void StartStep(){started=DateTime.UtcNow;hasBaseline=latest!=null&&latest.Skipped==0&&latest.PropertyErrors==0;baselinePresent=hasBaseline&&latest.Get(id).Present&&latest.Get(id).UsbCount<=1;var row=FreshRow();baselineCharge=row==null?null:row.Charge;evidenceCount=0;UpdateStep();}
  WidgetUiDevice FreshRow(){var rows=(ui()??new WidgetUiDevice[0]).Where(d=>d!=null&&d.Id==id&&!d.Stale&&d.MeasuredUtc!=DateTime.MinValue).ToArray();return rows.Length==1?rows[0]:null;}
  void UpdateStep(){
   if(IsDisposed)return;
   bool running=step>=0&&step<Steps.Length;skip.Enabled=confirm.Enabled=running;begin.Enabled=step<0&&devices.SelectedItem!=null;begin.Visible=step<0;confirm.Visible=running;skip.Visible=running;export.Enabled=samples.Count>0;devices.Enabled=select.Enabled=!running;select.Text=devices.SelectedItem==null?"选择设备  ▾":devices.Text+(running?"":"  ▾");
   records.Text="已记录 "+samples.Count+" 步 · 不会发送未知协议";
   if(step<0){stepLabel.Text="准备验证 · 共 "+Steps.Length+" 步";titleLabel.Text="选择要验证的设备";hint.Text="每一步可自动检测，也可以记录并继续或跳过。";status.Text=devices.Items.Count==0?"等待设备列表…":"已准备好，可以开始验证。";}
   else if(step>=Steps.Length){timer.Stop();stepLabel.Text="验证完成 · "+Steps.Length+" / "+Steps.Length;titleLabel.Text="记录已完成";hint.Text="报告包含观察结果，不代表所有设备功能均已适配。";status.Text="可导出脱敏报告，是否分享由你决定。";}
   else{stepLabel.Text="第 "+(step+1)+" 步 / "+Steps.Length+"    ·    "+samples.Count+" 步已记录";titleLabel.Text=Steps[step];hint.Text=Tips[step];status.Text=step==1||step==2?"操作完成后，点击「记录并继续」。":"正在等待可确认的设备状态…";}
   stage.Invalidate();
  }
  // The native ToolStrip still uses the menu after its Closed event returns.
  // Keep one owner-lifetime popup; never dispose it from a selection/Closed callback.
  ContextMenuStrip choicesMenu;
  void OpenChoices(){
   if(IsDisposed||Disposing||busy||!select.Enabled||devices.Items.Count==0)return;
   if(choicesMenu!=null&&!choicesMenu.IsDisposed&&choicesMenu.Visible){
    choicesMenu.Close(ToolStripDropDownCloseReason.CloseCalled);return;
   }
   if(choicesMenu==null||choicesMenu.IsDisposed)
    choicesMenu=new ContextMenuStrip{BackColor=Surface,ForeColor=Ink,ShowImageMargin=false};
   var menu=choicesMenu;
   // A previous popup is fully closed here, so stale choices can safely be released.
   foreach(ToolStripItem old in menu.Items.Cast<ToolStripItem>().ToArray()){menu.Items.Remove(old);old.Dispose();}
   for(int i=0;i<devices.Items.Count;i++){
    int index=i;string text=devices.Items[i].ToString();
    var item=new ToolStripMenuItem(text){ForeColor=Ink,BackColor=Surface};
    item.Click+=delegate{
     if(IsDisposed||Disposing||busy||!select.Enabled||index>=devices.Items.Count||devices.Items[index].ToString()!=text)return;
     devices.SelectedIndex=index;UpdateStep();
    };
    menu.Items.Add(item);
   }
   menu.Show(select,new Point(0,select.Height));
  }
  async Task Observe(){
   if(busy||step<0||step>=Steps.Length)return;
   busy=true;int current=step;
   try{var s=(current==0||current==5||current==6)?await Task.Run(scan):latest;if(IsDisposed||current!=step||s==null)return;ObserveSnapshot(s);}
   catch(Exception){if(!IsDisposed)status.Text="暂未确认变化，也可记录并继续。";}
   finally{busy=false;}
  }
  internal bool ObserveSnapshot(Snapshot s){
   latest=s;
   if(step<0||step>=Steps.Length)return false;
   bool completeScan=s.Skipped==0&&s.PropertyErrors==0, present=s.Get(id).Present;
   var fresh=FreshRow();bool recent=fresh!=null&&fresh.MeasuredUtc>=started;
   string proof=null;
   if(step==0 && completeScan&&present)proof="系统已检测到设备接口；不代表实时电量已确认";
   // Power off/on cannot be proven by a missing or merely fresh receiver read. Use one-click record.
   else if(step==3&&recent&&baselineCharge=="未充电"&&fresh.Charge=="充电中")proof="新读数确认充电中";
   else if(step==4&&recent&&baselineCharge=="充电中"&&fresh.Charge=="未充电")proof="新读数确认已停止充电";
   else if(step==5&&hasBaseline&&baselinePresent&&completeScan&&!present)proof="连续两次系统检测均未发现原 USB 设备";
   else if(step==6&&hasBaseline&&!baselinePresent&&completeScan&&present&&s.Get(id).UsbCount<=1)proof="连续两次系统检测恢复原 USB 设备";
   if(proof==null){evidenceCount=0;return false;}
   if(++evidenceCount<2&&(step==5||step==6))return false;
   var reading=new Reading(proof);
   if(recent){reading.Level=fresh.Level??"未知";reading.Charge=fresh.Charge??"未知";reading.Source="桌面组件新鲜记录";}
   Complete("自动记录："+proof,s,reading);return true;
  }
  async Task ManualRecord(){
   if(busy||step<0||step>=Steps.Length)return;busy=true;skip.Enabled=confirm.Enabled=false;
   int current=step;string selected=id;
   try{var s=await Task.Run(scan);if(IsDisposed||current!=step)return;var device=s.Get(selected);
    // Preserves the existing explicit single-query path and all Battery.SelectPort/Battery.Query guards.
    var reading=!device.Present?new Reading("未发现设备，未发送查询"):Battery.SelectPort(device)==null?new Reading(Battery.Reason(device)+"，未发送查询"):await Task.Run(()=>Battery.Query(s,selected));
    if(!IsDisposed&&current==step){latest=s;Complete("用户确认操作；结果如实记录",s,reading??new Reading("没有收到有效回复"));}
   }catch(Exception ex){if(!IsDisposed)status.Text="本次未记录，检测失败（"+ex.HResult+"）。";}
   finally{busy=false;if(!IsDisposed&&step<Steps.Length){skip.Enabled=confirm.Enabled=step>=0;}}
  }
  void Complete(string note,Snapshot s,Reading result){
   if(step<0||step>=Steps.Length)return;
   // An explicit skip never claims evidence or mutates device state.
   result.Note=note+"；"+result.Note;
   samples.Add(new Sample(s,id,Steps[step],result));step++;
   if(step>=Steps.Length){UpdateStep();return;}StartStep();
  }
  internal static string ResultNote(Reading r){if(r==null)return "没有收到有效回复。";if(r.Cached)return "仅接收器缓存，不作为实时电量或在线证据。";if(!WidgetDevice.HasLevel(r))return "未读到可确认电量；见下方原因。";return "本步读到电量；仍需与实际状态核对。";}
  void SaveReport(){
   using(var save=new SaveFileDialog{Filter="文本报告 (*.txt)|*.txt",FileName="几格-设备验证.txt"})if(save.ShowDialog(this)==DialogResult.OK){
    try{File.WriteAllText(save.FileName,Sample.Report(samples),new UTF8Encoding(true));}
    catch(IOException){MessageBox.Show(this,"保存失败，请另选文件夹。");}catch(UnauthorizedAccessException){MessageBox.Show(this,"保存失败，请另选文件夹。");}
   }
  }
  internal void PreviewBegin(){Begin();timer.Stop();}
  internal int PreviewStep{get{return step;}}
  protected override void Dispose(bool disposing){if(disposing){timer.Dispose();var menu=choicesMenu;choicesMenu=null;if(menu!=null&&!menu.IsDisposed){if(menu.Visible)menu.Close();new WindowsFormsSynchronizationContext().Post(delegate(object unused){if(!menu.IsDisposed)menu.Dispose();},null);}}base.Dispose(disposing);}
 }
}