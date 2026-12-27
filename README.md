<div align="center">
  <img src="docs/media/jige-logo.png" width="128" alt="几格 JiGe 标志" />
  <h1>几格 · JiGe</h1>
  <p><strong>随时知道，还剩几格。</strong></p>
  <p>为 Windows 打造的桌面设备电量与状态管理工具</p>
  <p><strong>Windows 10 / 11 x64</strong> · 14 款内置主题 · 本机电量历史 · AGPL-3.0-only</p>
  <p><a href="https://gitee.com/Yao1212124/JiGe/releases">国内下载</a> · <a href="https://github.com/YT121NS/JiGe/releases">GitHub 下载</a> · <a href="https://github.com/YT121NS/JiGe/issues">设备适配与问题反馈</a> · <a href="#设备兼容与适配">兼容目录</a></p>
</div>

几格将鼠标、键盘、手柄等外设的连接状态、电量读数及 Windows 音频快捷控制集中到桌面。无需反复打开各个驱动软件，就能快速了解设备状态，并把桌面组件设计成自己喜欢的样子。

> 下列 13 款主题及其他图片为 1.0 系列的真实原生界面及渲染动画；1.0.3 新增星旅像素。所有展示素材均重新从最终 R5 源码独立录制。带有数字的截图/GIF 使用模拟设备和演示数据，不代表对应真实硬件的兼容性证明；主题轮播为原生渲染截图逐款展示。动效仅供视觉预览，不作为帧率或性能基准。

![主题轮播：13 款原生主题](docs/media/themes-tour.gif)

## [1.0.5 更新](https://github.com/YT121NS/JiGe/releases/tag/v1.0.5)

