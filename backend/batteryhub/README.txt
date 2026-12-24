BatteryHub 2.9.0 · 几格 0.4.1

原项目：https://github.com/ferloom/Wireless-Device-Battery-Monitor
许可证：GPL-3.0-or-later，见 LICENSE。
source/Wireless-Device-Battery-Monitor-2.9 包含对应完整、可编辑的源码。几格新增的 Rust 命令行入口为 src/bin/jige-json.rs，根 build.rs 支持 JIGE_CLI_ONLY=1 从命令行构建。jige-json.exe 是预编译的独立读取器，无需启动 BatteryHub 主界面。
修改源码后，项目根目录的 batteryhub-build.ps1 通过 SHA256 校验判断是否重新编译。保持所有源代码、许可证与程序一起交付。使用 Rust 1.99 或以上及 Windows 编译工具链；已有二进制未发生改变时直接复用。
实验阶段仅接入剩余可验证的 USB HID 路由。现有几格及 MyFinder 已适配设备优先。蓝牙、非 HID 手柄、未核实的连接切换仍需实物验证。

