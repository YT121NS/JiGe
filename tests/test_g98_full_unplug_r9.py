import sys, datetime
sys.path.insert(0, sys.argv[1])
from server import ExternalChargeSpikeGuard, normalise
from providers.base import DeviceStatus
from providers.mchose_by_keyboard import MchoseByKeyboardProvider, parse_reply

from battery_hid import BatteryHidProvider
stamp=lambda sec: (datetime.datetime(2026,12,29,tzinfo=datetime.timezone.utc)+datetime.timedelta(seconds=sec)).isoformat()
check=lambda ok,msg: print("PASS",msg) if ok else (_ for _ in ()).throw(AssertionError(msg))
physical="g98-test"
info={"physical_id":physical,"path":b"x","vendor_id":0x41E4,"product_id":0x2004}
def mocked_poll(self):
    if self.vid!=0x41e4: return []
    self._key=(physical,b"x")
    self._models[self._key]="G98_V2"
    self._seen.add(self._key)
    reading=self._query(object(), info)
    return [DeviceStatus("g98-test","MCHOSE G98 V2",reading[0],reading[1],True,"mchose_by_keyboard",kind="keyboard",physical_id=physical,connection_known=True,charging_known=True)]
def status(level, raw_flag):
    raw=[0]*20;raw[0]=0x13;raw[1]=0x0A;raw[5]=5;raw[6]=level;raw[7]=raw_flag
    p=MchoseByKeyboardProvider()
    p._exchange=lambda dev,req,parser: parser(raw)
    orig=BatteryHidProvider.poll
    BatteryHidProvider.poll=mocked_poll
    try:
        return p.poll()[0]
    finally: BatteryHidProvider.poll=orig
guard=ExternalChargeSpikeGuard()
def feed(level,flag,sec):
    st=status(level,flag); row=normalise(st,None,stamp(sec))
    return guard.observe("g98",row,stamp(sec),g98_charge_flag=st.g98_charge_flag)
check(status(100,0x11).g98_charge_flag is True,"raw charge bit preserved at full")
check(status(100,0x01).g98_charge_flag is False,"raw discharge bit preserved at full")
check(feed(50,0,0)["percent"]==50,"50% exact")
a=feed(100,0x11,30)
check(a["percent"]==50 and a["approximate"] and a["externalChargeSpike"],"external charging spike remains protected")
a=feed(100,0x01,31)
check(a["percent"]==100 and a["approximate"] is False and not a.get("externalChargeSpike"),"G98 full unplug immediately trusts fresh exact 100")
check(feed(99,0,90)["percent"]==99,"normal discharging exact")
for provider,name in [("mchose_by_keyboard","MCHOSE G87"),("mchose","OTHER"),("mchose_by_keyboard","MCHOSE G98 V2")]:
    g=ExternalChargeSpikeGuard()
    def row(v):return {"name":name,"provider":provider,"percent":v,"online":True,"connectionState":"connected","measurementState":"current","fresh":True,"approximate":False,"sourceQuality":"device_reply","charging":False}
    g.observe("x",row(50),stamp(0))
    flag=None if name=="MCHOSE G98 V2" else False
    a=g.observe("x",row(100),stamp(30),g98_charge_flag=flag)
    check(a["percent"]==50 and a["externalChargeSpike"],"nonqualified device retains protection "+name)
print("PASS TOTAL 9")