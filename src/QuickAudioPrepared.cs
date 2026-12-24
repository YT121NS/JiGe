using System;
using System.Linq;
using System.Threading.Tasks;

namespace JiGe {
    // Immutable per-direction read taken before the native surface starts moving.
    internal sealed class QuickAudioDirection {
        internal readonly OutputSnapshot Devices;
        internal readonly EndpointLevel Level;
        internal QuickAudioDirection(OutputSnapshot devices,EndpointLevel level){Devices=devices;Level=level!=null&&level.Volume>=0&&level.Volume<=100?level:null;}
        internal string CurrentId {get{return Devices==null?null:Devices.Devices.Where(d=>Devices.IsCurrent(d.Id)).Select(d=>d.Id).FirstOrDefault();}}
    }
    internal sealed class QuickAudioPrepared {
        internal readonly QuickAudioDirection Output,Input;
        internal readonly DateTime ReadAt;
        internal QuickAudioPrepared(QuickAudioDirection output,QuickAudioDirection input){Output=output;Input=input;ReadAt=DateTime.UtcNow;}
        internal static QuickAudioPrepared Unavailable(){return new QuickAudioPrepared(new QuickAudioDirection(null,null),new QuickAudioDirection(null,null));}
    }
    // UI thread supplies demand and shares a single asynchronous flight. No volume
    // write, meter/capture, or extra polling timer is ever started here.
    internal sealed class QuickAudioWarmCache {
        readonly Func<OutputSnapshot> output,input;
        readonly Func<string,EndpointLevel> outputLevel,inputLevel;
        Task<QuickAudioPrepared> flight;
        QuickAudioPrepared latest;int generation,flightGeneration,latestGeneration=-1;
        internal QuickAudioWarmCache(Func<OutputSnapshot> output,Func<OutputSnapshot> input,Func<string,EndpointLevel> outputLevel,Func<string,EndpointLevel> inputLevel){
            this.output=output;this.input=input;this.outputLevel=outputLevel;this.inputLevel=inputLevel;
        }
        static T TryRead<T>(Func<T> run) where T:class{
            try{return run();}catch(System.Runtime.InteropServices.COMException){return null;}catch(InvalidOperationException){return null;}
        }
        static QuickAudioDirection Read(Func<OutputSnapshot> endpoints,Func<string,EndpointLevel> level,QuickAudioDirection cached){
            if(cached!=null&&!String.IsNullOrEmpty(cached.CurrentId)){
                string id=cached.CurrentId;var current=TryRead(()=>level(id));
                // A scalar read returns null if the exact default endpoint changed. Then re-enumerate once.
                if(current!=null&&current.Volume>=0&&current.Volume<=100)return new QuickAudioDirection(cached.Devices,current);
            }
            var devices=TryRead(endpoints);
            var route=new QuickAudioDirection(devices,null);string currentId=route.CurrentId;
            return new QuickAudioDirection(devices,String.IsNullOrEmpty(currentId)?null:TryRead(()=>level(currentId)));
        }
        internal void Invalidate(){generation++;}
        internal Task<QuickAudioPrepared> Warm(){return Request(true);}
        internal Task<QuickAudioPrepared> ForOpen(){return Request(false);}
        Task<QuickAudioPrepared> Request(bool full){
            if(flight!=null&&!flight.IsCompleted){if(flightGeneration==generation)return flight;return AfterOldFlight(flight,full);}
            if(!full&&latestGeneration==generation&&latest!=null&&(DateTime.UtcNow-latest.ReadAt).TotalMilliseconds<220&&latest.Output.Devices!=null&&latest.Input.Devices!=null)return Task.FromResult(latest);
            var cached=!full&&latest!=null&&(DateTime.UtcNow-latest.ReadAt).TotalSeconds<5.5?latest:null;
            flightGeneration=generation;flight=ReadPair(cached,generation);return flight;
        }
        async Task<QuickAudioPrepared> AfterOldFlight(Task<QuickAudioPrepared> old,bool full){await old;return await Request(full);}
        async Task<QuickAudioPrepared> ReadPair(QuickAudioPrepared cached,int version){
            var a=Task.Run(()=>Read(output,outputLevel,cached==null?null:cached.Output));
            var b=Task.Run(()=>Read(input,inputLevel,cached==null?null:cached.Input));
            await Task.WhenAll(a,b);var data=new QuickAudioPrepared(a.Result,b.Result);if(version==generation){latest=data;latestGeneration=version;}return data;
        }
    }
}
