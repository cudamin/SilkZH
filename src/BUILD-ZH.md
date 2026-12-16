# SilkZH 3.2.0 构建说明

2026-12-14，基于 Silkbound 发布包中的 SSMP 80da5b5，许可证见 SSMP/LICENSE。上游改动记录见 SSMP/CHANGES-COOP.md。保留 SSMP、Silkbound 及各原作者版权。修改文件清单见 CHANGED.txt，清单标明此次修改日期。

原简中版包含菜单、聊天、首领战汉化、中文输入、头顶文字、Steam 回调主线程分发、房主席位与重连处理。人数编译开关为 SILK_FIVE。

2026-12-15 的增强版新增五款自动分配的造型、角色重叠淡化、本机头顶箭头和队友地图标记。编号 248 至 252 依次为霜冠、绯印、青藤、流焰、星月。`FacePaint` 读取本机角色当前帧，由 `MaskDesign` 绘制额纹、双角与披风，保留眼窝、轮廓和透明度。插件不附带游戏角色图集，离房时恢复原有渲染。小怪倍率为 1.5 或 2，场景初始化时按静态实体编号选择增援。沿用 SSMP 的实体注册、场景主机和状态同步。首领集合通过 BossRule 的开战事件、随包首领表和游戏原生入口执行。BossRule 文件保持原样，文本与事件均在运行时挂接。

增强版在标准插件协商中注册 SilkboundZH，四人版为 `3.1-4`，五人版为 `3.1-5`，并新增 `SilkZH.Dps` 通道。服务器设置包含 DoubleMobHealth 和 RallyAtBoss，并使用可靠插件消息传送召集信息。房主可用 /set mobhp 1.5、/set mobhp 2 和 /set bosswarp on 或 off 调整设置。

与 2.0 相比，入房成功的 `ServerInfo` 在 `GameStarted` 后追加一个字节 `LocalSkinId`，可靠的 `PlayerConnect` 在 `Username` 后追加一个字节 `SkinId`。已有玩家沿用 `PlayerInfo.SkinId`。拒绝消息和存档字段表不变。升级前全队退出游戏，备份各自的插件和配置，再一起换成同版构建。回退时全队恢复备份并重新建房。旧的 `DressColor` 值保留，房内造型不写入存档。

本机原生二段跳生成特效时与队友动画共用 `WingPaint`。只更换当前实例的材质。当无造型角色复用特效、角色失去造型或离房时，恢复原材质。原生预制体和共享材质保持不变。

## 首领战结算与兼容

房主按 BossRule 的开战和结束事件记录场景与回合号。进入正在战斗的场景会收到当前轮次。房主用房间已有的重连身份关联成绩，换连接时仅以已确认伤害为基数，同一连接重复进场不重置。断线会清除本机记录、面板和待发报告。房主保留当轮数据到结算或关房，不追算断线前未收到的伤害。

`SilkZH.Dps` 继续用集合消息向参战者下发 `Begin`、`Finish`、`Result`。客户端的可靠 `Report` 保留单条布局，同一轮合并累计值，不同轮次依次发出。接收端独立分发重发记录。房主用起止时刻差计算小数秒，发出结束通知后等待至多 750 毫秒，收齐最终报告可提前出榜。等待时间不计入 DPS。两次开战之间的成绩相互独立。

每次连接首次收到该场景的开战通知前，客户端最多保留 1 秒内的 32 次候选命中，收到通知后按首领本体核对。同场重试时不追算轮次不明的命中。现有 `Result` 最多接受 `CoopLimit.Total` 行，中途换人导致参战身份超出人数上限时，只传伤害最高的四人或五人，团队合计和占比按榜内数据计算。

3.2.0 保留 `3.1-4` 和 `3.1-5`，未改消息布局或游戏存档。插件程序集版本为 `3.2.0.0`。发布脚本从已编译插件的 `PartyEdition` 常量读取联机标识并写入 `VERSION.txt`，独立于发布参数 `Version`。建议全队换用相同修复版本，旧构建仍可能漏报。

## 队友定位与界面

