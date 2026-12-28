"""R6 resource lifecycle regression: synthetic processes only, never opens hardware."""
import sys
import time
import unittest
from pathlib import Path
from types import SimpleNamespace

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "backend" / "engine"))
import server
from isolation import ReaderProcess

ECHO = ('import json,sys\n'
        'for line in sys.stdin:\n'
        ' c=json.loads(line); print(json.dumps({"sequence":c["sequence"],"echo":c.get("echo")}),flush=True)\n')


class Slot:
    def __init__(self):
        self.process = object()
        self.pending = None
        self.quarantined = False
        self.closes = 0

    def close(self):
        self.closes += 1
        self.process = None


def engine_with_empty_secondary(factory=Slot):
    e = server.BatteryEngine(process_factory=factory)
    e.read_dpi = False
    e._affinity.update(topology=0, bluetooth=1)
    e._affinity["logitech|unit"] = 0
    e.by_provider["logitech|unit"] = {"device-a": {"provider": "logitech", "percent": 72}}
    e.health["logitech|unit"] = {"state": "ok", "deviceCount": 1}
    e.health["bluetooth"] = {"state": "no_devices", "deviceCount": 0, "reason": "no_device"}
    e._empty_reader_evidence.add("bluetooth")
    return e


class ParkingTests(unittest.TestCase):
    def test_two_rounds_and_keep_live_topology(self):
        e = engine_with_empty_secondary()
        baseline = dict(e.by_provider)
        e._isolated_poll = lambda *a, **kw: {"errors": [], "complete": True}
        e.poll(force=True, park_empty_readers=True, read_dpi=False)
        self.assertEqual(e.children[1].closes, 0)
        e.poll(force=True, park_empty_readers=True, read_dpi=False)
        self.assertEqual(e.children[1].closes, 1)
        self.assertEqual(e.children[0].closes, 0)
        self.assertEqual(e.by_provider, baseline)
        self.assertEqual(e._affinity["bluetooth"], 1)
        e.poll(force=True, park_empty_readers=True, read_dpi=False)
        self.assertEqual(e.children[1].closes, 1)

    def test_fail_closed(self):
        cases = {
            "dpi": lambda e: setattr(e, "read_dpi", True),
            "pending_bluetooth": lambda e: setattr(e, "_bluetooth_slot", 1),
            "pending_request": lambda e: setattr(e.children[1], "pending", (1, 99)),
            "quarantined": lambda e: setattr(e.children[1], "quarantined", True),
            "deferred": lambda e: e._deferred.add("bluetooth"),
            "failed": lambda e: e.failures.update(bluetooth=1),
            "retry": lambda e: e.retry_after.update(bluetooth=99),
            "candidate": lambda e: e.health["bluetooth"].update(reason="no_measurement"),
            "unknown_evidence": lambda e: e._empty_reader_evidence.clear(),
            "live_group": lambda e: e.by_provider.update(bluetooth={"b":{"percent":42}}),
            "historical": lambda e: e.previous.update(b={"provider":"bluetooth","measurementState":"cached"}),
            "physical": lambda e: e._affinity.update({"standard_hid|x":1}),
            "topology": lambda e: e._affinity.update(topology=1),
            "package": lambda e: setattr(e, "package_smoke", True),
            "direct": lambda e: setattr(e, "_direct", True),
        }
        for name, mutate in cases.items():
            with self.subTest(name=name):
                e = engine_with_empty_secondary()
                e._park_unused_reader({"errors":[]})
                mutate(e)
                e._park_unused_reader({"errors":[]})
                e._park_unused_reader({"errors":[]})
                self.assertEqual(e.children[1].closes, 0)
        e = engine_with_empty_secondary()
        for _ in range(3):
            e._park_unused_reader({"errors":["backend: timeout"]})
        self.assertEqual(e.children[1].closes, 0)

    def test_confirmed_empty_not_unavailable(self):
        for name, lines, expected in [
            ("airpods_ble", ["no connected Apple audio device"], True),
            ("airpods_ble", ["Apple audio enumeration failed"], False),
            ("airpods_ble", [], False),
            ("airpods_ble", ["BLE passive scan unavailable; backing off"], False),
            ("phone_link", ["no connected Phone Link card"], True),
            ("phone_link", ["Phone Link card path unavailable"], False),
            ("xinput", [], True),
            ("xinput", ["slot 0: battery query failed"], False),
        ]:
            with self.subTest(name=name, lines=lines):
                obj = SimpleNamespace(name=name, diagnostics=lambda:lines,_functions=object())
                self.assertEqual(server._confirmed_empty_system_reader(obj, []), expected)
                self.assertFalse(server._confirmed_empty_system_reader(obj, [object()]))
        self.assertFalse(server._confirmed_empty_system_reader(SimpleNamespace(name="xinput", diagnostics=lambda:[], _functions=None), []))
        for timeout, shown, expected in [(False,{},True),(True,{},False),(False,{"b":1},False)]:
            self.assertEqual(server._confirmed_empty_system_reader(SimpleNamespace(name="bluetooth", _query_timed_out=timeout, _shown=shown), []), expected)
        self.assertFalse(server._confirmed_empty_system_reader(SimpleNamespace(name="standard_hid"), []))

    def test_manager_evidence_cleared_on_failure_and_unconfirmed(self):
        e = engine_with_empty_secondary()
        e._failure("bluetooth","bluetooth","timeout")
        self.assertNotIn("bluetooth",e._empty_reader_evidence)
        e._accept("bluetooth","bluetooth",[],server.utcnow(),idle_safe=True)
        self.assertIn("bluetooth",e._empty_reader_evidence)
        e._accept("bluetooth","bluetooth",[],server.utcnow())
        self.assertNotIn("bluetooth",e._empty_reader_evidence)

    def test_real_child_lifetime_and_reopen(self):
        e = engine_with_empty_secondary(lambda: ReaderProcess([sys.executable,"-B","-u","-c",ECHO]))
        try:
            a,b=e.children
            for child in (a,b):
                child.start({"echo":1},3)
                deadline=time.monotonic()+3
                while True:
                    result=child.result()
                    if result is not None: break
                    self.assertLess(time.monotonic(),deadline)
                    time.sleep(.01)
                self.assertEqual(result["echo"],1)
            old=b.process
            a_pid=a.process.pid
            e._park_unused_reader({"errors":[]})
            e._park_unused_reader({"errors":[]})
            self.assertIsNone(b.process)
            self.assertIsNotNone(old.poll())
            self.assertEqual(a.process.pid,a_pid)
            b.start({"echo":2},3)
            self.assertNotEqual(b.process.pid,old.pid)
            deadline=time.monotonic()+3
            while True:
                result=b.result()
                if result is not None: break
                self.assertLess(time.monotonic(),deadline)
                time.sleep(.01)
            self.assertEqual(result["echo"],2)
        finally:
            e.close()


if __name__ == "__main__":
    unittest.main(verbosity=2)
