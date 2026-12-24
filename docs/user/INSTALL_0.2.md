# 安装与 0.1.x 迁移 / Installation and migration

## 安装

MateEngine X4、X5 请用 **v0.3.0 或更新版本**。如果 v0.2.2 打得开面板，播放时却报 `AudioSource.set_time` 或 `get_time`，退出游戏后覆盖更新插件即可。0.2.x 升级无需运行迁移脚本。

> 建议将游戏安装在**全英文路径**下，例如 `D:\Games\MateEngine`。游戏目录或任一上级目录含中文时，播放器可能无法加载，按 **H** 也没有反应。

1. 退出 MateEngine。在 Steam 库右键 **MateEngine → 管理 → 浏览本地文件**，找到包含 `MateEngineX.exe` 的目录。GitHub 版也以这个程序所在目录为准。
2. 下载带 `With-BepInEx` 的整合包，把全部内容解压到这个目录。`winhttp.dll` 应与 `MateEngineX.exe` 同级。
3. 首次启动游戏时，先完成或跳过新手引导。等角色出现后，按 **H** 打开播放器。

整合包已包含 BepInEx 和 MateEngine 所需的配置、运行库。已经装过这套环境时，后续更新可使用较小的插件包，把 `BepInEx` 文件夹合并到游戏目录。请复制完整插件文件夹。

安装后的游戏根目录可对照下图，重点确认 `BepInEx`、`winhttp.dll` 和 `doorstop_config.ini` 与 `MateEngineX.exe` 同级。

![解压整合包后的游戏根目录](../images/install-game-root.png)

图中使用较早的安装包，版本号与附带说明文件可能有所不同；安装位置相同。

## 从 0.1.x 升级

解压整合包后，先双击 `Run-OldVersionMigration.cmd`，再启动游戏。脚本会备份旧 DLL、旧播放器 `.me` 和加载注册文件，然后移除旧入口。备份在游戏目录中的 `_CustomDancePlayer_Backup_*` 文件夹。

原有 `CustomDances` 舞蹈可以继续使用。脚本与控制台提示使用英文。

## 放置舞蹈

```text
MateEngineX_Data/StreamingAssets/CustomDances
```

支持子文件夹；面板中的“添加文件”也会放到这里。在设置页点击舞蹈目录旁的按钮，可直接打开文件夹。官方 `StreamingAssets/Mods` 中的舞蹈 `.me` 也会显示。

## 没有出现界面

确认 `winhttp.dll` 与游戏程序同级，插件完整位于 `BepInEx/plugins/CustomDancePlayer`。升级用户先运行迁移脚本，并检查是否存在重复的旧播放器文件。

如果 `BepInEx/LogOutput.log` 里有 `Loading [CustomDancePlayer 0.3.0]`，但一直没有 `ready; loaded via BepInEx`，按 **Win + R** 打开 `%USERPROFILE%\AppData\LocalLow\Shinymoon\MateEngineX`，查看 `Player.log`。

如果同时看到 `Illegal byte sequence` 和 `RuntimeAssembly.get_code_base`，请退出游戏。GitHub 版可将整个游戏文件夹移到 `D:\Games\MateEngine` 等全英文路径，直接运行新目录中的 `MateEngineX.exe`。Steam 版可在 Steam 的存储设置中移动游戏。仍有问题时，请附上同一次启动的两份日志和游戏版本。

## English

Use **v0.3.0 or later** on MateEngine X4 and X5. If the v0.2.2 panel opens but playback fails with `AudioSource.set_time` or `get_time`, exit the game and update the plugin. Upgrading from 0.2.x requires no migration script.

> Use **English folder names** throughout the game path, such as `D:\Games\MateEngine`. If any folder in the path contains Chinese characters, the player may fail to load and pressing **H** may do nothing.

1. Exit MateEngine. In Steam, choose **Manage → Browse local files**. Use the folder containing `MateEngineX.exe` for either distribution.
2. Extract the entire `With-BepInEx` archive there. `winhttp.dll` must be beside the executable.
3. If upgrading from 0.1.x, run `Run-OldVersionMigration.cmd`. It backs up legacy player files and loading registrations to `_CustomDancePlayer_Backup_*` before removing the old loader.
4. On first launch, complete or skip the in-game tutorial. Once the character appears, press **H**.

For later updates to an existing compatible setup, merge the smaller archive's `BepInEx` folder into the game directory. Copy the complete plugin folder.

Place dances in `MateEngineX_Data/StreamingAssets/CustomDances`, including subfolders. The Settings page can open this folder. Official dance `.me` files in `StreamingAssets/Mods` are also listed.

If the panel does not appear, check the installation location, migration and duplicate legacy files.

If `BepInEx/LogOutput.log` shows `Loading [CustomDancePlayer 0.3.0]` but never reaches `ready; loaded via BepInEx`, press **Win + R** and open `%USERPROFILE%\AppData\LocalLow\Shinymoon\MateEngineX`. Check `Player.log` for both `Illegal byte sequence` and `RuntimeAssembly.get_code_base`.

If you see both, exit the game. For the GitHub build, move the entire game folder to a path such as `D:\Games\MateEngine` and run `MateEngineX.exe` from there. For Steam, move the game through Steam's Storage settings. If the problem persists, include both logs from the same launch and the game version in your report.
