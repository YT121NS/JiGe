using System;
using System.Collections.Generic;
using System.Linq;

namespace JiGe {
    internal static class DpiCoordinator {
        // The synthetic F1 receiver card is already known to lack a DPI protocol in
        // both shipped engines. Do not warm another complete reader pool for it.
        // Never infer unsupported from a missing/failed battery reading, unknown
        // model, a vendor name, or an arbitrary physical device.
        internal static bool SkipKnownUnsupportedF1(WidgetDevice device) {
            return device!=null && device.Kind=="mouse" && device.Id==F1Activity.DisplayId &&
                (String.IsNullOrEmpty(device.VidPid) || device.VidPid==Battery.F1 || device.VidPid==Battery.Mouse);
        }

        internal static DpiMouse ForCard(IEnumerable<DpiMouse> targets,string cardId,string vidPid) {
            var exact=targets.Where(d=>d.Id==cardId).ToArray();
            if(exact.Length!=0) return exact.Length==1?exact[0]:null;
            // A card with a synthetic ID can use its unique receiver only.
            // Never fall back from a concrete physical ID to another mouse.
            if(String.IsNullOrEmpty(vidPid) || String.IsNullOrEmpty(cardId) || cardId.StartsWith("device-")) return null;
            var same=targets.Where(d=>String.Equals(d.VidPid,vidPid,StringComparison.OrdinalIgnoreCase)).ToArray();
            return same.Length==1?same[0]:null;
        }
        internal static Dictionary<string,object> ApplyStageResult(Dictionary<string,object> previous,
            Dictionary<string,object> reply,DpiMouse selected,int index) {
            var result=DpiMouse.ObjectField(reply,"dpiResult");
            bool confirmed=result!=null && BackendReader.Flag(result,"success") &&
                !BackendReader.Flag(result,"outcomeUnknown") &&
                BackendReader.Str(result,"confirmedDpi")==selected.Stages[index].ToString();
            var rows=BackendReader.Rows(previous,"devices").ToList();
            for(int i=0;i<rows.Count;i++) {
                var row=rows[i];
                bool fallback=BackendReader.Str(row,"engine")=="BatteryHub";
                bool target=BackendReader.Str(row,"id")==selected.Id &&
                    fallback==(selected.Engine=="BatteryHub");
                if(!target && !(fallback && selected.Engine=="BatteryHub")) continue;
                if(target && confirmed && !fallback) {
                    var updated=BackendReader.Rows(reply,"devices").FirstOrDefault(r=>
                        BackendReader.Str(r,"id")==selected.Id && BackendReader.Str(r,"engine")!="BatteryHub");
                    var mouse=updated==null?null:DpiMouse.FromSnapshot(new Dictionary<string,object>{{"devices",new[]{updated}}}).FirstOrDefault();
                    if(mouse!=null && mouse.Current==selected.Stages[index]) { rows[i]=updated; continue; }
                }
                var copy=new Dictionary<string,object>(row);
                var old=DpiMouse.ObjectField(row,"dpi");
                if(old==null) continue;
                var dpi=new Dictionary<string,object>(old);
                dpi["canSet"]=false;
                dpi["targetToken"]=null;
                if(target) {
                    dpi["current"]=confirmed?(object)selected.Stages[index]:null;
                    dpi["activeStageIndex"]=confirmed?index:-1;
                }
                copy["dpi"]=dpi;
                rows[i]=copy;
            }
            var snapshot=new Dictionary<string,object>(previous);
            snapshot["dpiWriteConfirmed"]=confirmed;
            snapshot["devices"]=rows;
            return snapshot;
        }

        internal static Dictionary<string,object> RefreshFallback(Dictionary<string,object> previous,
            Dictionary<string,object> reply) {
            var snapshot=new Dictionary<string,object>(previous);
            var fresh=BackendReader.Rows(reply,"devices").ToArray();
            snapshot["devices"]=BackendReader.Rows(previous,"devices").Select(row=>
                BackendReader.Str(row,"engine")=="BatteryHub"?
                    fresh.FirstOrDefault(r=>BackendReader.Str(r,"engine")=="BatteryHub" &&
                        BackendReader.Str(r,"id")==BackendReader.Str(row,"id"))??row:row).ToArray();
            return snapshot;
        }
        static bool IsDpiVendor(string id) { return id.StartsWith("046D:") || id.StartsWith("1532:"); }

        internal static string[] BatteryHubCandidates(Dictionary<string,object> primary,Snapshot scan) {
            if (scan==null || scan.Skipped!=0) return new string[0];
            var mice=DpiMouse.FromSnapshot(primary).ToArray();
            return scan.Devices.Values.Where(d=>d.UsbCount==1 && IsDpiVendor(d.Id) &&
                (d.Ports.Any(p=>p.Page==1 && p.Usage==2) || mice.Any(m=>m.VidPid==d.Id)) &&
                mice.Count(m=>m.VidPid==d.Id)<=1 && !mice.Any(m=>m.VidPid==d.Id && m.CanSet))
                .Select(d=>d.Id).ToArray();
        }

        internal static Dictionary<string,object> Merge(Dictionary<string,object> primary,
            Dictionary<string,object> fallback,Snapshot scan) {
            var result=new Dictionary<string,object>(primary);
            var rows=BackendReader.Rows(primary,"devices").ToList();
            var candidates=new HashSet<string>(BatteryHubCandidates(primary,scan));
            foreach(var row in BackendReader.Rows(fallback,"devices")) {
                string vid=BackendReader.VidPid(row);
                if (!candidates.Contains(vid) || BackendReader.Str(row,"engine")!="BatteryHub") continue;
                var alternative=DpiMouse.FromSnapshot(new Dictionary<string,object>{{"devices",new[]{row}}}).FirstOrDefault();
                if (alternative==null || alternative.Current<0) continue;
                var existing=DpiMouse.FromSnapshot(primary).SingleOrDefault(m=>m.VidPid==vid);
                if (existing!=null && existing.Current>=0 && !alternative.CanSet) continue;
                // A unique USB route without a writable MyFinder target may use BatteryHub.
                rows.RemoveAll(r=>BackendReader.Str(r,"kind")=="mouse" && BackendReader.VidPid(r)==vid);
                rows.Add(row);
            }
            if(scan!=null && scan.Skipped==0) {
                foreach(var device in scan.Devices.Values.Where(d=>d.UsbCount==1 && d.Ports.Any(p=>p.Page==1 && p.Usage==2))) {
                    if(rows.Any(r=>BackendReader.Str(r,"kind")=="mouse" && BackendReader.VidPid(r)==device.Id)) continue;
                    var ids=device.Id.Split(':');
                    if(ids.Length!=2) continue;
                    ushort vendor,product;
                    if(!UInt16.TryParse(ids[0],System.Globalization.NumberStyles.HexNumber,null,out vendor) ||
                        !UInt16.TryParse(ids[1],System.Globalization.NumberStyles.HexNumber,null,out product)) continue;
                    rows.Add(new Dictionary<string,object> {
                        {"id","dpi-unavailable-"+device.Id.Replace(":","")},{"kind","mouse"},
                        {"name",String.IsNullOrEmpty(device.Product)?"鼠标":device.Product},
                        {"vendorId",vendor},{"productId",product}
                    });
                }
            }
            result["devices"]=rows;
            return result;
        }
    }
}

