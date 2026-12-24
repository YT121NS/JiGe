using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JiGe {
    internal sealed class WidgetPopupMenu : ContextMenuStrip, IMessageFilter {
        readonly Timer outside=new Timer {Interval=15};
        bool down, filtering, disposed;
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        internal WidgetPopupMenu() {
            AutoClose=true;
            outside.Tick+=delegate {
                if(disposed || !Visible)return;
                int button=GetAsyncKeyState(1);
                bool pressed=(button&0x8000)!=0;
                if(!down && (pressed || (button&1)!=0))
                    DismissOutside(Cursor.Position);
                down=pressed;
            };
        }
        static System.Collections.Generic.IEnumerable<Rectangle> MenuBounds(ToolStripDropDown menu) {
            if(!menu.Visible)yield break;
            yield return menu.Bounds;
            foreach(var branch in menu.Items.OfType<ToolStripDropDownItem>().Where(x=>x.HasDropDownItems))
                foreach(var child in MenuBounds(branch.DropDown)) yield return child;
        }
        internal static bool IsInside(Point point,System.Collections.Generic.IEnumerable<Rectangle> bounds) {
            return bounds.Any(r=>r.Contains(point));
        }
        internal bool Inside(Point point) {return IsInside(point,MenuBounds(this));}
        internal bool DismissOutside(Point point) {
            if(!Visible || Inside(point))return false;
            Close(ToolStripDropDownCloseReason.AppClicked);return !Visible;
        }
        protected override void OnOpened(EventArgs e) {
            base.OnOpened(e);
            down=(GetAsyncKeyState(1)&0x8000)!=0;
            if(!filtering){Application.AddMessageFilter(this);filtering=true;}
            outside.Start();
        }
        protected override void OnClosed(ToolStripDropDownClosedEventArgs e) {
            if(!disposed)StopFilter(); base.OnClosed(e);
        }
        void StopFilter() {
            outside.Stop();
            if(filtering){Application.RemoveMessageFilter(this);filtering=false;}
        }
        public bool PreFilterMessage(ref Message m) {
            if(Visible && (m.Msg==0x0201 || m.Msg==0x00a1 || m.Msg==0x0204 || m.Msg==0x00a4))
                DismissOutside(Cursor.Position);
            return false; // Never eat the click on the other window.
        }
        protected override void Dispose(bool disposing) {
            if(disposing && !disposed) {
                disposed=true; StopFilter();
                base.Dispose(disposing);outside.Dispose();return;
            }
            base.Dispose(disposing);
        }
    }

    internal static class WidgetInteraction {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x,int y,int w,int h,uint flags);
        internal static void FocusFromClick(IntPtr handle) {SetForegroundWindow(handle);}
        internal static bool HasFocus(IntPtr handle) {return GetForegroundWindow()==handle;}
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int LayerFlags(IntPtr hwnd,int index);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint command);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        internal static bool IsActuallyTop(IntPtr hwnd) {return (LayerFlags(hwnd,-20)&8)!=0;}
        internal static bool IsAbove(IntPtr upper,IntPtr lower) {
            if(upper==IntPtr.Zero || lower==IntPtr.Zero || upper==lower)return false;
            for(IntPtr h=GetWindow(lower,3);h!=IntPtr.Zero;h=GetWindow(h,3))
                if(h==upper)return true;
            return false;
        }
        internal static IntPtr ForegroundWindow() {return GetForegroundWindow();}
        internal static void EnsureTopLayer(Form form,bool wanted,IntPtr competing) {
            if(!form.IsHandleCreated || form.IsDisposed)return;
            var hwnd=form.Handle;
            // Keep WinForms' managed state aligned with Win32; either side can
            // otherwise reset the style when a layered window is repositioned.
            if(form.TopMost!=wanted)form.TopMost=wanted;
            bool covered=wanted && competing!=IntPtr.Zero && competing!=hwnd &&
                IsWindowVisible(competing) && !IsIconic(competing) && IsAbove(competing,hwnd);
            if(IsActuallyTop(hwnd)!=wanted || covered)ApplyZOrder(hwnd,wanted);
        }
        // Explicit recovery/click: move to the front of the current z-order band.
        // HWND_TOP is not HWND_TOPMOST; an unpinned widget stays unpinned.
        // SWP_NOACTIVATE protects the active application and avoids keyboard-focus theft.
        internal static bool RaiseForUser(Form form,bool game,bool clickThrough,bool fromPointer) {
            if(game || (clickThrough&&fromPointer) || form==null || form.IsDisposed || !form.Visible || !form.IsHandleCreated)return false;
            IntPtr hwnd=form.Handle;
            return SetWindowPos(hwnd,IsActuallyTop(hwnd)?new IntPtr(-1):IntPtr.Zero,0,0,0,0,0x0013);
        }
        internal static bool HideForGame(bool game,bool autoHide) { return game && autoHide; }
        internal static bool ShouldTop(bool pinned,bool capsule,bool game,bool autoHide) {
            return !HideForGame(game,autoHide) && (pinned||capsule);
        }
        internal static bool ApplyZOrder(IntPtr handle,bool topMost) {
            return SetWindowPos(handle,new IntPtr(topMost?-1:-2),0,0,0,0,0x0013);
        }
        internal static string CursorAction(bool through) {return through?"禁止鼠标穿透":"允许鼠标穿透";}
        internal static int PageKey(Keys key,bool focused,bool passthrough,int pages) {
            if(!focused || passthrough || pages<2)return 0;
            return key==Keys.Left?-1:key==Keys.Right?1:0;
        }
    }
}