在“多人游戏 → 同行设置”切换“队友特效”后返回，重新进入核对保存值。在“多人游戏 → 创建房间 → 房间规则”选择预设。四人版读写自己的房规，保留五人配置和迁移标记。只有五人版会迁移完全匹配旧默认值的方案 B，手动设置但与旧默认一致时也会迁移。重新选 B 并重启即可验证持久化。

`GameMap.TryOpenQuickMap` 成功后和打开大地图时，`MapManager` 在原生地图上按房主的地图标记规则显示队友。罗盘头像跟随地图局部坐标，头像上方显示完整用户名，不加编号。多人靠近时只错开名字，保留头像的实际位置和本机原生罗盘的显示条件。

移除独立队伍面板、雷达、右侧名单和快捷标记轮盘，取消 G 与右摇杆键（R3）的标记操作。“同行设置”包含“队友身影”“队友特效”和“首领战队友”三行。首领战默认隐藏同场队友的人物、攻击和装饰，保留头顶名字，战斗结束恢复。该选项仅改变本机画面，可改为“保持显示”。左下角停止自动播报房规变更，保留手动聊天、命令回复、首领集合邀请和救援提示。

## 五人规则与兼容性

五人版只在首次创建 `FivePlayerRules` 时复制旧房主配置并应用方案 A（结伴同行）预设，采用小怪 1.5 倍、首领每多一人 +75%、自动集合且等待全员、每场两次救援、跨房地图图标。此前保存且仍是旧默认自由探索的 `FivePlayerRules` 会通过 `FivePlayerSchemeAApplied` 一次性迁移为方案 A。自定义规则和之后手动 `/set` 的选择不改动。四人版继续使用 `ServerSettings` 的原默认。原有物品共享和存档字段表不变。`/set preset A`、`/set preset B` 不会修改物品共享、外观或梯子开关。`/stats` 仅保留本次连接的本机统计。

`ServerSettingsUpdate` 在 `RallyAtBoss` 后顺序追加 `ConfirmRally`、`DynamicDifficulty`、`KeepLadders` 三个布尔值。召集请求增加序号，通知携带来源、落点序号和确认标志，完成与撤销消息带集合编号。移除队伍面板与快捷标记操作后，仍保留 `SilkZH.Status` 和 `SilkZH.Signal` 通道以兼容原有消息。这两个通道与 `SilkZH.Dps` 一起参与版本协商。旧接口端应在收到新布局前被拒绝。恢复旧版本时同时恢复所有人的旧插件和配置，退出后重新建房，无需转换游戏存档。

## 本地构建

需要 .NET SDK 10、Windows 游戏目录、BepInEx 5 和已安装的 Silkbound 0.3.40。在源码包解压根目录用 PowerShell 运行下列命令。若为启动器安装，可在独立的构建目录按手动安装版的结构组织自己的依赖。

```powershell
$g = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong'
dotnet run --project .\Refs -c Release -- $g
dotnet build .\SSMP\SSMP\LocalZH.csproj -c Release -p:Players=4 "-p:GameDir=$g" --source https://api.nuget.org/v3/index.json
dotnet build .\SSMP\SSMP\LocalZH.csproj -c Release -p:Players=5 "-p:GameDir=$g" --source https://api.nuget.org/v3/index.json
dotnet restore .\SSMP\SSMP.Tests\SSMP.Tests.csproj -p:TargetFramework=net10.0 --source https://api.nuget.org/v3/index.json
foreach ($n in 4,5) { dotnet test .\SSMP\SSMP.Tests\SSMP.Tests.csproj --no-restore -c Release -p:TargetFramework=net10.0 -p:Players=$n }
```

Refs 使用 Mono.Cecil 0.11.6 在 Refs/refs 下生成只用于编译的本地引用副本。这些文件不会写回游戏目录，请勿随插件发布。输出位于源码解压目录上一级的 build/4 和 build/5，安装时只使用 SSMP.dll。LocalZH.csproj 使用本地依赖和显式 BepInEx 插件元数据，原项目文件仍保留。
