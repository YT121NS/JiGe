using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace JiGe {
    // Owned by one native UI thread. Only one endpoint write may be in flight.
    // Each input replaces the unsent value; a release confirms the final value.
    internal sealed class QuickVolumeDispatch {
        readonly Func<string,int,bool> write;
        readonly Func<string,EndpointLevel> read;
        readonly Action<bool> busy;
        readonly Action<string,EndpointLevel,bool> settled;
        string endpoint;
        int requested,revision,sent=-1; bool ok; long last=-1000; readonly Stopwatch clock=Stopwatch.StartNew();
        bool final,running,detached,session;
        internal bool Busy {get{return session;}}
        internal QuickVolumeDispatch(Func<string,int,bool> write,Func<string,EndpointLevel> read,Action<bool> busy,Action<string,EndpointLevel,bool> settled) {
            this.write=write;this.read=read;this.busy=busy;this.settled=settled;
        }
        internal void Submit(string id,int value,bool finish){
            if(detached||String.IsNullOrEmpty(id)||value<0||value>100)return;
            if(session&&!AudioSwitch.Equal(id,endpoint))return;
            endpoint=id;requested=value;final=finish;revision++;
            if(!session){sent=-1;ok=false;session=true;busy(true);}
            if(!running)Run();
        }
        // Closing never starts new writes. Preserve any last explicitly requested value.
        internal void Detach(){detached=true;final=true;if(!running)session=false;}
        async void Run(){
            running=true;

            try {
                while(true){
                    if(sent!=requested||!ok){
                        int delay=(int)Math.Max(0,55-(clock.ElapsedMilliseconds-last));
                        if(delay>0)await Task.Delay(delay);
                        int value=requested;string id=endpoint;last=clock.ElapsedMilliseconds;
                        try{ok=await Task.Run(()=>write(id,value));}
                        catch(System.Runtime.InteropServices.COMException){ok=false;}
                        catch(InvalidOperationException){ok=false;}
                        sent=value;
                    }
                    if(requested!=sent)continue;
                    if(detached)return;
                    if(!final)return;
                    int generation=revision;string confirmedId=endpoint;EndpointLevel actual=null;
                    try{actual=await Task.Run(()=>read(confirmedId));}
                    catch(System.Runtime.InteropServices.COMException){}
                    catch(InvalidOperationException){}
                    if(detached)return;
                    if(generation!=revision)continue;
                    session=false;
                    settled(confirmedId,actual,ok&&actual!=null&&Math.Abs(actual.Volume-sent)<=1);
                    busy(false);
                    return;
                }
            }finally{running=false;if(detached)session=false;}
        }
    }
}
