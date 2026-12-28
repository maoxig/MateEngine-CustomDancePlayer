using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using Maoxig.RuntimeVmd;
using UnityEngine;
namespace CustomDancePlayer
{
    // LateUpdate runs after Animator evaluation but before host Look-At.
    [DefaultExecutionOrder(-9000)]
    public class DancePlayerCore : MonoBehaviour
    {
        public const float CameraReferenceHeight = 1.65f;
        public const float CameraReferenceEyeHeight = 1.65f;
        public DanceAvatarHelper avatarHelper;
        public DanceResourceManager resourceManager;
        public DancePlayerUIManager uiManager;
        public DancePlaylistManager playlistManager;
        public enum PlayMode { Sequence, Loop, Random }
        private DanceSettingsHandler settings => DanceSettingsHandler.Instance;
        private Coroutine loading;
        private Task<VmdNativePreparedSession> pendingNativeSession;
        private VmdNativePmxPlayer native;
        private IDanceMotion motion;
        private Animator leasedAnimator;
        private RuntimeAnimatorController originalController;
        private UniversalBlendshapes blendshapes;
        private bool originalBlendshapesEnabled;
        private DanceExpressionState originalExpression;
        private DanceSceneState originalScene;
        private AvatarDanceHandler official;
        private Behaviour pmxFace;
        private bool pmxFaceWasEnabled;
        private bool officialWasEnabled;
        private int generation;
        internal int PlaybackRevision { get; private set; }
        private bool endQueued;
        private string authoringPreviewId;
        private float timeAtPause;
        private AvatarAnimatorController hostAnimator;
        private bool hostAnimatorWasEnabled;
        private float originalAnimatorSpeed;
        private bool animatorWasEnabled;
        private void RestoreAnimator()
        {
            if (!leasedAnimator) return;
            leasedAnimator.runtimeAnimatorController = originalController;
            if (AnimatorMotion.SpeedSetter != null)
                AnimatorMotion.SpeedSetter.Invoke(leasedAnimator, new object[] { originalAnimatorSpeed });
            else
                leasedAnimator.enabled = animatorWasEnabled;
            SetDanceFlag(false);
        }
        private bool audioScheduled;
        private float pausedAudioTime;
        public bool Paused { get; private set; }
        public string LastError { get; private set; }
        public string CurrentResourceId { get; private set; }
        public VmdNativePmxPlayer CurrentVmdPlayer => native;
        public bool CanSeek => IsPlaying && loading == null && Duration > 0;
        public bool HasRuntimeCameraPose => native != null && native.HasAppliedCameraPose;
        public bool RuntimeCameraPerspective => native == null || native.LastAppliedCameraPerspective;
        public void SetRuntimeCamera(Camera camera) { if (native != null) native.TargetCamera = camera; }
        public void SetCameraScale(float value)
        {
            value = Mathf.Clamp(value, 0.1f, 10f);
            settings.data.mmdCameraScale = value;
            float effective = GetEffectiveCameraScale();
            if (native != null) native.CameraDistanceScale = effective;
        }
        public bool CapturePreviewCameraReference(string resourceId,float? eye,float? body,float totalScale)
        {
            if(!IsPlaying || CurrentResourceId!=resourceId || !resourceManager.IsVmdResource)return false;
            resourceManager.SetPreviewCameraReference(eye,body,totalScale);
            SetCameraScale(1f);DanceSettingsHandler.OnSettingChanged();return true;
        }
        public bool SetAuthoringPreviewCameraReference(string resourceId,float eye,float packageScale)
        {
            if(!IsPlaying || CurrentResourceId!=resourceId || !resourceManager.IsVmdResource || !IsFinitePositive(eye) || !IsFinitePositive(packageScale))return false;
            authoringPreviewId=resourceId;
            resourceManager.SetPreviewCameraReference(eye,null,packageScale);
            float effective=GetEffectiveCameraScale();
            if(native!=null)native.CameraDistanceScale=effective;
            return true;
        }
        private static bool IsFinitePositive(float value)=>value>0 && !float.IsNaN(value) && !float.IsInfinity(value);
        public float GetCameraReferenceEyeHeight() => resourceManager?.CurrentVmdCameraReferenceEyeHeight ?? (resourceManager?.CurrentVmdCameraReferenceBodyHeight.HasValue==true ? resourceManager.CurrentVmdCameraReferenceBodyHeight.Value*1.6f/1.65f : CameraReferenceEyeHeight);
        public float GetCameraReferenceBodyHeight() => resourceManager?.CurrentVmdCameraReferenceBodyHeight ?? (resourceManager?.CurrentVmdCameraReferenceEyeHeight.HasValue==true ? resourceManager.CurrentVmdCameraReferenceEyeHeight.Value*1.65f/1.6f : CameraReferenceHeight);
        public float GetCameraAuthoringScale() => resourceManager?.CurrentVmdCameraAuthoringScale ?? 1f;
        public float GetAvatarCameraScale()
        {
            float eye=avatarHelper==null?0f:avatarHelper.MeasureAvatarEyeHeight();
            float body=avatarHelper==null?0f:avatarHelper.MeasureAvatarHeight();
            return eye>0f?eye/GetCameraReferenceEyeHeight():body>0f?body/GetCameraReferenceBodyHeight():1f;
        }
        public float GetEffectiveCameraScale()
        {
            bool authoring=authoringPreviewId!=null && authoringPreviewId==CurrentResourceId;
            float adjustment=authoring?1f:Mathf.Clamp(settings.data.mmdCameraScale,.1f,10f);
            return Mathf.Clamp(GetCameraAuthoringScale()*((authoring||settings.data.autoMmdCameraScale)?GetAvatarCameraScale():1f)*adjustment,.01f,100f);
        }
        public void SetVmdFootIk(bool value)
        {
            settings.data.enableVmdFootIk = value;
            bool effective = resourceManager != null && resourceManager.CurrentVmdFootIk.HasValue ? resourceManager.CurrentVmdFootIk.Value : value;
            if (native != null) native.ApplyIk = effective;
        }
        public void SetVmdFacingLock(bool lockFacing)
        {
            settings.data.lockVmdFacingForward = lockFacing;
            if (native != null) native.LockBodyYaw = lockFacing;
        }
        public bool IsPlaying { get => DanceSettingsHandler.Existing != null && DanceSettingsHandler.Existing.data.isPlaying; set { if (DanceSettingsHandler.Existing != null) DanceSettingsHandler.Existing.data.isPlaying=value; } }
        public bool IsLoading => loading != null;
        public float Duration => motion?.Duration ?? 0f;
        public float PlaybackTime => !IsPlaying || IsLoading ? 0f : Paused ? timeAtPause : motion?.Position ?? 0f;
        void Start() { InitPlayer(); }
        public void InitPlayer()
        {
            if (playlistManager == null) playlistManager = GetComponent<DancePlaylistManager>();
            if (playlistManager == null) playlistManager = gameObject.AddComponent<DancePlaylistManager>();
            playlistManager.resourceManager = resourceManager; playlistManager.settingsHandler = settings;
            if (!playlistManager.Initialized) playlistManager.Init();
        }
        public bool PlayDanceByIndex(int index)
        {
            PlaybackRevision++;
            InitPlayer(); string id = playlistManager.GetFileByIndex(index);
            if (id == null) { LastError = DanceLocale.T("library.empty"); return false; }
            if (!avatarHelper.IsAvatarAvailable()) { LastError = DanceLocale.T("error.avatar"); return false; }
            if (!resourceManager.IsAvailable(id)) { LastError = DanceLocale.T("error.missing"); return false; }
            var outgoing = IsPlaying ? DancePoseTransition.Capture(avatarHelper.CurrentAnimator) : null;
            StopPlay();
            // Release the official bundle before opening the same dance in Unity.
            official = FindFirstObjectByType<AvatarDanceHandler>(FindObjectsInactive.Include);
            if (official != null) officialWasEnabled = official.enabled;
            try
            {
                if (official != null) MateDanceCatalog.Acquire(official);
                if (!resourceManager.LoadDanceResource(id))
                {
                    LastError = resourceManager.LastError ?? DanceLocale.T("error.load");
                    RestoreOfficial();
                    return false;
                }
            }
            catch (Exception error)
            {
                RestoreOfficial();
                resourceManager.UnloadCurrentResource();
                LastError = error.Message;
                Debug.LogException(error);
                return false;
            }
            CurrentResourceId = id; settings.data.currentPlayIndex = index; settings.data.lastResourceId = id;
            leasedAnimator = avatarHelper.CurrentAnimator;
            // Save the front view before any loading frame can run a follower.
            if (DanceBootstrap.Root != null)
            {
                foreach (var follower in DanceBootstrap.Root.GetComponentsInChildren<DanceWindowFollower>(true)) if (follower.isEnabled) follower.BeginDanceTransition();
                foreach (var keeper in DanceBootstrap.Root.GetComponentsInChildren<DanceCameraDistKeeper>(true)) if (keeper.enabled) keeper.BeginDanceTransition();
            }
            transition = outgoing;
            IsPlaying = true; Paused = false; LastError = null; endQueued = false;
            int ticket = ++generation;
            var routine = StartCoroutine(StartSequence(ticket));
            // A missing runtime can stop synchronously, before StartCoroutine returns.
            if (ticket != generation || !IsPlaying) return false;
            loading = routine;
            DanceSettingsHandler.OnSettingChanged();
            return true;
        }
        private DancePoseTransition transition;