- 国内 Gitee 主源、GitHub 备用，默认智能选择。无法访问 GitHub 的旧用户请从 [Gitee 国内发行页](https://gitee.com/Yao1212124/JiGe/releases) 覆盖安装一次。
- 启动桌面组件与首次打开控制面板直接原生弹出新版提醒，游戏模式延后、避免重复。
- 以下为实际 1.0.5 隔离程序渲染；更新窗口使用本版真实说明与模拟升级场景，不执行正式安装。

![国内及国际更新线路](docs/media/v1.0.5-update-route.png)

![1.0.5 专属更新详情](docs/media/v1.0.5-update-popup.png)

## 1.0.4 改进（合并至 1.0.5；原发行已撤下）

### 星旅像素组件优化

横版、竖版和网格布局都去掉了厚黑边，保留细紫色像素边框。背景清理了杂点，图标和电量数字更容易看清。

![横版组件](docs/media/v1.0.4-horizontal.png)

![竖版组件](docs/media/v1.0.4-vertical.png)
![网格组件](docs/media/v1.0.4-grid.png)

鼠标、键盘和音频迷你面板采用更深的午夜紫底色。调整了按钮文字和电量数字的比例，鼠标图标改用白色线条。面板尺寸和操作位置保持不变。

![鼠标控制](docs/media/v1.0.4-mouse.png)
![键盘信息](docs/media/v1.0.4-keyboard.png)
![音频控制](docs/media/v1.0.4-audio.png)

以上均为程序实绘截图，使用模拟设备和电量数据。

## 1.0.3 更新

1.0.3 新增主题中心、本地主题管理及星旅像素主题，完善横版/竖版/网格和贴边动画，优化 mini 面板、低电提醒与版本专属更新详情。安装后可从「关于几格」检查后续软件版本。**当前没有公开可下载的新主题，测试主题不属于正式版。** 详见 [更新记录](CHANGELOG.md) 和 [官方发行页](https://github.com/YT121NS/JiGe/releases)。

1.0.5 对应源码及编译所需已验证运行载荷可从 1.0.5 Release 的 `JiGe-1.0.5-source.zip` 获取；Git 仓库保持源码审阅用途，不提交本地安装包、二进制缓存、测试配置或个人数据。

## 1.0.3 最终版原生界面与动效

以下为实际几格程序渲染与采样，设备数据为模拟示例，更新下载演示使用隔离测试、**不执行正式安装**。火箭和更新窗口来自最终 1.0.3 二进制；迷你面板与贴边动效来自 M7/M8 已验收的原生渲染帧，最终版保留相同视觉。

### 主题中心 · 星旅像素

![1.0.3 最终主题广场实绘](docs/media/v1.0.3-theme-center.png)

![星旅像素点火、爆炸和回暖全流程（最终原生预览）](docs/media/v1.0.3-star-rocket.gif)

### 软件更新

![1.0.3 最终控制面板更新窗口](docs/media/v1.0.3-update-popup.png)

![下载、校验、完成更新的原生界面示例](docs/media/v1.0.3-update-flow.gif)

从 1.0.3 升级后续版本时使用新版更新流程；1.0.2 升级至 1.0.3 仍显示旧版更新界面。

<details><summary>更新详情滚动到底</summary>

![完整更新详情可滚动](docs/media/v1.0.3-update-notes.png)
</details>

### 迷你面板与贴边收展

<details><summary>鼠标、键盘、音频迷你面板原生效果</summary>

| 鼠标 | 键盘 | 音频 |
|---|---|---|
| ![鼠标原生动效](docs/media/v1.0.3-mini-mouse.gif) | ![键盘原生动效](docs/media/v1.0.3-mini-keyboard.gif) | ![音频原生动效](docs/media/v1.0.3-mini-audio.gif) |
</details>

<details><summary>上、下、左、右四边隐藏与展开（模拟设备实绘）</summary>

| 左 | 右 |
|---|---|
| ![左侧原生收展](docs/media/v1.0.3-edge-left.gif) | ![右侧原生收展](docs/media/v1.0.3-edge-right.gif) |
| 上 | 下 |
| ![上侧原生收展](docs/media/v1.0.3-edge-top.gif) | ![下侧原生收展](docs/media/v1.0.3-edge-bottom.gif) |
</details>

## 真实读数，不猜电量

- 只显示已经可靠读取的电量，未知状态用设备图标和「未知」表达，不捏造百分比。
- 区分当前读数、上次已知读数和未知状态；历史电量也不冒充实时值。
- 在控制面板集中管理已发现设备、连接方式与状态，查看支持的详细信息；不同型号的协议能力可能不同。

![设备概览：模拟键盘和模拟手柄有确认读数，模拟鼠标未知](docs/media/overview.png)

点击电量卡片进入设备详情，返回时自然衔接原有布局。

![电量概览与详情往返动效](docs/media/battery-detail.gif)

## 十三款主题，按你的桌面来

**官方简约**：Windows 11 风格、轻透磨砂、极简磨砂、极简透明。

![官方简约四款实际组件](docs/media/themes-classic.png)

**个性化**：液态玻璃、白透玻璃、霓虹电竞、原木雕刻、复古液晶、青瓷远山、蜜桃软糖。

![个性七款实际组件](docs/media/themes-personal.png)

**老钱风**：黑冰糖、赌桌绿。

![老钱风两款主题实际组件](docs/media/themes-luxury.png)

主题可在「组件外观」中直接切换，并可按需调整排布、尺寸、环形读数与边缘收起等设置。

<details>
<summary>查看实际主题设置页面</summary>

![主题库设置](docs/media/theme-settings.png)

</details>

## 灵动交互｜在需要时出现

- **边缘收起**：将组件放在屏幕边缘，需要时展开；不必一直占据屏幕空间。
- **液态玻璃**：轻透材质结合桌面背景产生层次，收放时延续组件的自然形态。
- **主题专属设计**：部分主题有专属边缘隐藏形态和专属面板。
- **减少打扰**：通过游戏模式、免打扰等设置管理通知与显示行为。

| 液态玻璃 · 靠边收放 | 赌桌绿 · 专属边缘样式 |
| :---: | :---: |
| <img src="docs/media/edge-glass.gif" alt="液态玻璃边缘收放实际组件渲染" width="410"/> | <img src="docs/media/edge-casino.gif" alt="赌桌绿主题专属边缘收放" width="410"/> |

## 迷你面板｜状态与快捷控制

左键点击桌面中的设备图标即可打开相应的迷你面板；也可从系统托盘进入快捷面板。设备操作按实际协议能力提供，不会为尚不支持的设备虚构控制项。

| 鼠标 | 手柄 |
| :---: | :---: |
| <img src="docs/media/mini-mouse.gif" alt="黑冰糖鼠标迷你面板" width="410"/> | <img src="docs/media/mini-controller.gif" alt="赌桌绿手柄迷你面板" width="410"/> |

- 对支持读取/设置 DPI 的鼠标，提供方便的档位切换。
- 键盘与手柄显示设备状态；电量不确定时保留未知状态。
- 可进入控制面板、刷新电量、调整显示及游戏/免打扰状态。

音频迷你面板集中展示当前 Windows 播放和录音端点。拖动液态玻璃音量滑块时，音量数值即时联动显示；输入和输出独立控制。支持有能力的端点切换、音量及静音调节，不把音量当作耳机电量。

![液态玻璃音频迷你面板：展开、实时音量滑块、收起](docs/media/mini-audio.gif)

<details>
<summary>查看设备迷你面板静态细节</summary>

| 鼠标 | 手柄 | 音频 |
| :---: | :---: | :---: |
| <img src="docs/media/mini-mouse.png" alt="鼠标迷你面板" width="270"/> | <img src="docs/media/mini-controller.png" alt="手柄迷你面板" width="270"/> | <img src="docs/media/mini-audio.png" alt="音频迷你面板" width="270"/> |

</details>

## 控制面板｜状态管理与个性化

一个控制面板集中处理设备概览、组件外观、通知提醒、电量历史、通用设置以及关于几格。浅色和深色可以随时切换，界面保持整洁一致。

![控制面板导航切换](docs/media/control-panel-nav.gif)

### 电量历史

仅记录本机确认过的历史读数，支持设备对比、时间区间查看和 CSV 导出。曲线区分充放电状态，缺测不凭空填补；它是已经发生的历史，不是设备的实时电量。

![本机电量趋势示例](docs/media/history.png)

### 通知提醒

设置低电量阈值、提示位置、停留时间与提示音；通过游戏模式、免打扰控制打扰程度。提醒基于确认的电量，不会因无法读取电量而误报。

![低电量提醒和免打扰设置](docs/media/notification.png)

<details>
<summary>深色模式和通用设置</summary>

![深浅主题切换](docs/media/dark-mode.gif)

![深色电量历史](docs/media/history-dark.png)

![通用设置](docs/media/general.png)

</details>

## 设备兼容与适配

几格设备兼容目录收录数百条设备兼容索引及待核实型号线索，共 **1037 个去重名称**（包括 286 条待核实线索）。这些索引和线索不等于已实测支持 1037 款硬件，实际能力由设备协议、固件、连接方式及当前版本决定。

| 设备类别 | 目录中的代表品牌 / 型号 |
| :--- | :--- |
| 鼠标 | Logitech、Razer、SteelSeries、VXE、WLmouse、Ninjutso、Pulsar、Scyrox |
| 键盘 | ROG、WOBKEY Rainy75、VGN、达尔优、狼蛛 |
| 耳机 / 音频 | HyperX、赛睿、iKF、西伯利亚、Audeze、AKG、EPOS |
| 手柄 | Sony DualSense、8BitDo、GameSir、Flydigi、BIGBIG WON |

这里列的是兼容目录的代表例子，不代表所有品牌旗下产品均支持；手柄界面已通过模拟设备验证，实体硬件仍应按型号核验。设备能被发现，也不一定能读取电量或修改设置。请查阅 [几格设备兼容目录](设备兼容目录.csv) 和 [设备适配指南](docs/COMPATIBILITY.md)。

**没有找到自己的设备？** 欢迎打开 [GitHub Issues](https://github.com/YT121NS/JiGe/issues) 或直接 [提交新问题](https://github.com/YT121NS/JiGe/issues/new) 反馈（需要 GitHub 账号）。请提供品牌、具体型号、连接方式（蓝牙 / 2.4G / USB）、几格版本、实际现象及可复现步骤；如需附上设备适配诊断报告，先检查并移除姓名、路径、序列号及其他隐私信息。

## 安装与首次使用

1. 在 [Gitee 国内发行页](https://gitee.com/Yao1212124/JiGe/releases) 或 [GitHub Releases](https://github.com/YT121NS/JiGe/releases) 下载 Windows x64 安装包 `JiGe-1.0.5-Setup-x64.exe`。
2. 安装前核对版本及发布页 SHA-256 校验值。如需更换安装目录，可在安装向导中选择。
3. 正常退出其他旧版本，再运行安装包。安装完成后打开几格。
4. 跟随七步新手指引，设置桌面显示、布局、主题和边缘收起。
5. 左键进入迷你面板，再进入控制面板；右键系统托盘打开快捷菜单。

![新手指引](docs/media/tutorial.png)

> [!IMPORTANT]
> 当前安装包未取得代码签名，Windows SmartScreen 可能提示未知发布者。不要关闭或绕过系统安全保护；请仅从本仓库 Releases 下载，核对 SHA-256 后再根据系统提示及自己的判断决定是否继续。若来源或校验值不一致，请勿运行。后续将继续完善签名流程。
>
> PowerShell 校验：
>
> ```powershell
> Get-FileHash .\JiGe-1.0.5-Setup-x64.exe -Algorithm SHA256
> ```
>
> 当前 1.0.5 正式安装包 SHA-256（以最终 Releases 的校验值为准）：
> `20627A23904F266988034FBB3A6D6E5590D527F270107AF31A30B828917DD0BA`

## 软件更新

正式桌面组件启动约 5 秒后自动检查更新，发现新版时直接弹出几格原生更新窗口；首次打开控制面板也自动检查或显示已发现的新版。游戏模式下延后提示。

也可主动打开「关于几格」→「检查更新」，选择「立即更新」或「稍后」。确认下载后，几格会核对下载文件的大小和 SHA-256；安装版需再次确认退出并打开安装向导，解压版只下载安装包。不会静默强制安装。

1.0.2 使用 GitHub 官方最新版页面定位稳定发行，从该版本的 SHA256.txt 核对安装包名称与 SHA-256，并核对服务器提供的文件大小，不再依赖匿名 REST 查询额度。从 1.0.5 开始默认使用国内 Gitee 主源与 GitHub 备用源，更新失败可从两边的官方发行页手动覆盖安装。旧版无法访问 GitHub 时，请从 Gitee 覆盖安装 1.0.5 一次。后续检查仍不会自动降级或强制安装。

## 反馈与贡献

无论是设备未支持、电量不准确、显示异常，还是希望新增主题或交互，都可以通过 [Issues](https://github.com/YT121NS/JiGe/issues) 或 [提交新问题](https://github.com/YT121NS/JiGe/issues/new) 告诉我们（需要 GitHub 账号）。欢迎按照仓库的构建说明提交修改，保留必要的来源与许可证信息。

几格不需要注册账号；确认过的历史记录保存于本机。请不要在公开反馈中附带私人记录、配置或设备标识。

## 开源许可证

几格自有代码采用 [GNU AGPL-3.0-only](LICENSE) 许可。第三方组件继续遵守各自原始许可证，保留著作权和来源说明，具体参见 [第三方许可与来源](THIRD_PARTY_NOTICES.md)；相应源码和说明随仓库提供。

本项目不保证与所有设备兼容，也不是各外设品牌的官方驱动。

## 资源占用｜实际常驻测试

几格的目标是长期驻留桌面，同时尽量减少资源占用。以下为同一台电脑上**已安装的 1.0 版本**实测，不是对所有机器的承诺。

| 场景 | CPU 平均占用 | CPU 采样范围 | CPU P95 | 合计工作集内存（平均） |
| :--- | ---: | ---: | ---: | ---: |
| 正常常驻 | 0.27% | 0.08%–0.56% | 0.48% | 约 237 MiB |
| 游戏模式（已启用，无实际游戏负载） | 0.02% | 0.00%–0.31% | 0.08% | 约 237 MiB |

测试设备：Intel Core i7-12700F（12 核 / 20 逻辑处理器）、约 32 GB 内存、Windows 11 Pro 26H2。两种模式各记录 60 秒，包含几格桌面进程及 3 个 Python 后端进程，CPU 每秒采样并以整机逻辑处理器总容量归一化，不含 DWM；合计工作集约为物理内存的 0.73%，其中共享页可能重复计入。

自然桌面环境下测量，无刻意施加游戏压力或隔离其它系统任务。游戏模式仅验证模式启用后常驻的资源占用，不是游戏帧率或负载测试。两种模式的内存占用基本一致；设备数量、主题、刷新任务及硬件性能均可能影响实际资源占用。

## 支持几格

如果你喜欢几格，欢迎自愿支持后续开发与维护。赞助不影响任何功能，也不是使用条件。

**[支持几格](docs/SUPPORT.md)** · 给仓库一个 Star、分享给朋友或反馈设备适配问题，也是对几格的支持。




