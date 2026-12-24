//! Independent JiGe adapter for BatteryHub v2.9.0 (GPL-3.0-or-later).
//! Uses the upstream driver core and its filtered hardware poll.
//! Command protocol: "all", "usb <VID>:<PID> ...", or "exit", one per line.
#![cfg(windows)]

use std::io::{self, BufRead, Write};
use std::time::Instant;
use batteryhub::{DeviceKind, DeviceStatus};
mod jige_dpi;

fn escape(s: &str) -> String {
    let mut out = String::with_capacity(s.len());
    for c in s.chars() {
        match c {
            '"' => out.push_str("\\\""),
            '\\' => out.push_str("\\\\"),
            c if (c as u32) < 0x20 => out.push_str(&format!("\\u{:04x}", c as u32)),
            c => out.push(c),
        }
    }
    out
}

fn kind(k: DeviceKind) -> &'static str {
    match k {
        DeviceKind::Mouse => "mouse",
        DeviceKind::Headset | DeviceKind::Earbuds => "headset",
        DeviceKind::Keyboard => "keyboard",
        DeviceKind::Gamepad => "gamepad",
        DeviceKind::Phone => "phone",
        _ => "other",
    }
}

fn usb_ids<'a>(words: impl Iterator<Item = &'a str>) -> Option<Vec<(u16, u16)>> {
    let mut result = Vec::new();
    for word in words {
        let (vid, pid) = word.split_once(':')?;
        if vid.len() != 4 || pid.len() != 4 { return None; }
        let pair = (u16::from_str_radix(vid, 16).ok()?, u16::from_str_radix(pid, 16).ok()?);
        if pair.0 == 0 || pair.1 == 0 { return None; }
        if !result.contains(&pair) { result.push(pair); }
    }
    if result.is_empty() { None } else { Some(result) }
}

fn row(s: &DeviceStatus) -> String {
    let (vid, pid) = s.hw.unwrap_or((0, 0));
    let measured = s.measured_at.map(|n| n.to_string()).unwrap_or_else(|| "null".to_owned());
    format!(
        concat!(
            "{{\"key\":\"{}\",\"name\":\"{}\",\"kind\":\"{}\",\"via\":\"{}\",",
            "\"vendorId\":{},\"productId\":{},\"percent\":{},\"level\":\"{}\",",
            "\"connected\":{},\"asleep\":{},\"awaitingReport\":{},",
            "\"charging\":{},\"chargingEstimated\":{},\"full\":{},",
            "\"measuredAt\":{},\"detail\":\"{}\"}}"
        ),
        escape(&s.key), escape(&s.name), kind(s.kind), escape(&s.via),
        vid, pid, s.percent, escape(&s.level_text),
        s.connected, s.asleep, s.awaiting_report,
        s.charging, s.charging_estimated, s.full, measured, escape(&s.detail)
    )
}

fn execute(command: &str) -> String {
    let mut words = command.split_whitespace();
    let start = Instant::now();
    let devices = match words.next() {
        Some("all") if words.next().is_none() => batteryhub::poll_all_devices(),
        Some("usb") => match usb_ids(words) {
            Some(ids) => batteryhub::device::poll_hardware(&ids),
            None => return "{\"complete\":false,\"error\":\"invalid USB identifiers\"}".into(),
        },
        _ => return "{\"complete\":false,\"error\":\"invalid command\"}".into(),
    };
    let rows: Vec<_> = devices.iter().filter(|s| !s.is_system()).map(row).collect();
    format!("{{\"complete\":true,\"elapsedMs\":{},\"devices\":[{}]}}", start.elapsed().as_millis(), rows.join(","))
}

fn main() -> io::Result<()> {
    batteryhub::i18n::set_language("en");
    batteryhub::drivers::razer::set_dpi_query_override(false);
    let mut dpi=jige_dpi::DpiBridge::default();
    let stdin = io::stdin();
    let stdout = io::stdout();
    let mut out = stdout.lock();
    for line in stdin.lock().lines() {
        let line = line?;
        if line.trim() == "exit" { break; }
        let response=dpi.execute(&line).unwrap_or_else(||execute(&line));
        writeln!(out, "{}", response)?;
        out.flush()?;
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn validates_ids() {
        assert_eq!(usb_ids("046D:C547 046d:c547".split_whitespace()), Some(vec![(0x046d, 0xc547)]));
        assert!(usb_ids("046D:NOPE".split_whitespace()).is_none());
        assert!(usb_ids("".split_whitespace()).is_none());
    }

    #[test]
    fn exports_sleep_and_cache_independently() {
        let s = DeviceStatus {
            name: "Test".into(), hw: Some((0x046D, 0xC547)),
            percent: 62, asleep: true, awaiting_report: true,
            measured_at: Some(123), ..Default::default()
        };
        let json = row(&s);
        assert!(json.contains("\"vendorId\":1133,\"productId\":50503"));
        assert!(json.contains("\"asleep\":true,\"awaitingReport\":true"));
        assert!(json.contains("\"measuredAt\":123"));
    }
}

