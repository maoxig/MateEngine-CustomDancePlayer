using System;
using System.Collections;
using System.IO;
using System.Linq;
using CustomDancePlayer;
using Newtonsoft.Json;
using UnityEngine;

public partial class DanceAudit
{
    private IEnumerator LibraryIndexChecks()
    {
        if (!Environment.GetCommandLineArgs().Contains("--cdp-isolated-output") ||
            !Path.GetFileName(Application.persistentDataPath).StartsWith("MEAudit",StringComparison.Ordinal))
            throw new InvalidOperationException("Run only with an isolated profile.");
        while (DanceBootstrap.Root == null) yield return null;
        ui = DanceBootstrap.Root.GetComponentInChildren<DancePlayerUIManager>(true);
        yield return new WaitForSecondsRealtime(2);
        yield return WaitForLibrary();
        var lib=ui.resourceManager;
        var core=ui.playerCore;
        var root=Path.Combine(Application.temporaryCachePath,"RuntimeVmdPackages");
        int Opened() => Directory.Exists(root) ? Directory.GetFiles(root,".vmdance.sha256",SearchOption.AllDirectories).Length : 0;
        int initial=Opened();
        var files=Directory.GetFiles(lib.LibraryFolder,"*.vmdance",SearchOption.AllDirectories);
        var entries=lib.Descriptors.Values.Where(d=>d.Format=="vmdance").ToArray();
        var missing=files.Where(f=>!entries.Any(d=>string.Equals(Path.GetFullPath(d.Path),Path.GetFullPath(f),StringComparison.OrdinalIgnoreCase))).ToArray();
        Record("archive-index-complete",files.Length>0 && missing.Length==0,
            new{missing,archives=files.Length,packages=entries.Length,count=lib.DanceFileList.Count,lib.LastRefreshMilliseconds,lib.LastApplyMilliseconds,initial});
        var cold=entries.First(d=>File.Exists(d.Path) && Path.GetFileName(d.Path).StartsWith("06-primary-star",StringComparison.OrdinalIgnoreCase));
        ui.RefreshDropdownAsync();
        yield return null;
        yield return WaitForLibrary();
        Record("refresh-no-extraction",Opened()==initial,new{lib.LastRefreshMilliseconds,lib.LastApplyMilliseconds});
        var list=core.playlistManager;
        list.Search=list.Format="";
        list.SetPlaylistType(DancePlaylistManager.PlaylistType.All);
        bool start=core.PlayDanceByIndex(list.GetIndexByFile(cold.Id));
        core.StopPlay();
        yield return new WaitForSecondsRealtime(.25f);
        Record("cancel-before-extraction",start && !core.IsPlaying && !core.IsLoading && Opened()==initial);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        bool started=core.PlayDanceByIndex(list.GetIndexByFile(cold.Id));
        long syncMs=watch.ElapsedMilliseconds;
        float end=Time.realtimeSinceStartup+15;
        while(core.IsLoading && Time.realtimeSinceStartup<end) yield return null;
        watch.Stop();
        yield return new WaitForSecondsRealtime(.25f);
        int after=Opened();
        Record("selected-only",started && core.IsPlaying && core.CurrentVmdPlayer && core.PlaybackTime>0 &&
            after>=initial && after<=initial+1 && File.Exists(lib.CurrentVmdPath) && ui.avatarHelper.CurrentAudioSource.isPlaying,
            new{initial,after,syncMs,elapsed=watch.ElapsedMilliseconds,core.LastError});
        core.StopPlay();
        Record("released",!core.IsPlaying && !core.IsLoading && !lib.IsVmdResource && ui.avatarHelper.CurrentAnimator.enabled);
        output=OutputDirectory();
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output,"index.json"),JsonConvert.SerializeObject(results,Formatting.Indented));
        Logger.LogInfo("INDEX_COMPLETE");
    }
}
