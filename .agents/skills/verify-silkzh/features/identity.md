# 昵称与基础配色

玩家可使用中文昵称和切换 13 种披风配色。霜羽、绯蝶、青藤、流焰和星月仅改变披风颜色。重叠时远端角色淡化，分开后恢复。

## Sub-features

- `name-input` 输入、粘贴及 Steam 留空回填。
- `dress-save` 修改角色皮肤并保留选择。
- `dress-peer` 核对队友昵称、基础配色和重叠透明度。

## How to get to it (user POV)

主菜单 → 多人游戏 → 用户名或角色皮肤。进入等候室和同一房间后，从另一台设备观察昵称与外观。

## Driving it with Unity EventSystem and Probe

Preconditions: 使用空配置。输入法、Steam 昵称回填和队友观测需要对应的实际环境。

- **换色**。执行 `py -3 $v --players 5 --mode menu`，核对首次页面为“红色”，`ACTION dress move right` 后出现 `VIEW Dress -> 橙色`。检查 `result.json` 中的 `dressColor` 为 1。
- **中文显示**。执行 `py -3 $v --players 5 --mode probe`，核对 `PASS IME glyphs and validation`、`PASS overhead name` 和 `PASS network roundtrip`。核对 20 字名称未截断。
- **纯配色**。检查 `PASS no accessory components in plugin`，以及编号 248 至 252 各一条 `PASS colour only`。在两端分别观察自己和队友，切换这五种颜色时均应保持原有角色轮廓，身后无附加图案。
- **实机输入**。分别键入和粘贴 `织梦者A5`，确认名字与旁观端头顶名字一致。尝试空格和标点，确认无法被当成合法昵称。用合法 Steam 昵称时另测留空加入。
- **远端观测**。切换为橙色后加入，核对队友视角中的配色。两人靠近重叠再分开，录下队友角色淡化、恢复的过程。

## Gotchas

- 自动探针能检查字形和字段，无法证明系统输入法能正常选词。字体缺失时记录字体与缺字。
- 两端需使用不同名字。已保存的配色会改变起始值，保留玩家原设置，只在独立副本复现默认状态。
