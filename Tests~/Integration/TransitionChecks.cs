using System;
using System.Collections;
using System.IO;
using System.Linq;
using CustomDancePlayer;
using Newtonsoft.Json;
using UnityEngine;

public partial class DanceAudit
{
    private IEnumerator TransitionChecks()
    {
        if (!Environment.GetCommandLineArgs().Contains("--cdp-isolated-output") ||
            !Path.GetFileName(Application.persistentDataPath).StartsWith("MEAudit",StringComparison.Ordinal))
            throw new InvalidOperationException("Use an isolated copy.");
        while (DanceBootstrap.Root == null) yield return null;
        ui = DanceBootstrap.Root.GetComponentInChildren<DancePlayerUIManager>(true);
        yield return new WaitForSecondsRealtime(3);
        yield return WaitForLibrary();
        ui.SetCameraEnabled(false);
        var core = ui.playerCore;
        core.InitPlayer();
        var lib = ui.resourceManager;
        var list = core.playlistManager;
        list.Search = list.Format = "";
        list.SetPlaylistType(DancePlaylistManager.PlaylistType.All);
        var settings = DanceSettingsHandler.Instance.data;
        settings.animationStartDelay = 0;
        string model = Environment.GetEnvironmentVariable("CDP_TRANSITION_MODEL");
        bool compare = !string.IsNullOrEmpty(model);
        if (compare)
        {
            var loader=UnityEngine.Object.FindFirstObjectByType<VRMLoader>(FindObjectsInactive.Include);
            var previous=ui.avatarHelper.CurrentAvatar;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            loader.LoadVRM(model);
            long call=timer.ElapsedMilliseconds;
            while ((!ui.avatarHelper.CurrentAvatar || previous==ui.avatarHelper.CurrentAvatar) && timer.ElapsedMilliseconds<9000) yield return null;
            long loaded=timer.ElapsedMilliseconds;
            yield return new WaitForSecondsRealtime(.8f);
            var source=typeof(VRMLoader).GetProperty("CurrentModelSource",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static)?.GetValue(loader);
            var renderers=ui.avatarHelper.CurrentAvatar.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int shapes=renderers.Sum(r=>r.sharedMesh?r.sharedMesh.blendShapeCount:0);
            Record("transition-model",previous!=ui.avatarHelper.CurrentAvatar && (string)source==model,
                new{source,model,call,loaded,meshes=renderers.Length,shapes,body=ui.avatarHelper.TargetSMR?.sharedMesh?.blendShapeCount});
        }
        var actor = ui.avatarHelper.CurrentAnimator;
        if (compare)
        {
            var meshes=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r.sharedMesh && r.sharedMesh.blendShapeCount>0).ToArray();
            var names=meshes.SelectMany(r=>Enumerable.Range(0,r.sharedMesh.blendShapeCount).Select(r.sharedMesh.GetBlendShapeName))
                .Concat(new[]{"あ","お","まばたき","ウィンク","笑い","にこり","はぅ","怒り","困る","びっくり","AA","E","blink_l","blink_r","unknown"}).Distinct().ToArray();
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var map=Maoxig.RuntimeVmd.VmdExpressionBindings.Create(actor,names);
            double matchMs=clock.Elapsed.TotalMilliseconds;
            using(var stream=new MemoryStream())
            using(var writer=new BinaryWriter(stream))
            using(var sha=System.Security.Cryptography.SHA256.Create())
            {
                foreach(var name in names)
                {
                    map.Apply(channel=>channel==name ? .75f : 0f);
                    foreach(var r in meshes)
                        for(int j=0;j<r.sharedMesh.blendShapeCount;++j) writer.Write(r.GetBlendShapeWeight(j));
                }
                writer.Flush();
                string digest=BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-","");
                Record("expression-routing",map.Count>0,new{digest,channels=names.Length,targets=map.Count,matchMs});
            }
            map.Restore();
            yield return new WaitForSecondsRealtime(.5f);
        }
        var joints = new[]{HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg}.Select(actor.GetBoneTransform).ToArray();
        var pose = new Quaternion[joints.Length];
        float Sample()
        {
            float peak=0;
            for(int i=0;i<pose.Length;i++)
            {
                var q=joints[i].localRotation;
                var p=pose[i];
                var dot=Math.Abs((double)p.x*q.x+(double)p.y*q.y+(double)p.z*q.z+(double)p.w*q.w);
                double p2=(double)p.x*p.x+(double)p.y*p.y+(double)p.z*p.z+(double)p.w*p.w;
                double q2=(double)q.x*q.x+(double)q.y*q.y+(double)q.z*q.z+(double)q.w*q.w;
                if(p2*q2>0) peak=Mathf.Max(peak,(float)(Math.Acos(Math.Min(dot/Math.Sqrt(p2*q2),1))*360/Math.PI));
                pose[i]=q;
            }
            return peak;
        }
        var legacy=lib.Descriptors.Values.First(d=>Path.GetFileName(d.Path)=="2 Phut Hon.unity3d").Id;
        var me=lib.Descriptors.Values.First(d=>d.Format=="me" && d.Title.Contains("fixture")).Id;
        var tests=new[]{"02-angelite.vmdance","03-catch-the-wave.vmdance",legacy,me,"02-angelite.vmdance"};
        if(compare)
        {
            string upper="Xenophn Duets/Upper Tune (Dance Pair)-Dancer 1.vmdance";
            string cure="安卓喵-堡垒之夜/No Cure.unity3d";
            var bundle=Environment.GetEnvironmentVariable("CDP_TRANSITION_BUNDLE") ?? "鸢忆/Camera gentlemen.unity3d";
            tests=new[]{upper,cure,bundle,upper,"03-catch-the-wave.vmdance",legacy,cure,upper};
        }
        var endOfFrame=new WaitForEndOfFrame();
        for(int i=0;i<tests.Length;++i)
        {
            yield return endOfFrame;
            Sample();
            var sw=System.Diagnostics.Stopwatch.StartNew();
            bool ok=core.PlayDanceByIndex(list.GetIndexByFile(tests[i]));
            long click=sw.ElapsedMilliseconds, last=0, worst=0, ready=-1,still=0,freeze=0;
            int frames=0;
            float jump=0;
            while(sw.ElapsedMilliseconds<13000)
            {
                yield return endOfFrame;
                long now=sw.ElapsedMilliseconds;
                if(!core.IsLoading && ready<0)ready=now;
                float delta=Sample();
                if (delta>20 || now-last>80) Logger.LogInfo($"Transition frame {i} at {now} span {now-last} delta {delta} loading={core.IsLoading}");
                jump=Mathf.Max(jump,delta);
                worst=Math.Max(worst,now-last);
                still=delta<.05f?still+now-last:0;
                freeze=Math.Max(freeze,still);
                last=now;
                frames++;
                if(ready>=0 && now-ready>320)break;
            }
            Record("transition-"+i,jump<40 && ok && core.IsPlaying && !core.IsLoading && core.PlaybackTime>0 && ui.avatarHelper.CurrentAudioSource.isPlaying,
                new{song=tests[i],click,ready,frames,worst,freeze,jump,load=core.CurrentVmdPlayer?.LastLoadTiming,core.LastError});
            core.Seek(.33f);
            yield return new WaitForSecondsRealtime(.4f);
        }
        core.StopPlay();
        yield return null;
        Record("released-after-switches",actor.enabled && !core.IsPlaying && !ui.avatarHelper.CurrentAudioSource.isPlaying);
        if(compare)
        {
            output=OutputDirectory();
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,"transition.json"),JsonConvert.SerializeObject(results,Formatting.Indented));
            Logger.LogInfo("TRANSITION_COMPLETE");
            yield break;
        }
        for (int attempt=0; attempt<3; attempt++)
        {
            core.PlayDanceByIndex(list.GetIndexByFile(legacy));
            for (int f=0; f<attempt+2; f++) yield return null;
            core.StopPlay();
        }
        core.PlayDanceByIndex(list.GetIndexByFile(legacy));
        yield return new WaitForSecondsRealtime(.8f);
        Record("bundle-drained-after-cancel",core.IsPlaying && !core.IsLoading && !core.CurrentVmdPlayer && ui.avatarHelper.CurrentAudioSource.isPlaying);
        core.StopPlay();
        core.PlayDanceByIndex(list.GetIndexByFile(tests[1]));
        yield return new WaitForSecondsRealtime(.09f);
        core.StopPlay();
        yield return new WaitForSecondsRealtime(.8f);
        Record("audio-cancelled",!core.IsPlaying && !core.IsLoading && !ui.avatarHelper.CurrentAudioSource.clip &&
            Directory.GetFiles(Application.temporaryCachePath,"cdp-*.wav").Length==0);
        output=OutputDirectory();
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output,"transition.json"),JsonConvert.SerializeObject(results,Formatting.Indented));
        Logger.LogInfo("TRANSITION_COMPLETE");
    }
}
