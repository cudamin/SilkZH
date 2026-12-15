# 房主设置与首领集合

房主从聊天调整普通怪物的生命倍率和首领战规则。队员触发支持的首领战时，其余队员可自动集合。

## Sub-features

- `host-mob` 查询和修改小怪倍率，观察换房生效。
- `host-boss` 分别调整首领等待、生命值增幅和自动集合。
- `boss-rally` 观察异地集合、已到场队员和关闭集合的行为。
- `boss-invite` 拒绝邀请、并发触发、离场撤销和分散落点。
- `coop-ladders` 多人同场通过限时通道，检查关闭和恢复。
- `boss-dynamic` 开战时按参战人数选取首领生命倍率。

## How to get to it (user POV)

联机中按 Y 输入 `/help` 查看命令，房主用 `/set` 调整选项。任一队员在支持的首领房触发开战事件。

建房前可在“房间规则”调预设和临时梯子。五人版方案 B 默认关闭集合和等待。四人版保持原有默认。聊天中用 `/set preset B` 恢复自由探索。

## Driving it with Probe and two clients

Preconditions: 两端已入局。准备可重复进入的普通房间和未击败且支持集合的首领存档。测试前记录房主各项原值。

- **组件检查**。运行 `py -3 $v --players 5 --mode probe`。检查 `PASS patrol 9 HP rounds up to 14`、`PASS patrol x2 includes reinforcements`、`PASS boss rally landing inside trigger`、`PASS boss rally reliable notice roundtrip` 和 `PASS Boss HP x3`。四人版默认倍率为 `x2.5`。
- **调整倍率**。用 `/set mobhp` 读回原值，依次输入 `/set mobhp 2`、`/set mobhp 1.5`。每次重新查询并进入新房间。用相同伤害条件比较同类小怪，双方应看到一致的结果。
- **开启集合**。房主依次输入 `/set bosswarp on`、`/set bosswait on`、`/set bosshp 50` 并分别查询。触发者走进战斗区正式开战。异地队友应收到“正在前往首领房”提示，抵达后观察落点和双方场景。已在战斗区内的队员应保持原位。
- **关闭集合**。在另一个未击败的支持场景或还原后的测试档中设置 `/set bosswarp off` 并查询确认。触发后队员仍在原房间。单独核对 `/set bosswait off` 的效果。结束后逐项恢复原值。
- **邀请与冲突**。房主输入 `/set bossconfirm on`。F6 前往、F7 或 15 秒超时留下。并发触发两个不同首领时只能有一个集合目标，原触发者离房后任务应撤销。核对 `PASS boss invitation sequence and rank` 与四条 `PASS boss landing rank`，实机检查狭窄落点仍安全。
- **限时通行**。检查 `PASS temporary step hook` 和 `PASS timed passage hook`。同场两端比较 `/set ladders on` 与 `off`，分别实测 Dock_02、Library_07 和 Song_04 对应临时桥，开启后首次无人时应多留约三秒。离开、退房、重新踏入和独自分队时核对恢复。Under_13 持久桥及阁楼梯进度应保持原样。
- **动态生命**。检查 `PASS optional boss scaling hook`。房主先输入 `/set bosshpfixed 0` 和 `/set dynamic on`。按人数依次核对生命倍率 1、1.7、2.5、3.3，五人版再核对第五人到场时的 4 倍。更换房主、跨房观战和战斗中途加入时检查各端生命基线一致。固定倍率优先，退出后恢复之前的规则。
- **规则变更提示**。核对探针 `invite is voluntary`、`switch from invitation to auto rally`、`dynamic scaling fits chat row`、`inactive bonus is not announced` 和 `dynamic scaling restored`。聊天框应区分询问和自动集合，动态生命提示不应只剩一个句号另起一行。固定倍率覆盖期间不应播报未生效的加成。
- **边界时序**。核对 `CancellationRejectsLateCompetingTriggerButAllowsFreshInvitation` 的离场及超时两种情形。检查 `OneFrameReentryResetsNativeTimerBeforeHeroLeavesAgain`，再在限时桥延长期间短暂踏回，核对原生计时能立即接管。

## Gotchas

- 进入房间和实际触发开战是两个动作。剧情、倒地、切换场景会延迟集合。出现“自动集合超时”时保存两端提示和时间，手动前往不计作自动集合通过。
- 若测试档缺少合适进度，记录所缺场景或未击败条件，保留失败证据。不要修改玩家存档来制造通过结果。
