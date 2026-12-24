"""Synthetic MyFinder beta.2 migration checks. Never open HID or BLE."""
import sys
from pathlib import Path
import importlib
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"backend"/"engine"))
import families,server,catalog,hid_guard
from providers import blackshark_joybuds_ble as joy,saitek_rat9 as rat,pulsar,fa6x_passive as fa,driver_queries
assert len(families.load())==64
assert len(catalog.load_catalog()["readers"])==134
for n,c in server.PROVIDERS:
    assert getattr(importlib.import_module("providers."+n),c)
for n,vid,pid in [("blackshark_joybuds_ble",0x3654,0x4255),("saitek_rat9",0x0738,0x1709)]:
    assert server.recognized_candidate_count(n,[{"vendor_id":vid,"product_id":pid}])==1
    assert not server.recognized_candidate_count(n,[{"vendor_id":vid,"product_id":pid+1}])
assert "blackshark_joybuds_ble" in hid_guard.PASSIVE_READ_ONLY_PROVIDERS
assert "saitek_rat9" in hid_guard.SYSTEM_NON_HID_PROVIDERS
def advert(identity,values):return joy.HEADER_PREFIX+identity+b"\x02"+bytes(values)
a=joy.parse_joybuds_advert(advert(b"123456",[0xE4,94,77]))
assert (a.left,a.right,a.case,a.left_charging)==(100,94,77,True)
assert joy.parse_joybuds_advert(advert(b"123456",[101,94,77])) is None
assert joy.parse_joybuds_advert(advert(b"123456",[0,0,0])) is None
q=joy.BlackSharkJoyBudsBleProvider(hid_probe=lambda vid:[],advert_scanner=lambda:[],clock=lambda:100,wall_clock=lambda:1000)
q.on_advert(1,-50,advert(b"123456",[80,90,70]))
assert q._pick_best(100).left==80
q.on_advert(2,-51,advert(b"654321",[60,90,70]))
assert q._pick_best(100) is None
q._find_dongles=lambda:["a","b"]
assert q.poll()==[]
assert rat.parse_battery_reply(bytes([82,0]))==82 and rat.parse_battery_reply(bytes([101,0])) is None
vals=iter([0,0]); assert rat._read_battery_with_debounce("fake",lambda _:next(vals),lambda _:None)==("offline",None)
vals=iter([0,82]); assert rat._read_battery_with_debounce("fake",lambda _:next(vals),lambda _:None)==("reading",82)
assert (0x3554,0xFB63) in pulsar.STRICT_COMPX_IDS and 0xF5A9 in pulsar.PIDS[0x3554]
assert fa.parse_in9_pro_fa60_battery(bytes([3,0x42,0x40,1,72]))==72
assert fa.parse_in9_pro_fa60_battery(bytes([3,0x42,0x40,3,72])) is None
assert fa.parse_sc680_fa60_battery(bytes([3,0x91,0x40,1,77]))==77
assert (0x3837,0x200E) in driver_queries.IDENTITIES
assert "g2_max" in driver_queries.CONFIRMED_PROTOCOLS
# Keep both original Rainy75 guard checks and existing F1 route.
engine=Path(server.__file__).parent
assert (engine/"hid_guard.py").read_text("utf-8").count("Rainy75 hardware access suspended")==2
assert "vid_320f" in (engine/"providers/hidlist.py").read_text("utf-8").lower()
assert "_jige_f1_ids" in (engine/"server.py").read_text("utf-8")
print("PASS MyFinder beta.2 catalogue, provider imports, scoped candidates, reply parsing, ambiguous BLE rejection, unchanged Rainy75/F1 guards")
