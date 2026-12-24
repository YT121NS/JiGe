"""JiGe BatteryHub routing evidence, separate from public diagnostic inventory.

No device I/O. The narrow xiberia adapter consumes only a known bundled driver
and the same report-shape proof as a built-in MyFinder family. The old legacy
selection is copied from the existing bounded diagnostic list for compatibility.
"""
from collections import Counter
from functools import lru_cache
import json
from pathlib import Path
import re

import families
from topology import physical_groups

VERSION = 1
_XIBERIA = 0x36F9
_RUST_XIBERIA_PIDS = frozenset({0xF001, 0xF002, 0xF008, 0xF016, 0xC001})
_NEVER_ROUTE = {(0x10D6, 0x4801)}  # no matching BatteryHub read in the bundled driver
_MAX_CONFIG_BYTES = 8192
_MAX_PROFILES = 32
_MAX_LEGACY = 16
_FIELDS = {"id", "vendorId", "productId", "productString", "family", "product"}
_PROFILE_ID = re.compile(r"xiberia-[a-z0-9-]{1,40}\Z", re.ASCII)
_PUBLIC_ID = re.compile(r"device-[0-9a-f]{24}\Z", re.ASCII)


def _pair(row):
    return (row.get("vendor_id"), row.get("product_id"))


def _object(items):
    result = {}
    for key, value in items:
        if key in result:
            raise ValueError("duplicate key")
        result[key] = value
    return result


@lru_cache(maxsize=1)
def _profiles():
    config = Path(__file__).with_name("batteryhub_routes.json")
    try:
        with config.open("rb") as file:
            data = file.read(_MAX_CONFIG_BYTES + 1)
        if len(data) > _MAX_CONFIG_BYTES:
            return ()
        doc = json.loads(data, object_pairs_hook=_object)
        if not isinstance(doc, dict) or set(doc) != {"schema","profiles"} or type(doc["schema"]) is not int or doc["schema"] != VERSION:
            return ()
        rows = doc["profiles"]
        if not isinstance(rows, list) or len(rows) > _MAX_PROFILES:
            return ()
        for row in rows:
            if not isinstance(row, dict) or set(row) != _FIELDS:
                return ()
            if (type(row["vendorId"]) is not int or row["vendorId"] != _XIBERIA
                    or type(row["productId"]) is not int or row["productId"] not in _RUST_XIBERIA_PIDS
                    or not isinstance(row["id"], str) or not _PROFILE_ID.fullmatch(row["id"])):
                return ()
            for key in ("productString","family","product"):
                text = row[key]
                if not isinstance(text,str) or not text or len(text)>80 or not text.isprintable() or text.strip()!=text:
                    return ()
        if len({(r["vendorId"],r["productId"]) for r in rows})!=len(rows) or len({r["id"] for r in rows})!=len(rows):
            return ()
        return tuple(rows)
    except (OSError, ValueError, RecursionError):
        return ()


def _valid_physical(physical, vid, pid):
    parent = (rf"pnp:usb\\vid_{vid:04x}&pid_{pid:04x}(?:&rev_[0-9a-f]{{4}})?"
              rf"\\[^\\/\s\x00-\x1f]+")
    return isinstance(physical,str) and bool(re.fullmatch(parent,physical,re.I | re.ASCII))


def _hid_path(path, vid, pid):
    if isinstance(path,bytes):
        try:
            path = path.decode("utf-8")
        except UnicodeError:
            return ""
    if not isinstance(path,str) or "\0" in path:
        return ""
    path = path.casefold()
    if not re.match(r"^\\\\\?\\hid#vid_%04x&pid_%04x(?:&|#)" % (vid,pid),path):
        return ""
    return path


def _rust_candidate(row, pid):
    # Match the Rust driver's collection predicates, not just the narrower
    # MyFinder predicate, so Rust cannot pick a different collection.
    page, usage = row.get("usage_page"), row.get("usage")
    inbound, outbound = row.get("input_report_length"), row.get("output_report_length")
    if not all(type(x) is int for x in (page,usage,inbound,outbound)) or usage!=1:
        return False
    if pid==0xC001:
        return page==0xFF90 and inbound>=64 and outbound>=64
    return page in (0xFF90,0xFF82,0xFF00) and inbound==64 and outbound==64


def proved_candidates(inventory, public_id, disabled=None, vendor_busy=None):
    if not inventory:
        return []
    profiles={(row["vendorId"],row["productId"]):row for row in _profiles()}
    groups=physical_groups(inventory)
    counts=Counter(pair for rows in groups.values() for pair in {_pair(row) for row in rows})
    result=[]
    for physical, rows in groups.items():
        pairs={_pair(row) for row in rows}
        if len(pairs)!=1:
            continue
        vid,pid=pair=next(iter(pairs))
        profile=profiles.get(pair)
        if profile is None or counts[pair]!=1 or not _valid_physical(physical,vid,pid):
            continue
        paths=[_hid_path(row.get("path"),vid,pid) for row in rows]
        collections=[row for row in rows if _rust_candidate(row,pid)]
        if not all(paths) or len(set(paths))!=len(paths) or len(collections)!=1:
            continue
        row=collections[0]
        family=families.builtin_families().get(profile["family"])
        if (family is None or family.probe or row.get("usage_page")!=0xFF90
                or row.get("input_report_length")!=64 or row.get("output_report_length")!=64
                or str(row.get("product_string") or "").strip().casefold()!=profile["productString"].casefold()):
            continue
        device=next((d for d in family.devices if (d.vendor_id,d.product_id)==pair
                     and isinstance(d.product_string,str) and d.product_string.casefold()==profile["productString"].casefold()),None)
        chosen, _ = families.select(rows)
        if (device is None or (device.kind or family.kind)!="headset" or len(chosen)!=1
                or chosen[0][0].id!=family.id or chosen[0][1]!=device or chosen[0][2] is not row
                or (disabled is not None and disabled(family.id,physical))
                or (vendor_busy is not None and vendor_busy(family.stand_aside_for))):
            continue
        opaque=public_id(physical)
        if isinstance(opaque,str) and _PUBLIC_ID.fullmatch(opaque):
            result.append({"physicalId":opaque,"vendorId":vid,"productId":pid,
                           "profile":profile["id"],"expectedKey":f"xiberia:{pid:04x}",
                           "expectedKind":"headset","product":profile["product"]})
    ids=Counter(row["physicalId"] for row in result)
    return sorted((row for row in result if ids[row["physicalId"]]==1),key=lambda row:(row["vendorId"],row["productId"],row["physicalId"]))


def legacy_candidates(diagnostics):
    # Exact seed IDs are never allowed to bypass their guard through the old path,
    # even if the optional profile file is malformed or missing.
    blocked=_NEVER_ROUTE | {(_XIBERIA,0xC001),(_XIBERIA,0xF016)}
    blocked |= {(row["vendorId"],row["productId"]) for row in _profiles()}
    return [dict(vendorId=d["vendorId"],productId=d["productId"],product=d.get("product",""),profile="legacy")
            for d in diagnostics[:_MAX_LEGACY] if (d["vendorId"],d["productId"]) not in blocked]


