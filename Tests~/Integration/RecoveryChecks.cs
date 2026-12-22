using System;
using System.Collections;
using System.IO;
using System.Linq;
using CustomDancePlayer;
using Maoxig.RuntimeVmd;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UI;

public partial class DanceAudit
{
    private IEnumerator RecoveryChecks()
    {
        while (DanceBootstrap.Root == null) yield return null;
        ui = DanceBootstrap.Root.GetComponentInChildren<DancePlayerUIManager>(true);
        var lib = ui.resourceManager;
        if (!Environment.GetCommandLineArgs().Contains("--cdp-isolated-output") ||
            !Path.GetFileName(Application.persistentDataPath).StartsWith("MEAudit", StringComparison.Ordinal) ||
            (File.GetAttributes(lib.LibraryFolder) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Run only in the dedicated audit copy.");
        output = OutputDirectory();
        Directory.CreateDirectory(output);
        yield return new WaitForSecondsRealtime(3);
        yield return WaitForLibrary();
        ui.SetCameraEnabled(false);
        ui.SetPanelVisible(true);
        ui.Window.SetMiniMode(false);
        ui.Window.SetTab("library");
        yield return null;
        var core=ui.playerCore;
        var playlist=core.playlistManager;
        var settings=DanceSettingsHandler.Instance.data;
        var host=UnityEngine.Object.FindFirstObjectByType<AvatarDanceHandler>(FindObjectsInactive.Include);
        settings.animationStartDelay=.03f;
        settings.currentPlayMode=DancePlayerCore.PlayMode.Sequence;
        playlist.Format=playlist.Search="";
        playlist.SetPlaylistType(DancePlaylistManager.PlaylistType.All);
        string folder="Regression-"+Guid.NewGuid().ToString("N");
        string path=Path.Combine(lib.LibraryFolder,folder);
        Directory.CreateDirectory(path);
        string unique = folder + ".vmdance";
        string archive=Path.Combine(path,unique);
        string motion=Path.Combine(path,"broken.vmd");
        string primary=Path.Combine(lib.LibraryFolder,"02-angelite.vmdance");
        string alternate=Path.Combine(lib.LibraryFolder,"03-catch-the-wave.vmdance");
        string raw=Path.Combine(lib.LibraryFolder,"RuntimeVmdSmoke","RuntimeVmd_Doodle.vmd");
        string archiveId=folder+"/"+unique, rawId=folder+"/broken.vmd";
        var audio=ui.avatarHelper.CurrentAudioSource;
        bool Play(string id) => core.PlayDanceByIndex(playlist.GetIndexByFile(id));
        IEnumerator Ready()
        {
            float deadline=Time.realtimeSinceStartup+10;
            while(core.IsLoading && Time.realtimeSinceStartup<deadline) yield return null;
            yield return new WaitForSecondsRealtime(.3f);
        }
        try
        {
            File.Copy(primary,archive);
            File.WriteAllText(motion,"truncated");
            ui.RefreshDropdownAsync();
            ui.RefreshDropdown();
            yield return WaitForLibrary();
            Record("concurrent-refresh",!lib.IsRefreshing && lib.Descriptors.ContainsKey(archiveId) && lib.Descriptors.ContainsKey(rawId));
            Play(rawId);
            yield return Ready();
            Record("damaged-motion-returned",!core.IsPlaying && !core.IsLoading && host.enabled && !audio.isPlaying &&
                !string.IsNullOrEmpty(core.LastError) && !core.LastError.Contains("\n") && !core.LastError.Contains("{0}"),core.LastError);
            File.Copy(raw,motion,true);
            Play(rawId);
            yield return Ready();
            Record("retry-repaired-motion",core.IsPlaying && core.CurrentVmdPlayer && core.PlaybackTime>0 && core.LastError==null);
            File.Move(archive,archive+".away");
            Record("moved-archive-not-played-from-cache",!Play(archiveId) && core.CurrentResourceId==rawId && core.IsPlaying);
            File.Copy(alternate,archive);
            Record("replacement-needs-refresh",!Play(archiveId) && core.CurrentResourceId==rawId && core.IsPlaying);
            ui.RefreshDropdown();
            Play(archiveId);
            yield return Ready();
            Record("replacement-after-refresh",core.IsPlaying && core.CurrentResourceId==archiveId &&
                core.Duration>150 && audio.isPlaying && core.LastError==null,new {core.Duration,core.LastError});
            core.StopPlay();
            var search=ui.Window.GetComponentsInChildren<InputField>().First(i=>i.placeholder is Text hint && hint.text==DanceLocale.T("library.search"));
            search.text="02 Angelite";
            yield return null;
            var controls=ui.Window.GetComponentsInChildren<Transform>().First(t=>t.name=="TransportControls");
            var buttons=controls.GetComponentsInChildren<Button>();
            var slider=ui.Window.GetComponentsInChildren<Transform>().First(t=>t.name=="TransportSeek").GetComponentInChildren<Slider>();
            settings.currentPlayIndex=10;
            settings.lastResourceId=archiveId;
            buttons[1].onClick.Invoke();
            yield return Ready();
            Record("panel-filtered-start",core.CurrentResourceId=="02-angelite.vmdance" && core.IsPlaying && slider.interactable);
            buttons[1].onClick.Invoke();
            slider.value=.5f;
            yield return null;
            Record("panel-paused-half",core.Paused && Math.Abs(core.PlaybackTime/core.Duration-.5f)<.001f && !audio.isPlaying);
            ui.Window.SetMiniMode(true);
            yield return new WaitForEndOfFrame();
            var miniPlay=ui.Window.GetComponentsInChildren<Button>().First(b=>b.GetComponentInChildren<Text>()?.text==DanceLocale.T("player.play"));
            miniPlay.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.3f);
            Record("mini-resumes-same",!core.Paused && core.PlaybackTime>core.Duration*.5f && audio.isPlaying);
            ui.Window.SetMiniMode(false);
            yield return null;
            var full=ui.Window.GetComponentsInChildren<Transform>().First(t=>t.name=="TransportControls");
            full.GetComponentsInChildren<Button>()[2].onClick.Invoke();
            Record("expanded-stop",!core.IsPlaying && !audio.clip && host.enabled);
            search=ui.Window.GetComponentsInChildren<InputField>().First(i=>i.placeholder is Text hint && hint.text==DanceLocale.T("library.search"));
            Record("filter-survives-mini",search.text=="02 Angelite" && playlist.CurrentPlaylistData.Count==1);
            ui.Window.SetTab("import");
            bool ok=ui.RefreshAndPlayPackage(archive);
            yield return Ready();
            ui.Window.SetTab("library");
            yield return null;
            Record("preview-clears-visible-search",ok && core.CurrentResourceId==archiveId && playlist.Search=="" && search.text=="",search.text);
            settings.autoPlayOnStart=true;
            var queued=ui.StartCoroutine(ui.TryAutoPlay());
            yield return new WaitForSecondsRealtime(.2f);
            core.TogglePause();
            yield return queued;
            Record("autoplay-respects-manual-pause",core.Paused && core.CurrentResourceId==archiveId && !audio.isPlaying);
            core.StopPlay();
            ui.StartCoroutine(ui.TryAutoPlay());
            yield return new WaitForSecondsRealtime(.2f);
            Play("02-angelite.vmdance");
            yield return Ready();
            core.StopPlay();
            yield return new WaitForSecondsRealtime(3);
            Record("autoplay-respects-manual-stop",!core.IsPlaying && !core.IsLoading && !audio.isPlaying);
            settings.lastResourceId="02-angelite.vmdance";
            yield return ui.TryAutoPlay();
            yield return Ready();
            Record("autoplay-uninterrupted",core.IsPlaying && core.CurrentResourceId=="02-angelite.vmdance" && audio.isPlaying,core.CurrentResourceId);
            settings.autoPlayOnStart=false;
            core.StopPlay();
            string bundle=lib.Descriptors.Values.First(d=>Path.GetFileName(d.Path)=="2 Phut Hon.unity3d").Id;
            Play(bundle);
            yield return Ready();
            var controller=ui.avatarHelper.CurrentOverrideController;
            core.StopPlay();
            yield return null;
            Record("controller-released",!controller && !ui.avatarHelper.CurrentOverrideController);
        }
        finally
        {
            core.StopPlay();
            settings.autoPlayOnStart=false;
            foreach (var file in new[]{archive,archive+".away",motion}) if(File.Exists(file)) File.Delete(file);
            Directory.Delete(path,false);
        }
        ui.RefreshDropdown();
        Record("refresh-drops-removed",!lib.Descriptors.ContainsKey(archiveId) && !lib.Descriptors.ContainsKey(rawId) && !lib.IsRefreshing);
        File.WriteAllText(Path.Combine(output,"recovery.json"),JsonConvert.SerializeObject(results,Formatting.Indented));
        Logger.LogInfo("RECOVERY_COMPLETE");
    }
}
