using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;

namespace JiGe {
    internal sealed class DpiMouse {
        internal string Id,Name,Token,Source,VidPid,Engine;
        internal int Current,SessionVersion,Topology;
        internal int[] Stages;
        internal int ActiveIndex;
        internal bool CanSet;
        internal static Dictionary<string,object> ObjectField(Dictionary<string,object> row,string key) {
            object value;
            return row.TryGetValue(key,out value)?value as Dictionary<string,object>:null;
        }
        internal static IEnumerable<DpiMouse> FromSnapshot(Dictionary<string,object> snapshot) {
            foreach(var row in BackendReader.Rows(snapshot,"devices")) {
                if (BackendReader.Str(row,"kind")!="mouse") continue;
                var dpi=ObjectField(row,"dpi");
                int current,session,topology;
                Int32.TryParse(BackendReader.Str(row,"dpiSessionVersion"),out session);
                Int32.TryParse(BackendReader.Str(row,"dpiTopology"),out topology);
                string engine=BackendReader.Str(row,"engine")=="BatteryHub"?"BatteryHub":"MyFinder";
                string id=BackendReader.Str(row,"id");
                if (id=="") continue;
                if (dpi==null || !BackendReader.Flag(dpi,"supported") ||
                    !Int32.TryParse(BackendReader.Str(dpi,"current"),out current) || current<50 || current>65535) {
                    yield return new DpiMouse { Id=id,Name=CompatibilityReport.Safe(BackendReader.Str(row,"name")),
                        VidPid=BackendReader.VidPid(row),Engine=engine,Token="",Current=-1,Stages=new int[0],ActiveIndex=-1,CanSet=false };
                    continue;
                }
                object input;
                var values=dpi.TryGetValue("stages",out input)?input as IEnumerable:null;
                var stages=new List<int>();
                if (values!=null) foreach(var value in values) {
                    int n;
                    if (!Int32.TryParse(Convert.ToString(value),out n) || n<50 || n>65535 || stages.Count>=8) {
                        stages.Clear(); break;
                    }
                    stages.Add(n);
                }
                string token=BackendReader.Str(dpi,"targetToken");
                int active;
                if (!Int32.TryParse(BackendReader.Str(dpi,"activeStageIndex"),out active) ||
                    active<0 || active>=stages.Count || stages[active]!=current) active=stages.IndexOf(current);
                yield return new DpiMouse {
                    Id=id,Name=CompatibilityReport.Safe(BackendReader.Str(row,"name")),VidPid=BackendReader.VidPid(row),
                    Engine=engine,Token=token,Current=current,Stages=stages.ToArray(),ActiveIndex=active,
                    SessionVersion=session,Topology=topology,Source=BackendReader.Str(dpi,"stageSource"),
                    CanSet=BackendReader.Flag(dpi,"canSet") && BackendReader.Flag(row,"online") &&
                        Regex.IsMatch(id,engine=="BatteryHub"?@"\Abh-dpi-[a-f0-9]{8}\z":@"\Adevice-[a-f0-9]{24}\z") &&
                        Regex.IsMatch(token,@"\A[a-f0-9]{64}\z") && stages.Count>0
                };
            }
        }
        internal static bool SameAfterIdle(DpiMouse expected,DpiMouse fresh,int index) {
            // A BatteryHub handle is an incrementing, process-local slot. Its new slot
            // is valid only for this route; the bridge repeats its physical checks.
            if(expected==null||fresh==null||expected.Topology!=fresh.Topology||
                expected.VidPid!=fresh.VidPid||expected.Name!=fresh.Name)return false;
            if(expected.Engine!="BatteryHub")return SameSelection(expected,fresh,index);
            var copy=(DpiMouse)expected.MemberwiseClone();
            copy.Token=fresh.Token;
            return SameSelection(copy,fresh,index);
        }
        internal static bool SameSelection(DpiMouse expected,DpiMouse fresh,int index) {
            return expected!=null && fresh!=null && expected.CanSet && fresh.CanSet &&
                expected.Id==fresh.Id && expected.Token==fresh.Token && expected.Engine==fresh.Engine &&
                expected.Current==fresh.Current && expected.Source==fresh.Source &&
                expected.Stages.SequenceEqual(fresh.Stages) &&
                (fresh.Source!="onboard" || expected.ActiveIndex==fresh.ActiveIndex) &&
                index>=0 && index<fresh.Stages.Length;
        }
        public override string ToString() { return Name+(VidPid==""?"":"  ("+VidPid+")"); }
    }

