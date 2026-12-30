# 材料小屏 · v0.2.0

把 Litematica 投影材料列表变成一张可以逐项勾选、忽略、自动排队的小屏。

[![License: MIT](https://img.shields.io/badge/license-MIT-2f6b54.svg)](LICENSE)

![主界面](docs/screenshot-main.png)

> 截图里的 `C:\Users\Public\Documents\MaterialScreenDemo` 是公开演示用的临时目录。

## 下载与使用

- **下载成品**：[GitHub Releases](https://github.com/BlueIceWatermelon/minecraft-material-screen/releases/latest)
- 下载 `MaterialScreen-v0.2.0.exe` 后双击就能用。Windows 10 / 11 单文件小程序，不需要安装，也不依赖 Python、Node.js 或联网，使用系统自带的 .NET Framework 4.8。
- 第一次打开不会读取任何写死的本地路径：点“选择文件夹”，找到存放 Litematica 材料列表 TXT 的文件夹即可。
- 第一次打开时还会自动在桌面创建一个“材料小屏”快捷方式。
- 之后再打开会记住上次选的文件夹和 TXT。

> 发布说明：`main` 会继续接收小调整，但只有明确说“发版”时才会创建新的 Release。最近一次 Release 还是 `v0.2.0`，可能比 `main` 旧一些；想直接用最新代码，可以按下面的“本地构建与测试”自己生成 EXE。

## 主材料列表

- **选择文件夹 / 当前文件**：点左边选文件夹，点右边展开当前文件夹里的 TXT；完整路径可以把鼠标停在文件夹名上查看。
- **找出 TXT**：只扫描所选文件夹当前这一层的 `.txt` / `.TXT`，不递归子文件夹，最近修改的排在前面。
- **显示材料**：每行显示物品、需求总数和组数；组数按 64 个/组显示，数量取自 TXT 的 `Total` 列。
- **打勾并排到队尾**：点每行右边的圆圈，圆圈打勾，整行变浅并移到最下面。
- **取消勾选**：再点一次已勾选的圆圈，会恢复亮色，也会重新排到队尾。
- **忽略**：点“忽略”会把这一项从主列表移到当前 TXT 的忽略列表；如果它已经打勾，勾选也会一起清除。被忽略的项不占主列表进度。
- **更新并排序**：点右上角的更新按钮，会重新读取当前 TXT，把材料清单和忽略列表都按需求总数从高到低重排。已勾选的项仍然放在主列表末尾，已勾选组内部也按需求总数降序；需求总数相同的项保持原来的先后顺序。排序结果会自动保存。
- **置顶对照**：点右上角的竖向图钉，可以把窗口固定在最前面，再点一次取消。置顶状态会被记住，适合窗口化或无边框全屏游戏时对照；如果游戏使用“独占全屏”，外部窗口可能仍会被盖住，这时把 Minecraft 改成无边框全屏或窗口化即可。
- **重置队列**：恢复 TXT 原始顺序，并清空全部勾选和忽略项，操作前会确认。

勾选后的行会变浅并排到队尾：

![队尾的已勾选行](docs/screenshot-queue.png)

## 忽略列表

菜单栏在文件夹/当前文件那一行的下方，有“材料清单”和“忽略列表”两个入口，后面的数字是当前项数。忽略列表跟着当前 TXT 走，切换 TXT 后各自独立。

![忽略列表](docs/screenshot-ignore.png)

忽略列表里每行也有物品、需求总数和组数，行尾有两个操作：

- **点圆圈打勾**：这一项离开忽略列表，接到主材料列表的最末尾，并直接变成已勾选的浅色行，同时计入完成进度。
- **点“取消忽略”**：这一项也回到主材料列表末尾，但保持普通未勾选状态，不会自动变成已完成。

从忽略列表放回主列表后，切回“材料清单”会自动滚到队尾：

![打勾放回主列表队尾](docs/screenshot-restored.png)

## 进度保存在哪里

进度保存在 `%LOCALAPPDATA%\MaterialScreen\state.json`，会记住上次的文件夹、当前文件、每份清单的队列、勾选和忽略状态以及置顶开关，不会改动你的材料 TXT。

## 支持范围

- 支持 Litematica 导出的带 `|` 的表格格式；选中的 TXT 不是材料表时会给出“暂时读不出来”的提示。
- 只扫描所选文件夹的当前层级，不递归子文件夹；不监听文件变化，TXT 更新后请点右上角更新按钮。
- 只支持 Windows 10 / 11。

## 本地构建与测试

源码是 C# + WPF，没有第三方依赖。

- `src/`：解析、队列、状态存储、文件夹选择器、界面与交互
- `tests/`：核心逻辑测试、离屏界面测试和匿名示例材料表
- `assets/`：应用图标、DPI 清单
- `docs/`：界面截图
- `dist/`：本地构建输出，不提交到仓库

```powershell
git clone https://github.com/BlueIceWatermelon/minecraft-material-screen.git
cd minecraft-material-screen

# 生成 dist\材料小屏.exe
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

# 解析、组数显示、队列、忽略/恢复、状态保存和 TXT 扫描测试
powershell -NoProfile -ExecutionPolicy Bypass -File .\run-tests.ps1

# 离屏渲染界面，并验证按钮和列表状态
powershell -NoProfile -ExecutionPolicy Bypass -File .\run-ui-smoke.ps1
```

当前测试结果：核心逻辑 **88 项通过**，界面与交互 **105 项通过**。测试覆盖首次启动无写死路径、首次启动创建桌面快捷方式且不覆盖已有快捷方式、文件夹与文件选择器同排、菜单在下方、表头与列表逐像素对齐、竖向图钉置顶和状态记忆、勾选移尾、忽略列表、更新排序以及刷新恢复等。

应用图标由 `tools/make_icon.py` 生成；只有重新生成图标时才需要 Python 和 Pillow，`assets/app.ico` 已经放在项目里。

## 碎碎念

我不是生电大佬，只是轻度生电+建筑玩家。

因为在每次做一项工程前的备货时，如果材料不在背包或背包的潜影盒中，投影模组的材料列表就会显示缺失，导致备货效率低下，所以我做了这个符合我习惯的软件来辅助备货。

如果本软件有帮到你，不妨点个小星星吧(〇*>∀<)ゞ★☆

## 许可证

本项目采用 [MIT License](LICENSE)。
