# 房主设置与首领集合

房主从聊天调整普通怪物的生命倍率和首领战规则。队员触发支持的首领战时，其余队员可自动集合。首领战结束时结算每位玩家对首领造成的伤害与 DPS。

## Sub-features

- `host-feedback` 房规变更直接生效，保留手动聊天、命令回复和集合邀请。
- `host-mob` 查询和修改小怪倍率，观察换房生效。
- `host-boss` 分别调整首领等待、生命值增幅和自动集合。
- `boss-rally` 观察异地集合、已到场队员和关闭集合的行为。
- `boss-invite` 拒绝邀请、并发触发、离场撤销和分散落点。
- `coop-ladders` 多人同场通过限时通道，检查关闭和恢复。
- `boss-dynamic` 开战时按参战人数选取首领生命倍率。
- `boss-dps` 胜利或团灭后结算各玩家的首领伤害、DPS、占比和用时。

## How to get to it (user POV)

联机中按 Y 输入 `/help` 查看命令，房主用 `/set` 调整选项。任一队员在支持的首领房触发开战事件。

建房前可在“房间规则”调预设和临时梯子。五人版方案 A 默认开启自动集合和等待、小怪 1.5 倍、首领每多一人 +75%、每场两次救援、跨房地图图标。四人版保持原有默认。聊天中用 `/set preset A` 恢复方案 A，用 `/set preset B` 切回自由探索。

## Driving it with Probe and two clients

Preconditions: 两端已入局。准备可重复进入的普通房间和未击败且支持集合的首领存档。测试前记录房主各项原值。

- **组件检查**　分别用 `--players 4` 和 `--players 5` 执行 `probe`。检查 `PASS patrol 9 HP rounds up to 14`、`PASS patrol x2 includes reinforcements`、`PASS boss rally landing inside trigger` 和 `PASS boss rally reliable notice roundtrip`。四人版需有 `PASS classic 4P defaults` 与 `PASS Boss HP default x2.5`。五人版需有 `PASS scheme A five-player defaults`、`PASS Boss HP default x4` 和 `PASS Boss HP scheme B x3`。
- **配置和兼容**　核对 `PASS isolated host profile 4P` 与 `PASS addon compatibility 3.1-4`，五人版对应 `5P` 与 `3.1-5`。四人版保存后五人规则与迁移标记应保持不变。五人版首次遇到完全符合旧默认的方案 B 会迁移到 A，包括手动选定且与默认值相同的情况。再次选择 B 并重启后仍应为 B。另用两台设备实际尝试同版和异版入房，核对房主要求的版本。
- **跨轮与断线**　检查 `PASS boss DPS queued finals`、`PASS boss DPS full roster wipe` 和 `dps-sample.png` 的满员长昵称、伤害、DPS、占比。用可控时钟复测 1.9 秒 190 点、结束后延迟 750 毫秒处理和同场立即重开。双端检查晚到首击、原身份重连后 40 加 60 等于 100、同名不继承、分队同时结算和旧结果只进聊天。离房时本机清空面板与待发报告，房主仅保留当轮已确认成绩到结算或关房。
- **调整倍率**。用 `/set mobhp` 读回原值，依次输入 `/set mobhp 2`、`/set mobhp 1.5`。每次重新查询并进入新房间。用相同伤害条件比较同类小怪，双方应看到一致的结果。
- **开启集合**。房主依次输入 `/set bosswarp on`、`/set bosswait on`、`/set bosshp 50` 并分别查询。触发者走进战斗区正式开战。异地队友应收到“正在前往首领房”提示，抵达后观察落点和双方场景。已在战斗区内的队员应保持原位。
- **关闭集合**。在另一个未击败的支持场景或还原后的测试档中设置 `/set bosswarp off` 并查询确认。触发后队员仍在原房间。单独核对 `/set bosswait off` 的效果。结束后逐项恢复原值。
- **邀请与冲突**。房主输入 `/set bossconfirm on`。F6 前往、F7 或 15 秒超时留下。并发触发两个不同首领时只能有一个集合目标，原触发者离房后任务应撤销。核对 `PASS boss invitation sequence and rank` 与四条 `PASS boss landing rank`，实机检查狭窄落点仍安全。
- **限时通行**。检查 `PASS temporary step hook` 和 `PASS timed passage hook`。同场两端比较 `/set ladders on` 与 `off`，分别实测 Dock_02、Library_07 和 Song_04 对应临时桥，开启后首次无人时应多留约三秒。离开、退房、重新踏入和独自分队时核对恢复。Under_13 持久桥及阁楼梯进度应保持原样。
- **动态生命**。检查 `PASS optional boss scaling hook`。房主先输入 `/set bosshpfixed 0` 和 `/set dynamic on`。按人数依次核对生命倍率 1、1.7、2.5、3.3，五人版再核对第五人到场时的 4 倍。更换房主、跨房观战和战斗中途加入时检查各端生命基线一致。固定倍率优先，退出后恢复之前的规则。
- **DPS 结算**。核对探针 `PASS boss DPS start hook`、`PASS boss DPS outcome hook`、`PASS boss DPS begin roundtrip`、`PASS boss DPS report roundtrip`、`PASS boss DPS result roundtrip`、`PASS boss DPS body matching`、`PASS boss DPS settlement lines` 和 `PASS boss DPS panel layout`。双端实机击败一个支持的首领，检查聊天框和屏幕中央结算面板列出每位参战者、伤害、DPS、占比和用时；让首领战团灭一次，确认标题变为失败（团灭）。另测中途加入、倒地观战、离房和断线时只统计各端本机命中的首领伤害，且结果不重复显示。
- **房规更新与聊天**。核对 `PASS room rule updates apply without chat`。探针检查客户端应用集合、首领生命、小怪倍率及地图规则时没有追加聊天消息。双端实测时，房主依次调整规则并查询，队员观察效果及左下角。房规变更不应自动刷出提示。双方按 Y 互发一条消息，核对聊天内容和手动查询的回复。切到“询问队友”后触发首领战，仍应收到可操作的集合邀请。
- **边界时序**。核对 `CancellationRejectsLateCompetingTriggerButAllowsFreshInvitation` 的离场及超时两种情形。检查 `OneFrameReentryResetsNativeTimerBeforeHeroLeavesAgain`，再在限时桥延长期间短暂踏回，核对原生计时能立即接管。

## Gotchas

- 进入房间和实际触发开战是两个动作。剧情、倒地、切换场景会延迟集合。出现“自动集合超时”时保存两端提示和时间，手动前往不计作自动集合通过。
- 若测试档缺少合适进度，记录所缺场景或未击败条件，保留失败证据。不要修改玩家存档来制造通过结果。