        private void BeginMotion()
        {
            // The host keeps animating while assets load. Only take the rig and
            // face when we can sample frame zero and start the audio together.
            transition = DancePoseTransition.Capture(leasedAnimator);
            originalScene = DanceSceneState.Capture(leasedAnimator);
            originalController = leasedAnimator.runtimeAnimatorController;
            animatorWasEnabled = leasedAnimator.enabled;
            if (AnimatorMotion.SpeedSetter != null) originalAnimatorSpeed = leasedAnimator.speed;
            hostAnimator=leasedAnimator.GetComponent<AvatarAnimatorController>();
            if(hostAnimator!=null){hostAnimatorWasEnabled=hostAnimator.enabled;hostAnimator.enabled=false;}
            blendshapes = leasedAnimator.GetComponent<UniversalBlendshapes>();
            originalExpression = DanceExpressionState.Capture(avatarHelper.CurrentAvatar, blendshapes);
            if (blendshapes != null)
            {
                originalBlendshapesEnabled = blendshapes.enabled;
                // The dummy bridge writes UniversalBlendshapes inputs. Its LateUpdate
                // must remain enabled to apply those inputs to VRM 0.x / 1.x faces.
                blendshapes.enabled = !resourceManager.IsVmdResource && avatarHelper.TargetSMR == null;
            }
            var pmxType = typeof(AvatarDanceHandler).Assembly.GetType("MateEngine.Mmd.PmxExpressions");
            pmxFace = pmxType == null ? null : leasedAnimator.GetComponent(pmxType) as Behaviour;
            if (pmxFace != null)
            {
                pmxFaceWasEnabled = pmxFace.enabled;
                pmxFace.enabled = false;
            }
            originalExpression.ClearHostFace(leasedAnimator);
            if (!resourceManager.IsVmdResource) { avatarHelper.PrepareBodyForDance(); if (avatarHelper.TargetSMR == null) avatarHelper.SetupDummyForDance(); avatarHelper.ResetMMDCameraHierarchy(); }
            avatarHelper.SetupAnimation(resourceManager.CurrentAnimationClip);
        }

