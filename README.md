# SnakeUnbound（解限蛇）

2024 CiGA Game Jam 参赛作品。CiGA Game Jam（CGJ）是中国独立游戏联盟组织的限时游戏开发活动，参赛队伍在约 48 小时内围绕现场公布的主题制作可玩的原型。2024 年的活动于 7 月 5 日至 7 日举行，主题为「有限与无限」。 [CiGA 活动公告](https://www.ciga.me/blog/48-2024-ciga-game-jam) · [活动主题报道](https://cbgc.scol.com.cn/news/5166970)

![解限蛇主菜单，装甲蛇车在金色沙尘中穿行](Media/Screenshots/title-screen.png)

《解限蛇》是一款俯视角荒漠战车生存游戏。你从一节装甲车头起步，击毁敌车并拾取掉落的机炮、霰弹、火箭或护盾，把它们接成一列自动作战的车队。食物可以恢复车头生命。

![履带车队穿过沙地，在护盾掩护下与围上来的敌车交战](Media/Screenshots/desert-convoy.png)

敌车一波接一波地涌来。为了抢到下一件装备，你得在岩石、警戒线和敌群之间选好行车路线。车厢一旦被击毁，从断点开始的整段车队都会脱落。出发前可以选择简单、普通、困难三档，也可以自定义敌群数量和敌车生命成长。

![游戏设定界面的三挡难度旋钮指向普通档](Media/Screenshots/difficulty-selector.png)

## 游玩

1.0.0 正式版适用于 Windows x64。解压完整的发布包，运行 `SnakeUnbound.exe`。

| 操作 | 按键 |
| --- | --- |
| 转向 | `A` / `D` |
| 调整速度 | `W` / `S` |
| 缩放镜头 | 鼠标滚轮 |
| 暂停 | 右上角菜单按钮 |

## 工程

项目使用 Unity 6.3（`6000.3.27f1`）。检出 Git LFS 资源后，用对应版本的 Unity 打开工程。Windows 构建由 `MainModulePlayerBuild` 生成玩家程序及 XFAB 资源包。

仓库许可见 [LICENSE](LICENSE)。
