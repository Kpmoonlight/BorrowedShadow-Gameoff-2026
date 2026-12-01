# 美术 / UI 交接

代码已完成，可以开始美术和 UI 改版

（2026-11-27 夜：关卡从 5 关扩到 15 关，难度逐关递增；目标折角底边修了两处接缝。测试结果：15 关自动通关测试 177 项全部通过（截图在 `AutoDemo/all15/`））

## 这次改动涉及的场景

| 场景 | 改动 | 美术要做什么 |
|---|---|---|
| `Room06.unity` ~ `Room15.unity` | **新增 10 关**，由代码生成（`PrototypeBuilder.Levels.cs`） | 目前复用房间 2–5 的四套侧边小摆设，只换了墙色和地毯，需要逐关做专属装饰 |
| `Room05.unity` | 原来是最后一关，现在通关后进入 Room06（只改了 nextScene） | 不用动 |
| `Menu.unity` | 重建：选关页改为 15 关 | 见下方 UI |
| 所有房间的**目标折角** | `GoalBeacon.cs`：折角底边加了柔和的接触阴影，去掉了缺口和硬直线 | 风格保持你的设计 |
| `Room01` ~ `Room04` | 没有改动 | — |

### 新关卡一览（美术可按“故事”来装饰）

| 关 | 名字 | 机关 / 玩法 | 当前复用的装饰 | 侧墙 |
|---|---|---|---|---|
| 6 | The Right Hour | 什么都搬不动，只能找对时间（黎明）让三件家具的影子连成台阶 | 客厅 | — |
| 7 | Over the Wardrobe | 靠墙的衣柜是一堵墙；站在柜顶上，把桌子和书架搬到另一边再爬一次 | 储藏室 | — |
| 8 | Let It Fall | 站在影子“将要落下”的地方再改时间，被升起的影子托上去 | 厨房 | — |
| 9 | Two Ropes | 绳子 A 放下第一块吊板，站上去才够得到绳子 B | 储藏室 | — |
| 10 | The Blinds | 右侧百叶挡住下午和黄昏；拉绳打开后，黄昏让屏风影子托起你 | 窗帘房 | 右侧百叶窗 |
| 11 | Over and Under | 爬过衣柜墙，再在另一边让黄昏影子托起你 | 客厅 | — |
| 12 | Curtain Call | 窗帘绳挂得高，只有黄昏站在屏风影子上才够得到；开窗帘后黎明过关 | 窗帘房 | 左侧窗帘 |
| 13 | The Highest Window | 拉绳让天花板下的折叠搁板摆出来，黎明时它的影子是最高的台阶 | 厨房 | — |
| 14 | Both Sides | 左窗帘 + 右百叶，开局只有正午；先开百叶，再开窗帘 | 窗帘房 | 左右都有 |
| 15 | Home | 最后一关：翻过衣柜墙、拉窗帘绳、站到床上等黎明把你托起 | 窗帘房 | 左侧窗帘 |

## 这次改动涉及的界面

- **选关页**（`MainMenu.cs` 的 `DrawLevels`）：一排 5 个、共 3 排的网格。卡片宽度从 272 缩到 250，房间名字号 26 → 22，“ROOM n / ✓ cleared” 字号 18 → 16，标题上移。悬停时的提示条现在在第三排下方。**这是最需要 UI 重新设计的地方。**
- **选关缩略图**：`Assets/UI/LevelThumbs/room06.png` ~ `room15.png` 是线稿自动生成的占位图（`LineArt/make_lineart.py`），可以直接替换成画好的图，文件名保持不变即可。
- **关卡名和提示文字**：`MainMenu.cs` 的 `roomNames` / `roomHints` 各新增 10 条（英文）。
- **关卡内标题和目标文字**：每关左上角的 “Room N · …” 与 “Goal: …”（写在 `PrototypeBuilder.Levels.cs` 的 `NewRoom(...)` 里）。
- **通关横幅**：最后一关的文字从 “All five rooms done!” 改成 “All fifteen rooms done!”（`GameController.cs`）。
- **太阳面板的锁定提示**：新增 “The blinds block afternoon and dusk” 和 “Curtain and blinds: only noon gets in”。

## 新增的美术资源 / 文件

- **线稿**：`LineArt/08_room06.svg` ~ `17_room15.svg`（含 PNG），是新关卡的家具布局线稿，给上色同学用。注意旧文件 `08_texture_brief.png`、`09_character_options.png` 的编号和新线稿撞号了，但文件名不同，没有被覆盖。
- **材质**：`Assets/Materials/Bedroom/` 下新增每关的墙面、侧墙和地毯材质，例如 `Limewash D9C7AE`、`Limewash bay CAB79C`、`Kilim 8F8A72`。
- **右侧百叶窗**：新的侧墙窗户可以放在左边或右边（`RoomFurnishings.SideWindow`），百叶用的是窗帘模型和窗帘材质，可以单独换成百叶的样子。
- **第二件同类家具**：“Wardrobe B”、“Plank B”、“PullRope B” 会自动套用同一个模型。

## 怎么重新生成

- 只改了美术代码（墙色、装饰）：菜单 **Borrowed Shadow → Re-apply room art to all rooms**。它现在会处理全部 15 关，不会重新生成场景。
- 改了第 6–15 关的布局：菜单 **Borrowed Shadow → Add Rooms 6-15 (keep 1-5)**。只重新生成第 6–15 关和菜单，第 1–5 关的场景不会动。
- 自动测试：`BorrowedShadow.exe -batchmode -autodemo -shotdir <文件夹>`。加上 `-from 6` 可以从第 6 关开始跑。
