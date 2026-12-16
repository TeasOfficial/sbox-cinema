# S&box Cinema 基底玩法

这是一个用 s&box（Source 2 / C#）实现的 **GMod Cinema 风格电影院玩法基底**，参考了 [PurrCoding/cinema](https://github.com/PurrCoding/cinema) 的玩法结构（影院状态机、队列、播放同步、投票切片、房主控制、媒体直链播放器），代码为全新编写的 s&box C# 实现。

- 工程位置：`cinema/cinema.sbproj`，用 s&box 编辑器打开并编译场景。仓库不含游戏、SteamCMD、专服程序或本机配置。
- 开发清单与本地多人验收步骤：[TODO.md](TODO.md)。
- 工程标识：`local.cinema`（本地未发布）
- 引擎版本：`26.12.15b`（s&box 客户端 / 编辑器 / 专用服务器均已对齐）

---

## 当前已实现的基底功能

### 影院与播放
- **一个公共影院**：进入即加入影院，服务器权威维护当前影片、队列、播放时钟、跳过票数和队列锁。
- **3D 电影院场景**：代码生成的放映厅，包含地板、墙面、天花板、舞台、6 排座椅、壁灯、出口标识、发光银幕边框，以及一个 800×450 的 `WorldPanel` 世界银幕。
- **多来源播放**：直链 HTTP(S) 视频（MP4 / WebM 等）由 s&box 原生 `VideoPlayer` 解码；YouTube 和 Bilibili 普通视频链接使用平台嵌入页显示在世界银幕。
- **播放同步**：客户端按序接收快照，估算半程延迟、小幅平滑校时。直链可读取播放进度并纠偏；网页暂停时卸载，恢复或跳转时按服务器秒数重载。控制台 `cinema_resync` 可让本机重新对时，不影响其他观众。
- **Bilibili**：支持普通 BV/av 视频及 `?p=2` 等分 P。开始播放时主机尝试读取该分 P 的标题及时长；播放使用[官方外链播放器](https://player.bilibili.com/)。外部接口可能拒绝访问（如 HTTP 412），此时保留嵌入播放，管理员可在客户端控制台执行 `cinema_duration 180` 设置当前影片总时长为 180 秒。
- **自动切片**：按已知时长或未知时长的 `cinema_max_duration` 上限推进，队列为空则待机。网页的实际进度、缓冲、播放结束与失败事件无法直接读取，切片依据服务器时钟，并非网页结束回调。
- **内置演示片单**：默认启用（`cinema_demo_playlist`），启动时自动排队 3 段 Facepunch 测试视频；传 `+cinema_demo_playlist 0` 可关闭。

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
| `cinema_demo_playlist` | `1` | 启动时自动排入 3 段演示片；`0` 为空影院 |
| `cinema_skip_ratio` | `0.66` | 投票跳过所需观众比例（0.05–1） |
| `cinema_queue_limit` | `50` | 等待队列最大长度（1–200） |
| `cinema_sync_interval` | `1.0` | 状态快照广播间隔，秒（0.25–10） |
| `cinema_max_duration` | `10800` | 单部影片允许的最大时长（秒） |
| `cinema_admin_steamids` | 空 | 逗号分隔的额外管理员 SteamID64 |

### 多语言 / I18N

- **当前提供 4 套完整词典**（各 116 个键，键集合与占位符完全一致）：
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

## 测试服务器怎么用

> **重要限制（已在本机 26.12.15b 实测）：**
> 无头专用服务器 `sbox-server.exe` 运行**未发布的本地工程** `local.cinema` 时，服务端逻辑、演示片单、自动切片都正常，但零售版 `sbox.exe` 客户端连接时会报
> `Package local.cinema wasn't found!` / `GameInstance load failed`，因为无头服务器不会向零售客户端广播 dev-host 流式包。
> 因此当前阶段：
> - **本地多人实测** → 用 `start-cinema-host.bat`（编辑器 Play 模式作为宿主，支持 `-joinlocal` 本地客户端）；
> - **无头专用服务器** → 用于服务端逻辑/日志回归测试，或等工程发布到 sbox.game / Steam Workshop 后，把 `+game` 换成已发布识别人即可让真实玩家加入。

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
- 通过 `join-cinema-host.bat` 拉起的访客客户端只支持本地回环连接，不能用于远程好友测试；远程联机需要发布工程后走 Steam 大厅/专用服务器。

### 方式 B：无头专用服务器（逻辑回归 / 发布后使用）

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
  +cinema_demo_playlist 1 ^
  +cinema_skip_ratio 0.66
```

已实测结果：
- 本地工程编译成功、场景加载成功、公共大厅创建请求发出、`Server started!`；
- 内置演示片单自动播放并按设定时长自动切片（日志：`Auto-advanced after finishing ...`）；
- 玩家连接路径当前受未发布 `local.cinema` 限制，见上方说明。

**发布后启用真正的专用服务器：** 在 s&box 编辑器中完善 `Org` / `Ident` 和发布信息，通过 `Publish...` 发布（Hidden 可见性也足以让客户端按 ident 解析包），然后把 `scripts/start-cinema-server.ps1` 里的 `+game "<本地 .sbproj 路径>"` 换成 `+game <org.ident>`，并去掉仅本地开发用的参数即可。之后玩家可从服务器列表加入，或从服务器控制台 `status` 取大厅 ID 后用 `connect <lobbyId>` 加入。

---

## 工程结构

```
sbox-cinema\                     ← 以下包含本地安装和运行时生成的文件
├─ README.md                     ← 本文件
├─ cinema\                       ← s&box 游戏工程
│  ├─ cinema.sbproj
│  ├─ Code\
│  │  ├─ CinemaModels.cs          数据模型、ConVar、演示片单、URL/文本工具
│  │  ├─ CinemaTheater.cs         服务端权威状态机（队列、时钟、投票、权限、快照）
│  │  ├─ CinemaNetwork.cs         RPC 边界 + 客户端状态缓存/本地插值时钟
│  │  ├─ CinemaBootstrap.cs       场景入口：大厅创建、连接监听、服务端 Tick
│  │  ├─ CinemaClient.cs          本地表现层装配（场景、HUD、相机）
│  │  ├─ CinemaWorld.cs           影院房间生成 + WorldPanel 世界银幕/VideoPlayer
│  │  ├─ CinemaHud.cs             屏幕 HUD（底部 Premiere Dock / 右侧 Concierge 面板 / Toast）
│  │  ├─ CinemaObserver.cs        第一人称观察者相机与 TAB 菜单切换
│  │  └─ UI\
│  │     ├─ CinemaLoc.cs          本地化门面（Language.GetPhrase / Notice 解析 / 语气徽标键）
│  │     ├─ CinemaTheme.cs        Art Deco 设计令牌、语气解析、HUD/银幕内嵌样式表
│  │     ├─ CinemaScreenPanel.cs  3D 世界银幕 UI + VideoPlayer 同步
│  │     └─ CinemaUiHelpers.cs    纯 C# UI 构建助手
│  ├─ Localization\              多语言词典（en / zh-cn / zh-tw / ja，各含 cinema.json）
│  ├─ Editor\Assembly.cs
│  ├─ Assets\scenes\theater.scene 启动场景（编辑器编译生成 theater.scene_c）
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
- **银幕布局注意点**：`WorldPanel` 以 0.05 的屏幕→世界比例映射面板像素，并通过 GameObject 的均匀缩放决定物理尺寸；屏幕对象用 `LocalScale = (20,20,20)` + `PanelSize = (800,450)` 得到 800×450 世界单位的银幕。其根面板内部再以 2 倍渲染子元素，所以 `CinemaScreenPanel` 里的子元素坐标/字号用了减半值。

### 开发迭代提示
- 修改 `Code\*.cs` 后，编辑器会自动重编译并热加载；重新 Play 即可看到新逻辑（若在 Play 中热加载失败，先 `stop-cinema-host.bat` 再启动）。
- 修改 `.scene` 或 `Input.config` 需要重开编辑器 / 重新 Play，不能只靠 C# 热加载。
- 首次打开工程或新增资源时，让编辑器先完成一次场景/资产编译，生成最新的 `Assets\scenes\theater.scene_c`；只靠无头 `sbox-server.exe` 不会把未编译的 `.scene` 源码变成可加载资源。

---

## 这个基底刻意还没做的部分（后续路线）

1. **平台播放完善**：验证并完善 YouTube、Bilibili 的自动播放、时长/结束回报、直播/番剧/短链接和代理支持；当前普通视频使用嵌入页，行为需在真实客户端验证。
2. **队列投票排序 / 点赞点踩**（GMod cinema 的 upvote-only 队列模式与 queue mode 3）；当前为 FIFO + 跳过投票。
3. **多影院与私有影院**：当前只有 1 个公共影院；没有影院租赁、货币/PointShop 对接、租客过滤器。
4. **场景化地图/座位编辑**：当前影院房间由代码生成，座位不可交互就座；没有地图位置盒、座位编辑器、观战/走动角色模型。
5. **玩家表现**：当前是第一人称观察者相机，没有物理角色、第三人称模型、头像/名称牌、语音、爆米花武器。
6. **持久化与运维**：没有影片历史数据库、自动更新提示、Discord 通知、RCON/Web 管理面板；I18N 目前提供 en / zh-cn / zh-tw / ja 四套完整词典，更多语言可按上方步骤直接添加。
7. **发布配置**：`Org` 仍是 `local`，尚未发布到 sbox.game / Steam Workshop；这是专用服务器对真实玩家开放前必须做的一步。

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
| `cinema_queue_mode` / `cinema_skip_ratio` 等 ConVar | `cinema_demo_playlist` / `cinema_skip_ratio` / `cinema_queue_limit` 等 ConVar（按 s&box 架构取舍） |