        private IEnumerator WaitForAudio()
        {
            var clip = resourceManager.CurrentAudioClip;
            if (clip)
            {
                if (clip.loadState == AudioDataLoadState.Unloaded)
                {
                    // Some legacy clips decode synchronously. Keep that long frame
                    // out of the animator's first time step.
                    float start = Time.realtimeSinceStartup;
                    clip.LoadAudioData();
                    if (Time.realtimeSinceStartup - start > .025f) yield return null;
                }
                float timeout = Time.realtimeSinceStartup + 2f;
                while (clip && clip.loadState == AudioDataLoadState.Loading && Time.realtimeSinceStartup < timeout)
                    yield return null;
            }
            float delay = Mathf.Clamp(settings.data.animationStartDelay, 0, 1);
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
        }

        private IEnumerator StartSequence(int ticket)
        {
            if (resourceManager.IsVmdResource)
            {
                if (string.IsNullOrEmpty(resourceManager.CurrentVmdPath))
                {
                    yield return resourceManager.PrepareArchive();
                    if (ticket != generation || !IsPlaying) yield break;
                    if (string.IsNullOrEmpty(resourceManager.CurrentVmdPath))
                    {
                        LastError = resourceManager.LastError ?? DanceLocale.T("error.load");
                        StopPlay();
                        yield break;
                    }
                }
                string error = null; var sync = uiManager.CameraSync;
                if (settings.data.enableMMDCamera && sync != null) sync.PrepareSwitch();
                Camera camera = settings.data.enableMMDCamera && sync != null ? sync.RenderCamera : null;
                string pmx = resourceManager.CurrentVmdReferencePmxPath;
                bool useNative = !string.IsNullOrEmpty(pmx) && File.Exists(pmx) && NativeMmdSession.FindDefaultLibraryPath() != null;
                if (useNative)
                {
                    native = leasedAnimator.GetComponent<VmdNativePmxPlayer>() ?? leasedAnimator.gameObject.AddComponent<VmdNativePmxPlayer>();
                    native.CameraOverrideAllowed=AllowRuntimeCamera;
                    native.enabled = true; native.TargetAnimator = leasedAnimator; native.TargetCamera = camera; native.CameraOrigin = avatarHelper.CurrentAvatar.transform;
                    native.NativeLibraryPath = NativeMmdSession.FindDefaultLibraryPath(); native.NativePhysicsMode = VmdNativePhysicsMode.Off;
                    native.UseExternalCameraScale=true;native.ExternalCameraGroundHeight=avatarHelper.MeasureAvatarGroundHeight();
                    native.ReferenceImportScale = resourceManager.CurrentVmdPositionScale ?? 0.08f; native.RespectAnimatorSpeed = false; native.Loop = false;
                    native.ApplyIk = resourceManager.CurrentVmdFootIk ?? settings.data.enableVmdFootIk; native.LockBodyYaw = settings.data.lockVmdFacingForward;
                    native.CameraDistanceScale = GetEffectiveCameraScale();
                    Task<VmdNativePreparedData> prepareTask = null;
                    try { prepareTask = VmdNativePmxPlayer.PrepareCachedAsync(pmx, resourceManager.CurrentVmdPath, resourceManager.CurrentVmdOverlayPaths); }
                    catch (Exception exception) { error = exception.ToString(); }
                    // Decode the sidecar concurrently with PMX/VMD preparation.
                    if (prepareTask != null) yield return resourceManager.LoadVmdAudio();
                    if (ticket != generation || !IsPlaying) yield break;
                    while (prepareTask != null && !prepareTask.IsCompleted)
                    {
                        if (ticket != generation || !IsPlaying) yield break;
                        yield return null;
                    }
                    if (prepareTask != null)
                    {
                        if (prepareTask.IsCanceled) error = "VMD preparation was cancelled.";
                        else if (prepareTask.IsFaulted) error = prepareTask.Exception.GetBaseException().ToString();
                        else
                        {
                            Task<VmdNativePreparedSession> sessionTask = VmdNativePmxPlayer.CreateSessionAsync(
                                prepareTask.Result, native.NativeLibraryPath, native.NativePhysicsMode);
                            pendingNativeSession = sessionTask;
                            try
                            {
                                while (!sessionTask.IsCompleted)
                                {
                                    if (ticket != generation || !IsPlaying) yield break;
                                    yield return null;
                                }
                                if (sessionTask.IsCanceled) error = "Native VMD session preparation was cancelled.";
                                else if (sessionTask.IsFaulted) error = sessionTask.Exception.GetBaseException().ToString();
                                else
                                {
                                    yield return WaitForAudio();
                                    if (ticket != generation || !IsPlaying) yield break;
                                    BeginMotion();
                                    native.TryLoadPrepared(prepareTask.Result, sessionTask.Result, out error);
                                }
                            }
                            finally
                            {
                                DisposePreparedSessionWhenReady(sessionTask);
                                if (ReferenceEquals(pendingNativeSession, sessionTask)) pendingNativeSession = null;
                            }
                        }
                    }
                    if (error != null) { native.Unload(); native.enabled = false; native = null; }
                }
                if (native == null)
                {
                    LastError = useNative ? DanceLocale.T("error.motion") : DanceLocale.T("error.native.missing");
                    Debug.LogError("[CustomDancePlayer] " + CurrentResourceId + ": " + (error ?? LastError));
                    StopPlay(); yield break;
                }
                AnimatorMotion.SetRunning(leasedAnimator, false);
                motion = new VmdMotion(native);
                native.PoseApplied += AfterVmdPose;
            }
            else
            {
                yield return resourceManager.PrepareBundle();
                if (ticket != generation || !IsPlaying) yield break;
                if (!resourceManager.CurrentAnimationClip)
                {
                    LastError = resourceManager.LastError ?? DanceLocale.T("error.load");
                    StopPlay();
                    yield break;
                }
                yield return WaitForAudio();
                if (ticket != generation || !IsPlaying) yield break;
                BeginMotion();
                motion = new AnimatorMotion(leasedAnimator, resourceManager.CurrentAnimationClip);
            }
            var audio = avatarHelper.CurrentAudioSource;
            avatarHelper.UpdateAudioVolume();
            settings.data.audioStartTime = Time.time;
            motion.Start();
            if (audio != null && audio.clip != null)
            {
                float offset = resourceManager.IsVmdResource ? resourceManager.CurrentVmdAudioOffsetSeconds : 0;
                audioScheduled = offset > 0;
                if (!audioScheduled && -offset < audio.clip.length)
                {
                    audio.Play();
                    if (offset < 0) DanceAudioPosition.Seek(audio, -offset);
                }
            }
            loading = null; Debug.Log("[CustomDancePlayer] PLAY " + CurrentResourceId + "; backend=" + (native != null ? "native-pmx" : "unity-animation"));
        }
        private static void DisposePreparedSessionWhenReady(Task<VmdNativePreparedSession> task)
        {
            if (task == null) return;
            if (task.Status == TaskStatus.RanToCompletion) task.Result.Dispose();
            else if (!task.IsCompleted)
                task.ContinueWith(completed => { if (completed.Status == TaskStatus.RanToCompletion) completed.Result.Dispose(); }, TaskScheduler.Default);
        }
        private void LateUpdate()
        {
            motion?.SamplePose(Paused);
            if (transition != null && !transition.Apply()) transition = null;
        }