    internal sealed class DpiDialog : Form {
        readonly Func<Task<Dictionary<string,object>>> refresh;
        readonly Func<DpiMouse,int,Task<Dictionary<string,object>>> setStage;
        readonly Func<string[],Task<Dictionary<string,object>>> refreshFallback;
        Dictionary<string,object> currentSnapshot;
        readonly ComboBox mice=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Top };
        readonly Label current=new Label { AutoSize=false,Height=54,Dock=DockStyle.Top,TextAlign=ContentAlignment.MiddleLeft };
        readonly FlowLayoutPanel stages=new FlowLayoutPanel { Dock=DockStyle.Fill,AutoScroll=true,WrapContents=true };
        readonly Label status=new Label { Dock=DockStyle.Bottom,Height=48,TextAlign=ContentAlignment.MiddleLeft };
        readonly Button reload=new Button {Text="重新读取",Dock=DockStyle.Bottom,Height=34};
        bool busy;
        bool fallbackUnavailable;
        readonly Func<DpiMouse[],DpiMouse> onlyDevice;
        internal DpiDialog(Func<Task<Dictionary<string,object>>> read,Func<DpiMouse,int,Task<Dictionary<string,object>>> write,
            Func<string[],Task<Dictionary<string,object>>> readFallback,Func<DpiMouse[],DpiMouse> device=null) {
            onlyDevice=device;
            refresh=read; setStage=write; refreshFallback=readFallback;
            Text="几格 · 鼠标 DPI";
            ClientSize=new Size(452,260); BackColor=Color.White;
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false; MinimizeBox=false;
            Font=new Font("Microsoft YaHei UI",10f);
            Padding=new Padding(14);
            Controls.Add(stages); Controls.Add(current); Controls.Add(mice); Controls.Add(reload); Controls.Add(status);
            mice.SelectedIndexChanged+=delegate { RenderStages(); if(!busy) ShowCapability(); };
            reload.Click+=async delegate { await LoadDpi(); };
            Shown+=async delegate { await LoadDpi(); };
        }
        void SetBusy(bool value) {
            busy=value;
            mice.Enabled=!value;
            stages.Enabled=!value;
            reload.Enabled=!value;
        }
        void LoadSnapshot(Dictionary<string,object> snapshot) {
            currentSnapshot=snapshot;
            fallbackUnavailable=BackendReader.Flag(snapshot,"batteryHubDpiUnavailable");
            string selected=(mice.SelectedItem as DpiMouse)==null?null:((DpiMouse)mice.SelectedItem).Id;
            var targets=DpiMouse.FromSnapshot(snapshot).ToArray();
            mice.Items.Clear();
            if(onlyDevice!=null) {
                var match=onlyDevice(targets);
                targets=match==null?new DpiMouse[0]:new[]{match};
            }
            mice.Items.AddRange(targets.Cast<object>().ToArray());
            if (targets.Length>0) {
                int index=Array.FindIndex(targets,d=>d.Id==selected);
                mice.SelectedIndex=index<0?0:index;
            }
            RenderStages();
        }
        void RenderStages() {
            foreach(Control control in stages.Controls.Cast<Control>().ToArray()) control.Dispose();
            var mouse=mice.SelectedItem as DpiMouse;
            if (mouse==null) {
                current.Text=onlyDevice==null?"未找到可读取 DPI 的鼠标":"选中的鼠标未返回可读取的 DPI，不会切换到其他鼠标";
                return;
            }
            current.Text=mouse.Current<0?"当前无 DPI 数据":
                "当前 "+mouse.Current+" DPI · "+mouse.Engine+"\r\n"+(mouse.Source=="onboard"?"鼠标现有档位":"可选 DPI");
            for(int i=0;i<mouse.Stages.Length;i++) {
                int index=i;
                bool confirmed=mouse.Source=="onboard"?i==mouse.ActiveIndex:mouse.Stages[i]==mouse.Current;
                var button=new Button { Text=(confirmed?"✓  ":"")+mouse.Stages[i]+" DPI",Size=new Size(95,35),FlatStyle=FlatStyle.Flat,BackColor=Color.White,
                    Enabled=mouse.CanSet && (mouse.Source=="onboard"?i!=mouse.ActiveIndex:mouse.Stages[i]!=mouse.Current) };
                button.FlatAppearance.BorderColor=Color.FromArgb(224,229,227);
                button.FlatAppearance.MouseOverBackColor=Color.FromArgb(229,246,237);
                button.AccessibleName=(confirmed?"当前确认档位 ":"切换到 ")+mouse.Stages[i]+" DPI";
                if(confirmed) {
                    button.Enabled=true;
                    button.BackColor=Color.FromArgb(229,246,237);
                    button.ForeColor=Color.FromArgb(8,125,86);
                    button.FlatAppearance.BorderColor=Color.FromArgb(153,212,185);
                }
                button.Resize+=delegate { StyleStageCorner(button); };
                StyleStageCorner(button);
                button.Click+=async delegate { if(!confirmed && mouse.CanSet) await SelectStage(mouse,index); };
                stages.Controls.Add(button);
            }
        }
        static void StyleStageCorner(Button button) {
            var old=button.Region;
            int r=Math.Min(16,Math.Min(button.Width,button.Height));
            if(r<2)return;
            using(var p=new System.Drawing.Drawing2D.GraphicsPath()) {
                p.AddArc(0,0,r,r,180,90); p.AddArc(button.Width-r,0,r,r,270,90);
                p.AddArc(button.Width-r,button.Height-r,r,r,0,90); p.AddArc(0,button.Height-r,r,r,90,90);
                p.CloseFigure(); button.Region=new Region(p);
            }
            if(old!=null)old.Dispose();
        }
        void ShowCapability() {
            var mouse=mice.SelectedItem as DpiMouse;
            status.Text=mouse==null?"未发现鼠标。":mouse.Current<0?
                (fallbackUnavailable && (mouse.VidPid.StartsWith("046D:") || mouse.VidPid.StartsWith("1532:"))?
                    "BatteryHub 本轮查询失败，请重新读取。":"两套兼容库当前均无可用 DPI 数据。"):
                mouse.CanSet?"点击档位切换，由 "+mouse.Engine+" 读取确认。":"此鼠标当前仅可读取 DPI，无法切换。";
        }
        async Task LoadDpi() {
            if (busy) return;
            SetBusy(true); status.Text="正在读取鼠标 DPI…";
            try {
                var snapshot=await refresh();
                if (IsDisposed) return;
                LoadSnapshot(snapshot);
                ShowCapability();
            } catch (Exception ex) {
                if (!IsDisposed) status.Text=ex is InvalidOperationException?ex.Message:"获取 DPI 失败，请重新读取。";
            } finally { if (!IsDisposed) SetBusy(false); }
        }
        async Task SelectStage(DpiMouse mouse,int index) {
            if (busy) return;
            SetBusy(true); status.Text="等待鼠标回读 · 保留上次确认值";
            try {
                var reply=await setStage(mouse,index);
                if (IsDisposed) return;
                var result=DpiMouse.ObjectField(reply,"dpiResult");
                var updated=DpiCoordinator.ApplyStageResult(currentSnapshot,reply,mouse,index);
                LoadSnapshot(updated);
                if (!BackendReader.Flag(updated,"dpiWriteConfirmed")) {
                    status.Text=result!=null && BackendReader.Flag(result,"outcomeUnknown")?
                        "鼠标未返回确认，请重新读取后再操作。":"切换未确认，请重新读取当前档位。";
                    return;
                }
                string confirmed="已确认 "+mouse.Stages[index]+" DPI";
                status.Text=confirmed;
                if(mouse.Engine=="BatteryHub") {
                    // A successful bridge write consumes its tokens. Refresh only the
                    // known fallback targets after presenting the confirmed result.
                    var ids=DpiMouse.FromSnapshot(updated).Where(m=>m.Engine=="BatteryHub")
                        .Select(m=>m.VidPid).Distinct().ToArray();
                    try {
                        var fresh=await refreshFallback(ids);
                        if(!IsDisposed) {
                            LoadSnapshot(DpiCoordinator.RefreshFallback(updated,fresh));
                            status.Text=confirmed;
                        }
                    } catch {
                        if(!IsDisposed) status.Text=confirmed+"，再次切换前请重新读取。";
                    }
                }
            } catch (Exception ex) {
                if (!IsDisposed) { status.Text=ex is InvalidOperationException?ex.Message:"无法确定切换结果，请重新读取。"; mice.Items.Clear(); RenderStages(); }
            } finally { if (!IsDisposed) SetBusy(false); }
        }
    }
}

