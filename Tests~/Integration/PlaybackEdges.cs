using System;
using System.Collections;
using System.IO;
using System.Linq;
using CustomDancePlayer;
using Maoxig.RuntimeVmd;
using Newtonsoft.Json;
using UnityEngine;

public partial class DanceAudit
{
    private IEnumerator PlaybackEdges()
    {
        if (!Environment.GetCommandLineArgs().Contains("--cdp-isolated-output") ||
            !Path.GetFileName(Application.persistentDataPath).StartsWith("MEAudit", StringComparison.Ordinal))
            throw new InvalidOperationException("Use an isolated game and library.");
        output = OutputDirectory();
        Directory.CreateDirectory(output);
        while (DanceBootstrap.Root == null) yield return null;
        ui = DanceBootstrap.Root.GetComponentInChildren<DancePlayerUIManager>(true);
        yield return new WaitForSecondsRealtime(3);
        yield return WaitForLibrary();
        ui.SetCameraEnabled(false);
        var core = ui.playerCore;
        core.InitPlayer();
        var list = core.playlistManager;
        var lib = ui.resourceManager;
        var settings = DanceSettingsHandler.Instance.data;
        settings.animationStartDelay = .05f;
        settings.currentPlayMode = DancePlayerCore.PlayMode.Sequence;
        var host = UnityEngine.Object.FindFirstObjectByType<AvatarDanceHandler>(FindObjectsInactive.Include);
        bool x4 = typeof(AvatarDanceHandler).Assembly.GetType("MateEngine.Mmd.VmdSong") != null;
        var audio = ui.avatarHelper.CurrentAudioSource;
        void All()
        {
            list.Search = list.Format = "";
            list.SetPlaylistType(DancePlaylistManager.PlaylistType.All);
            list.ApplyFilters();
        }
        IEnumerator Settle()
        {
            float deadline = Time.realtimeSinceStartup + 12;
            while (core.IsLoading && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(.25f);
        }
        bool Play(string id) => core.PlayDanceByIndex(list.GetIndexByFile(id));
        bool Running(string id) => core.IsPlaying && !core.IsLoading && core.CurrentResourceId == id &&
            !core.Paused && core.PlaybackTime > 0 && !host.enabled;
        bool Idle() => !core.IsPlaying && !core.IsLoading && !core.Paused && !audio.isPlaying &&
            !audio.clip && !core.CurrentVmdPlayer && host.enabled;
        All();
        const string first = "02-angelite.vmdance", second = "03-catch-the-wave.vmdance";
        string bundle = lib.Descriptors.Values.First(d => Path.GetFileName(d.Path) == "2 Phut Hon.unity3d").Id;
        string me = lib.Descriptors.Values.First(d => d.Format=="me" && d.Title.Contains("fixture")).Id;
        string raw = lib.Descriptors.Values.First(d => Path.GetFileName(d.Path) == "RuntimeVmd_Doodle.vmd").Id;
        string[] cycle = {first, second, bundle, raw, me, first};
        int accepted = 0;
        for (int i=0; i<18; ++i)
        {
            if (Play(cycle[i%cycle.Length])) accepted++;
            if (i%3==1) yield return null;
            if (i%4==2) core.StopPlay();
        }
        yield return Settle();
        Record("burst-last-selection", accepted==18 && Running(first) && audio.isPlaying, new {accepted,core.LastError});
        core.TogglePause();
        core.Seek(.65f);
        ui.RefreshDropdownAsync();
        yield return WaitForLibrary();
        Record("refresh-keeps-paused", core.Paused && core.CurrentResourceId==first && !audio.isPlaying &&
            Math.Abs(core.PlaybackTime/core.Duration-.65f)<.001f);
        core.TogglePause();
        core.Seek(1);
        yield return new WaitForEndOfFrame();
        core.Seek(.1f);
        yield return Settle();
        Record("rewind-cancels-advance", Running(first) && core.PlaybackTime < core.Duration*.2f && audio.isPlaying, core.CurrentResourceId);
        core.StopPlay();
        Play(first);
        yield return Settle();
        core.TogglePause();
        core.Seek(1);
        core.TogglePause();
        yield return Settle();
        Record("resume-end-restarts-in-sync",Running(first) && audio.isPlaying && core.PlaybackTime < 2 &&
            Math.Abs(core.PlaybackTime-DanceAudioPosition.Read(audio))<.25f, new {core.PlaybackTime, sound=DanceAudioPosition.Read(audio)});
        core.StopPlay();
        Record("stop-cleans",Idle());
        list.Search="02 Angelite";
        list.ApplyFilters();
        settings.lastResourceId = second;
        settings.currentPlayIndex=500;
        ui.OnPlayPauseBtnClick();
        yield return Settle();
        Record("play-after-filter", Running(first), new {list.CurrentPlaylistData.Count,core.LastError});
        core.StopPlay();
        All();
        settings.favorites.Clear();
        settings.favorites.AddRange(new[]{first,second,bundle});
        list.SetPlaylistType(DancePlaylistManager.PlaylistType.Favorites);
        list.Search="Angelite";
        list.ApplyFilters();
        list.ToggleFavorite(first);
        Record("unfavorite-keeps-filter",list.CurrentPlaylistData.Count==0,list.CurrentPlaylistData.ToArray());
        All();
        Play(first);
        yield return Settle();
        core.TogglePause();
        core.Seek(0);
        core.AdjustPreviewAudioOffset(first,.7f);
        core.TogglePause();
        yield return new WaitForSecondsRealtime(.2f);
        Record("positive-offset-silent",Running(first) && !audio.isPlaying);
        yield return new WaitForSecondsRealtime(.85f);
        Record("positive-offset-catches-up",audio.isPlaying && Math.Abs(core.PlaybackTime-DanceAudioPosition.Read(audio)-.7f)<.25f);
        core.TogglePause();
        core.AdjustPreviewAudioOffset(first,-.45f);
        Record("negative-offset-paused",!audio.isPlaying && Math.Abs(core.PlaybackTime+.45f-DanceAudioPosition.Read(audio))<.2f);
        core.TogglePause();
        yield return new WaitForSecondsRealtime(.3f);
        Record("negative-offset-resumes",audio.isPlaying && Math.Abs(core.PlaybackTime+.45f-DanceAudioPosition.Read(audio))<.25f);
        core.StopPlay();
        list.CurrentPlaylistData.Add("missing-edge.vmd");
        Play(first);
        yield return Settle();
        Record("missing-keeps-current", !Play("missing-edge.vmd") && Running(first) && audio.isPlaying && !string.IsNullOrEmpty(core.LastError));
        core.StopPlay();
        All();
        Play(raw);
        yield return Settle();
        Record("motion-only-after-audio", Running(raw) && !audio.clip && !audio.isPlaying);
        core.StopPlay();
        Play(bundle);
        yield return Settle();
        core.TogglePause();
        core.Seek(.42f);
        var animator = ui.avatarHelper.CurrentAnimator;
        var normalizedField = typeof(AnimatorStateInfo).GetField("m_NormalizedTime",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        float Fraction() => (float)normalizedField.GetValue(animator.GetCurrentAnimatorStateInfo(0));
        float fraction = Fraction();
        yield return new WaitForSecondsRealtime(.3f);
        float held = Fraction();
        Record("legacy-pose-held",Math.Abs(fraction-.42f)<.02f && Math.Abs(held-fraction)<.005f,new{fraction,held});
        core.TogglePause();
        yield return new WaitForSecondsRealtime(.35f);
        float resumed = Fraction();
        Record("legacy-resume-pose",animator.enabled && resumed>held && Math.Abs(resumed*core.Duration-core.PlaybackTime)<.25f,new{held,resumed,core.PlaybackTime,core.Duration});
        core.TogglePause();
        core.Seek(0);
        ui.OnPlayPauseBtnClick();
        yield return new WaitForSecondsRealtime(.35f);
        Record("legacy-zero-restart",Running(bundle) && audio.isPlaying && Math.Abs(core.PlaybackTime - DanceAudioPosition.Read(audio))<.25f);
        core.StopPlay();
        settings.currentPlayMode = DancePlayerCore.PlayMode.Loop;
        Play(first);
        yield return Settle();
        core.Seek(.99999f);
        yield return new WaitForSecondsRealtime(1);
        Record("auto-loop", Running(first) && core.PlaybackTime < 2 && audio.isPlaying);
        core.StopPlay();
        settings.currentPlayMode = DancePlayerCore.PlayMode.Sequence;
        settings.queue.Clear();
        settings.queue.AddRange(new[]{first,second});
        list.SetPlaylistType(DancePlaylistManager.PlaylistType.Queue);
        Play(first);
        yield return Settle();
        core.Seek(.99999f);
        yield return new WaitForSecondsRealtime(1);
        yield return Settle();
        Record("queue-auto-advance",Running(second) && audio.isPlaying);
        core.Seek(.99999f);
        yield return new WaitForSecondsRealtime(.4f);
        Record("queue-end-releases",Idle());
        core.StopPlay();
        All();
        if (x4)
        {
            var type=typeof(AvatarDanceHandler);
            var play=type.GetMethod("PlayIndex");
            int idx=(int)type.GetMethod("FindIndexByTitle").Invoke(host,new object[]{"2 Phut Hon"});
            bool HostStart() => (bool)play.Invoke(host,new object[]{idx});
            bool HostRunning() => host.enabled && host.IsPlaying && host.audioSource && host.audioSource.isPlaying && !core.IsPlaying && !audio.isPlaying;
            Play(second);
            Record("take-over-while-loading",core.IsLoading && HostStart());
            yield return new WaitForSecondsRealtime(3);
            Record("host-after-load-cancel",HostRunning() && !core.IsLoading);
            host.StopPlay();
            Play(bundle);
            yield return Settle();
            Record("take-over-pending-stop",Running(bundle) && !host.IsPlaying && audio.isPlaying);
            core.StopPlay();
            HostStart();
            Play(first);
            yield return new WaitForSecondsRealtime(3);
            Record("take-over-pending-start",Running(first) && !host.IsPlaying && audio.isPlaying);
            host.StopPlay();
            yield return new WaitForSecondsRealtime(.35f);
            Record("host-stop-does-not-break-cdp",Running(first) && audio.isPlaying && (!ui.avatarHelper.CurrentAnimator.enabled || ui.avatarHelper.CurrentAnimator.speed==0));
            core.StopPlay();
            HostStart();
            yield return new WaitForSecondsRealtime(3);
            Record("host-after-rapid-switch",HostRunning());
            host.StopPlay();
            yield return new WaitForSecondsRealtime(2.5f);
            Play(first);
            yield return Settle();
            ui.SetCameraEnabled(true);
            core.TogglePause();
            core.Seek(.25f);
            yield return new WaitForEndOfFrame();
            var loader=UnityEngine.Object.FindFirstObjectByType<VRMLoader>(FindObjectsInactive.Include);
            var previous=ui.avatarHelper.CurrentAvatar;
            string alt=Environment.GetEnvironmentVariable("CDP_TEST_PMX");
            if (string.IsNullOrEmpty(alt)) loader.ActivateDefaultModel(); else loader.LoadVRM(alt);
            float deadline=Time.realtimeSinceStartup+20;
            while ((!ui.avatarHelper.CurrentAvatar || ui.avatarHelper.CurrentAvatar==previous) && Time.realtimeSinceStartup<deadline) yield return null;
            yield return new WaitForSecondsRealtime(1);
            Record("paused-model-change",ui.avatarHelper.CurrentAvatar && ui.avatarHelper.CurrentAvatar!=previous && Idle() && !ui.CameraSync.IsUsingDanceView);
            ui.SetCameraEnabled(false);
            Play(first);
            yield return Settle();
            Record("play-on-replacement",Running(first) && audio.isPlaying && core.CurrentVmdPlayer && core.CurrentVmdPlayer.IsLoaded,core.LastError);
            core.StopPlay();
        }
        Record("final-ready",ui.avatarHelper.CurrentAnimator.enabled && Idle() && !ui.CameraSync.IsUsingDanceView);
        File.WriteAllText(Path.Combine(output,"edge.json"), JsonConvert.SerializeObject(results,Formatting.Indented));
        Logger.LogInfo("EDGE_COMPLETE");
    }
}
