# 队友定位

玩家用头顶箭头认出自己，在游戏原生的快速地图和大地图上查看队友位置。队友的罗盘头像上方显示完整用户名，自己的地图图标沿用游戏原有规则。

## Sub-features

- `party-self` 本机角色头顶的黄色箭头。
- `boss-hide` 本机所在场景触发首领战后隐藏同场队友的人物，只保留头顶名字，结束后恢复；可在同行设置关闭。
- `party-return` 切图重逢后，同一房间内每名队友只显示一个人物，离开后人物消失。
- `party-map` 原生快速地图和大地图上的队友头像、用户名避让、无效坐标及跨房显示权限。
- `party-hud` 确认独立队伍面板、雷达、右侧名单和快捷标记轮盘已移除。
- `party-status` 队伍状态消息与救援提示。
- `party-signal` 保留的标记消息读写兼容性。
- `party-recovery` 断线后的手动重连、地图和位置补送。
- `party-stats` 本次联机个人战斗记录。

## How to get to it (user POV)

开始联机后，在游戏画面查看自己的头顶箭头。先打开覆盖当前场景的半透明快速地图，再打开大地图。房主可在“创建房间 → 房间规则 → 地图标记”设置显示条件，入局后按 Y 打开聊天调整。

进入“多人游戏 → 同行设置”调整队友身影、特效和首领战队友隐藏；在“首领战队友”选“保持显示”可关闭本机的首领战隐藏。游玩时按 Y 输入 `/stats` 查看个人记录。

## Driving it with Probe and two clients

双端实测前准备已解锁对应区域地图的测试存档。两端入局后，选择在同一张快速地图上可见且有有效坐标的两个相邻房间。另备一个无有效地图坐标的场景。

- **本地检查**。分别运行 `py -3 $v --players 4 --mode probe` 和 `py -3 $v --players 5 --mode probe`。核对 `PASS rendered geometry Self Arrow`、`PASS native quick map hook`、`PASS map usernames above peer icons`、`PASS retired party overlays absent`、`PASS remove guide`、`PASS boss fight hides peer figure and keeps overhead name`、`PASS boss hide follows local switch` 和 `PASS boss finish restores peer figure`。查看 `party-sample.png` 的模拟用户名布局。钩子和模拟图只能作为组件证据。`BossFightStateTests` 检查开战与结束轮次、迟到或乱序消息和断线清空。
- **首领战隐藏实景**。未击败的首领房中触发支持的 BossRule 首领战，同场玩家查看队友人物（含攻击和装饰）隐藏、头顶用户名仍显示，且本机角色不受影响。分别让首领战胜利、团灭、换图和离房，并测试中途加入、分队在另一场景开战以及“首领战队友”切到“保持显示”。对照菜单保存值，确认隐藏只影响本机画面；恢复后人物、面具、披风和二段跳羽翼正常。
- **原生地图实景**。同一分辨率和界面缩放下，分别留存原生和联机画面。双端先打开半透明快速地图，确认仍能看到下方的游戏场景，再开大地图并平移、缩放。每个有权限和有效坐标的队友只显示一个罗盘头像，上方完整显示用户名，不带编号。自己沿用原生罗盘的显示条件，不额外显示自己的用户名。分别尝试先开大地图和先开快速地图，关闭后均不得残留队友地图标记。
- **游戏画面**。移动、攻击、换房后检查自己头顶的箭头。确认没有独立队伍面板、雷达和右侧名单。分别轻按、长按并松开 G 和实体手柄的右摇杆键（R3），两端均不应出现标记轮盘或快捷标记。
- **切图消息**。分别用 4 人和 5 人版运行 `probe`。两名队友离开、只有 1 号返回时，同批发送和延迟重发的离开名单都应只剩 2 号。核对 `PASS same-room reload keeps the new scene on the host`、`PASS later real departure still works` 和 `PASS second retry preserves original scene order and new departures`。这些检查只覆盖消息处理。
- **双方重逢**。房主留在门边，队员切到邻图后立即返回并站定，再走动。交换角色重复，最后两人先后穿过同一道门。录下双方视角，确认分开后人物移除，重逢后各能看到对方的一个人物且位置跟随移动。只看到名字或地图标记也算失败。
- **状态与救援**。检查 `PASS party status notice roundtrip`、`PASS party signal notice roundtrip`、`PASS rescue prompt`、`PASS rebind reach widened` 和 `PASS rebind ground and revive state hooks`。前两项仅检查旧状态和信号通道的 `Notice` 消息读写兼容性；后三项只确认救援半径和 BossRule 挂钩已安装。另核对 `PASS rebind revive decision captured before release` 和 `PASS rebind revive decision survives released state`，确认生产接收前缀会保存本机复活判定，在 BossRule 清除倒地状态后仍保留。该模拟检查没有实际角色，不代表刚体与控制恢复已实测。实机让队友倒地，靠近约 4.5 单位内检查救援提示和救起效果；在首领房空中被打至倒地时茧应落在下方地面，空中/地面复活后人物应能正常下落、受击和操作。
- **个人记录**。检查 `/stats` 命中和估计伤害只统计本人，离房清空。
- **恢复**。断线后保留进程和昵称，手动从原入口重入，队友保持静止。查验地图标记、朝向和席位，移交场景后无重复。地图定位最多每秒五次，入房后约 0.5 和 3 秒补送，停步及转身约 350 毫秒补送。连续三次往返延迟不低于 250 毫秒时提示偏高，连续三次有效读数不高于 150 毫秒时提示恢复。
- **换位与长名**。两端在同一房间贴身左右换位。另用多个不同的 20 字中文昵称，让队友聚到一起再分开。在两种地图上记录换位前后双方画面，检查用户名完整、互相错开，头像始终对应实际位置。
- **离房和补发**。核对 `RecoveryRulesTests` 的先入图后名单、等待期间转身、收到离场与延迟补发场景。让一名成员中途离开，检查其他队员地图更新不被推迟。核对 `PartyStatusTests` 中状态序号回绕和旧消息去重。
- **换房和无效坐标**。开启“始终显示”，让队友进入相邻房间，两种地图都应显示更新后的位置。再让队友进入无有效坐标的区域，确认旧位置和名字消失，地图原点没有误标。回到可定位区域后只恢复一份标记。
- **设置和离开**。房主输入 `/set globalmapicons off`，让队员分别卸下和佩戴罗盘，在跨房条件下检查该队员的位置按罗盘规则隐藏和恢复。用 `/set globalmapicons on` 复查始终显示，随后恢复原值。分别测试主动离房和断线，另一端在两种地图上都应清除该玩家的头像和用户名。

## Gotchas

- `party-sample.png` 无法证明原生地图实景效果或换房同步。首领战隐藏的组件检查不能证明实景渲染、触发时机或恢复画面，缺对应进度、第二台设备或多人长名条件时，分别记录缺失条件与未测入口。
