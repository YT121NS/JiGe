using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace JiGe {
    internal sealed class WidgetOrder {
        static readonly string Storage=Path.Combine(WidgetUiPreferences.DataDirectory,"widget-order.ini");
        internal string[] Sequence=new string[0],Pinned=new string[0];
        static readonly Regex KeyFormat=new Regex(@"\A[a-f0-9]{64}\z",RegexOptions.CultureInvariant);
        static string[] Keys(string csv,int max) {
            return csv.Split(',').Where(s=>s.Length==64 && KeyFormat.IsMatch(s)).Distinct().Take(max).ToArray();
        }
        internal static WidgetOrder Decode(IEnumerable<string> lines) {
            var result=new WidgetOrder();
            foreach(var line in lines) {
                if(line.Length>11000)continue;
                if(line.StartsWith("sequence=",StringComparison.Ordinal)) result.Sequence=Keys(line.Substring(9),160);
                else if(line.StartsWith("pinned=",StringComparison.Ordinal)) result.Pinned=Keys(line.Substring(7),12);
            }
            return result;
        }
        internal static WidgetOrder Load() {
            try { if(new FileInfo(Storage).Length<=16384) return Decode(File.ReadAllLines(Storage)); }
            catch(IOException){} catch(UnauthorizedAccessException){}
            return new WidgetOrder();
        }
        internal bool Save() {
#if JIGE_VISUAL_PREVIEW
            if(Widget.VisualPreviewFlag)return true;
#endif
            return WidgetUiPreferences.Write(Storage,"format=1\r\nsequence="+String.Join(",",Sequence)+"\r\npinned="+String.Join(",",Pinned));
        }
        internal static int KindRank(string kind,bool keyboardFirst) {
            if(String.Equals(kind,"mouse",StringComparison.OrdinalIgnoreCase))return keyboardFirst?1:0;
            if(String.Equals(kind,"keyboard",StringComparison.OrdinalIgnoreCase))return keyboardFirst?0:1;
            return 2;
        }
        internal int Rank(string key) {int i=Array.IndexOf(Sequence,key);return i<0?Int32.MaxValue:i;}
        internal bool IsPinned(string key) {return Pinned.Contains(key);}
        internal void Move(string[] visible,string from,string to) {
            var list=visible.Distinct().ToList();
            int i=list.IndexOf(from),j=list.IndexOf(to);
            if(i<0 || j<0 || i==j)return;
            list.RemoveAt(i);list.Insert(Math.Min(j,list.Count),from);
            Sequence=list.Concat(Sequence).Distinct().Take(160).ToArray();
        }
    }

    internal sealed partial class Widget {
        WidgetOrder ordering;
        WidgetDevice contextDevice;
        string sortDragging;
        ToolStripMenuItem hideCard;
        WidgetOrder Order {get {return ordering??(ordering=WidgetOrder.Load());}}
        static string DeviceKey(WidgetDevice d) {return ControlPreferences.Key(d.Id);}
        void WireWidgetOrder() {
            hideCard=Add("在桌面隐藏此设备",delegate {
                if(contextDevice==null)return;
                var found=PanelDevices().FirstOrDefault(d=>d.Id==contextDevice.Id);
                if(found==null)return;
                var current=ControlPreferences.Load();current.SetHidden(found,true);
                if(current.Save())LoadWidgetUi(true); else SetUiFeedback("设备设置未保存");
            });
            Add("组件外观",delegate {OpenControlPanel();if(controlPanel!=null)controlPanel.Navigate(2);});
            MouseUp+=delegate(object sender,MouseEventArgs e) {
                if(sortDragging==null)return;
                var fromId=sortDragging;sortDragging=null;Capture=false;
                var to=tiles.FirstOrDefault(t=>t.Hit(e.X/Zoom,e.Y/Zoom));
                if(to==null || to.Device.Id==fromId)return;
                var arranged=OrderedTiles();
                var from=arranged.FirstOrDefault(d=>d.Id==fromId);
                if(from==null)return;
                if(Order.IsPinned(DeviceKey(from))!=Order.IsPinned(DeviceKey(to.Device))) {
                    SetUiFeedback("先调整固定状态，再跨组排序");return;
                }
                Order.Move(arranged.Select(DeviceKey).ToArray(),DeviceKey(from),DeviceKey(to.Device));
                if(Order.Save()) {ui.SortMode=0;CommitWidgetUi();}
                else SetUiFeedback("顺序未保存");
            };
            MouseCaptureChanged+=delegate {if(sortDragging!=null)sortDragging=null;};
        }
        bool TryBeginSort(MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left || (ModifierKeys&Keys.Alt)==0)return false;
            var selected=tiles.FirstOrDefault(t=>t.Hit(e.X/Zoom,e.Y/Zoom));
            if(selected==null)return false;
            sortDragging=selected.Device.Id;Capture=true;dragMoved=true;return true;
        }
        void FillOrderMenu(WidgetTile tile) {
            contextDevice=tile==null?null:tile.Device;
            hideCard.Visible=contextDevice!=null && !contextDevice.IsAudio;
        }
    }
    internal sealed partial class ControlPanelWindow {
        internal void OpenWidgetDevice(string id) {
            Navigate(0);detailId=id;PaintPage();
        }
    }
}