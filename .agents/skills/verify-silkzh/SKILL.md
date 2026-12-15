---
name: verify-silkzh
description: 在 Windows 上验证 SilkZH（空洞骑士丝之歌 Silkbound／SSMP 多人联机插件）的中文菜单、皮肤、4 人与 5 人房、队友显示和首领规则。用于插件修改后回归、复现联机问题、发版前检查及收集实机证据。
---

# 验证 SilkZH

先读[功能地图](features/README.md)，按入口标记结果。从仓库根目录使用 Windows PowerShell。游戏是主入口，辅助入口为 xUnit 和 BepInEx 探针。不能同时驱动同一用户下的游戏实例。

## Launch

使用 Python 3.12+、.NET SDK 10、简体中文字体和至少 12 GiB 临时空间。首次还原可能访问 NuGet。编译引用默认取自 `C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong`，由 `--game` 覆盖。另需自有的 GOG 游戏及 BepInEx 5、Silkbound 0.3.40。默认运行源是 `%TEMP%\SilkZH-80da5b5-check`，也可以为所有命令加 `--runtime 'C:\GOG Games\Hollow Knight Silksong'`。二者只读。不要把 Steam 安装当作批处理运行源。

```powershell
$v = '.\.agents\skills\verify-silkzh\scripts\verify.py'
py -3 $v --doctor
if ($LASTEXITCODE -ne 0) { throw '检查运行条件' }
py -3 $v --players 5 --mode menu
```

每条非诊断命令独立完成启动、驱动和清理。在随机临时目录复制源文件，运行 Refs，从 Steam 引用构建 `LocalZH.csproj`，再运行同人数的 net10.0 测试。按清单复制 GOG 运行库、BossRule 与加载器，安装刚生成的 SSMP 和一个本次编译的驱动。无须预置配置或存档，SSMP 首次启动在副本 `LocalMenuTest` 内生成设置。仅菜单验证，无选档或开房。启动参数为 `-batchmode -force-d3d11 -nosound -logFile runtime.log`。

`menu` 要看到 `READY StartMultiplayerButton players=5`（4 人版对应 4）和首个 `VIEW Multiplayer`。`probe` 要看到 `PASS isolated configuration` 与 `PASS GameStyleMenu`。只有加载器日志不足以证明菜单可用。两种模式各自退出进程并删除副本。

需要在本机保留通过验证的插件时，可加 `--keep-plugin`。驱动在本轮证据目录保留 `SSMP.dll` 并比对哈希。只在 `result.json` 的 `passed`、`cleaned`、`savesUnchanged` 全为真时使用该文件，不提交二进制文件或分享原始日志。

## Doctor

有异常时先运行 `py -3 $v --doctor`。只读检查进程占用、SDK、剩余空间、引用和运行依赖，输出两套游戏程序集和 BossRule 的哈希。副本和正式版哈希可以不同，记录实际版本。缺少运行源则显式传入已有 GOG 路径。已有游戏实例时等其退出，不接管。运行后核对本轮 `result.json` 中的模式、人数、哈希、退出码与同目录日志，不复用根目录的历史记录。

## Drive

```powershell
py -3 $v --players 4 --mode menu
py -3 $v --players 4 --mode probe
py -3 $v --players 5 --mode probe
```

- `menu` 在 Unity 事件系统提交主菜单按钮和各页面的按钮，检查同行设置保存、返回焦点和导航顺序。五人版首次选择方案 B 并退出，确认进程结束后在同一副本重启，读回 B 再切回 A。首次证据在 `first-launch/`，重启证据在本轮证据目录，两次均须通过。用[菜单导航](features/menu.md)判定。只在外部匹配兼容查询处返回离线结果，核对 `MMS offline responses=`。这不代表整个程序没有其他网络流量。
- `probe` 复用仓库探针，用隔离配置、模拟名单和临时对象覆盖[昵称与独占造型](features/identity.md)、[房间](features/rooms.md)、[队友位置](features/party.md)和[首领与房主设置](features/boss.md)的部分行为。该模式涉及内部调用，结果只计作组件检查。
- 真机联机按地图另测。使用获准的独立测试机器、同版插件、不同名字和可丢弃存档。逐项记录实测、失败或未测。无授权时不开放公网房间、不邀请真实联系人。

## Evidence

在 `artifacts/verify/` 下查看命令输出指定的唯一目录。留存 `sources.json`、构建日志、`unit.trx`、`LogOutput.log`、`runtime.log`、`result.json` 以及对应模式的 `menu-journey.txt` 或 `probe-results.txt`。在 `menu-journey.txt` 按顺序核对 `ACTION` 和 `VIEW`，检查目标加载、原页面消失及返回后的状态。空配置的旧选色值应保持 `DressColor=0`。视觉验收另对照同分辨率下的原生界面与菜单截图。要求测试数大于零、无失败跳过、进程退出 0、`passed`、`cleaned`、`savesUnchanged` 都为真。存档比对只涵盖脚本列出的文件类型，不涵盖注册表和全部游戏偏好。

多人证明须记录双方操作前后画面、端别、游戏与插件版本、连接方式、观察到的副作用。失败写清未满足的条件和最早失败步骤。断线重连、Steam 邀请、公开匹配各自取证。只在生产已有的外部接口边界模拟，不能用内部赋值、模拟包或单端结果推断跨机成功。证据留在本地，分享前隐藏邀请码、身份、地址、个人路径和密钥。

## Cleanup

驱动请求正常退出。超时只结束本次启动的进程，脚本在异常路径亦清除临时目录。每次查看 `result.json` 的 `cleaned` 并重新打开证据文件。若进程被外部中断，核实本次命令、临时路径和 PID 的归属再清理，保留证据。切勿按进程名批量结束或删除 `run`、运行源及正式目录。手动联机时仅退出本次测试房间，恢复改过的设置，核对存档备份。

## Helpers

[verify.py](scripts/verify.py) 是唯一命令入口。它将 [MenuJourney.cs](scripts/MenuJourney.cs) 或 `probe/Probe.cs` 单独交给 `probe/Probe.csproj` 编译。不要将驱动装入正式游戏。仓库原 `check.ps1` 依赖已准备好的固定副本，会覆盖其中的插件和日志，不能与其他验证共用。
