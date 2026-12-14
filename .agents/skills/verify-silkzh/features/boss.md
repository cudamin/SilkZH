# 房主设置与首领集合

房主从聊天调整普通怪物的生命倍率和首领战规则。队员触发支持的首领战时，其余队员可自动集合。

## Sub-features

- `host-mob` 查询和修改小怪倍率，观察换房生效。
- `host-boss` 分别调整首领等待、生命值增幅和自动集合。
- `boss-rally` 观察异地集合、已到场队员和关闭集合的行为。

## How to get to it (user POV)

联机中按 Y 输入 `/help` 查看命令，房主用 `/set` 调整选项。任一队员在支持的首领房触发开战事件。

## Driving it with Probe and two clients

Preconditions: 两端已入局。准备可重复进入的普通房间和未击败且支持集合的首领存档。测试前记录房主各项原值。

- **组件检查**。运行 `py -3 $v --players 5 --mode probe`。检查 `PASS patrol 9 HP rounds up to 14`、`PASS patrol x2 includes reinforcements`、`PASS boss rally landing inside trigger`、`PASS boss rally reliable notice roundtrip` 和 `PASS Boss HP x3`。四人版默认倍率为 `x2.5`。
- **调整倍率**。用 `/set mobhp` 读回原值，依次输入 `/set mobhp 2`、`/set mobhp 1.5`。每次重新查询并进入新房间。用相同伤害条件比较同类小怪，双方应看到一致的结果。
- **开启集合**。房主依次输入 `/set bosswarp on`、`/set bosswait on`、`/set bosshp 50` 并分别查询。触发者走进战斗区正式开战。异地队友应收到“正在前往首领房”提示，抵达后观察落点和双方场景。已在战斗区内的队员应保持原位。
- **关闭集合**。在另一个未击败的支持场景或还原后的测试档中设置 `/set bosswarp off` 并查询确认。触发后队员仍在原房间。单独核对 `/set bosswait off` 的效果。结束后逐项恢复原值。

## Gotchas

- 进入房间和实际触发开战是两个动作。剧情、倒地、切换场景会延迟集合。出现“自动集合超时”时保存两端提示和时间，手动前往不计作自动集合通过。
- 若测试档缺少合适进度，记录所缺场景或未击败条件，保留失败证据。不要修改玩家存档来制造通过结果。
