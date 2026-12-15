# Silkbound 0.3.40 简中增强版 v3

2026-12-14，基于 Silkbound 发布包中的 SSMP 80da5b5，许可证见 SSMP/LICENSE。上游改动记录见 SSMP/CHANGES-COOP.md。保留 SSMP、Silkbound 及各原作者版权。修改文件清单见 CHANGED.txt，清单标明此次修改日期。

原简中版包含菜单、聊天、首领战汉化、中文输入、头顶文字、Steam 回调主线程分发、房主席位与重连处理。人数编译开关为 SILK_FIVE。

2026-12-15 的增强版新增五款自动分配的造型、角色重叠淡化、本机箭头、队友雷达和地图姓名。编号 248 至 252 依次为霜冠、绯印、青藤、流焰、星月。`FacePaint` 读取本机角色当前帧，由 `MaskDesign` 绘制额纹、双角与披风，保留眼窝、轮廓和透明度。插件不附带游戏角色图集，离房时恢复原有渲染。小怪倍率为 1.5 或 2，场景初始化时按静态实体编号选择增援。沿用 SSMP 的实体注册、场景主机和状态同步。首领集合通过 BossRule 的开战事件、随包首领表和游戏原生入口执行。BossRule 文件保持原样，文本与事件均在运行时挂接。

增强版在标准插件协商中注册 SilkboundZH，四人版为 `3.0-4`，五人版为 `3.0-5`。服务器设置包含 DoubleMobHealth 和 RallyAtBoss，并使用可靠插件消息传送召集信息。房主可用 /set mobhp 1.5、/set mobhp 2 和 /set bosswarp on 或 off 调整设置。

与 2.0 相比，入房成功的 `ServerInfo` 在 `GameStarted` 后追加一个字节 `LocalSkinId`，可靠的 `PlayerConnect` 在 `Username` 后追加一个字节 `SkinId`。已有玩家沿用 `PlayerInfo.SkinId`。拒绝消息和存档字段表不变。升级前全队退出游戏，备份各自的插件和配置，再一起换成同版构建。回退时全队恢复备份并重新建房。旧的 `DressColor` 值保留，房内造型不写入存档。

## 五人规则与兼容性

五人版只在首次创建 `FivePlayerRules` 时复制旧房主配置并应用自由探索预设。四人版继续使用 `ServerSettings`。原有物品共享和存档字段表不变。`/set preset B` 不会修改物品共享、外观或梯子开关。`/stats` 仅保留本次连接的本机统计。

`ServerSettingsUpdate` 在 `RallyAtBoss` 后顺序追加 `ConfirmRally`、`DynamicDifficulty`、`KeepLadders` 三个布尔值。召集请求增加序号，通知携带来源、落点序号和确认标志，完成与撤销消息带集合编号。新增独立的 `SilkZH.Status` 队伍状态和 `SilkZH.Signal` 快捷标记通道，随核心插件一起协商版本。旧接口端应在收到新布局前被拒绝。恢复旧版本时同时恢复所有人的旧插件和配置，退出后重新建房，无需转换游戏存档。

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
