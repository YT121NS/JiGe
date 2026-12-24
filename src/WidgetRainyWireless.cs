using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JiGe {
    internal sealed partial class Widget {
        string rainyProfile,rainyConfirmedPath;
        CancellationTokenSource rainyCancellation;
        readonly Stopwatch rainySchedule=Stopwatch.StartNew();

        long rainyNextAt,rainyLastCommand=-1;
        bool rainyCableSeen,rainyTopologyRunning,rainyTopologyQueued;
        Snapshot rainyLatestScan;
        string rainyWirelessStatus;
        void InitRainyWireless() { rainyProfile=Rainy0102.LoadProfile(); }
        void StopRainyWireless() {
            rainyConfirmedPath=null;
            rainyWirelessStatus=null;
            if(rainyCancellation!=null)rainyCancellation.Cancel();
            if(!closing && !IsDisposed)ClearRainyWirelessDisplay(DateTime.UtcNow);
        }
        void ClearRainyWirelessDisplay(DateTime now) {
            var d=devices.FirstOrDefault(x=>x.Id==RainyDisplayId && x.Last!=null &&
                (x.Last.Source==Rainy0102.Source || x.Last.Source==Rainy0102.LastSource || x.Pending));
            if(d!=null) { d.Apply(false,null,now); UpdateBatteryDisplay(); }
        }
        async void QueueRainyTopology() {
            if(closing || String.IsNullOrEmpty(rainyProfile))return;
            rainyTopologyQueued=true;
            if(rainyTopologyRunning)return;
            rainyTopologyRunning=true;
            try {
                do {
                    rainyTopologyQueued=false;
                    await Task.Delay(120);
                    if(closing || IsDisposed)return;
                    var scan=await Task.Run(()=>WindowsProbe.Scan());
                    if(closing || IsDisposed)return;
                    ObserveRainyWireless(scan,DateTime.UtcNow);
                    TickRainyWireless(DateTime.UtcNow);
                } while(rainyTopologyQueued && !closing);
            } catch(Win32Exception) {} finally {rainyTopologyRunning=false;}
        }
        WidgetDevice RainyTile() {
            var d=devices.FirstOrDefault(x=>x.Id==RainyDisplayId);
            if(d==null){d=new WidgetDevice(RainyDisplayId,"Rainy75"){Kind="keyboard"};devices.Add(d);}
            d.VidPid=Battery.Keyboard;d.Transport="2.4G 接收器";
            return d;
        }
        void ObserveRainyWireless(Snapshot scan,DateTime now) {
            if(scan==null || scan.Skipped!=0 || String.IsNullOrEmpty(rainyProfile))return;
            if(rainyLatestScan!=null && rainyLatestScan.Time>scan.Time)return;
            rainyLatestScan=scan;
            var p=Rainy0102.Candidate(scan);
            string path=Rainy0102.Confirmed(p,rainyProfile)?p.Path:null;
            bool cable=scan.Get(Battery.RainyWired).UsbCount>0;
            bool changed=!String.Equals(path,rainyConfirmedPath,StringComparison.OrdinalIgnoreCase);
            if(changed && rainyCancellation!=null)rainyCancellation.Cancel();
            if(changed || cable!=rainyCableSeen)
                rainyNextAt=Rainy0102.RecheckAt(rainySchedule.ElapsedMilliseconds,rainyLastCommand);
            rainyCableSeen=cable;
            rainyConfirmedPath=path;
            if(changed && path==null) {
                ClearRainyWirelessDisplay(now);
                rainyWirelessStatus=scan.Get(Battery.Keyboard).UsbCount==0?"等待已确认接收器重连":"当前接口与已核对接收器不匹配";
            } else if(changed) {
                rainyWirelessStatus="已连接，正在读电量";
                RainyTile().ShowRainyWaiting(rainyWirelessStatus);
                UpdateBatteryDisplay();
            }
        }
        async void TickRainyWireless(DateTime now) {
            ObserveRainyWireless(lastScan,now);
            if(rainyConfirmedPath==null)return;
            if(closing)return;
            // Generic fullscreen is not necessarily a game. Only a user-selected
            // game or manual game mode pauses the confirmed keyboard's route.
            if(Rainy0102.PauseForGame(forceGame,
                GameModeDetector.IsGameForeground(Handle,notificationOptions.GameProcesses,false))) {
                rainyWirelessStatus="主动游戏模式暂停无线读取";
                if(rainyCancellation!=null)rainyCancellation.Cancel();
                return;
            }
            if(rainyCancellation!=null || closing || rainySchedule.ElapsedMilliseconds<rainyNextAt ||
                !Rainy0102.Same(Rainy0102.Candidate(rainyLatestScan),rainyConfirmedPath))return;

            rainyWirelessStatus="正在等待接收器回复";
            var path=rainyConfirmedPath;
            var profile=rainyProfile;
            var cancellation=new CancellationTokenSource();
            var token=cancellation.Token;
            rainyCancellation=cancellation;
            // Skipped requests do not move the safety interval for issued writes.
            rainyNextAt=rainySchedule.ElapsedMilliseconds+2000;
            long issued=-1;
            Reading result=null;
            try { result=await Task.Run(()=>Rainy0102.Read(path,profile,token,()=>issued=rainySchedule.ElapsedMilliseconds)); }
            catch(OperationCanceledException) {}
            catch(Win32Exception) {result=new Reading("无线接口暂不可读");}
            finally {
                if(issued>=0) {
                    rainyLastCommand=issued;
                    rainyNextAt=Rainy0102.RecheckAt(rainySchedule.ElapsedMilliseconds,rainyLastCommand);
                }
                rainyCancellation=null;
                cancellation.Dispose();
            }
            if(closing || IsDisposed || token.IsCancellationRequested || result==null ||
                !String.Equals(path,rainyConfirmedPath,StringComparison.OrdinalIgnoreCase) ||
                !Rainy0102.Same(Rainy0102.Candidate(rainyLatestScan),path))return;
            var stamp=DateTime.UtcNow;
            rainyWirelessStatus=WidgetDevice.HasLevel(result)?result.Level+" · "+result.Charge:result.Note;
            var d=devices.FirstOrDefault(x=>x.Id==RainyDisplayId);
            if(WidgetDevice.HasLevel(result)) {
                RainyTile().Apply(true,result,result.MeasuredAtUtc.Value);
            } else if(result.Online=="未响应") {
                if(d!=null)d.ConfirmLinkLost(stamp);
            } else if(d!=null && d.Pending) {
                d.ShowRainyWaiting("已连接，等待重试");
            } else if(d!=null && d.Last!=null && d.Last.Source==Rainy0102.Source) {
                var prev=d.Last;
                d.Apply(true,new Reading(result.Note){Level=prev.Level,Cached=true,
                    Source=Rainy0102.LastSource,MeasuredAtUtc=prev.MeasuredAtUtc},prev.MeasuredAtUtc.GetValueOrDefault(stamp));
            }
            UpdateBatteryDisplay();
        }
    }
}
