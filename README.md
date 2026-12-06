# EvoTarget

EvoTarget 是《BALL x PIT》的简体中文模组。它可以追踪一个进化目标。当升级或融合选项出现目标道具或配方材料时，模组会在对应卡片上显示金色边框。多级配方的中间进化及其材料也会高亮。

![升级界面中，目标材料卡片显示金色边框](images/material-highlight.webp)

## 使用方法

1. 打开游戏内的「百科全书」，切到球或被动道具页。
2. 点击「选择追踪目标」，按键盘 `F8`，或按手柄的上方面键（Steam Deck / Xbox 的 `Y`）。列表直接读取游戏配方，所以尚未发现的进化也会显示名称。用 `LB` / `RB`、键盘左右方向键或屏幕按钮切换，再按 `Y` 或 `F8` 确认。
3. 升级或融合时，寻找带金框的卡片。

![百科显示问号时，追踪列表仍可按名称浏览进化](images/encyclopedia-tracking.webp)

百科右下角会显示「未追踪」或「正在追踪：道具名」。重新打开列表时，列表会定位到当前目标。确认按钮会显示「开始追踪」或「取消追踪」。追踪新目标会替换旧目标。模组将目标和键盘快捷键保存在 `BepInEx/config/local.ballxpit.evolutiontarget.cfg`。

## 安装

1. 安装 BepInEx 6 Bleeding Edge 的 Windows x64 Unity IL2CPP 版本。本模组使用 `6.0.0-be.793` 验证。Steam Deck / Proton 也使用 Windows 版。首次设置 BepInEx 时可在 Steam 启动选项使用 `WINEDLLOVERRIDES="winhttp=n,b" %command%`。
2. 从 Steam 启动游戏一次，让 BepInEx 生成 `interop/` 目录，然后退出游戏。
3. 从 GitHub Releases 下载 `EvoTarget-vX.Y.Z.zip`，把 ZIP 解压到 `Balls.exe` 所在的游戏目录。也可以按下方说明自行编译，把 DLL 放入 `BepInEx/plugins/EvolutionTarget/`。再次启动游戏即可。 [GitHub Releases](https://github.com/Butanediol/EvoTarget/releases)

EvoTarget 可以独立使用。卸载时删除 `BepInEx/plugins/EvolutionTarget/EvolutionTarget.dll`。

## 编译

安装 .NET 6 SDK，并将 `BepInEx` 参数指向游戏目录下已初始化的 BepInEx 目录。

```sh
dotnet build EvolutionTarget.csproj -c Release -p:BepInEx="/path/to/BALLxPIT/BepInEx"
```

生成文件位于 `bin/Release/net6.0/EvolutionTarget.dll`。

## 发布新版本

维护者需要注册一台带 `evotarget-build` 标签的专用 Linux x64 GitHub Actions runner。该机器需要 .NET 6 SDK、`zip` 和已经生成 `interop/` 的游戏安装。在仓库的 Actions variables 里，把 `EVOTARGET_BEPINEX_PATH` 设为 runner 上的 BepInEx 绝对路径。 [Runner 设置](https://github.com/Butanediol/EvoTarget/settings/actions/runners)

在 `master` 更新插件版本后，推送相同版本的 `vX.Y.Z` 标签。Actions 会编译插件，并将安装 ZIP 上传到对应的 GitHub Release。用同一个 ZIP 上传 Nexus Mods。

可以用同一打包脚本在本地生成 ZIP。产物位于 `dist/`。

```sh
BEPINEX_PATH="/path/to/BALLxPIT/BepInEx" bash scripts/package-release.sh v1.2.1
```
