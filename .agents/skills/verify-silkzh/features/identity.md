# 昵称与独占造型

玩家可使用中文昵称。入房时，插件从霜冠、绯印、青藤、流焰、星月中为每人分配一种面具纹样和披风配色。自己和队友看到的二段跳羽翼都沿用这款造型的纹章与配色。造型在同一局内独占，换地图不变，离房释放。

## Sub-features

- `name-input` 输入、粘贴及 Steam 留空回填。
- `dress-auto` 检查只读提示、自动分配、同身份替换重连和离房释放。
- `dress-peer` 核对队友昵称、面具、披风和重叠透明度。
- `dress-wings` 核对本机和队友的二段跳羽翼、特效复用与离房恢复。

## How to get to it (user POV)

主菜单 → 多人游戏 → 用户名。创建或加入房间后，等候室的提示行会显示自己的造型。进入游戏后按 Y 输入 `/skin` 可查询。用另一台设备对照昵称、额纹、双角与披风。

## Driving it with Unity EventSystem and Probe

Preconditions: 使用空配置。输入法、Steam 昵称回填和队友观测需要对应的实际环境。

- **只读提示**。分别执行 `py -3 $v --players 5 --mode menu` 和 4 人版。核对 `PASS automatic outfit note and navigation`，从用户名向下导航应跳过提示，直达创建房间。空配置中的 `dressColor` 保持 0。
- **中文显示**。执行 `py -3 $v --players 5 --mode probe`，核对 `PASS IME glyphs and validation`、`PASS overhead name` 和 `PASS network roundtrip`。核对 20 字名称未截断。
- **五款造型**。两个人数版本的 `probe` 应各出现五条 `PASS unique mask`，编号为 248 至 252。检查 `outfit-sample.png` 中待机、坐姿、跑步、疾跑、抬头、冲刺的面具方向、眼窝和披风。核对 `PASS independent masks on shared atlas`、`PASS restore original face and renderer`、`PASS assigned outfit in waiting room`、`PASS pooled mask reassigned`、`PASS outfit login roundtrip` 和 `PASS reliable outfit arrival roundtrip`。`PartyOutfitsTests` 检查绘制边界、32 种占用组合、同身份替换、满员和释放。
- **实机输入**。分别键入和粘贴 `织梦者A5`，确认名字与旁观端头顶名字一致。尝试空格和标点，确认无法被当成合法昵称。用合法 Steam 昵称时另测留空加入。
- **远端观测**。先到和后到的玩家各自查询 `/skin`，核对双方画面的面具、披风和二段跳羽翼。输入 `/skin 248` 不得改款。检查转身、跳跃、隐身、重叠淡化和分离恢复。分头换地图再汇合，检查面具无错位或串色。离开一人后补位，确认仍在线的人保持原款，满员时所有造型两两不同。
- **羽翼组件检查**　`WingDesignTests` 检查五款 114×342 三帧羽翼表的透明轮廓、纹样与配色。四人版与五人版均需 `PASS local double jump spawn hook` 和 `PASS five pooled wing designs`。检查 `result.json` 的 `wingSource`。加载了原生预制体时应为 `prefab`，需有 `PASS restore vanilla wings`。标题场景未加载该资源时应为 `fixture`，需有 `PASS restore fixture wing material`。后者只证明原生生成点已挂接、合成粒子上的材质轮换与恢复，仍须实机验证原生特效。
- **羽翼双机实测**。双方交替连续二段跳，换地图、重新汇合后再跳。对照两端相同分辨率的画面，检查面具、披风和羽翼配套，原版光晕与粒子运动不变。离房后在单人游戏再跳，确认羽翼恢复原版。菜单中的组件检查无法证明双方实战画面。

## Gotchas

- 自动探针能检查字形和字段，无法证明系统输入法能正常选词。字体缺失时记录字体与缺字。
- 新旧协议不能混连。已保存的 `DressColor` 只用于旧版回退。同一身份替换尚未清除的连接时保留造型，彻底离房再加入按当前空位重新分配。
