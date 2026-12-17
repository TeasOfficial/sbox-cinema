# S&box Cinema

**[在 Steam 创意工坊查看 S&box Cinema](https://steamcommunity.com/sharedfiles/filedetails/?id=3857667276)** · 游戏包 `teasofficial.cinema` · 1–24 人

进入影厅后按 **TAB** 打开菜单，粘贴视频链接开始点播。新房间的播放列表为空。B 站网页首次默认静音，拖动「本机音量」即可开启声音。

这是一个用 s&box（Source 2 / C#）实现的 **GMod Cinema 风格电影院玩法基底**，参考了 [PurrCoding/cinema](https://github.com/PurrCoding/cinema) 的玩法结构（影院状态机、队列、播放同步、投票切片、房主控制、媒体直链播放器），代码为全新编写的 s&box C# 实现。

- 工程位置：`cinema/cinema.sbproj`，用 s&box 编辑器打开并编译场景。仓库不含游戏、SteamCMD、专服程序或本机配置。
- 开发清单与本地多人验收步骤：[TODO.md](TODO.md)。
- 发行组织为 Teas Official，工坊条目编号为 `3857667276`。工坊封面和可编辑的矢量源文件在 [workshop](workshop/)。
- 引擎版本：`26.12.15b`（s&box 客户端 / 编辑器 / 专用服务器均已对齐）

---

## 当前已实现的基底功能

### 影院与播放
- **一个公共影院**：进入即加入影院，服务器权威维护当前影片、队列、播放时钟、跳过票数和队列锁。
- **3D 电影院场景**：在 s&box 编辑器中搭建的首映厅，包含 6 排共 60 把座椅、阶梯走道、红幕舞台、扇形壁灯、放映间和双出口。世界银幕保持 800×450 的逻辑尺寸。座椅用于布景，房间人数上限仍为 24。
- **多来源播放**：直链 HTTP(S) 视频（MP4 / WebM 等）由 s&box 原生 `VideoPlayer` 解码；YouTube 使用平台嵌入页。Bilibili 先走无弹幕外链播放器，客户端在后台尝试原生 MP4。
- **播放同步**：客户端按序接收快照，估算半程延迟、小幅平滑校时。原生播放按 `PlaybackTime` 显示实际进度，在播放中偏差超过 0.65 秒时尝试纠偏。HUD 中 `≈` 表示使用影院时钟估算。控制台 `cinema_resync` 可让本机重新对时，不影响其他观众。
- **Bilibili**：支持普通 BV/av 视频及 `?p=2` 等分 P。入队时主机尝试读取该分 P 的标题、时长、CID 和封面。播放器按[官方嵌入参数](https://player.bilibili.com/)请求关闭弹幕并静音自动播放。外部接口可能拒绝访问（如 HTTP 412），此时保留嵌入播放，管理员可在客户端控制台执行 `cinema_duration 180` 设置当前影片总时长为 180 秒。
- **B 站网页控制**：已打开的同一影片通过后台模式暂停和恢复，保留页面与本机音量。暂停期间新加入的观众先看封面。播放器用影片时长和网页进度条估算偏差，连续检测到同向漂移才发出方向键指令或短暂挂起本机播放。缺少有效时长或进度条时停止自动纠偏。较大跳转或无法估算的显式跳转会重新按目标秒数加载。YouTube 仍通过重载同步。
- **部署**：影院逻辑随游戏专服运行，面板只需启动一个 Linux 版 `sbox-server`。网页控制和解码由每位观众的客户端完成，无需额外媒体服务。仓库中的 PowerShell 验收脚本仅供 Windows 本地开发使用。
- **自动切片**：按已知时长或未知时长的 `cinema_max_duration` 上限推进，队列为空则待机。网页没有公开的实际进度或结束回调。未知时长直链也可在全部在线观众都报告结束或失败后切片。已知时长直链的完成回报须来自当前影片及跳转序号，且距片尾不超过 2 秒。
- **空场启动**：影院启动时银幕待机，队列为空。观众提交的第一部影片立即播放。

### 播放故障处理

- 每个客户端仅请求自己的 MP4 地址。只接收单段、HTTPS、默认端口、`.bilivideo.com` 子域的主地址和备用地址，最多检查三个。编辑器通过系统 HTTP 客户端做小范围读取，普通客户端使用游戏 HTTP 接口做 HEAD 检查。无头服务器同样使用引擎 HTTP，本机代理环境下元数据请求被拒绝，可用 `cinema_duration` 手动指定时长。检查通过并且静音试播有画面、有音轨、播放时间推进时才切换。浏览器可以播放的影片也可能遇到原生 CDN 拒绝、代理限制或不支持的编码。
- 原生 B 站试播最长等待 8 秒，失败保留网页，切换后卡住会回退到网页。普通直链首次加载 15 秒未就绪或播放进度停滞 12 秒，会自动重试一次。单个观众失败不会打断其他人，所有剩余观众都失败才跳过。网页加载 20 秒仍无页面标题会重试一次。标题存在无法证明视频正在播放。
- 本机控制台 `cinema_playback` 显示播放路径、影院时间和可用的解码时间、偏差及音轨状态。`cinema_resync` 重新对时并可重试失败的播放。`cinema_web_hold 0.6` 可将本机领先的 B 站网页暂缓 0.6 秒，范围 0.1～4 秒。不会修改其他观众的进度。
- 参照 [GMod Cinema 的 TAB 调音方式](https://steamcommunity.com/workshop/filedetails/discussion/118824086/828935672624191282/)，按 `TAB` 在右侧房间统计下方点击或拖动「本机音量」调节 0–100%。每位观众都能操作，音量和静音状态保存在本机。点击「静音」再点「开启声音」可恢复之前的音量。
- 原生播放器以 1% 为一档，B 站网页以 10% 为一档。首次未设置过音量时网页默认静音。设置后，网页会在暂停状态下先把未知增益降到零，再恢复个人音量。显示「…」表示等待识别网页，期间仍可设置目标值。`cinema_web_sound` 可切换本机 B 站静音。YouTube 嵌入页暂不支持调音。实测见[播放验收记录](tests/PLAYBACK.md)。

### 队列与权限
- **玩家请求**：输入支持的直链视频、YouTube 或 Bilibili 视频 URL 后加入队列；当前没有影片时立即播放，否则进入等待队列。
- **队列管理**：播放者/房主可移除自己的队列请求；管理员可锁定/解锁队列、清空队列、强制切片。
- **投票跳过**：普通观众可投票/取消投票；票数达到 `cinema_skip_ratio` × 当前观众数（向上取整，至少 1 票）即跳过当前影片；管理员直接强制跳过。
- **播放控制**：管理员可暂停/恢复、-10 秒 / +10 秒跳转、下一部。
- **服务端校验**：URL 合法性、标题清洗、时长上限、队列上限、队列锁、重复请求、非管理员越权全部在服务端拦截，并广播可读的拒绝提示。
- **管理员判定**（任一满足即可）：
  1. 编辑器 Play 会话的宿主（listen host）；
  2. 专用服务器 `config/users.json` 中带有 `kick` / `ban` / `restart` / `cinema_admin` 权限的 SteamID；
  3. 启动参数 `+cinema_admin_steamids "7656119...,..."` 中的 SteamID64。

  专服脚本默认不附加管理员。可在启动前设置本机环境变量 `CINEMA_ADMIN_STEAMIDS`，多个 SteamID64 用英文逗号分隔。

### 界面与操作
UI 采用 **Art Deco「首映影院」** 视觉风格（`Code\UI\CinemaTheme.cs` 中的设计令牌与内嵌样式表），目前全部界面文案均已接入 I18N。

- **底部 Premiere Dock**：影片标题、播放/暂停/待机状态、请求者、进度条、时间码、观众数、跳过票数、队列锁状态与菜单开关；菜单关闭时额外显示观察者操作提示。
- **右侧 Concierge & Projection Booth 面板**（`TAB` 开关）：
  - 房间遥测（观众 / 跳过票数 / 队列状态 / 节目单数量）；
  - 本机音量滑块、百分比和静音开关，所有观众均可使用；
  - 直链、Bilibili、YouTube 链接输入框 + `Queue Video` / 排队播放按钮 + 状态条（空闲、锁定、操作反馈）；
  - 投票跳过、−10 秒 / 暂停·继续 / +10 秒 / 下一部、锁定·解锁队列、清空队列、关闭菜单、排队行移除按钮；
  - Up Next 节目单列表、空状态卡片与超出 50 条时的汇总提示。
- **左上角语义化通知 Toast**：服务端通知按 `info / success / warning / error` 四种语气着色并带倒计时条，不再依赖对英文文本做关键词匹配。
- **3D 银幕世界 UI**：待机幕布、加载中、暂停、播放中的顶部状态徽标四套覆盖层；银幕本体按来源使用原生 `VideoPlayer` 或平台网页嵌入。
- **本地第一人称观察者相机**：
  - `TAB`：开关右侧菜单，同时切换鼠标指针模式（菜单打开时显示鼠标并停止视角转动）；
  - `WASD`：移动；鼠标：转动视角；`Shift`：加速；`Close Menu` 按钮等价于按 TAB 关闭菜单；
  - 初始菜单打开，让玩家一眼看到如何排队影片。

### 可调 ConVar（服务器启动参数 `+名称 值`，或游戏内控制台）
| ConVar | 默认值 | 说明 |
|---|---|---|
| `cinema_skip_ratio` | `0.66` | 投票跳过所需观众比例（0.05–1） |
| `cinema_queue_limit` | `50` | 等待队列最大长度（1–200） |
| `cinema_sync_interval` | `1.0` | 状态快照广播间隔，秒（0.25–10） |
| `cinema_max_duration` | `10800` | 单部影片允许的最大时长（秒） |
| `cinema_admin_steamids` | 空 | 逗号分隔的额外管理员 SteamID64 |

### 多语言 / I18N

- **当前提供 4 套完整词典**（各 123 个键，键集合与占位符完全一致）：
  | 语言 | 代码 | 词典文件 |
  |---|---|---|
  | English（基准/回退语言） | `en` | `cinema\Localization\en\cinema.json` |
  | 简体中文 | `zh-cn` | `cinema\Localization\zh-cn\cinema.json` |
  | 繁體中文 | `zh-tw` | `cinema\Localization\zh-tw\cinema.json` |
  | 日本語 | `ja` | `cinema\Localization\ja\cinema.json` |

- **语言选择**：沿用 s&box 客户端自身的语言设置（主菜单 Settings → Language；`Language.SelectedCode` / `Application.LanguageCode`），游戏不额外做一套语言切换 UI。引擎先加载 `en` 再加载当前语言，当前语言缺少某个键时会自动回退到英文；选择未提供词典的语言（例如 `fr`）时整体回退英文。
- **运行时切换**：`CinemaHud` 监听实际生效语言 `CinemaLoc.SelectedCode`（取自 `Language.Current.Abbreviation`，确保短语缓存重载完成后再重建），切换语言后自动重建静态标签；`CinemaScreenPanel` 的银幕状态文本每帧按当前语言刷新。
- **UI 文本**：统一通过 `CinemaLoc.Get("cinema.xxx", ("arg", value), ...)` 取词，底层是 `Language.GetPhrase(key, args)`；按键分组：`cinema.common.*`、`cinema.brand.*`、`cinema.tone.*`、`cinema.hud.dock.*`、`cinema.hud.menu.*`、`cinema.screen.*`、`cinema.notice.*`。`CinemaUi` 创建的 Label 仍保持 `Tokenize=false / IsRich=false`，避免玩家输入被当作富文本或短语标记。
- **服务端通知的 I18N**：`CinemaTheater` 不再发送拼好的英文句子，而是发送 **`NoticeKey` + `NoticeArgs` + `NoticeTone`**（同时 `NoticeSerial` 递增）。客户端通过 `CinemaLoc.ResolveNotice(snapshot)` 按各自语言渲染，因此同一服务器内不同语言的玩家会看到各自语言的同一事件；通知语气颜色也与文本语言解耦。旧的纯文本 `Notice` 字段仅保留为无 `NoticeKey` 时的兼容回退。
- **新增一种语言**：
  1. 复制 `cinema\Localization\en\cinema.json` 为 `cinema\Localization\<语言代码>\cinema.json`（代码用 s&box API 语言码，如 `fr`、`de`、`es`、`ko` 等）；
  2. 翻译所有值，**保留 `{name}`、`{title}`、`{count}` 等占位符原样**；
  3. 运行 `node scripts\validate-localization.mjs` 校验；编辑器打开时本地化文件有 watcher，会自动重载；正式发布时重新构建/发布即可。
- **校验脚本**：在仓库根目录执行 `node scripts/validate-localization.mjs` 检查词条、占位符和源码引用。使用 PowerShell 7.7 运行 `pwsh -File scripts/test-playback.ps1` 做离线模拟测试（可选 `-Live` 请求 B 站元数据）；`pwsh -File scripts/check-code.ps1` 依赖本机 s&box 程序集，不代替引擎代码生成和运行验证。

---

## Linux 面板运行工坊版

安装 s&box 专用服务器并按[官方专服说明](https://sbox.game/dev/doc/networking/dedicated-servers/)配置 Steam 客户端库。在专服安装目录运行一个进程即可。

```sh
./sbox-server +game teasofficial.cinema +hostname "S&box Cinema" +cinema_skip_ratio 0.66
```

面板若将可执行文件和参数分开填写，可执行文件选 `sbox-server`，参数从 `+game` 开始。需要显式安装工坊内容时，可按[工坊专服说明](https://sbox.game/dev/doc/networking/dedicated-servers/server-workshop)将 `3857667276` 加入现有 `config/workshop.json` 数组。Linux 面板启动和跨机器加入仍待实测。

## Windows 本地开发与测试

### 方式 A：本地联机测试宿主（当前推荐，可真实进人）

```bat
:: 1. 启动测试宿主：打开 s&box 编辑器并自动进入 Play 模式
start-cinema-host.bat

:: 2. 另开一个本地客户端（实例 2，窗口 1280x720）加入宿主
join-cinema-host.bat

:: 3. 要更多本地玩家，换实例号（同机最多几十个，建议 2-4 个）
join-cinema-host.bat 3

:: 4. 停止 Play、关闭本工程的编辑器进程和由脚本拉起的本地访客客户端
stop-cinema-host.bat
```

- 也可以用编辑器右上角的网络图标 → `Join via new instance`，或命令行：
  `"E:\SteamLibrary\steamapps\common\sbox\sbox.exe" -joinlocal +instanceid 2 -sw -720`
- `-joinlocal` 客户端使用临时访客名（Homer / Ralph 等）和假 SteamID，**不是管理员**，适合测试排队、投票跳过、队列锁被拒等普通玩家路径。
- 编辑器 Play 里的宿主持有管理员权限，可在游戏界面里直接操作 Pause / Seek / Next / Lock / Clear。
- `join-cinema-host.bat` 使用本机回环连接。远程联机使用工坊版的 Steam 大厅或专用服务器。

### 方式 B：无头专用服务器（本地工程回归）

```bat
:: 启动，后台运行并写入 test-server.pid / test-server-console.log
start-cinema-server.bat

:: 停止
stop-cinema-server.bat
```

实际执行的核心命令：

```bat
"sbox dedicated server\sbox-server.exe" ^
  +game "%CD%\cinema\cinema.sbproj" ^
  +hostname "Cinema Test Server" ^
  +net_allow_local 1 ^
  +cinema_skip_ratio 0.66
```

已实测结果：
- 本地工程编译成功、场景加载成功、公共大厅创建请求发出、`Server started!`；
- 影片达到设定时长后自动切片；
- 早期使用 `local.cinema` 测试时，零售客户端无法解析本地包。此脚本仍直接加载开发目录，联机发布时请按上文使用工坊包标识，避免服务端代码与玩家端版本不一致。

---

## 工程结构

```
sbox-cinema\                     ← 以下包含本地安装和运行时生成的文件
├─ README.md                     ← 本文件
├─ cinema\                       ← s&box 游戏工程
│  ├─ cinema.sbproj
│  ├─ Code\
│  │  ├─ CinemaBilibili.cs        分 P、元数据、封面与客户端取流
│  │  ├─ CinemaBilibiliSync.cs    桌面网页进度条读取、音量量化及自动纠偏判定
│  │  ├─ CinemaPlaybackWatch.cs   加载、停滞及原生播放器纠偏判定
│  │  ├─ CinemaVolume.cs          本机音量、静音和偏好保存
│  │  ├─ CinemaModels.cs          数据模型、ConVar、URL/文本工具
│  │  ├─ CinemaTheater.cs         服务端权威状态机（队列、时钟、投票、权限、快照）
│  │  ├─ CinemaNetwork.cs         RPC 边界 + 客户端状态缓存/本地插值时钟
│  │  ├─ CinemaBootstrap.cs       场景入口：大厅创建、连接监听、服务端 Tick
│  │  ├─ CinemaClient.cs          本地 HUD 与观察者装配
│  │  ├─ CinemaHud.cs             屏幕 HUD（底部 Premiere Dock / 右侧 Concierge 面板 / Toast）
│  │  ├─ CinemaObserver.cs        第一人称观察者相机与 TAB 菜单切换
│  │  └─ UI\
│  │     ├─ CinemaLoc.cs          本地化门面（Language.GetPhrase / Notice 解析 / 语气徽标键）
│  │     ├─ CinemaTheme.cs        Art Deco 设计令牌、语气解析、HUD/银幕内嵌样式表
│  │     ├─ CinemaScreenPanel.cs  3D 世界银幕 UI + VideoPlayer 同步
│  │     ├─ CinemaBilibiliPlayer.cs  B 站网页按键、暂停和本机校时
│  │     └─ CinemaUiHelpers.cs    纯 C# UI 构建助手
│  ├─ Localization\              多语言词典（en / zh-cn / zh-tw / ja，各含 cinema.json）
│  ├─ Editor\CinemaBilibiliEditor.cs 仅编辑器使用的 HTTP 适配
│  ├─ Assets\scenes\theater.scene 启动场景（编辑器编译生成 theater.scene_c）
│  ├─ Assets\models\premiere\    首映厅的模型及 OBJ 源文件
│  ├─ Assets\materials\premiere\ 模型与建筑使用的材质
│  └─ ProjectSettings\Input.config（新增 CinemaMenu = Tab）
├─ start-cinema-host.bat / stop-cinema-host.bat / join-cinema-host.bat
├─ start-cinema-server.bat / stop-cinema-server.bat
├─ scripts\                      ← bat 的 PowerShell 实现与公共辅助、validate-localization.mjs
├─ sbox dedicated server\        ← SteamCMD 安装的专用服务器（App 1892930）
│  └─ config\users.json          ← 本地管理员配置，不提交
├─ steamcmd\                     ← SteamCMD
├─ update-server.bat             ← 更新专用服务器
└─ test-server-console.log       ← 最近一次无头专用服务器日志
```

### 关键设计说明
- **服务器权威**：`CinemaTheater` 只存在于宿主/专用服务器；客户端没有修改状态的权限，只能调用 `[Rpc.Host]` 方法，由服务端校验 `Rpc.Caller` 后修改状态。
- **状态快照**：`CinemaSnapshot` 通过 `[Rpc.Broadcast(NetFlags.HostOnly)]` 每秒广播一次，包含当前影片、锚点进度、队列、跳过票数、通知序号等；暂停/恢复/跳转/入队等操作会立即额外广播一次。
- **I18N 架构**：界面静态文案用 `CinemaLoc.Get("key")`，带参数文本用命名占位符；服务端通知只传 `NoticeKey / NoticeArgs / NoticeTone / NoticeSerial`，由各客户端按自己的语言渲染。`CinemaTheme.ParseTone` 直接读取语气字符串，不再依赖文本关键词，因此所有语言的通知颜色/徽标一致。本地化词典位于 `cinema\Localization\<lang>\cinema.json`，详见上方「多语言 / I18N」。
- **媒体播放限制**：直播、番剧、`b23.tv` 短链接和需要登录的视频尚未支持。自动播放、嵌入策略、地区和网络限制可能阻止播放，浏览器代理尚未接入游戏设置。

### 在编辑器里修改首映厅

打开 `cinema/cinema.sbproj` 和 `Assets/scenes/theater.scene`，在编辑模式下展开 **Premiere • Auditorium**。保存时保留配套的 `theater.scene_d`。按 Play 可检查银幕和菜单。

- **03 Seating** 下的 Row A 至 Row F 由前向后排列。移动整排会带上座椅、地台、地毯和半阶。也可以单独选中 A01 等座椅，替换 ModelRenderer 的模型。编辑 `club_seat.vmdl` 会影响所有引用它的座椅。
- **02 Stage & Drapes → Screen** 同时包含实体边框和 Projection Surface。移动或等比缩放 Screen 可以保持两者对齐。Projection Surface 上保留 `WorldPanel` 和 `CinemaScreenPanel`。面板尺寸 800×450、缩放 12，对应 480×270 世界单位。
- **Camera** 决定初始位置、朝向和视野。相机初始高度与脚下地面的差值决定观察高度。可行走的地面、地台和半阶需要 `BoxCollider` 及 `cinema_floor` 标签。墙面和舞台的碰撞体用于限制移动。座椅可穿行。
- **01 Architecture、04 Side Galleries、05 Projection Booth、06 Lighting** 分别管理建筑、侧墙、放映间和灯光。移动壁灯模型时，记得同步移动 Lighting 下对应的 Sconce 光源。

### 开发迭代提示
- 更改发行组织或包名后，先保存工作并重启编辑器。本项目从 `local.cinema` 切换到 `teasofficial.cinema` 时，旧会话保留了两套程序集，造成命令重复注册、材质输出归属冲突和模型构建阻塞。检查最新的 `Content build` 统计和资源状态，单看 C# 编译结果会漏掉这类问题。
- 本机访客加入时可能先加载已发布的工坊包，再接收编辑器构建。排查启动异常时，分别查看引擎目录的 `logs/sbox.log`（访客）和 `logs/sbox-dev.log`（编辑器），留意异常出现在本地项目编译之前还是之后。只更新开发目录不会替换已发布的版本。
- 修改 `Code\*.cs` 后，编辑器会自动重编译并热加载；重新 Play 即可看到新逻辑（若在 Play 中热加载失败，先 `stop-cinema-host.bat` 再启动）。
- 修改 `.scene` 或 `Input.config` 需要重开编辑器 / 重新 Play，不能只靠 C# 热加载。
- 首次打开工程或新增资源时，让编辑器先完成一次场景/资产编译，生成最新的 `Assets\scenes\theater.scene_c`；只靠无头 `sbox-server.exe` 不会把未编译的 `.scene` 源码变成可加载资源。

---

## 这个基底刻意还没做的部分（后续路线）

1. **平台播放完善**：继续验证 B 站不同布局的音量条、原生 MP4 兼容性和跨机器画面同步，完善 YouTube 音量、时长、结束回报及直播、番剧、短链接和代理支持。
2. **队列投票排序 / 点赞点踩**（GMod cinema 的 upvote-only 队列模式与 queue mode 3）；当前为 FIFO + 跳过投票。
3. **多影院与私有影院**：当前只有 1 个公共影院；没有影院租赁、货币/PointShop 对接、租客过滤器。
4. **座位交互**：座位已可在场景编辑器中布局，尚未实现游戏内就座、换座、占用与断线释放。
5. **玩家表现**：当前是第一人称观察者相机，没有物理角色、第三人称模型、头像/名称牌、语音、爆米花武器。
6. **持久化与运维**：没有影片历史数据库、自动更新提示、Discord 通知、RCON/Web 管理面板；I18N 目前提供 en / zh-cn / zh-tw / ja 四套完整词典，更多语言可按上方步骤直接添加。
7. **专服验收**：验证 Linux 面板下载工坊版、远程客户端加入、服务器重启和后续工坊更新。

---

## 与参考仓库的对应关系

| PurrCoding/cinema（GMod Lua） | 本工程（s&box C#） |
|---|---|
| `THEATER`：状态、队列、所有权、跳过票、锁定 | `CinemaTheater`：服务端权威状态机 |
| `VIDEO`：服务类型、标题/时长、请求者、播放时间 | `CinemaQueueItem` + 当前影片字段 |
| `SERVICE`：URL 匹配/元数据/播放器 | `CinemaText`、`CinemaBilibili`、`VideoPlayer` 和 `WebPanel` |
| 剧院网络消息 / 定时同步 | `CinemaRpc`：`[Rpc.Host]` + 快照广播 + 客户端本地插值/漂移校正 |
| DHTML/CEF 播放器 | 原生 `VideoPlayer` + `WorldPanel` 大银幕 |
| Scoreboard 队列/请求/管理员 UI | `CinemaHud` 纯 C# 屏幕 HUD |
| `cinema_queue_mode` / `cinema_skip_ratio` 等 ConVar | `cinema_skip_ratio` / `cinema_queue_limit` 等 ConVar（按 s&box 架构取舍） |
