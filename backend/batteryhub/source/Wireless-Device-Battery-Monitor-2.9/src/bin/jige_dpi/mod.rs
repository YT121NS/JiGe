//! Explicit DPI bridge around BatteryHub's Logitech and Razer driver APIs.
use std::collections::HashMap;
use batteryhub::{DeviceKind, DeviceStatus, device::DpiState, drivers, hid};
use super::{escape,usb_ids};

struct Target {
    vid:u16,
    pid:u16,
    key:String,
    name:String,
    paths:Vec<String>,
    feature_path:Option<String>,
    state:DpiState,
}

#[derive(Default)]
pub struct DpiBridge {
    targets:HashMap<String,Target>,
    next:u64,
}

fn paths(vid:u16,pid:u16)->(Vec<String>,Option<String>) {
    let collections:Vec<_>=hid::enum_hid().into_iter().filter(|c| c.vid==vid && c.pid==pid).collect();
    let mut ids:Vec<String>=collections.iter().map(|c|c.path.clone()).collect();
    ids.sort();
    let features:Vec<_>=collections.iter().filter(|c|c.feat_len()==91).collect();
    let feature=if features.len()==1 {Some(features[0].path.clone())} else {None};
    (ids,feature)
}

fn read_mouse(vid:u16,pid:u16)->Option<DeviceStatus> {
    if vid!=0x046d && vid!=0x1532 {return None;}
    drivers::razer::set_dpi_query_override(true);
    let samples=batteryhub::device::poll_hardware(&[(vid,pid)]);
    drivers::razer::set_dpi_query_override(false);
    let mut mice=samples.into_iter().filter(|s| s.hw==Some((vid,pid)) && s.kind==DeviceKind::Mouse && s.has_live_state());
    let mouse=mice.next()?;
    if mice.next().is_some() {return None;}
    let state=mouse.dpi.as_ref()?;
    if state.stages.is_empty() || state.stages.len()>8 || state.value().is_none() {return None;}
    Some(mouse)
}

fn allowed_stage(state:&DpiState,stage:usize)->Option<u16>{
    if state.active==stage {return None;}
    state.stages.get(stage).map(|s|s.1).filter(|v|*v>=50)
}

fn result(success:bool,confirmed:Option<u16>,unknown:bool)->String {
    format!("{{\"complete\":true,\"dpiResult\":{{\"success\":{},\"confirmedDpi\":{},\"outcomeUnknown\":{}}}}}",
        success,confirmed.map(|v|v.to_string()).unwrap_or("null".into()),unknown)
}

impl DpiBridge {
    pub fn execute(&mut self,line:&str)->Option<String> {
        let mut words=line.split_whitespace();
        match words.next()? {
            "dpi-read"=>Some(self.read(usb_ids(words).unwrap_or_default())),
            "dpi-set"=>{
                let args:Vec<_>=words.collect();
                if args.len()!=2 {return Some(result(false,None,false));}
                Some(self.set(args[0],args[1].parse::<usize>().unwrap_or(usize::MAX)))
            }
            _=>None
        }
    }

    fn read(&mut self,ids:Vec<(u16,u16)>)->String {
        self.targets.clear();
        let mut rows=Vec::new();
        for (vid,pid) in ids {
            let Some(mouse)=read_mouse(vid,pid) else {continue};
            let Some(state)=mouse.dpi.clone() else {continue};
            let (path_list,feature_path)=paths(vid,pid);
            let can_set=!path_list.is_empty() && if vid==0x046d {mouse.key.starts_with("logi:unit:")} else {feature_path.is_some()};
            self.next=self.next.wrapping_add(1);
            let token=format!("{:064x}",self.next);
            let stages=state.stages.iter().map(|s| s.1.to_string()).collect::<Vec<_>>().join(",");
            let source=if vid==0x046d {"quick"} else {"onboard"};
            rows.push(format!(concat!(
                "{{\"id\":\"bh-dpi-{:04x}{:04x}\",\"name\":\"{}\",\"kind\":\"mouse\",\"online\":true,",
                "\"engine\":\"BatteryHub\",\"vendorId\":{},\"productId\":{},",
                "\"dpi\":{{\"supported\":true,\"canSet\":{},\"current\":{},\"stages\":[{}],",
                "\"activeStageIndex\":{},\"stageSource\":\"{}\",\"targetToken\":\"{}\"}}}}"),
                vid,pid,escape(&mouse.name),vid,pid,can_set,state.value().unwrap_or(0),stages,state.active,source,token));
            if can_set {self.targets.insert(token,Target{vid,pid,key:mouse.key,name:mouse.name,paths:path_list,feature_path,state});}
        }
        format!("{{\"complete\":true,\"devices\":[{}]}}",rows.join(","))
    }

    fn set(&mut self, token:&str, stage:usize)->String {
        let target=self.targets.remove(token);
        self.targets.clear();
        let Some(t)=target else {return result(false,None,false)};
        let Some(value)=allowed_stage(&t.state,stage) else {return result(false,None,false)};
        let (now_paths,feature)=paths(t.vid,t.pid);
        if now_paths!=t.paths || feature!=t.feature_path {return result(false,None,false);}
        let Some(current)=read_mouse(t.vid,t.pid) else {return result(false,None,false)};
        if current.key!=t.key || current.name!=t.name || current.dpi.as_ref()!=Some(&t.state) ||
            paths(t.vid,t.pid).0!=t.paths {return result(false,None,false);}
        let readback=if t.vid==0x046d {
            drivers::logitech::set_dpi_checked(&t.key,value,&t.state)
        } else {
            let Some(path)=t.feature_path else {return result(false,None,false)};
            drivers::razer::set_dpi_stage_checked(t.vid,t.pid,&path,&t.state,stage)
        };
        match readback {
            Some(state) if state.value()==Some(value) && (t.vid==0x046d || state.active==stage)=>result(true,Some(value),false),
            _=>result(false,None,true)
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn stage_validation() {
        let state=DpiState{active:1,stages:vec![(0,400),(1,800),(2,1600)]};
        assert_eq!(allowed_stage(&state,2),Some(1600));
        assert_eq!(allowed_stage(&state,1),None);
        assert_eq!(allowed_stage(&state,7),None);
    }
    #[test]
    fn unknown_token_never_writes() {
        let mut bridge=DpiBridge::default();
        assert_eq!(bridge.set("stale",1),result(false,None,false));
        assert_eq!(bridge.execute("dpi-set stale").unwrap(),result(false,None,false));
    }
}

