# [Mate Engine](https://github.com/shinyflvre/Mate-Engine) - Custom Dance Player

**Languages: [English](README.md), [中文](README_zh.md)**

This mod started as a way to play MMD dances converted for our 7 Days to Die VRoidMod in MateEngine. Dance playback later became part of MateEngine itself; this player continues to support the existing dance collection.

MateEngine X4 can play VMD motions directly. Use Custom Dance Player to watch a dance with its original camera, package motion and music into a single `.vmdance` file, or favorite the current dance and switch playback modes in the mini player. [Changelog](CHANGELOG.md)

![Hatsune Miku dancing with the panel following her](docs/images/player-preview.gif)

Model: [Hatsune Miku (YYB Default)](https://steamcommunity.com/sharedfiles/filedetails/?id=3582662597) by YYB, from the MateEngine Workshop. Dance: Catch The Wave. The library panel follows the character while the front camera stays active.

## Installation and migration

> Use **English folder names** throughout the game path, such as `D:\Games\MateEngine`. If any folder in the path contains Chinese characters, the player may fail to load and pressing **H** may do nothing.

Download the `With-BepInEx` archive, exit the game, and extract everything beside `MateEngineX.exe`. When upgrading from 0.1.x, run `Run-OldVersionMigration.cmd`. Start the game and press **H** to open the player.

For later updates to an existing compatible BepInEx installation, use the smaller plugin archive. See [installation instructions](docs/user/INSTALL_0.2.md).

Tested on Windows x64 with GitHub X3.3 and X4.0 and Steam X3.4, X5.0-GM and X5.1-2. **Use [v0.3.0 or later](https://github.com/maoxig/MateEngine-CustomDancePlayer/releases/latest) on X4 or X5.** To upgrade from 0.2.x, exit the game and replace the plugin.

## Using the player

### Dance library

![Dance library](docs/images/library-en.png)

Place dances in `MateEngineX_Data/StreamingAssets/CustomDances`; subfolders can organize your collection. You can also use **Add files** or open the dance folder from Settings. Refresh the library after adding files.

After importing a VMD in X4 via **Mods → Load Mod**, wait for it to appear in the game's dance list and refresh the library here. The player uses the soundtrack and facial tracks paired by MateEngine. To add camera motion, select the original motion and camera files in **Import & create**.

| Format | Description |
| --- | --- |
| `.unity3d` | Existing animation and audio bundles, including expressions and MMD cameras |
| `.me` | Official dance containers; ordinary avatar or object mods are not dances |
| `.vmdance` | A package containing VMD motion, expressions, lip sync, camera and audio |
| `.vmd` | Direct motion preview; use the creation page to package accompanying files |

Search and filter by format or folder, browse favorites, or create a queue. The star saves a favorite and `+` adds a dance to the queue. The current dance also has a favorite button beside its title.

The bottom bar provides seeking, previous, play/pause, stop, next and volume. Its playback order button cycles through sequential playback, repeat one and shuffle. This bar appears in the library and creation pages; Settings uses the space for options.

The small window icon switches to the mini player; the expand icon returns to the full view. Each view remembers its position. Drag an empty area to move the panel. You can also drag the character while the panel is open.

![Mini player](docs/images/mini-en.png)

### Import and create

![Import and create](docs/images/composer-en.png)

Choose a body motion VMD and optional audio, enter a title, then add the dance to the library and preview it. Folder matching can fill in a set of accompanying files. Expressions, lip sync and cameras embedded in the body VMD are included; separate files can be added in Advanced options. Hover over or click `?` for help.

**Open dance package** restores an existing `.vmdance` and its settings for preview, editing or exporting a copy. Use the music timing controls to adjust synchronization while listening.

For dances with a camera, the creator captures the current character's reference eye height. Adjust the reference multiplier during preview to frame that character. Other characters are then adapted using their own eye height. Foot IK preferences can also be saved per dance.

See the [creation guide](docs/user/IMPORT_AND_CREATE.md) for steps and field descriptions.

VMD playback is new in this update, and some motions still need improvement. If you encounter a problem, please [open an issue on GitHub](https://github.com/maoxig/MateEngine-CustomDancePlayer/issues), preferably with the relevant VMD, model and reproduction steps. I will continue investigating and fixing these issues.

### Settings

![Settings](docs/images/settings-en.png)

Configure panel and desktop-window following, startup playback, background shadows, MMD cameras and global VMD options. Enabling an MMD camera switches to the dance camera; disabling it or stopping playback restores the front camera. Native game menus temporarily use the front camera and resume the dance camera when closed.

Shortcuts are customizable. Click a key button and press a new combination; Esc cancels. The switch on the left temporarily disables the shortcut while keeping its binding; the buttons on the right clear or reset it. **H** opens the panel by default. Play/pause, play/stop, stop, previous and next can each be bound separately. Matching global shortcuts can control multiple MateEngine instances together.

### Languages

English and Simplified Chinese are included. Additional languages can be added by translating a JSON file; see [adding a language](docs/dev/LOCALIZATION.md).

## Old dance audio stalls: DanceBundleAudioFixer

Some old `.unity3d` bundles stall while loading audio. The optional `DanceBundleAudioFixer.rar` is available in the [0.1.2 release assets](https://github.com/maoxig/MateEngine-CustomDancePlayer/releases/tag/v0.1.2).

Exit the game, select your `CustomDances` folder in the tool, scan, and repair with backups. Its default folder targets 7 Days to Die, so MateEngine users need to choose their folder manually. See the [tool guide](docs/user/DANCE_BUNDLE_AUDIO_FIXER.md).

## Dance resources and feedback

### Download `.unity3d` dances

Collections available through Baidu Netdisk for users in mainland China:

| Collection | Download | Access code |
| --- | --- | --- |
| Xenoph | [Baidu Netdisk](https://pan.baidu.com/s/1mLFdJne7RW5RJSs2UAFaHA?pwd=a77p) | a77p |
| 勇气佬 | [Baidu Netdisk](https://pan.baidu.com/s/156ytXmLIRT7oxB4qI57IvA) | knsl |
| tanito | [Baidu Netdisk](https://pan.baidu.com/s/12NNLm-7jedz5eRZylhYNoQ) | gzdv |
| [散歩猫](https://space.bilibili.com/95425983) | [Baidu Netdisk](https://pan.baidu.com/s/5EFJmm1QsKi-GrGlufjj38g) | — |

Outside mainland China, use [Google Drive](https://drive.google.com/drive/folders/1YU7-Hz-O8-9B2E58mxQxexJTBTCT42jr?usp=sharing). The collection may be incomplete.

Please follow the asset authors' usage rules and MMD community conventions when downloading, using or sharing dances. Previously converted dances in the Google Drive collection must not be uploaded to Steam Workshop. Follow each author's rules for sharing the other collections.

### Create `.unity3d` dances

Use my [UnityMMDConverter](https://github.com/maoxig/UnityMMDConverter) in a Unity project to convert VMD motion, include expressions and camera curves, and export `.unity3d`. Installation and production steps are in the tool's repository. Place exported bundles in `CustomDances` and refresh the library to play them.

Before creating or sharing a dance, check the usage and redistribution rules for its motion, camera, model, music and other assets, and provide the required credits.

The [demo video](https://www.bilibili.com/video/BV1Yge6zqETU/) and [0.1.2 instructions](docs/legacy/LEGACY_0.1.2_README.md) remain available. When reporting an issue, include the game version, dance file, model, reproduction steps and relevant errors from `BepInEx/LogOutput.log`.
