# 材料小屏 · v0.4.0

本软件注重轻量化设计，把 Litematica 投影材料列表变成一张可以逐项勾选、忽略、自动排队的小屏。

[![License: MIT](https://img.shields.io/badge/license-MIT-2f6b54.svg)](LICENSE)

![主界面](docs/screenshot-main.png)

## 下载与使用

- **下载成品**：[GitHub Releases](https://github.com/BlueIceWatermelon/minecraft-material-screen/releases/latest)
- **详细教程**：[材料小屏详细教学（PDF）](docs/详细教学.pdf)
- **前置资源下载地址**：
  - 投影模组下载地址：https://www.mcmod.cn/class/2261.html
  - MaLiLib（投影前置模组）下载地址：https://www.mcmod.cn/class/2298.html
- 下载 `MaterialScreen-v0.4.0.exe` 后双击即可使用。Windows 10 / 11 单文件程序，无需安装，使用系统自带的 .NET Framework 4.8。
- 第一次打开时点“选择文件夹”，选择存放 Litematica 材料清单的文件夹即可；之后会记住上次的选择。
- 温馨提示：本软件需要在窗口模式下使用（按 F11 切换）。

## 主要功能

- 读取所选文件夹当前层级的 Litematica TXT / CSV 材料清单，显示物品名称、需求总数和组数（64 个/组）。
- 勾选后计入进度并移到队尾；忽略的项移入忽略列表，可随时取消忽略或打勾放回；重置队列可清空全部勾选和忽略。
- 点“更新”会重新读取并排序材料清单。进度、勾选、忽略状态以及窗口位置和大小自动保存在 `%LOCALAPPDATA%\MaterialScreen\state.json`，不会改动原清单；下次打开会回到上次的屏幕位置。
- 支持窗口置顶、透明化对照，以及可自定义的全局快捷键和列表操作快捷键。
- 物品贴图默认不显示，需要时点“显示贴图”从本机 Minecraft 读取；未找到时用问号占位。

基本操作：点圆圈或按 `→` 打勾/取消勾选，点“忽略”或按 `←` 忽略/取消忽略，`↑` / `↓` 选中上一项/下一项，鼠标点击行可选中。

## 界面

透明化对照：

![透明化后的主界面](docs/screenshot-transparent.png)

设置页：

![设置页](docs/screenshot-settings.png)

## 备注

- 置顶、贴图和透明化不会保存，每次启动恢复默认。
- 全局快捷键默认 `` ` ``（显示并置顶），列表快捷键默认 `↑` `↓` `→` `←`，均可在设置页修改。
- 只扫描当前层级，不递归子文件夹，也不监听文件变化；清单更新后请点“更新”。

## 本地构建与测试

源码是 C# + WPF，无第三方依赖。

```powershell
git clone https://github.com/BlueIceWatermelon/minecraft-material-screen.git
cd minecraft-material-screen

# 生成 dist\材料小屏.exe
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

# 核心逻辑测试
powershell -NoProfile -ExecutionPolicy Bypass -File .\run-tests.ps1

# 界面与交互测试
powershell -NoProfile -ExecutionPolicy Bypass -File .\run-ui-smoke.ps1
```

当前测试结果：核心逻辑 **128 项通过**，界面与交互 **183 项通过**。测试覆盖材料清单解析（TXT / CSV）、组数显示、队列与忽略/恢复、状态保存与窗口位置记忆、桌面快捷方式、贴图加载与回退、透明化、快捷键、置顶以及界面交互等。

应用图标由 `tools/make_icon.py` 生成，只有重新生成图标时才需要 Python 和 Pillow；`assets/app.ico` 已随项目提供。

## 碎碎念

我不是生电大佬，只是轻度生电+建筑玩家。

因为在每次做一项工程前的备货时，如果材料不在背包或背包的潜影盒中，投影模组的材料列表就会显示缺失，导致备货效率低下，所以我做了这个符合我习惯的软件来辅助备货。

如果本软件有帮到你，不妨点个小星星吧(〇*>∀<)ゞ★☆

## 许可证

本项目采用 [MIT License](LICENSE)。
