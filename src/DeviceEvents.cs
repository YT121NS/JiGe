using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace JiGe {
 internal sealed class DeviceEvents : NativeWindow, IDisposable {
  [StructLayout(LayoutKind.Sequential)] struct Filter { public int Size,Type,Reserved; public Guid Class; }
  [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern IntPtr RegisterDeviceNotification(IntPtr window,ref Filter filter,int flags);
  [DllImport("user32.dll")] static extern bool UnregisterDeviceNotification(IntPtr handle);
  readonly Action changed;
  IntPtr notification;
  internal DeviceEvents(Action callback) {
   changed=callback;
   CreateHandle(new CreateParams { Caption="JiGe device events",Style=0 });
   var filter=new Filter { Size=Marshal.SizeOf(typeof(Filter)),Type=5 };
   notification=RegisterDeviceNotification(Handle,ref filter,4);
   if (notification==IntPtr.Zero) { DestroyHandle(); throw new System.ComponentModel.Win32Exception(); }
  }
  protected override void WndProc(ref Message m) {
   base.WndProc(ref m);
   if (m.Msg==0x219 && ((int)m.WParam==0x8000 || (int)m.WParam==0x8004 || (int)m.WParam==7)) changed();
   if (m.Msg==0x218 && ((int)m.WParam==18 || (int)m.WParam==7)) changed();
  }
  public void Dispose() {
   if (notification!=IntPtr.Zero) { UnregisterDeviceNotification(notification); notification=IntPtr.Zero; }
   DestroyHandle();
  }
 }
}
