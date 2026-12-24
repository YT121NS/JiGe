import sys
from pathlib import Path
from types import SimpleNamespace

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "backend" / "engine"))
from server import BatteryEngine, utcnow, CHARGING_TWINS, _JIGE_GUARDED_NAMES, jige_charging_connections
import topology

e = BatteryEngine(providers=[], probe_families=False)
try:
    a = "pnp:usb\\vid_1234&pid_4567\\unit_a"
    b = "pnp:usb\\vid_1234&pid_4567\\unit_b"
    pa = "hid#vid_1234&pid_4567#a"
    pb = "hid#vid_1234&pid_4567#b"
    e._inventory_groups = {a:[dict(vendor_id=0x1234,product_id=0x4567,path=pa)],
                           b:[dict(vendor_id=0x1234,product_id=0x4567,path=pb)]}
    for key, physical in (("device-a",a),("device-b",b)):
        e.physical_by_id[key]=physical
        e.provider_by_id[key]="test_provider"
        e.by_provider[key]={key:dict(id=key, name=key, kind="mouse", provider="test_provider",
            percent=55, measurementState="cached", confirmedAtUtc=utcnow(), physicalId=key)}
    paths={pa,pb}
    e._hidlist=SimpleNamespace(interface_paths=lambda: paths)
    original_parent=topology.usb_parent
    topology.usb_parent=lambda path: b if path==pb else a
    try:
        assert len(e._snapshot()["devices"])==2
        paths=None
        assert len(e._snapshot()["devices"])==2, "Enumeration failure must retain rows"
        paths={pb}
        rows=e._snapshot()["devices"]
        assert [r["id"] for r in rows]==["device-b"], rows
        assert rows[0]["vendorId"]==0x1234
        paths=set()
        assert e._snapshot()["devices"]==[]
    finally:
        topology.usb_parent=original_parent
    print("PASS same-model physical removal, cached removal, failed enumeration")
finally:
    e.close()

# Exercise every declared pair, without sending any hardware requests.
def live_row(key, identity, name, charging=False, percent=65):
    return dict(id=key, physicalId=key, name=name, kind="mouse",
                vendorId=identity[0], productId=identity[1], percent=percent,
                measurementState="current", fresh=True, connectionState="connected",
                charging=charging)


for cable, receiver in CHARGING_TWINS.items():
    name = next(iter(sorted(_JIGE_GUARDED_NAMES[cable]))) if cable in _JIGE_GUARDED_NAMES else "declared model"
    radio = live_row("radio", receiver, name)
    wired = live_row("cable", cable, name, True)
    before, _ = jige_charging_connections([radio], {})
    inserted, _ = jige_charging_connections([radio, wired], {})
    cable_only, _ = jige_charging_connections([wired], {})
    removed, _ = jige_charging_connections([radio], {})
    assert len(before) == len(inserted) == len(cable_only) == len(removed) == 1
    assert before[0]["displayId"] == inserted[0]["displayId"] == cable_only[0]["displayId"] == removed[0]["displayId"]
    assert inserted[0]["id"] == "cable" and inserted[0]["charging"] is True
    assert removed[0]["id"] == "radio" and removed[0]["charging"] is False
    distinct = dict(wired, percent=20)
    assert len(jige_charging_connections([radio, distinct], {})[0]) == 2
    groups = {key: [dict(vendor_id=receiver[0], product_id=receiver[1])] for key in ("a", "b")}
    assert not jige_charging_connections([radio], groups)[0][0].get("displayId")
    if cable in _JIGE_GUARDED_NAMES:
        assert not jige_charging_connections([dict(radio, name="different model")], {})[0][0].get("displayId")
assert not jige_charging_connections([live_row("unknown", (0x1234, 0x5678), "unknown")], {})[0][0].get("displayId")
print(f"PASS {len(CHARGING_TWINS)} declared cable/receiver pairs, ambiguity and unknown-device guards")
