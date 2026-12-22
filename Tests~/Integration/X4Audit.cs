using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CustomDancePlayer;
using Maoxig.RuntimeVmd;
using Newtonsoft.Json;
using UnityEngine;

public partial class DanceAudit
{
    private IEnumerator X4Only()
    {
        if (!Environment.GetCommandLineArgs().Contains("--cdp-isolated-output") ||
            !Path.GetFileName(Application.persistentDataPath).StartsWith("MEAudit", StringComparison.Ordinal))
            throw new InvalidOperationException("Run the import test only with an isolated MEAudit profile.");
        output = OutputDirectory();
        Directory.CreateDirectory(output);
        while (DanceBootstrap.Root == null) yield return null;
        ui = DanceBootstrap.Root.GetComponentInChildren<DancePlayerUIManager>(true);
        yield return new WaitForSecondsRealtime(3);
        yield return WaitForLibrary();
        ui.SetCameraEnabled(false);
        var core = ui.playerCore;
        core.InitPlayer();
        var playlist = core.playlistManager;
        playlist.Search = playlist.Format = "";
        playlist.SetPlaylistType(DancePlaylistManager.PlaylistType.All);
        var resource = ui.resourceManager;
        var folder = Path.Combine(output, "X4 import");
        Directory.CreateDirectory(folder);
        string motion = Path.Combine(folder, "motion.vmd");
        File.Copy(Path.Combine(resource.LibraryFolder, "RuntimeVmdSmoke", "RuntimeVmd_Doodle.vmd"), motion, true);
        File.Copy(Path.Combine(resource.LibraryFolder, "primary-star", "audio.ogg"), Path.Combine(folder, "music.ogg"), true);
        var morph = new VmdMotion();
        morph.MorphFrames.Add(new VmdMorphKeyframe { MorphName="あ", FrameNumber=1, Weight=0.8f });
        File.WriteAllBytes(Path.Combine(folder, "facial.vmd"), VmdWriter.Write(morph));

        var type = typeof(AvatarDanceHandler);
        var host = UnityEngine.Object.FindFirstObjectByType<AvatarDanceHandler>(FindObjectsInactive.Include);
        string model = Environment.GetEnvironmentVariable("CDP_TEST_PMX");
        if (!string.IsNullOrEmpty(model))
        {
            var loader = UnityEngine.Object.FindFirstObjectByType<VRMLoader>(FindObjectsInactive.Include);
            var old = ui.avatarHelper.CurrentAvatar;
            loader.LoadVRM(model);
            float until = Time.realtimeSinceStartup + 25;
            while ((!ui.avatarHelper.CurrentAvatar || ui.avatarHelper.CurrentAvatar == old) && Time.realtimeSinceStartup < until)
                yield return null;
            yield return new WaitForSecondsRealtime(1);
            Record("actual-pmx", ui.avatarHelper.CurrentAvatar && ui.avatarHelper.CurrentAvatar != old &&
                ui.avatarHelper.CurrentAnimator.isHuman && ui.avatarHelper.CurrentAnimator.GetComponent(type.Assembly.GetType("MateEngine.Mmd.PmxRig")));
        }
        var song = type.Assembly.GetType("MateEngine.Mmd.VmdSong", true);
        var imported = song.GetMethod("Install").Invoke(null, new object[] { motion, Path.Combine(Application.persistentDataPath, "Mods") });
        var path = (string)song.GetField("MotionPath").GetValue(imported);
        var title = (string)song.GetField("Title").GetValue(imported);
        type.GetMethod("RescanMods").Invoke(host, null);
        ui.RefreshDropdown();
        playlist.ApplyFilters();
        var entries = resource.Descriptors.Values.Where(d => Path.GetDirectoryName(d.Path) == Path.GetDirectoryName(path)).ToArray();
        Record("import-one-entry", entries.Length == 1 && entries[0].Title == title, new {title, path, count=entries.Length});
        bool StartHost() => (bool)type.GetMethod("PlayByStableId").Invoke(host, new object[]{"vmd:" + title});
        IEnumerator WaitHost()
        {
            float end = Time.realtimeSinceStartup + 10;
            while (!host.IsPlaying && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSecondsRealtime(.3f);
        }
        Record("host-start", StartHost());
        yield return WaitHost();
        Record("host-playing", host.IsPlaying && host.enabled);
        core.StopPlay();
        Record("independent-audio", host.IsPlaying && host.audioSource && host.audioSource.isPlaying &&
            host.audioSource != ui.avatarHelper.CurrentAudioSource);
        if (entries.Length == 1)
        {
            int index = playlist.GetIndexByFile(entries[0].Id);
            Record("cdp-start", core.PlayDanceByIndex(index), new {index, core.LastError});
            float deadline = Time.realtimeSinceStartup + 12;
            while (core.IsLoading && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            Record("host-released", !host.IsPlaying && !host.enabled && (!host.audioSource || !host.audioSource.clip));
            Record("cdp-motion", core.IsPlaying && core.CurrentVmdPlayer != null, core.LastError);
            if (!string.IsNullOrEmpty(model))
            {
                var face = ui.avatarHelper.CurrentAnimator.GetComponent(type.Assembly.GetType("MateEngine.Mmd.PmxExpressions")) as Behaviour;
                Record("pmx-face-leased", face && !face.enabled);
            }
            type.GetMethod("PlayIndex").Invoke(host, new object[]{int.MaxValue});
            Record("invalid-request-ignored", core.IsPlaying);
            Record("cdp-overlay", resource.CurrentVmdOverlayPaths.Length == 1, resource.CurrentVmdOverlayPaths);
            var audio = ui.avatarHelper.CurrentAudioSource;
            Record("cdp-music", audio && audio.clip && audio.isPlaying, resource.CurrentVmdAudioPath);
            core.TogglePause();
            core.Seek(.25f);
            Record("paused-seek", core.Paused && Math.Abs(DanceAudioPosition.Read(audio) - core.PlaybackTime) < .15f);
            core.Seek(0);
            core.TogglePause();
            yield return new WaitForSecondsRealtime(.35f);
            Record("resume-zero", audio && audio.isPlaying && DanceAudioPosition.Read(audio) > 0 && core.PlaybackTime > 0);
            Record("return-to-host", StartHost());
            yield return WaitHost();
            Record("cdp-released", !core.IsPlaying && host.enabled && host.IsPlaying && (!audio || !audio.isPlaying));
        }
        var bundle = resource.Descriptors.Values.First(d => Path.GetFileName(d.Path) == "2 Phut Hon.unity3d");
        int officialIndex = (int)type.GetMethod("FindIndexByTitle").Invoke(host, new object[]{"2 Phut Hon"});
        bool StartBundle() => (bool)type.GetMethod("PlayIndex").Invoke(host, new object[]{officialIndex});
        Record("host-bundle-start", StartBundle(), officialIndex);
        yield return new WaitForSecondsRealtime(3);
        Record("host-bundle-loaded", host.IsPlaying && host.audioSource && host.audioSource.clip);
        Record("same-bundle-cdp", core.PlayDanceByIndex(playlist.GetIndexByFile(bundle.Id)), core.LastError);
        yield return new WaitForSecondsRealtime(2);
        Record("same-bundle-playing", !host.IsPlaying && core.IsPlaying && !core.IsLoading && core.PlaybackTime > 0);
        Record("same-bundle-return", StartBundle());
        yield return WaitHost();
        Record("host-reloaded", !core.IsPlaying && host.IsPlaying && host.enabled && host.audioSource && host.audioSource.clip);
        host.StopPlay();
        yield return new WaitForSecondsRealtime(3);
        playlist.CurrentPlaylistData.Add("missing-audit-motion.vmd");
        Record("load-failure-releases-host", !core.PlayDanceByIndex(playlist.CurrentPlaylistData.Count - 1) && host.enabled);
        if (!string.IsNullOrEmpty(model))
        {
            var face = ui.avatarHelper.CurrentAnimator.GetComponent(type.Assembly.GetType("MateEngine.Mmd.PmxExpressions")) as Behaviour;
            Record("pmx-face-restored", face && face.enabled);
        }
        File.WriteAllText(Path.Combine(output,"x4.json"), JsonConvert.SerializeObject(results,Formatting.Indented));
        Logger.LogInfo("X4_COMPLETE");
    }
}
