# SilkZH

《空洞骑士：丝之歌》Windows 简体中文多人联机插件。项目基于 [Silkbound 0.3.40](https://github.com/Dahshan228/silkbound/releases/tag/v0.3.40) 所附的 SSMP 源码 `80da5b5`，提供 4 人和 5 人两种构建，人数包含房主。当前版本为 **3.0.0**，安装包与校验和见 [Releases](https://github.com/cudamin/SilkZH/releases)。

玩家可以用中文昵称组队，通过邀请码、IP 直连或 Steam 好友加入，借助雷达和地图定位队友。房主可调整小怪生命倍率和首领战集合规则。全员应使用相同游戏更新、插件版本和人数配置，联机前备份存档。

入房时，插件会从霜冠、绯印、青藤、流焰和星月中自动分配一款造型。五款分别绘在大黄蜂的额心、双角和脸侧，并搭配不同颜色的披风。房主和队员各占一款，换地图时保持不变。等候室显示自己的造型，游戏内按 Y 输入 `/skin` 可查询。

## 五人自由探索

五人版首次建房采用方案 B，可分队探索、各自开战。首领不强制集合、不等待全员，小怪生命 1.5 倍，首领每多一人增加 50% 生命，每人每场可被救起两次。原来的四人配置独立保留。房主在“创建房间 → 房间规则”切换玩法，或在聊天中用 `/set preset B` 恢复。全员须使用相同人数和版本。

“多人游戏 → 同行设置”可调队伍状态、身影、特效和标记。轻按 G 或右摇杆键标记当前位置，长按选择集合、准备、跟随、求助等。输入 `/stats` 查看本次联机的个人战斗记录。详见[使用说明](使用说明.txt)。

## 从源码开始

1. 准备 Windows、.NET SDK 10、自有游戏安装、BepInEx 5 与 Silkbound 0.3.40。仓库不含游戏本体或第三方运行库。
2. 进入 `src`，按[构建说明](src/BUILD-ZH.md)生成本地编译引用、构建两种 `SSMP.dll` 并运行单元测试。输出分别位于仓库的 `build/4` 和 `build/5`。
3. 查看[玩家说明模板](使用说明.txt)了解安装、联机方式及房主命令。模板中的 `{N}` 由打包脚本替换。不要将验证驱动安装到正常游玩的目录。

## 验证

在支持项目技能的工具中调用 `/verify-silkzh`，或从仓库根目录按[验证技能](.agents/skills/verify-silkzh/SKILL.md)运行。自动化游戏验证还需 Python 3.12+ 和可用的独立 GOG 运行源。

```powershell
py -3 .agents/skills/verify-silkzh/scripts/verify.py --doctor
py -3 .agents/skills/verify-silkzh/scripts/verify.py --players 5 --mode menu
```

菜单流程通过 Unity 按钮事件检查页面，确认手柄导航跳过自动分配提示。`--mode probe` 用模拟数据检查组件和造型消息。跨机联机、Steam 好友邀请及匹配服务需按[功能地图](.agents/skills/verify-silkzh/features/README.md)分别实测。原始证据仅保存在本机 `artifacts/verify/`。

## 项目与许可

开发约定见 [AGENTS.md](AGENTS.md)。保留 [SSMP 许可](src/SSMP/LICENSE)、[上游改动记录](src/SSMP/CHANGES-COOP.md)与 [Silkbound 许可](LICENSE-Silkbound.txt)。本项目为非官方修改版，与游戏开发商无隶属关系。
