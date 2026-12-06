# EvoTarget

EvoTarget 是《BALL x PIT》的简体中文模组。它可以追踪一个进化目标。当升级或融合选项出现配方材料时，模组会在对应卡片上显示金色边框和「目标材料」标签。多级配方的中间进化及其材料也会高亮。

![升级界面中，地震卡片显示金色边框和「目标材料」标签](images/material-highlight.webp)

## 使用方法

1. 打开游戏内的「百科全书」，选中一个可以通过合成获得的进化道具。
2. 点击「设为追踪目标」，按键盘 `F8`，或按手柄的**上方面键**（Steam Deck / Xbox 的 `Y`，PlayStation 的 `△`，Switch 的 `X`）。手柄可以用方向键或摇杆选中百科条目。
3. 升级或融合时，寻找带金框的卡片。材料显示「目标材料」，目标本身显示「追踪目标」。

![百科全书中的进化目标与快捷键](images/encyclopedia-tracking.webp)

再次对同一进化操作可取消追踪。追踪新目标会替换旧目标。目标会保存在 `BepInEx/config/local.ballxpit.evolutiontarget.cfg`，并在下次启动时恢复。也可以在配置内修改键盘快捷键。

## 安装

1. 安装 BepInEx 6 Bleeding Edge 的 Windows x64 Unity IL2CPP 版本。本模组使用 `6.0.0-be.793` 验证。Steam Deck / Proton 也使用 Windows 版。首次设置 BepInEx 时可在 Steam 启动选项使用 `WINEDLLOVERRIDES="winhttp=n,b" %command%`。
2. 从 Steam 启动游戏一次，让 BepInEx 生成 `interop/` 目录，然后退出游戏。
3. 编译本项目，将生成的 `EvolutionTarget.dll` 复制到 `BepInEx/plugins/EvolutionTarget/`。再次启动游戏即可。

EvoTarget 可以独立使用。卸载时删除 `BepInEx/plugins/EvolutionTarget/EvolutionTarget.dll`。

## 编译

安装 .NET 6 SDK，并将 `BepInEx` 参数指向游戏目录下已初始化的 BepInEx 目录。

```sh
dotnet build EvolutionTarget.csproj -c Release -p:BepInEx="/path/to/BALLxPIT/BepInEx"
```

生成文件位于 `bin/Release/net6.0/EvolutionTarget.dll`。
