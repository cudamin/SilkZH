# Silkbound 0.3.40 简中增强版 v2

2026-12-14，基于 Silkbound 发布包中的 SSMP 80da5b5，许可证见 SSMP/LICENSE。上游改动记录见 SSMP/CHANGES-COOP.md。保留 SSMP、Silkbound 及各原作者版权。修改文件清单见 CHANGED.txt，清单标明此次修改日期。

原简中版包含菜单、聊天、首领战汉化、中文输入、头顶文字、Steam 回调主线程分发、房主席位与重连处理。人数编译开关为 SILK_FIVE。

2026-12-15 的增强版新增五款披风配色、角色重叠淡化、本机箭头、队友雷达和地图姓名。五款配色沿用皮肤编号 248 至 252。小怪倍率为 1.5 或 2，场景初始化时按静态实体编号选择增援。沿用 SSMP 的实体注册、场景主机和状态同步。首领集合通过 BossRule 的开战事件、随包首领表和游戏原生入口执行。BossRule 文件保持原样，文本与事件均在运行时挂接。

增强版在标准插件协商中注册 SilkboundZH 2.0。服务器设置增加 DoubleMobHealth 和 RallyAtBoss，并使用可靠插件消息传送召集信息。只应与同版联机，沿用原游戏版本校验、存档字段表和角色皮肤字节。房主可用 /set mobhp 1.5、/set mobhp 2 和 /set bosswarp on 或 off 调整设置。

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