        void Update()
        {
            if (!IsPlaying || loading != null || Paused) return;
            if (audioScheduled && PlaybackTime >= resourceManager.CurrentVmdAudioOffsetSeconds)
            {
                audioScheduled = false;
                var audio = avatarHelper.CurrentAudioSource;
                float elapsed = PlaybackTime - resourceManager.CurrentVmdAudioOffsetSeconds;
                if (audio != null && audio.clip != null && elapsed < audio.clip.length)
                {
                    audio.Play();
                    DanceAudioPosition.Seek(audio, elapsed);
                }
            }
            if (Duration > 0 && !endQueued && PlaybackTime >= Duration - 0.01f) OnLegacyAnimationCompleted();
        }
        public void OnLegacyAnimationCompleted()
        {
            if (!IsPlaying || Paused || IsLoading || endQueued) return;
            endQueued = true;
            StartCoroutine(Advance(generation));
        }
        private IEnumerator Advance(int ticket)
        {
            yield return null;
            if (ticket != generation || !endQueued) yield break;
            endQueued = false;
            if (IsPlaying && !Paused) PlayNext();
        }
        public void TogglePause()
        {
            if (!IsPlaying || loading != null || motion == null) return;
            var audio = avatarHelper.CurrentAudioSource;
            if (!Paused)
            {
                transition = null;
                timeAtPause = PlaybackTime;
                pausedAudioTime = DanceAudioPosition.Read(audio);
                Paused = true;
                motion.Pause();
                audio?.Pause();
            }
            else
            {
                // The VMD backend restarts at the end. Rewind the paused audio and
                // legacy animator through the same seek, including any music offset.
                if (Duration > 0 && timeAtPause >= Duration) Seek(0f);
                settings.data.audioStartTime = Time.time - timeAtPause;
                Paused = false;
                if (!motion.Resume(timeAtPause)) LastError = DanceLocale.T("error.seek");
                if (audio != null && audio.clip != null && !audioScheduled &&
                    timeAtPause - resourceManager.CurrentVmdAudioOffsetSeconds < audio.clip.length)
                    DanceAudioPosition.Resume(audio, pausedAudioTime);
            }
        }
        public void Seek(float normalized)
        {
            if (!CanSeek || float.IsNaN(normalized) || float.IsInfinity(normalized)) return;
            transition = null;
            float seconds = Mathf.Clamp01(normalized) * Duration;
            endQueued = false;
            if (!motion.Seek(seconds, Paused)) { LastError = DanceLocale.T("error.seek"); return; }
            if (uiManager.CameraSync != null && uiManager.CameraSync.enabled) uiManager.CameraSync.ApplyPose();
            settings.data.audioStartTime = Time.time - seconds; timeAtPause = seconds; var audio = avatarHelper.CurrentAudioSource;
            if (audio != null && audio.clip != null)
            {
                float audioSeconds = seconds - resourceManager.CurrentVmdAudioOffsetSeconds;
                audioScheduled = audioSeconds < 0;
                pausedAudioTime = Mathf.Clamp(audioSeconds, 0, Mathf.Max(0, audio.clip.length - 0.001f));
                audio.Stop();
                if (!audioScheduled && audioSeconds < audio.clip.length) { audio.Play(); DanceAudioPosition.Seek(audio, pausedAudioTime); if (Paused) audio.Pause(); }
            }
        }
        public bool AdjustPreviewAudioOffset(string resourceId, float seconds)
        {
            if (!IsPlaying || CurrentResourceId != resourceId || !resourceManager.IsVmdResource || IsLoading) return false;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || Mathf.Abs(seconds) > 3600f) return false;
            resourceManager.SetPreviewAudioOffset(seconds);
            // Seek re-synchronizes the audio while retaining the current pose,
            // pause state and scheduled positive-offset start.
            if (Duration > 0f) Seek(PlaybackTime / Duration);
            return true;
        }
        public void PlayNext()
        {
            if (playlistManager == null || playlistManager.CurrentPlaylistData.Count == 0) { StopPlay(); return; }
            int index = playlistManager.GetIndexByFile(CurrentResourceId); int next = index + 1;
            if (settings.data.currentPlayMode == PlayMode.Loop) next = Mathf.Max(0, index);
            if (settings.data.currentPlayMode == PlayMode.Random) { next = UnityEngine.Random.Range(0, playlistManager.CurrentPlaylistData.Count); if (playlistManager.CurrentPlaylistData.Count > 1 && next == index) next = (next + 1) % playlistManager.CurrentPlaylistData.Count; }
            if (next >= playlistManager.CurrentPlaylistData.Count) StopPlay();
            else if (!PlayDanceByIndex(next) && IsPlaying && PlaybackTime >= Duration - .01f)
                StopPlay(); // Do not retry a missing next item every frame.
        }
        public void PlayPrev() { if (playlistManager != null) PlayDanceByIndex(Mathf.Max(0, playlistManager.GetIndexByFile(CurrentResourceId) - 1)); }
        public void StopPlay()
        {
            PlaybackRevision++;
            authoringPreviewId=null;
            // Avatar changes and the Stop hotkey can also arrive during official playback.
            if (MateDanceCatalog.IsX4 && !IsPlaying && official == null && leasedAnimator == null) return;
            generation++; StopAllCoroutines(); loading = null; Paused = false; endQueued = false; audioScheduled=false;
            Task<VmdNativePreparedSession> abandonedSession = pendingNativeSession; pendingNativeSession = null; DisposePreparedSessionWhenReady(abandonedSession);
            // The VMD component may already exist while its async load is pending.
            if (native != null) native.PoseApplied -= AfterVmdPose;
            if (motion != null) motion.Dispose();
            else if (native != null) new VmdMotion(native).Dispose();
            motion = null;
            native = null;
            if (avatarHelper != null && avatarHelper.CurrentAudioSource != null) avatarHelper.CurrentAudioSource.Stop();
            transition = null;
            if (originalScene != null) RestoreAnimator();
            if(hostAnimator!=null)hostAnimator.enabled=hostAnimatorWasEnabled;hostAnimator=null;
            if (blendshapes != null) blendshapes.enabled = originalBlendshapesEnabled;
            if (pmxFace != null) pmxFace.enabled = pmxFaceWasEnabled;
            pmxFace = null;
            if (avatarHelper != null) { avatarHelper.ReleaseDanceController(); avatarHelper.RestoreOriginalBody(); avatarHelper.ResetMMDCameraHierarchy(); }
            originalExpression?.Restore(); originalExpression = null;
            originalScene?.Restore(); originalScene = null;
            uiManager.CameraSync?.RestoreFrontView();
            if (DanceBootstrap.Root != null)
            {
                foreach (var keeper in DanceBootstrap.Root.GetComponentsInChildren<DanceCameraDistKeeper>(true)) keeper.RestoreForDanceTransition();
                foreach (var follower in DanceBootstrap.Root.GetComponentsInChildren<DanceWindowFollower>(true)) follower.RestoreForDanceTransition();
            }
            resourceManager?.UnloadCurrentResource(); IsPlaying = false; leasedAnimator = null; blendshapes = null; RestoreOfficial(); DanceSettingsHandler.OnSettingChanged();
        }
        private void RestoreOfficial()
        {
            if (official != null) official.enabled = officialWasEnabled;
            official = null;
        }
        public static void BeforeHostPlay(object player, int index)
        {
            if (DanceBootstrap.Root == null || !MateDanceCatalog.ValidRequest(player, index)) return;
            var core = DanceBootstrap.Root.GetComponentInChildren<DancePlayerCore>(true);
            if (core == null) return;
            core.PlaybackRevision++;
            if (core.IsPlaying && ReferenceEquals(player, core.official)) core.StopPlay();
        }
        private void SetDanceFlag(bool value) { if (leasedAnimator != null) foreach (var p in leasedAnimator.parameters) if (p.name == "isDancing") { leasedAnimator.SetBool("isDancing", value); break; } }
        private void AfterVmdPose()
        {
            // The authored camera is ready. Followers run once in their own late slots.
            if (uiManager.CameraSync != null && uiManager.CameraSync.enabled) uiManager.CameraSync.ApplyPose();
            var follow = settings.hipsFollower;
            if (follow != null && follow.enabled) follow.ApplyAfterVmdPose();
        }
        private bool AllowRuntimeCamera()
        {
            if (!settings.data.enableMMDCamera || uiManager.CameraSync == null ||
                !uiManager.CameraSync.enabled || DanceNativeMenus.IsOpen()) return false;
            // Seeking can run inside a UI event before CameraSync.Update.
            // Capture the host view before the first resumed camera write.
            var sync = uiManager.CameraSync;
            if (sync != null && sync.enabled) sync.PrepareSwitch();
            return true;
        }
        public string GetCurrentPlayFileName() { return CurrentResourceId != null && resourceManager.Descriptors.TryGetValue(CurrentResourceId, out var d) ? d.Title : DanceLocale.T("player.idle"); }
        void OnDestroy() { StopPlay(); }
    }
}
