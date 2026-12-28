# Changelog

## v0.3.1

- Fixed the head and upper body twisting while a `.unity3d` or `.me` dance was paused on newer MateEngine builds. Your avatar can still follow the cursor according to your Look-At settings. Thanks to [Fleurlis for reporting this](https://github.com/maoxig/MateEngine-CustomDancePlayer/issues/3#issuecomment-8130680744).
- During playback and pause, `.vmdance` and `.vmd` now follow the cursor using the same Look-At settings as `.unity3d` and `.me`. Turn off Look-At in MateEngine to keep the original head movements.

## v0.3.0

### MateEngine X4 / X5

- Added support for X4 and Steam X5.0-GM while keeping X3 compatibility. Fixed playback, pause and seeking after a game update.
- Refresh the library after importing a VMD in MateEngine to pick up its music and facial tracks. Switching players stops the previous dance first, even when both players use the same `.unity3d` file.
- After the first-run tutorial, you can play a dance as soon as the character appears. Skipping the tutorial works too.

### Interface and playback

- The full and mini players use the game's colors and background effects. Hue and saturation changes apply immediately.
- Browse the first tracks while the library loads. The player extracts each `.vmdance` on demand and lists folders alongside packages with the same name.
- The character blends into the next dance. OGG decoding runs in the background, and `.unity3d` and `.me` bundles load asynchronously. Starting a dance is smoother on avatars with many facial blend shapes, including Fiona.
- Press Play after scrubbing to the end while paused to restart both motion and music. Seeking back cancels the pending track change.
- Fixed list errors after filtering or removing favorites, startup autoplay interrupting manual playback, and library refreshes missing new or replaced packages.

## v0.2.2

> Use **English folder names** throughout the game path, such as `D:\Games\MateEngine`. If any folder in the path contains Chinese characters, v0.2.2 may fail to load and pressing **H** may do nothing.

- Clear lingering avatar expressions, such as a blink or lip shape, before the dance starts. Restore the host's expression state when playback stops.
- Read VMD camera curve control points in the correct order to reduce stutter in densely keyed camera moves such as 404. Existing dance packages work as-is.
- Remove the keep-upright option so VMD motions retain authored pitch and roll. Facing lock remains available.

## v0.2.1

- Preserve the authored starting direction of VMD motions, including motions that begin facing sideways. Explicit facing lock remains available.
- Scale IK tolerances and reach margins with leg length to improve playback at very small display sizes.
- Prevent seeking from applying a disabled MMD camera, including legacy `.unity3d` dances.
- Interpolate continuous movement in densely baked VMD camera tracks between render frames, while retaining isolated cuts and abrupt transitions.

## v0.2.0: changes since 0.1

### Installation

- BepInEx 5 loading, with a ready-to-extract complete archive and a smaller plugin archive.
- A 0.1.x migration script backs up legacy player files and removes old loading registrations.
- Existing dance folders and `.unity3d` dances remain supported, alongside official dance `.me` containers.

### Player

- Redesigned library, import/create and settings pages, plus a mini player.
- Search, folder/format filters, favorites, queues, sequential playback, repeat one and shuffle.
- A favorite button beside the current title; playback controls in both the library and creation pages.
- Separate saved positions for full and mini views; drag empty panel areas or move the character while the panel is open.
- Customizable shortcuts with disable, clear and reset controls, plus separate play/stop and other playback bindings.
- English and Chinese UI, with JSON-based additional languages.

### VMD playback and creation

VMD playback is new in this update, and some motions still need improvement. If you encounter a problem, please [open an issue on GitHub](https://github.com/maoxig/MateEngine-CustomDancePlayer/issues), preferably with the relevant VMD, model and reproduction steps. I will continue investigating and fixing these issues.

- `.vmdance` packages for motion, expressions, lip sync, cameras, audio and additional layers; direct `.vmd` previews.
- Embedded expressions and cameras retained from body VMDs, with separate files and folder matching supported.
- Open existing packages, restore fields, save edits with backups, or export copies.
- Free-form multiline credits for asset authors, sources and notes, saved with each package.
- Live audio timing adjustment.
- Per-package foot IK, reference eye height and camera multiplier for adaptation across characters.
- Reworked skeleton adaptation, leg IK and scale handling to improve twisting, hip movement and motion continuity.
- Broader expression mapping for MMD shape keys and VRM expression definitions across multiple meshes.

### Cameras and game controls

- Switch between dance and front cameras, restoring camera state when playback stops.
- Camera adaptation uses the character's original eye height independently of mouse-wheel display scaling; packages without reference metadata use a 1.65 m baseline.
- Improved projection and clipping, including missing character parts in distant shots.
- Native menus, settings and BlendShape editing temporarily take camera control; dance cameras resume afterward.
- Desktop-window following pauses during MMD cameras and returns to its previous setting afterward.
- Global background-shadow control and preserved character display size when switching dances.

### Companion tool

The optional `DanceBundleAudioFixer` is available in the 0.1.2 assets for some old `.unity3d` audio loading stalls. See the [tool guide](docs/user/DANCE_BUNDLE_AUDIO_FIXER.md).

### Thanks

Thanks to [**散歩猫**](https://space.bilibili.com/95425983) for her suggestions and feedback, which helped improve this update.
