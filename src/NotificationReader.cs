using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace JiGe {
 internal sealed class NotificationReader : IDisposable {
  sealed class Listener {
   internal Port Port;
   internal readonly CancellationTokenSource Stop=new CancellationTokenSource();
   internal Task Work;
  }
  readonly Dictionary<string,Listener> listeners=new Dictionary<string,Listener>(StringComparer.OrdinalIgnoreCase);
  readonly Action<string,byte[]> received;
  internal NotificationReader(Action<string,byte[]> callback) { received=callback; }
  internal void Update(IEnumerable<Port> ports) {
   var wanted=ports.ToDictionary(p=>p.Path,StringComparer.OrdinalIgnoreCase);
   foreach(var key in listeners.Keys.Where(k=>!wanted.ContainsKey(k)).ToArray()) {
    Stop(listeners[key]); listeners.Remove(key);
   }
   foreach(var port in wanted.Values) {
    Listener previous;
    if (listeners.TryGetValue(port.Path,out previous) && !previous.Work.IsCompleted) continue;
    if (previous!=null) Stop(previous);
    var listener=new Listener { Port=port };
    listeners[port.Path]=listener;
    listener.Work=Task.Run(()=>Listen(listener));
   }
  }
  void Listen(Listener listener) {
   var port=listener.Port;
   try {
    using(var handle=WindowsProbe.CreateFile(port.Path,0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)) {
     if (handle.IsInvalid) return;
     var actual=WindowsProbe.Inspect(handle,port.Path,port.Id);
     if (actual.Error!=null || actual.Page!=port.Page || actual.Usage!=port.Usage || actual.Input!=port.Input) return;
     while(!listener.Stop.IsCancellationRequested) {
      byte[] report=null;
      lock(Battery.Gate(port.Path)) {
       if (listener.Stop.IsCancellationRequested) return;
       try {
        using(var read=new Battery.Transfer(handle)) {
         read.Start(null,port.Input);
         report=read.Finish(150);
        }
       } catch(TimeoutException) { }
      }
      if (report!=null) received(port.Path,report);
      if (listener.Stop.Token.WaitHandle.WaitOne(15)) return;
     }
    }
   } catch(Win32Exception) { }
  }
  static void Stop(Listener listener) {
   listener.Stop.Cancel();
   listener.Work.ContinueWith(t=>listener.Stop.Dispose());
  }
  internal void Pause() {
   var active=listeners.Values.ToArray();
   foreach(var listener in active) listener.Stop.Cancel();
   foreach(var listener in active) {
    try { listener.Work.Wait(); } catch(AggregateException) {}
    listener.Stop.Dispose();
   }
   listeners.Clear();
  }
  public void Dispose() {
   foreach(var listener in listeners.Values) Stop(listener);
   listeners.Clear();
  }
 }
}
