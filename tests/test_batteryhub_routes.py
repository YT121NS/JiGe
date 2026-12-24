"""Offline BatteryHub hand-off fixtures; no engine launch or device I/O."""
import hashlib
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"backend"/"engine"))

import batteryhub_routes as routes
import server


def opaque(key):
    return "device-"+hashlib.sha256(key.encode("utf-8")).hexdigest()[:24]


def receiver(pid=0xC001, vid=0x36F9, instance="unit-a", col="01", page=0xFF90, usage=1, **attrs):
    model="XIBERIA K03S Wireless 7.1" if pid==0xC001 else "XIBERIA K03S"
    row=dict(vendor_id=vid,product_id=pid,product_string=model,usage_page=page,usage=usage,
             physical_id=rf"pnp:usb\vid_{vid:04x}&pid_{pid:04x}\{instance}",
             path=rf"\\?\hid#vid_{vid:04x}&pid_{pid:04x}&mi_00&col{col}#{instance}#interface",
             input_report_length=64,output_report_length=64,input_report_sizes={"85":64},
             output_report_sizes=None,output_constant_only=True)
    row.update(attrs)
    return row


class BatteryHubRoutingTests:
    def assertEqual(self,left,right):
        assert left==right, (left,right)

    def assertFalse(self,value):
        assert not value, value

    def assertTrue(self,value):
        assert value

    def assertNotIn(self,needle,value):
        assert needle not in value, (needle,value)

    def match(self,*rows,**options):
        return routes.proved_candidates(rows,opaque,**options)

    def test_both_known_interfaces(self):
        a=receiver()
        b=receiver(0xF016,instance="unit-b")
        matches=self.match(a,b)
        self.assertEqual(["xiberia:c001","xiberia:f016"],[x["expectedKey"] for x in matches])
        self.assertEqual(opaque(a["physical_id"]),matches[0]["physicalId"])
        self.assertEqual("headset",matches[0]["expectedKind"])
        self.assertEqual("XIBERIA K03S",matches[0]["product"])
        self.assertNotIn("unit-a",str(matches))

    def test_unknown_identity_and_unsupported_k03s_variant(self):
        self.assertFalse(self.match(receiver(product_string="S21 Wireless 7.1")))
        self.assertFalse(self.match(receiver(0x4801,vid=0x10D6)))
        self.assertFalse(self.match(receiver(0xF017)))
        self.assertFalse(self.match(receiver(physical_id="collection:unknown")))

    def test_wrong_shape_or_name_never_routes(self):
        self.assertFalse(self.match(receiver(input_report_sizes=None)))
        self.assertFalse(self.match(receiver(output_report_length=63)))
        self.assertFalse(self.match(receiver(input_report_sizes={"65":64})))
        self.assertFalse(self.match(receiver(path=r"\\?\hid#vid_046d&pid_c547#unit#interface")))
        self.assertFalse(self.match(receiver(),receiver(col="02",usage=1,input_report_length=2)))
        self.assertEqual({0xF001,0xF002,0xF008,0xF016,0xC001},routes._RUST_XIBERIA_PIDS)

    def test_duplicate_and_mixed_roots_are_rejected(self):
        row=receiver()
        self.assertFalse(self.match(row,receiver(instance="unit-b")))
        self.assertFalse(self.match(row,receiver(col="02")))
        self.assertFalse(self.match(row,receiver(0xF016,col="02",physical_id=row["physical_id"])))
        self.assertFalse(self.match(row,row))
        f=receiver(0xF016)
        self.assertFalse(self.match(f,receiver(0xF016,col="02",page=0xFF82)))

    def test_companion_outside_rust_predicate_is_fine(self):
        self.assertTrue(self.match(receiver(),receiver(col="02",page=0xFF82)))
        self.assertTrue(self.match(receiver(0xF016),receiver(0xF016,col="02",page=0x000C)))

    def test_disabled_and_vendor_busy_suppress_proved_route(self):
        self.assertFalse(self.match(receiver(),disabled=lambda family,root: True))
        seen=[]
        def busy(names):
            seen.extend(names)
            return True
        self.assertFalse(self.match(receiver(),vendor_busy=busy))
        self.assertTrue(seen)

    def test_exact_proof_is_independent_from_diagnostic_limit(self):
        rows=[receiver(0x0100+i,vid=0x0300,instance="other-"+str(i)) for i in range(18)]
        row=receiver()
        rows.append(row)
        diagnostics=server.unadapted_devices(rows,{})
        self.assertEqual(16,len(diagnostics))
        self.assertNotIn(row["product_id"],[d["productId"] for d in diagnostics])
        self.assertEqual(1,len(self.match(*rows)))
        self.assertEqual(16,len(routes.legacy_candidates(diagnostics)))

    def test_legacy_has_no_escape_around_exact_checks(self):
        diagnostics=[{"vendorId":vid,"productId":pid} for vid,pid in (
            (0x36F9,0xC001),(0x36F9,0xF016),(0x10D6,0x4801),(0x36F9,0xF008))]
        self.assertEqual([{"vendorId":0x36F9,"productId":0xF008,"product":"","profile":"legacy"}],
                         routes.legacy_candidates(diagnostics))

    def test_complete_snapshot_handoff_does_not_depend_on_history(self):
        engine=server.BatteryEngine(providers=[],package_smoke=True,probe_families=False)
        row=receiver()
        history_id=opaque(row["physical_id"])
        self.assertEqual([],server.unadapted_devices([row],{"old":{"physicalId":history_id}}))
        engine.previous={"old":{"physicalId":history_id}}
        partial=engine._snapshot(complete=False,unadapted_inventory=[row])
        self.assertNotIn("batteryHubRoutingVersion",partial)
        self.assertNotIn("batteryHubCandidates",partial)
        complete=engine._snapshot(unadapted_inventory=[row])
        self.assertEqual(1,complete["batteryHubRoutingVersion"])
        self.assertEqual("xiberia:c001",complete["batteryHubCandidates"][0]["expectedKey"])
        none=engine._snapshot()
        self.assertFalse(any(item["profile"]!="legacy" for item in none["batteryHubCandidates"]))


if __name__=="__main__":
    fixture=BatteryHubRoutingTests()
    checks=[name for name in dir(fixture) if name.startswith("test_")]
    for name in checks:
        getattr(fixture,name)()
    print(f"{len(checks)} BatteryHub routing tests passed")



