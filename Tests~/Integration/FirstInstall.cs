using System;
using System.Collections;
using System.IO;
using CustomDancePlayer;
using Newtonsoft.Json;
using UnityEngine;

public partial class DanceAudit
{
    private IEnumerator FirstInstall()
    {
        while (DanceBootstrap.Root == null) yield return null;
        ui = DanceBootstrap.Root.GetComponentInChildren<DancePlayerUIManager>(true);
        yield return new WaitForSecondsRealtime(4);
        yield return WaitForLibrary();
        var lib = ui.resourceManager;
        var core = ui.playerCore;
        if (!Array.Exists(Environment.GetCommandLineArgs(), s => s == "--cdp-isolated-output") ||
            !Path.GetFileName(Application.persistentDataPath).StartsWith("MEAudit", StringComparison.Ordinal) ||
            !Directory.Exists(lib.LibraryFolder) || (File.GetAttributes(lib.LibraryFolder) & FileAttributes.ReparsePoint) != 0 ||
            lib.Descriptors.Count != 0)
            throw new InvalidOperationException("Start with an empty audit library.");
        output = OutputDirectory();
        Directory.CreateDirectory(output);
        ui.SetPanelVisible(true);
        yield return null;
        Record("first-empty", ui.TargetCanvas.isActiveAndEnabled && core.playlistManager.CurrentPlaylistData.Count == 0);
        ui.OnPlayPauseBtnClick();
        core.PlayNext();
        core.PlayPrev();
        core.Seek(.5f);
        core.TogglePause();
        Record("empty-transport-idle", !core.IsPlaying && !core.IsLoading);
        string id = "测试 空格 あ " + Guid.NewGuid().ToString("N") + ".vmdance";
        string file = Path.Combine(lib.LibraryFolder, id);
        File.Copy(Environment.GetEnvironmentVariable("CDP_FIRST_DANCE"), file);
        try
        {
            ui.RefreshDropdownAsync();
            yield return null;
            yield return WaitForLibrary();
            Record("first-package", lib.Descriptors.Count == 1 && lib.Descriptors.ContainsKey(id));
            ui.OnPlayPauseBtnClick();
            if (!ui.avatarHelper.IsAvatarAvailable())
            {
                Record("no-avatar-safe", !core.IsPlaying && !core.IsLoading && !string.IsNullOrEmpty(core.LastError), core.LastError);
                // The first-run tutorial hides the whole model group, including the default avatar.
                var type = typeof(AvatarDanceHandler).Assembly.GetType("TutorialMenu", true);
                var tutorial = UnityEngine.Object.FindFirstObjectByType(type, FindObjectsInactive.Include);
                var skip = (UnityEngine.UI.Button)type.GetField("skipButton").GetValue(tutorial);
                Record("tutorial-active", skip && skip.gameObject.activeInHierarchy);
                skip.onClick.Invoke();
                float until = Time.realtimeSinceStartup + 10;
                while (!ui.avatarHelper.IsAvatarAvailable() && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSecondsRealtime(.5f);
                var loader = UnityEngine.Object.FindFirstObjectByType<VRMLoader>(FindObjectsInactive.Include);
                Record("default-model-ready", ui.avatarHelper.IsAvatarAvailable() && ui.avatarHelper.CurrentAvatar == loader.mainModel);
                ui.OnPlayPauseBtnClick();
            }
            float deadline = Time.realtimeSinceStartup + 10;
            while (core.IsLoading && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(.5f);
            Record("first-play", core.IsPlaying && core.CurrentResourceId == id && core.PlaybackTime > 0 &&
                ui.avatarHelper.CurrentAudioSource.isPlaying, core.LastError);
            ui.SetPanelVisible(false);
            yield return null;
            Record("hidden-playing", !ui.TargetCanvas.gameObject.activeSelf && core.IsPlaying);
            ui.SetPanelVisible(true);
            core.StopPlay();
        }
        finally { File.Delete(file); }
        ui.RefreshDropdown();
        yield return new WaitForEndOfFrame();
        ui.OnPlayPauseBtnClick();
        Record("empty-again", ui.TargetCanvas.isActiveAndEnabled && !core.IsPlaying &&
            !core.IsLoading && lib.Descriptors.Count == 0 && core.playlistManager.CurrentPlaylistData.Count == 0);
        File.WriteAllText(Path.Combine(output, "first.json"), JsonConvert.SerializeObject(results, Formatting.Indented));
        Logger.LogInfo("FIRST_COMPLETE");
    }
}
