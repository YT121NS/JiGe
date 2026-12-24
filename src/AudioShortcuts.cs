using System;
using System.Linq;

namespace JiGe {
    // Call on a worker. Explicit endpoint direction; never update Communications or capture samples.
    internal static class AudioShortcuts {
        internal static OutputSnapshot ReadOutputs(){return ReadEndpoints(AudioDirection.Playback);}
        internal static OutputSnapshot ReadInputs(){return ReadEndpoints(AudioDirection.Recording);}
        static OutputSnapshot ReadEndpoints(AudioDirection direction) {
            using(var windows=new WindowsAudioOutput()) {
                var snapshot=windows.ReadEndpoints(direction);
                var local=AudioEndpointAppearance.Load();
                return new OutputSnapshot(snapshot.Devices
                    .Where(d=>!local.IsHidden(direction,d.Id) || snapshot.IsCurrent(d.Id))
                    .Select(d=>new OutputDevice(d.Id,local.Name(direction,d),d.Headphones)).ToArray(),
                    snapshot.Console,snapshot.Multimedia);
            }
        }
        internal static bool SelectInput(string id) {
            if(String.IsNullOrEmpty(id))return false;
            using(var windows=new WindowsAudioOutput())
                return AudioEndpointSwitch.Select(windows,AudioDirection.Recording,id);
        }
        internal static EndpointLevel ReadInputLevel(string id) {
            using(var windows=new WindowsAudioOutput())
                return windows.ReadCurrentLevel(AudioDirection.Recording,id,false);
        }
        internal static bool SetInputLevel(string id,int? volume,bool? mute) {
            using(var windows=new WindowsAudioOutput())
                return AudioEndpointSwitch.ApplyCurrentLevel(windows,AudioDirection.Recording,id,volume,mute);
        }
        internal static bool SelectOutput(string id) {
            if(String.IsNullOrEmpty(id)) return false;
            using(var windows=new WindowsAudioOutput())
                return AudioEndpointSwitch.Select(windows,AudioDirection.Playback,id);
        }
        internal static EndpointLevel ReadOutputLevel(string id) {
            using(var windows=new WindowsAudioOutput())
                return windows.ReadCurrentLevel(AudioDirection.Playback,id,false);
        }
        // CurrentEndpoint validates the exact current default before and after this scalar
        // operation. Avoid the complete endpoint-list enumeration for every coalesced drag.
        internal static bool DragOutputLevel(string id,int volume){
            using(var windows=new WindowsAudioOutput())return windows.SetCurrentLevel(AudioDirection.Playback,id,volume,null);
        }
        internal static bool DragInputLevel(string id,int volume){
            using(var windows=new WindowsAudioOutput())return windows.SetCurrentLevel(AudioDirection.Recording,id,volume,null);
        }
        internal static bool SetOutputLevel(string id,int? volume,bool? mute) {
            using(var windows=new WindowsAudioOutput())
                return AudioEndpointSwitch.ApplyCurrentLevel(windows,AudioDirection.Playback,id,volume,mute);
        }
    }
}


