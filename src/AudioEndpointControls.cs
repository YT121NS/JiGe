using System;
using System.Linq;
using System.Threading;

namespace JiGe {
    internal enum AudioDirection { Playback=0, Recording=1 }

    internal sealed class EndpointLevel {
        internal readonly int Volume, Peak;
        internal readonly bool Muted;
        internal EndpointLevel(int volume,bool muted,int peak) { Volume=volume; Muted=muted; Peak=peak; }
    }

    internal interface IAudioEndpointControls : IDisposable {
        OutputSnapshot ReadEndpoints(AudioDirection direction);
        void SetEndpointDefault(AudioDirection direction,string id,OutputRole role);
        EndpointLevel ReadCurrentLevel(AudioDirection direction,string expectedId,bool renderMeter);
        bool SetCurrentLevel(AudioDirection direction,string expectedId,int? volume,bool? muted);
    }

    internal static class AudioEndpointSwitch {
        internal static bool Valid(AudioDirection direction) {
            return direction==AudioDirection.Playback || direction==AudioDirection.Recording;
        }
        internal static bool ApplyCurrentLevel(IAudioEndpointControls audio,AudioDirection direction,string id,int? volume,bool? mute) {
            if(audio==null || !Valid(direction) || String.IsNullOrEmpty(id) || (!volume.HasValue && !mute.HasValue) ||
                (volume.HasValue && (volume.Value<0 || volume.Value>100))) return false;
            var before=audio.ReadEndpoints(direction);
            if(before==null || !before.IsCurrent(id) || !before.Devices.Any(d=>AudioSwitch.Equal(d.Id,id))) return false;
            if(!audio.SetCurrentLevel(direction,id,volume,mute)) return false;
            var after=audio.ReadEndpoints(direction);
            if(after==null || !after.IsCurrent(id) || !after.Devices.Any(d=>AudioSwitch.Equal(d.Id,id))) return false;
            var actual=audio.ReadCurrentLevel(direction,id,false);
            return actual!=null && (!volume.HasValue || actual.Volume>=0 && Math.Abs(actual.Volume-volume.Value)<=1) &&
                (!mute.HasValue || actual.Muted==mute.Value);
        }
        internal static bool Select(IAudioEndpointControls audio,AudioDirection direction,string id) {
            if (!Valid(direction) || String.IsNullOrEmpty(id)) return false;
            var before=audio.ReadEndpoints(direction);
            if (!before.Devices.Any(d=>AudioSwitch.Equal(d.Id,id))) return false;
            if (!AudioSwitch.Equal(before.Console,id)) audio.SetEndpointDefault(direction,id,OutputRole.Console);
            if (!AudioSwitch.Equal(before.Multimedia,id) && !AudioSwitch.Equal(audio.ReadEndpoints(direction).Multimedia,id))
                audio.SetEndpointDefault(direction,id,OutputRole.Multimedia);
            for(int i=0;i<5;i++) {
                if(audio.ReadEndpoints(direction).IsDefault(id)) return true;
                if(i<4) Thread.Sleep(35);
            }
            return false;
        }
    }
}

