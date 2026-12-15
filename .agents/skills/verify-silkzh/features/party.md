# 队友定位

玩家用头顶箭头认出自己，用雷达判断同房间队友的相对方向，还能在地图上查看队友编号和名字。

## Sub-features

- `party-self` 本机角色头顶的黄色箭头。
- `party-return` 切图重逢后，同一房间内每名队友只显示一个人物，离开后人物消失。
- `party-radar` 同房间队友的方位、编号和昵称。
- `party-map` 快速地图和大地图上的队友标签及跨房显示设置。
- `party-status` 生命与临时面具、同房和异地状态、救援指向。
- `party-signal` 标记轮盘、方向、冷却和自动清理。
- `party-recovery` 断线后的手动重连、地图和位置补送。
- `party-stats` 本次联机个人战斗记录。

## How to get to it (user POV)

开始联机后，在游戏画面查看自己头顶和右上角。打开快速地图，再打开大地图。房主按 Y 打开聊天调整地图显示。

进入“多人游戏 → 同行设置”选面板、身影、特效与同行标记。游玩时按 G 或右摇杆键，按 Y 输入 `/stats`。

## Driving it with Probe and two clients

Preconditions: 两端已入局并可自由移动。选择有有效地图坐标的相邻房间，准备可查看该区域的测试存档。

- **本地检查**。运行 `py -3 $v --players 5 --mode probe`，核对 `PASS rendered geometry Self Arrow`、`PASS rendered geometry Party Radar`、`PASS map player ID and name` 及 `PASS remove guide`。
- **切图消息**。分别用 4 人和 5 人版运行 `probe`。两名队友离开、只有 1 号返回时，同批发送和延迟重发的离开名单都应只剩 2 号。核对 `PASS same-room reload keeps the new scene on the host`、`PASS later real departure still works` 和 `PASS second retry preserves original scene order and new departures`。这些检查只覆盖消息处理。
- **双方重逢**。房主留在门边，队员切到邻图后立即返回并站定，再走动。交换角色重复，最后两人先后穿过同一道门。录下双方视角，确认分开后人物移除，重逢后各能看到对方的一个人物且位置跟随移动。只看到名字、雷达或地图标记也算失败。
- **状态与救援**。检查 `PASS party status masks and rescue hint`、`PASS party signal wheel labels` 与两类通知读写。`party-sample.png` 是模拟绘制。实机让队友受伤、换房、倒地和接受救援，检查只有同场且确认有茧才指向救援，靠近可提示缚丝。攻击时精简，停止三秒后恢复。隐藏不影响队友显示。
- **快捷标记**。轻按标记，长按 0.25 秒，键盘按 1 至 7 或右摇杆选向，松开发送，8 取消。测试两秒冷却、八秒消失、跨房只显示文字、聊天时不触发。检查 `/stats` 命中和估计伤害只统计本人，离房清空。
- **恢复**。断线后保留进程和昵称，手动从原入口重入，队友保持静止。查验地图标记、朝向和席位，移交场景后无重复。地图定位最多每秒五次，入房后约 0.5 和 3 秒补送，停步及转身约 350 毫秒补送。连续三次往返延迟不低于 250 毫秒时提示偏高，连续三次有效读数不高于 150 毫秒时提示恢复。
- **换位**。两端在同一房间贴身左右换位，再让多名队友同时站在一侧。箭头跟随本机，雷达里队友点随相对位置换边。同向队友避让时应保留在正确一侧。在两种地图缩放下检查长名不重叠，记录换位前后双方画面。
- **离房和补发**。核对 `RecoveryRulesTests` 的先入图后名单、等待期间转身、收到离场与延迟补发场景。让一名成员中途离开，检查其他队员地图更新不被推迟。核对 `ReusedSeatRejectsLastOccupantsDelayedDownBeforeFirstNewHeartbeat` 和 `FullPartyIgnoresLateCopiesAcrossTwoSerialWraps`，防止旧状态覆盖新队员。
- **摇杆松开**。摇杆已偏转时轻按 R3 仍应标记当前位置。长按选中取消再松开，不应因为回弹误发集合。核对 `ReleasingStickOverAnAdjacentSectorDoesNotUndoDisplayedCancel` 和 `KeyboardNumberPressedInTheGReleaseFrameIsStillAnExplicitChoice`，同时记录实体手柄表现。
- **换房**。让队友进入相邻房间，确认同房雷达不再显示该队友。分别打开快速地图与大地图，默认应看到带有编号和昵称的队友标签。让队友返回，检查没有重复标记。
- **设置和离开**。房主输入 `/set globalmapicons off`，在未佩戴罗盘的测试条件下复测，随后恢复原值。队友退出后确认两种地图和雷达均不再保留该玩家。

## Gotchas

- 仅有探针生成的模拟坐标无法证明换房同步。未解锁地图、无有效坐标或缺第二名玩家时记录缺失条件。长昵称在雷达上可能缩写，用编号核对。
