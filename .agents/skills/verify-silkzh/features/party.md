# 队友定位

玩家用头顶箭头认出自己，用雷达判断同房间队友的相对方向，还能在地图上查看队友编号和名字。

## Sub-features

- `party-self` 本机角色头顶的黄色箭头。
- `party-radar` 同房间队友的方位、编号和昵称。
- `party-map` 快速地图和大地图上的队友标签及跨房显示设置。

## How to get to it (user POV)

开始联机后，在游戏画面查看自己头顶和右上角。打开快速地图，再打开大地图。房主按 Y 打开聊天调整地图显示。

## Driving it with Probe and two clients

Preconditions: 两端已入局并可自由移动。选择有有效地图坐标的相邻房间，准备可查看该区域的测试存档。

- **本地检查**。运行 `py -3 $v --players 5 --mode probe`，核对 `PASS rendered geometry Self Arrow`、`PASS rendered geometry Party Radar`、`PASS map player ID and name` 及 `PASS remove guide`。
- **换位**。两端在同一房间左右换位。箭头跟随本机，雷达里队友点随相对位置换边。记录换位前后双方画面，核对编号和昵称。
- **换房**。让队友进入相邻房间，确认同房雷达不再显示该队友。分别打开快速地图与大地图，默认应看到带有编号和昵称的队友标签。让队友返回，检查没有重复标记。
- **设置和离开**。房主输入 `/set globalmapicons off`，在未佩戴罗盘的测试条件下复测，随后恢复原值。队友退出后确认两种地图和雷达均不再保留该玩家。

## Gotchas

- 仅有探针生成的模拟坐标无法证明换房同步。未解锁地图、无有效坐标或缺第二名玩家时记录缺失条件。长昵称在雷达上可能缩写，用编号核对。
