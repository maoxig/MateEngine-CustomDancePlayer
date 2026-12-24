using System.Collections.Generic;
using System.IO;
using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using Maoxig.RuntimeVmd;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace CustomDancePlayer
{ // Manages loading and unloading of dance resources

    public class DanceResourceManager : MonoBehaviour
    {
        private const string DANCE_FOLDER_NAME = "CustomDances"; private AssetBundle _currentAssetBundle;
        private bool _ownsCurrentAudioClip;
        public string LastError { get; private set; }
        public readonly Dictionary<string, DanceDescriptor> Descriptors = new Dictionary<string, DanceDescriptor>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string LibraryFolder => GetDanceFolderPath();
        private readonly Dictionary<string, VmdDancePackageDescriptor> _packagesByListPath =
            new Dictionary<string, VmdDancePackageDescriptor>(StringComparer.OrdinalIgnoreCase);
        private int refreshGeneration;
        public bool IsRefreshing { get; private set; }
        public bool LastRefreshRanAsync { get; private set; }
        public long LastRefreshMilliseconds { get; private set; }
        public long LastApplyMilliseconds { get; private set; }
        public AudioClip CurrentAudioClip { get; private set; }
        public AnimationClip CurrentAnimationClip { get; private set; }
        public string CurrentVmdPath { get; private set; }
        public string[] CurrentVmdOverlayPaths { get; private set; } = new string[0];
        public string CurrentVmdAudioPath { get; private set; }
        public string CurrentVmdReferencePmxPath { get; private set; }
        public float CurrentVmdAudioOffsetSeconds { get; private set; }
        internal void SetPreviewAudioOffset(float seconds) { CurrentVmdAudioOffsetSeconds = seconds; }
        internal void SetPreviewCameraReference(float? eye,float? body,float scale)
        {
            CurrentVmdCameraReferenceEyeHeight=eye;CurrentVmdCameraReferenceBodyHeight=body;CurrentVmdCameraAuthoringScale=scale;
        }
        public float? CurrentVmdCameraReferenceEyeHeight { get; private set; }
        public float? CurrentVmdCameraReferenceBodyHeight { get; private set; }
        public float? CurrentVmdCameraAuthoringScale { get; private set; }
        public float? CurrentVmdPositionScale { get; private set; }
        public bool? CurrentVmdLoop { get; private set; }
        public bool? CurrentVmdFootIk { get; private set; }
        private VmdDancePackageDescriptor pendingArchive;
        public bool IsVmdResource => pendingArchive != null || !string.IsNullOrEmpty(CurrentVmdPath);

        //public RuntimeAnimatorController CurrentAnimatorCtrl { get; private set; }
        public List<string> DanceFileList { get; private set; } = new List<string>();

        public DanceAvatarHelper avatarHelper;


        // Refreshes dance file list from folder
        public void RefreshDanceFileList()
        {
            ++refreshGeneration;
            IsRefreshing = true;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            LibrarySnapshot snapshot = ScanLibrary(GetDanceFolderPath(),
                Path.Combine(Application.streamingAssetsPath, "Mods"));
            watch.Stop();
            ApplySnapshot(snapshot);
            LastRefreshRanAsync = false;
            LastRefreshMilliseconds = watch.ElapsedMilliseconds;
            IsRefreshing = false;
            LogWarnings(snapshot);
        }

        public IEnumerator RefreshDanceFileListAsync() => RefreshDanceFileListAsync(null);

        internal IEnumerator RefreshDanceFileListAsync(Action showFirstBatch)
        {
            int ticket = ++refreshGeneration;
            IsRefreshing = true;
            string danceRoot = GetDanceFolderPath();
            string officialRoot = Path.Combine(Application.streamingAssetsPath, "Mods");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            // Manual refresh keeps the previous list usable until its replacement is ready.
            var first = showFirstBatch != null && DanceFileList.Count == 0
                ? new TaskCompletionSource<LibrarySnapshot>() : null;
            Action<LibrarySnapshot> publish = null;
            if (first != null) publish = batch => first.TrySetResult(batch);
            Task<LibrarySnapshot> task = Task.Run(() => ScanLibrary(danceRoot, officialRoot, publish));
            bool shown = false;
            while (!task.IsCompleted)
            {
                if (ticket != refreshGeneration) yield break;
                if (!shown && first != null && first.Task.IsCompleted)
                {
                    shown = true;
                    try
                    {
                        ApplySnapshot(first.Task.Result, false);
                        showFirstBatch();
                        Debug.Log("[CustomDancePlayer] First library batch in " + watch.ElapsedMilliseconds +
                            " ms; dances=" + DanceFileList.Count + ".");
                    }
                    catch (Exception error) { Debug.LogWarning("[CustomDancePlayer] Initial library view: " + error); }
                }
                yield return null;
            }
            watch.Stop();
            if (ticket != refreshGeneration) yield break;
            try
            {
                if (task.IsCanceled) yield break;
                if (task.IsFaulted) throw task.Exception.GetBaseException();
                var applyWatch = System.Diagnostics.Stopwatch.StartNew();
                ApplySnapshot(task.Result);
                applyWatch.Stop();
                LastRefreshRanAsync = true;
                LastRefreshMilliseconds = watch.ElapsedMilliseconds;
                LastApplyMilliseconds = applyWatch.ElapsedMilliseconds;
                LogWarnings(task.Result);
                Debug.Log("[CustomDancePlayer] Library scan completed off the Unity main thread in " +
                    LastRefreshMilliseconds + " ms; main-thread apply " + LastApplyMilliseconds +
                    " ms; dances=" + DanceFileList.Count + ".");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[CustomDancePlayer] Library scan: " + exception);
            }
            finally
            {
                if (ticket == refreshGeneration) IsRefreshing = false;
            }
        }

        private sealed class LibrarySnapshot
        {
            public readonly Dictionary<string, DanceDescriptor> Descriptors = new Dictionary<string, DanceDescriptor>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, string> Paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, VmdDancePackageDescriptor> Packages = new Dictionary<string, VmdDancePackageDescriptor>(StringComparer.OrdinalIgnoreCase);
            public readonly List<string> Warnings = new List<string>();
        }

        private static LibrarySnapshot ScanLibrary(string danceRoot, string officialRoot, Action<LibrarySnapshot> publish = null)
        {
            var snapshot = new LibrarySnapshot();
            foreach (var pair in new[] {
                new KeyValuePair<string,string>(danceRoot, ""),
                new KeyValuePair<string,string>(officialRoot, "@official/") })
            {
                try
                {
                    Directory.CreateDirectory(pair.Key);
                    ScanRoot(snapshot, pair.Key, pair.Value, publish);
                }
                catch (Exception exception) { snapshot.Warnings.Add("Scan '" + pair.Key + "': " + exception.Message); }
            }
            return snapshot;
        }

        private void ApplySnapshot(LibrarySnapshot snapshot, bool mergeHost = true)
        {
            DanceFileList.Clear(); _packagesByListPath.Clear(); _paths.Clear(); Descriptors.Clear();
            foreach (var pair in snapshot.Descriptors) Descriptors[pair.Key] = pair.Value;
            foreach (var pair in snapshot.Paths) _paths[pair.Key] = pair.Value;
            foreach (var pair in snapshot.Packages) _packagesByListPath[pair.Key] = pair.Value;
            try { if (mergeHost) MateDanceCatalog.Merge(Descriptors, _paths); }
            catch (Exception error) { Debug.LogWarning("[CustomDancePlayer] MateEngine VMD catalog: " + error.Message); }
            DanceFileList.AddRange(Descriptors.Keys.OrderBy(path => path, StringComparer.OrdinalIgnoreCase));
        }

        private static void LogWarnings(LibrarySnapshot snapshot)
        {
            foreach (string warning in snapshot.Warnings) Debug.LogWarning("[CustomDancePlayer] " + warning);
        }

        private static void Register(LibrarySnapshot snapshot, string id, string path, string format, string title = null, string author = null)
        {
            id = id.Replace('\\', '/');
            snapshot.Paths[id] = path;
            snapshot.Descriptors[id] = new DanceDescriptor { Id = id, Path = path, Format = format,
                Title = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(path) : title, Author = author ?? "" };
        }

        private static void ScanRoot(LibrarySnapshot snapshot, string root, string prefix, Action<LibrarySnapshot> publish)
        {
            var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            foreach (var file in files.Where(f => f.EndsWith(".unity3d", StringComparison.OrdinalIgnoreCase)))
                Register(snapshot, prefix + MakeRelativePath(root, file), file, "unity3d");
            // Never share a dictionary being populated on the worker with the UI.
            void PublishOnce()
            {
                if (publish == null || snapshot.Descriptors.Count == 0) return;
                var batch = new LibrarySnapshot();
                foreach (var row in snapshot.Descriptors) batch.Descriptors.Add(row.Key, row.Value);
                foreach (var row in snapshot.Paths) batch.Paths.Add(row.Key, row.Value);
                foreach (var row in snapshot.Packages) batch.Packages.Add(row.Key, row.Value);
                publish(batch);
                publish = null;
            }
            PublishOnce();
            var folders = new List<string>();
            foreach (string file in files)
            {
                VmdDancePackageDescriptor package;
                if (VmdDancePackage.IsPackageManifest(file))
                {
                    if (!VmdDancePackage.TryOpenDirectory(Path.GetDirectoryName(file), out package, out var error))
                    {
                        snapshot.Warnings.Add(file + ": " + error);
                        continue;
                    }
                    folders.Add(Path.GetFullPath(package.PackageRoot).TrimEnd('\\','/') + Path.DirectorySeparatorChar);
                }
                else if (file.EndsWith(VmdDancePackage.ArchiveExtension, StringComparison.OrdinalIgnoreCase))
                {
                    try { package = VmdDancePackage.ReadArchiveIndex(file); }
                    catch (Exception e) { snapshot.Warnings.Add(file + ": " + e.Message); continue; }
                }
                else continue;

                string id = prefix + MakeRelativePath(root, package.SourcePath).TrimEnd('\\','/');
                // A folder and an exported archive may share the same base name.
                if (!package.IsArchive)
                    id += File.Exists(package.SourcePath + VmdDancePackage.ArchiveExtension)
                        ? "/dance.json" : VmdDancePackage.ArchiveExtension;
                id = id.Replace('\\','/');
                Register(snapshot, id, package.SourcePath, "vmdance", package.Title, package.Author);
                snapshot.Packages[id] = package;
                if (publish != null && snapshot.Packages.Count >= 16) PublishOnce();
            }
            var packageRoots = folders.ToArray();
            var vmds = files.Where(p => p.EndsWith(".vmd", StringComparison.OrdinalIgnoreCase)).ToArray();
            var overlays = new HashSet<string>(VmdLayerFiles.FindExplicitManifestOverlays(vmds, message => snapshot.Warnings.Add(message)), StringComparer.OrdinalIgnoreCase);
            foreach (var file in vmds)
                if (!IsInsideAnyRoot(file, packageRoots) && !VmdLayerFiles.IsOverlaySidecar(file) && !overlays.Contains(Path.GetFullPath(file)))
                    Register(snapshot, prefix + MakeRelativePath(root, file), file, "vmd");
            foreach (var file in files.Where(p => p.EndsWith(".me", StringComparison.OrdinalIgnoreCase)))
            {
                try {
                    var meta = OfficialDancePackage.ReadMetadata(file);
                    if (meta != null) Register(snapshot, prefix + MakeRelativePath(root, file), file, "me", (string)meta["songName"], (string)meta["songAuthor"] ?? (string)meta["mmdAuthor"]);
                } catch (Exception e) { snapshot.Warnings.Add(Path.GetFileName(file) + ": " + e.Message); }
            }
        }

        // Recheck the actual selection before releasing either player's current dance.
        // A package cache can outlive the original archive.
        internal bool IsAvailable(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (!_packagesByListPath.TryGetValue(id, out var package))
                return _paths.TryGetValue(id, out var path) && File.Exists(path);
            if (package.IsIndexOnly) return package.SourceIsCurrent();
            return package.SourceIsCurrent() &&
                (string.IsNullOrEmpty(package.AudioPath) || File.Exists(package.AudioPath)) &&
                (string.IsNullOrEmpty(package.ReferencePmxPath) || File.Exists(package.ReferencePmxPath)) &&
                File.Exists(package.ManifestPath) && File.Exists(package.PrimaryVmdPath) &&
                (package.OverlayVmdPaths == null || package.OverlayVmdPaths.All(File.Exists));
        }

        // Loads dance resource by file name
        public bool LoadDanceResource(string fileName)
        {
            LastError = null;
            VmdDancePackageDescriptor package = null;
            bool isPackage = !string.IsNullOrEmpty(fileName) && _packagesByListPath.TryGetValue(fileName, out package);
            bool isMe = fileName != null && fileName.EndsWith(".me", StringComparison.OrdinalIgnoreCase);
            bool isBundle = isMe || (fileName != null && fileName.EndsWith(".unity3d", StringComparison.OrdinalIgnoreCase));
            bool isVmd = fileName != null && fileName.EndsWith(".vmd", StringComparison.OrdinalIgnoreCase);
            if (!avatarHelper.IsAvatarAvailable() || string.IsNullOrEmpty(fileName) || (!isBundle && !isVmd && !isPackage))
            {
                return false;
            }

            UnloadCurrentResource();
            if (isPackage)
            {
                if (!package.IsIndexOnly) return ApplyPackage(package);
                pendingArchive = package;
                return true;
            }

            string fullPath;
            if (!_paths.TryGetValue(fileName.Replace('\\','/'), out fullPath)) fullPath = Path.Combine(GetDanceFolderPath(), fileName);

            if (!File.Exists(fullPath))
            {
                return false;
            }

            if (isVmd)
            {
                CurrentVmdPath = Path.GetFullPath(fullPath);
                CurrentVmdOverlayPaths = VmdLayerFiles.ResolveOverlays(CurrentVmdPath,
                    message => Debug.LogWarning("[CustomDancePlayer] " + message));
                CurrentVmdAudioPath = FindSidecarAudio(CurrentVmdPath);
                if (Descriptors.TryGetValue(fileName, out var song))
                {
                    if (CurrentVmdAudioPath == null && File.Exists(song.MateAudio)) CurrentVmdAudioPath = song.MateAudio;
                    if (song.MateOverlays != null && !VmdLayerFiles.TryGetManifestPath(CurrentVmdPath, out _))
                        CurrentVmdOverlayPaths = CurrentVmdOverlayPaths.Concat(song.MateOverlays.Where(File.Exists))
                            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                }
                CurrentVmdReferencePmxPath = FindSidecarPmx(CurrentVmdPath);
                Debug.Log("[CustomDancePlayer] Selected runtime VMD: " + CurrentVmdPath);
                return true;
            }

            pendingBundle = fullPath;
            return true;
        }

        private string pendingBundle;
        private int bundleGeneration;
        private bool bundleBusy;
        private static readonly object ExtractionLock = new object();

        internal IEnumerator PrepareBundle()
        {
            int ticket = bundleGeneration;
            // A superseded Unity request must finish and release its handle before
            // the next request can load a bundle with the same internal name.
            yield return null;
            while (bundleBusy && ticket == bundleGeneration) yield return null;
            if (ticket != bundleGeneration || pendingBundle == null) yield break;
            bundleBusy = true;
            StartCoroutine(ReadBundle(ticket, pendingBundle));
            while (bundleBusy && ticket == bundleGeneration) yield return null;
        }

        // This coroutine belongs to the resource manager, separately from the
        // playback coroutine. Cancellation always drains the active Unity request.
        private IEnumerator ReadBundle(int ticket, string path)
        {
            AssetBundle bundle = null;
            try
            {
                JObject meta = null;
                if (path.EndsWith(".me", StringComparison.OrdinalIgnoreCase))
                {
                    string cache = Path.Combine(Application.temporaryCachePath, "CustomDancePlayerME");
                    string archive = path;
                    var extract = Task.Run(() =>
                    {
                        lock (ExtractionLock)
                        {
                            var info = OfficialDancePackage.ReadMetadata(archive);
                            if (info == null) throw new InvalidDataException("This .me is not a dance package.");
                            string folder = OfficialDancePackage.Extract(archive, cache);
                            var files = Directory.GetFiles(folder, "*.bundle", SearchOption.AllDirectories);
                            if (files.Length != 1) throw new InvalidDataException("Expected one dance bundle.");
                            return (info, file: files[0]);
                        }
                    });
                    while (!extract.IsCompleted) yield return null;
                    if (ticket != bundleGeneration) yield break;
                    if (extract.IsFaulted || extract.IsCanceled)
                    {
                        LastError = extract.Exception?.GetBaseException().Message ?? "Loading cancelled.";
                        yield break;
                    }
                    meta = extract.Result.info;
                    path = extract.Result.file;
                }
                var open = AssetBundle.LoadFromFileAsync(path);
                yield return open;
                bundle = open.assetBundle;
                if (ticket != bundleGeneration || !bundle) yield break;
                var clips = bundle.LoadAllAssetsAsync(typeof(AnimationClip));
                var songs = bundle.LoadAllAssetsAsync(typeof(AudioClip));
                yield return clips;
                yield return songs;
                if (ticket != bundleGeneration) yield break;
                var animations = clips.allAssets.OfType<AnimationClip>().ToArray();
                var dance = animations.FirstOrDefault(c => c.name != "CUSTOM_DANCE" && c.name != "DANCE_END") ?? animations.FirstOrDefault();
                var song = songs.allAssets.OfType<AudioClip>().FirstOrDefault();
                if (meta != null)
                {
                    var objects = bundle.LoadAllAssetsAsync(typeof(GameObject));
                    var controllers = bundle.LoadAllAssetsAsync(typeof(RuntimeAnimatorController));
                    yield return objects;
                    yield return controllers;
                    if (ticket != bundleGeneration) yield break;
                    var type = typeof(DanceResourceManager).Assembly.GetType("MEDanceModCreator") ??
                        typeof(AvatarDanceHandler).Assembly.GetType("MEDanceModCreator");
                    if (type != null)
                    {
                        foreach (var prefab in objects.allAssets.OfType<GameObject>())
                        {
                            var creator = prefab.GetComponent(type);
                            if (!creator) continue;
                            dance = type.GetField("danceClip")?.GetValue(creator) as AnimationClip ?? dance;
                            song = type.GetField("song")?.GetValue(creator) as AudioClip ?? song;
                        }
                    }
                    string placeholder = (string)meta["placeholderClipName"] ?? "CUSTOM_DANCE";
                    foreach (var overrides in controllers.allAssets.OfType<AnimatorOverrideController>())
                    {
                        try { dance = overrides[placeholder] ?? dance; } catch (ArgumentException) { }
                    }
                }
                if (!dance) { LastError = "No dance animation was found."; yield break; }
                _currentAssetBundle = bundle;
                bundle = null;
                CurrentAnimationClip = dance;
                CurrentAudioClip = song;
                if (avatarHelper.CurrentAudioSource)
                {
                    avatarHelper.CurrentAudioSource.clip = song;
                    avatarHelper.CurrentAudioSource.loop = false;
                }
            }
            finally
            {
                if (bundle) bundle.Unload(true);
                bundleBusy = false;
                if (ticket == bundleGeneration) pendingBundle = null;
            }
        }

        // Only the selected archive is materialized. StopPlay cancels the
        // owning coroutine. A worker can finish caching but never mutates Unity.
        internal IEnumerator PrepareArchive()
        {
            var index = pendingArchive;
            if (index == null) yield break;
            // Coalesce changes made in the same frame before starting disk I/O.
            yield return null;
            if (pendingArchive != index) yield break;
            var cache = Path.Combine(Application.temporaryCachePath, "RuntimeVmdPackages");
            var task = Task.Run(() =>
            {
                if (!index.SourceIsCurrent()) return (package: (VmdDancePackageDescriptor)null, error: "Archive changed");
                VmdDancePackage.TryOpenArchive(index.SourcePath, cache, out var package, out var error);
                return (package, error);
            });
            while (!task.IsCompleted) yield return null;
            if (pendingArchive != index) yield break;
            pendingArchive = null;
            if (task.IsFaulted || task.IsCanceled || task.Result.package == null || !index.SourceIsCurrent() ||
                !ApplyPackage(task.Result.package))
            {
                LastError = DanceLocale.T("error.motion");
                var message = task.IsFaulted ? task.Exception.GetBaseException().Message :
                    task.IsCanceled ? "Cancelled" : task.Result.error ?? "Archive changed";
                Debug.LogWarning("[CustomDancePlayer] " + index.SourcePath + ": " + message);
            }
        }

        private bool ApplyPackage(VmdDancePackageDescriptor package)
        {
            if (package == null || !File.Exists(package.PrimaryVmdPath)) return false;
            CurrentVmdPath = package.PrimaryVmdPath;
            CurrentVmdOverlayPaths = package.OverlayVmdPaths ?? new string[0];
            CurrentVmdAudioPath = package.AudioPath;
            CurrentVmdReferencePmxPath = !string.IsNullOrEmpty(package.ReferencePmxPath) && File.Exists(package.ReferencePmxPath)
                ? package.ReferencePmxPath
                : FindSidecarPmx(CurrentVmdPath);
            CurrentVmdAudioOffsetSeconds = package.AudioOffsetSeconds;
            CurrentVmdCameraReferenceEyeHeight = package.CameraReferenceEyeHeight;
            CurrentVmdCameraReferenceBodyHeight = package.CameraReferenceBodyHeight;
            CurrentVmdCameraAuthoringScale = package.CameraAuthoringScale;
            CurrentVmdPositionScale = package.PositionScale;
            CurrentVmdLoop = package.Loop;
            CurrentVmdFootIk = package.FootIk;
            Debug.Log("[CustomDancePlayer] Selected VMD dance package: " + package.SourcePath +
                "; motion=" + CurrentVmdPath + "; layers=" + (1 + CurrentVmdOverlayPaths.Length));
            return true;
        }

        // Loads an optional same-name .ogg/.wav/.mp3 next to a VMD file.
        private UnityWebRequest pendingAudio;
        private DanceVorbisJob vorbis;
        public IEnumerator LoadVmdAudio()
        {
            if (!IsVmdResource) yield break;
            string audioPath = CurrentVmdAudioPath;
            AudioType audioType = AudioType.UNKNOWN;
            if (string.IsNullOrEmpty(audioPath)) yield break;
            string extension = Path.GetExtension(audioPath);
            if (extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase)) audioType = AudioType.OGGVORBIS;
            else if (extension.Equals(".wav", StringComparison.OrdinalIgnoreCase)) audioType = AudioType.WAV;
            else if (extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase)) audioType = AudioType.MPEG;

            if (audioType == AudioType.OGGVORBIS)
            {
                var job = vorbis = new DanceVorbisJob(audioPath, Application.temporaryCachePath);
                while (!job.Ready.IsCompleted) yield return null;
                if (job != vorbis) yield break;
                if (job.Ready.Result) yield return ReadAudio(job.PathToWave, AudioType.WAV);
                if (job != vorbis) yield break;
                job.Dispose();
                vorbis = null;
            }
            if (!CurrentAudioClip) yield return ReadAudio(audioPath, audioType);

            if (avatarHelper.CurrentAudioSource != null)
            {
                avatarHelper.CurrentAudioSource.clip = CurrentAudioClip;
                avatarHelper.CurrentAudioSource.loop = false;
            }
        }

        private IEnumerator ReadAudio(string path, AudioType type)
        {
            using (var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, type))
            {
                pendingAudio = request;
                yield return request.SendWebRequest();
                if (pendingAudio != request) yield break;
                pendingAudio = null;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[CustomDancePlayer] Audio: " + request.error);
                    yield break;
                }
                try
                {
                    CurrentAudioClip = DownloadHandlerAudioClip.GetContent(request);
                    _ownsCurrentAudioClip = CurrentAudioClip != null;
                }
                catch (Exception e) { Debug.LogWarning("[CustomDancePlayer] Audio: " + e.Message); }
            }
        }

        // Unloads current resources
        public void UnloadCurrentResource()
        {
            bundleGeneration++;
            pendingBundle = null;
            if (pendingAudio != null)
            {
                pendingAudio.Dispose();
                pendingAudio = null;
            }
            vorbis?.Dispose();
            vorbis = null;
            if (avatarHelper.IsAvatarAvailable() && avatarHelper.CurrentAudioSource != null)
            {
                avatarHelper.CurrentAudioSource.Stop();
                avatarHelper.CurrentAudioSource.clip = null;
            }

            if (_currentAssetBundle != null)
            {
                _currentAssetBundle.Unload(true);
                _currentAssetBundle = null;
            }

            if (_ownsCurrentAudioClip && CurrentAudioClip != null)
            {
                Destroy(CurrentAudioClip);
            }

            CurrentAnimationClip = null;
            CurrentAudioClip = null;
            pendingArchive = null;
            CurrentVmdPath = null;
            CurrentVmdOverlayPaths = new string[0];
            CurrentVmdAudioPath = null;
            CurrentVmdReferencePmxPath = null;
            CurrentVmdAudioOffsetSeconds = 0f;
            CurrentVmdCameraReferenceEyeHeight = null;
            CurrentVmdCameraReferenceBodyHeight = null;
            CurrentVmdCameraAuthoringScale = null;
            CurrentVmdPositionScale = null;
            CurrentVmdLoop = null;
            CurrentVmdFootIk = null;
            _ownsCurrentAudioClip = false;
        }

        private static string FindSidecarAudio(string vmdPath)
        {
            string basePath = Path.Combine(Path.GetDirectoryName(vmdPath) ?? string.Empty, Path.GetFileNameWithoutExtension(vmdPath));
            foreach (string extension in new[] { ".ogg", ".wav", ".mp3" })
            {
                string candidate = FindExistingPathIgnoringFileNameCase(basePath + extension);
                if (candidate != null) return candidate;
            }
            return null;
        }

        private string FindSidecarPmx(string vmdPath)
        {
            string directory = Path.GetDirectoryName(vmdPath) ?? string.Empty;
            foreach (string candidate in new[]
            {
                Path.ChangeExtension(vmdPath, ".pmx"),
                Path.Combine(directory, "_model.pmx"),
                Path.Combine(directory, "reference.pmx"),
                Path.Combine(GetDanceFolderPath(), "_model.pmx"),
                Path.Combine(GetDanceFolderPath(), "reference.pmx"),
                Path.Combine(Application.streamingAssetsPath, "_model.pmx")
                ,Path.Combine(Path.GetDirectoryName(typeof(DanceResourceManager).Assembly.Location),"Native","_model.pmx")
            })
            {
                string existing = FindExistingPathIgnoringFileNameCase(candidate);
                if (existing != null) return existing;
            }
            return null;
        }

        private static string FindExistingPathIgnoringFileNameCase(string candidate)
        {
            string fullCandidate = Path.GetFullPath(candidate);
            if (File.Exists(fullCandidate)) return fullCandidate;
            string directory = Path.GetDirectoryName(fullCandidate);
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return null;
            string expectedName = Path.GetFileName(fullCandidate);
            string[] siblings = Directory.GetFiles(directory, "*", SearchOption.TopDirectoryOnly);
            for (int index = 0; index < siblings.Length; index++)
                if (string.Equals(Path.GetFileName(siblings[index]), expectedName, StringComparison.OrdinalIgnoreCase))
                    return Path.GetFullPath(siblings[index]);
            return null;
        }

        private static bool IsInsideAnyRoot(string path, string[] roots)
        {
            string fullPath = Path.GetFullPath(path);
            for (int index = 0; index < roots.Length; index++)
                if (fullPath.StartsWith(roots[index], StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string GetSelectionKey(string relativePath)
        {
            return Path.Combine(Path.GetDirectoryName(relativePath) ?? string.Empty,
                Path.GetFileNameWithoutExtension(relativePath));
        }

        private static string MakeRelativePath(string root, string path)
        {
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) return fullPath.Substring(fullRoot.Length);
            return fullPath;
        }

        // Gets dance folder path
        private string GetDanceFolderPath()
        {
            return Path.Combine(Application.streamingAssetsPath, DANCE_FOLDER_NAME);
        }

        // Checks if resources are loaded
        public bool IsResourceLoaded()
        {
            return IsVmdResource || CurrentAnimationClip != null;
        }
    }
}
