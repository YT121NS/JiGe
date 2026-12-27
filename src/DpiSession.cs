using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace JiGe {
    // One serial, on-demand channel for the menu, mini and full DPI dialog.
    // Ordinary battery polls clear server-side DPI targets, so they keep their own reader.
    internal sealed class DpiSession : IDisposable {
        internal const int IdleMs=40000;
        readonly object gate=new object();
        readonly string bridgePath;
        readonly Timer timer;
        readonly Stopwatch idle=new Stopwatch();
        readonly Func<Snapshot> scanDevices;
        BackendReader reader;
        BatteryHubReader bridge;
        volatile bool disposed,active;
        int version,topology;
        internal DpiSession(string path):this(path,WindowsProbe.Scan){}
        internal DpiSession(string path,Func<Snapshot> scan){
            bridgePath=path;scanDevices=scan;
            timer=new Timer(ReleaseIdle,null,Timeout.Infinite,Timeout.Infinite);
        }
        internal bool Active {get{return active&&!disposed;}}
        internal void TopologyChanged(){Interlocked.Increment(ref topology);}

        // Called on a worker. No UI lock is held while stopping a child process.
        internal T Run<T>(Func<T> action){
            lock(gate){
                if(disposed)throw new ObjectDisposedException("DpiSession");
                idle.Reset();
                timer.Change(Timeout.Infinite,Timeout.Infinite);
                if(reader==null){
                    reader=new BackendReader();
                    if(!String.IsNullOrEmpty(bridgePath))bridge=new BatteryHubReader(bridgePath);
                }
                active=true;
                try{return action();}
                catch{version++;throw;}
                finally{
                    if(!disposed){
                        idle.Restart();
                        timer.Change(IdleMs,Timeout.Infinite);
                    }
                }
            }
        }
        void ReleaseIdle(object state){
            lock(gate){
                if(disposed||!active||!idle.IsRunning)return;
                long left=IdleMs-idle.ElapsedMilliseconds;
                // A queued callback from an earlier operation can run after a later one.
                if(left>0){timer.Change((int)left,Timeout.Infinite);return;}
                Release();
            }
        }
        void Release(){
            active=false;idle.Reset();version++;
            var old=reader;var backup=bridge;
            reader=null;bridge=null;
            if(old!=null)old.StopOnWorker();
            if(backup!=null)backup.Dispose();
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;
            ThreadPool.QueueUserWorkItem(delegate{lock(gate){timer.Dispose();Release();}});
        }
        Dictionary<string,object> Stamp(Dictionary<string,object> result,int deviceGeneration){
            foreach(var row in BackendReader.Rows(result,"devices")){
                row["dpiSessionVersion"]=version;
                row["dpiTopology"]=deviceGeneration;
            }
            return result;
        }
        internal Dictionary<string,object> Read(){
            int start=Volatile.Read(ref topology);
            version++;
            var primary=reader.Poll(false,true);
            var scan=scanDevices();
            Dictionary<string,object> fallback=new Dictionary<string,object>();
            bool failed=false;
            if(bridge!=null){
                var candidates=DpiCoordinator.BatteryHubCandidates(primary,scan);
                try{fallback=bridge.ReadDpi(candidates,12000);}
                catch{failed=true;}
            }
            var merged=DpiCoordinator.Merge(primary,fallback,scan);
            if(failed)merged["batteryHubDpiUnavailable"]=true;
            if(start!=Volatile.Read(ref topology))throw Changed();
            return Stamp(merged,start);
        }
        static InvalidOperationException Changed(){
            return new InvalidOperationException("鼠标或档位已变化，请重新读取。");
        }
        internal Dictionary<string,object> ReadFallback(string[] ids){
            int start=Volatile.Read(ref topology);
            version++;
            var scan=scanDevices();
            if(bridge==null||scan.Skipped!=0)throw Changed();
            var reply=bridge.ReadDpi(ids.Where(id=>scan.Get(id).UsbCount==1),12000);
            if(start!=Volatile.Read(ref topology))throw Changed();
            return Stamp(reply,start);
        }
        internal Dictionary<string,object> Set(DpiMouse selected,int index){
            if(selected==null||!selected.CanSet||index<0||index>=selected.Stages.Length||
                selected.Topology!=Volatile.Read(ref topology))throw Changed();
            bool fallback=selected.Engine=="BatteryHub";
            var target=selected;
            if(selected.SessionVersion!=version){
                // An already open mini may outlive its engine. Refresh the exact route
                // before the first write. Never replay a write, even on timeout.
                var snapshot=fallback?ReadFallback(new[]{selected.VidPid}):Read();
                var exact=DpiMouse.FromSnapshot(snapshot).Where(m=>m.Engine==selected.Engine&&m.Id==selected.Id).ToArray();
                if(exact.Length!=1||!DpiMouse.SameAfterIdle(selected,exact[0],index))throw Changed();
                target=exact[0];
            }
            if(fallback){
                var scan=scanDevices();
                if(bridge==null||scan.Skipped!=0||scan.Get(target.VidPid).UsbCount!=1)throw Changed();
            }
            if(Volatile.Read(ref topology)!=selected.Topology)throw Changed();
            version++;
            var result=fallback?bridge.SetDpiStage(target,index):reader.SetDpiStage(target,index,true);
            if(Volatile.Read(ref topology)!=selected.Topology)throw Changed();
            return Stamp(result,selected.Topology);
        }
    }
}
