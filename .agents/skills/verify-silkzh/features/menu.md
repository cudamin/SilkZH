# 多人菜单与返回

玩家从标题画面打开联机选项，查看建房和直连设置，然后原路返回。整个旅程无需建立连接。

## Sub-features

- `menu-open` 从主菜单进入中文多人菜单。
- `menu-host` 查看创建房间的连接方式与可见性，再返回。
- `menu-ip` 从加入房间进入 IP 直连，核对默认端口后逐级返回。

## How to get to it (user POV)

在游戏主菜单选择“多人游戏”。从这里分别走“创建房间 → 返回”和“加入房间 → IP 直连 → 返回 → 返回”。

## Driving it with Unity EventSystem

Preconditions: 独立副本中没有旧设置，匹配兼容查询使用离线结果。运行 `py -3 $v --players 5 --mode menu`，4 人版将参数改为 `4`。

- **进入**。查找 `READY StartMultiplayerButton` 和 `ACTION submit StartMultiplayerButton`。下一条 `VIEW Multiplayer` 应含“用户名”“角色皮肤”“创建房间”“加入房间”。
- **创建页**。提交 `Content/Host a Game`，核对 `VIEW Host a Game` 有“连接方式”“房间可见性”“创建”。提交 `Controls/ApplyButton` 应回到多人菜单。
- **直连页**。提交 `Content/Join a Game` 后查看“邀请码”和“IP 直连”，再提交 `Content/Join by IP`。确认 `VIEW Join by IP` 出现“服务器地址”“端口”“26960”“加入”。
- **返回**。连续两次按“返回”，依次看到加入页、多人菜单。上一页必须隐去。检查 `PASS menu-navigation` 和退出码 0，保留完整动作及页面日志。

## Gotchas

- 只见 `Loading [SSMP ...]` 不能证明按钮可操作。旧组件探针能读隐藏控件，菜单旅程仅接受活动页面。
- 此路径止于设置页。匹配离线时部分操作不可用，真实开房、Steam、公开房间见[房间](rooms.md)。
