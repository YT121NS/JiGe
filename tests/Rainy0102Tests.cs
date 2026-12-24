using System;
using System.Linq;

namespace JiGe {
    internal static class Rainy0102Tests {
        static void Check(bool ok,string msg) {
            if(!ok)throw new Exception(msg);
            Console.WriteLine("PASS "+msg);
        }
        static Port Make(ushort version,string mi,string col) {
            return new Port {Path=@"\\?\hid#vid_320f&pid_5088&"+mi.ToLowerInvariant()+"&"+col+"#device",
                Id=Battery.Keyboard,Mi=mi,Version=version,Page=0xff1c,Usage=0x92,Input=64,Output=64,
                InIds="04",OutIds="04"};
        }
        static int Main() {
            try {
                Check(!Rainy0102.PauseForGame(false,false) && Rainy0102.PauseForGame(true,false) &&
                    Rainy0102.PauseForGame(false,true),"Rainy polling is paused only by manual mode or a configured game, not generic fullscreen");

                var scan=new Snapshot();
                var receiver=scan.Get(Battery.Keyboard);
                receiver.UsbCount=1; receiver.Product="Wireless Gaming Keyboard";
                var exact=Make(0x0102,"MI_01","col04");
                receiver.Ports.Add(exact);
                Check(Rainy0102.Candidate(scan)==exact && !Rainy0102.Same(exact,null) && !Rainy0102.Same(exact,exact.Path+"other") &&
                    Rainy0102.Same(exact,exact.Path),"0102 route is bound to one explicitly confirmed receiver path");
                Check(!Rainy0102.Exact(Make(0x0101,"MI_01","col04")) && !Rainy0102.Exact(Make(0x0102,"MI_02","col04")) &&
                    !Rainy0102.Exact(Make(0x0102,"MI_01","col03")),"0101 and wrong HID collections are blocked");
                exact.OutIds="04,05"; Check(Rainy0102.Candidate(scan)==null,"Unexpected report IDs are blocked"); exact.OutIds="04";
                receiver.Ports.Add(exact); Check(Rainy0102.Candidate(scan)==null,"Multiple eligible interfaces are blocked"); receiver.Ports.RemoveAt(1);
                receiver.UsbCount=2; Check(Rainy0102.Candidate(scan)==null,"Multiple receiver USB instances are blocked"); receiver.UsbCount=1;
                scan.Get(Battery.RainyWired).UsbCount=1; Check(Rainy0102.Candidate(scan)==exact,"Host cable coexistence does not block the confirmed wireless endpoint"); scan.Get(Battery.RainyWired).UsbCount=0;
                string profile=Rainy0102.Fingerprint(exact);
                receiver.UsbCount=0;
                Check(!Rainy0102.Confirmed(Rainy0102.Candidate(scan),profile),"Removing receiver clears present state without discarding saved consent");
                receiver.UsbCount=1;
                Check(Rainy0102.Confirmed(Rainy0102.Candidate(scan),profile),"Replugging the same 0102 endpoint recovers saved consent");
                var moved=Make(0x0102,"MI_01","col04"); moved.Path+="other";
                Check(!Rainy0102.Confirmed(moved,profile) && !Rainy0102.Confirmed(exact,""),"Changed HID path or disabled consent never auto-enables");
                Check(Rainy0102.RecheckAt(1200,-1)==1200 && Rainy0102.RecheckAt(6000,5000)==35000 &&
                    Rainy0102.RecheckAt(36000,5000)==36000,"Reconnect and cable refresh respect 30-second safety floor while first or overdue check can run immediately");
                scan.Skipped=1; Check(Rainy0102.Candidate(scan)==null,"Incomplete enumeration blocks the wireless write path");
                var utc=DateTime.UtcNow;
                var reply=Rainy0102.Request();
                Check(reply.Length==64 && reply.Take(5).SequenceEqual(new byte[]{4,0x20,0,0x1a,6}) && reply.Skip(5).All(x=>x==0)
                    && Rainy0102.Parse(reply,utc)==null,"Exact validated request and echoed request rejected");
                reply[8]=72;
                var unplugged=Rainy0102.Parse(reply,utc);
                Check(unplugged.Level=="72%" && unplugged.Charge=="未充电" && unplugged.MeasuredAtUtc==utc ,"Measured unplugged frame stays live with its real charge flag");
                reply[9]=1;
                var charging=Rainy0102.Parse(reply,utc);
                Check(charging.Charge=="充电中" ,"Only the verified charge byte displays charging");
                reply[9]=4; Check(Rainy0102.Parse(reply,utc).Charge=="未知","Unknown charging byte not inferred");
                reply[8]=101; Check(Rainy0102.Parse(reply,utc)==null,"Invalid battery percentage rejected");
                reply[8]=72; reply[1]=0; Check(Rainy0102.Parse(reply,utc)==null,"Missing checksum prefix rejected");
                reply=Rainy0102.Request(); reply[3]=0xff;
                var offline=Rainy0102.Parse(reply,utc);
                var tile=new WidgetDevice(Widget.RainyDisplayId,"Rainy75");
                tile.Apply(true,charging,utc); tile.ConfirmLinkLost(utc.AddSeconds(1));
                Check(offline.Online=="未响应" && !tile.Visible && Rainy0102.Parse(null,utc)==null,"Explicit FF drops the existing tile, timeout is not an offline frame");
                reply[3]=0x1a;reply[8]=73;
                tile.Apply(true,Rainy0102.Parse(reply,utc.AddSeconds(2)),utc.AddSeconds(2));
                Check(tile.Visible && tile.Last.Level=="73%" && !tile.Charging,"New verified wireless reply recovers the same widget tile");
                return 0;
            } catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
        }
    }
}
