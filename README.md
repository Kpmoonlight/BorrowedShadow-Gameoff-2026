# Borrowed Shadow · 借影子

A puzzle game about a little shadow that walks on the wall. Arrange the furniture in the room, change the hour of the day, pull the ropes — then step into the wall and climb the shadows you made, up to the door cut into the wallpaper.

一个关于墙上小影子的解谜游戏：在房间里摆家具、调时段、拉绳子，再走进墙里，沿着自己摆出来的影子爬到墙纸上裁开的那扇门。

## Project

- Unity **6000.4.11f1**
- Scenes: `Assets/Scenes/Menu.unity`, `Room01`–`Room20.unity`
- Rooms are built from code: `Assets/Editor/PrototypeBuilder*.cs` (menu: **Borrowed Shadow**)
- Level design: `ArtSource/Levels/level_plan_v3.md`; design checks: `Tools/level_solver.py`, `Tools/rooms_v3.py`
- Automated play-through of every room: run a build with `-autodemo -shotdir <folder>` (writes `report.txt`)

## Build

- Windows: **Borrowed Shadow → Build Windows Player** (output `Builds/Windows/`)
- Other platforms: File → Build Profiles

## Credits

- Music: 7T (PuzzleGameShift GJ26)
