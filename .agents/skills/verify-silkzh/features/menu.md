# 多人菜单与返回

玩家从标题画面打开联机选项，查看建房和直连设置，然后原路返回。整个旅程无需建立连接。

## Sub-features

- `menu-open` 从主菜单进入中文多人菜单。
- `menu-host` 查看创建房间的连接方式与可见性，再返回。
- `menu-party` 查看队友身影、调整队友特效和首领战队友显示，再重新进入，检查三行导航与保存值。
- `menu-rules` 查看房间规则与方案 B，验证预设往返和保存。
- `menu-ip` 从加入房间进入 IP 直连，核对默认端口后逐级返回。

## How to get to it (user POV)

在游戏主菜单选择“多人游戏”。先走两次“同行设置 → 返回”，再走“创建房间 → 房间规则 → 返回 → 返回”和“加入房间 → IP 直连 → 返回 → 返回”。五人版还会在同一隔离副本中关闭游戏、重启，再走一遍菜单。

## Driving it with Unity EventSystem

前置条件为独立副本中没有旧设置，匹配兼容查询使用离线结果。运行 `py -3 $v --players 5 --mode menu`，4 人版将参数改为 `4`。

- **进入**。查找 `READY StartMultiplayerButton` 和 `ACTION submit StartMultiplayerButton`。下一条 `VIEW Multiplayer` 应含“用户名”“入房时自动分配造型，每人独占一款”“创建房间”“加入房间”。姓名行向下导航应跳过造型提示。对照同分辨率原生菜单截图检查字体、选中装饰和留白。
- **创建页**。提交 `Content/Host a Game`，核对 `VIEW Host a Game` 有“连接方式”“房间可见性”“创建”。提交 `Controls/ApplyButton` 应回到多人菜单。
- **同行设置**。在 `VIEW Party View` 核对“队友身影”“队友特效”“首领战队友”三行设置。向下导航应依次到达这三行和“返回”，没有队伍面板和标记轮盘的设置。首次启动时在 `Content/Party Effects` 向右将“简化”切至“完整”。在 `Content/Party Boss` 将默认的“仅留名字”切至“保持显示”，再切回“仅留名字”。返回应选中“同行设置”，再次进入和五人版重启后均应直接显示特效“完整”和首领战队友“仅留名字”。核对 `PASS Party Effects full and no retired controls`、`PASS Party Effects reopened`、退出后 `partyEffects=1` 和 `partyBossHide=true`。
- **房间规则**。四人版初始为自定义、集合并等待、一次救援，退出后 `preset=classic`。五人版首次显示“结伴同行”、集合并等待、两次救援，向左切至“自由探索”、各自行动。查看 `first-launch/menu-journey.txt` 和 `result.json` 中的 `firstLaunch.preset=B`。重启后应先显示“自由探索”，再向右恢复“结伴同行”，核对 `PASS preset B after restart then A` 和顶层 `preset=A`。返回创建页时焦点应在“房间规则”。对照 `native-title.png`、`party-view.png`、`room-rules.png` 和 `host.png`，检查焦点、中文宽度、行距和禁用样式。
- **首领生命**。在房间规则把常规加成切到参战人数，检查四人版说明止于 3.3 倍，五人版止于 4 倍。切回后复查其他行。用隔离配置分别在动态开关两种状态下设置 200% 固定值，检查该行显示固定倍率，再用原生左右选项切到参战人数并恢复常规加成。确认关闭后保存的设置不残留固定倍率。
- **直连页**。提交 `Content/Join a Game` 后查看“邀请码”和“IP 直连”，再提交 `Content/Join by IP`。确认 `VIEW Join by IP` 出现“服务器地址”“端口”“26960”“加入”。
- **返回**。连续两次按“返回”，依次看到加入页、多人菜单。上一页必须隐去。检查 `PASS menu-navigation` 和退出码 0，保留完整动作及页面日志。

## Gotchas

- 只见 `Loading [SSMP ...]` 不能证明按钮可操作。缺少任意一次菜单日志、必要截图或保存值都应失败。事件系统检查按键路径，实体键盘和手柄另测。
- 此路径止于设置页。匹配离线时部分操作不可用，真实开房、Steam、公开房间见[房间](rooms.md)。
