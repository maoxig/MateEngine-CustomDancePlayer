# Changelog

## v0.2.3-rc.2

- Fixed the player failing to detect the character after the first-run tutorial. You can now play a dance as soon as the character appears.
- Fixed playback, pause and seeking on MateEngine X4, which removed the audio position API used by X3. The same package still runs on X3.
- Refresh the library to see VMD motions imported through X4, including the music and facial tracks matched by the game.
- Switching players now stops the previous dance and soundtrack before loading the next one, even when both players select the same `.unity3d` bundle.
- Press Play after scrubbing to the end while paused to restart both motion and music. Seeking back cancels the pending track change.
- Fixed list errors after filtering, filters resetting when removing a favorite, and startup autoplay overriding manual playback.
- Fixed new dance packages occasionally missing from the library during refresh. Replaced packages are reloaded and incomplete caches are rebuilt.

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
