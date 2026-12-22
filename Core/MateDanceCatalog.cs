using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace CustomDancePlayer
{
    // X4 already resolves enabled mods, Workshop identities, stems and facial layers.
    // Read its in-memory catalog on the main thread, never rescan the user's Mods tree.
    internal static class MateDanceCatalog
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly Type Host = typeof(AvatarDanceHandler);
        private static readonly Type Song = Host.Assembly.GetType("MateEngine.Mmd.VmdSong");
        private static readonly FieldInfo Entries = Host.GetField("entries", Fields);
        private static readonly FieldInfo Transition = Host.GetField("holdDuringTransition", Fields);
        private static readonly FieldInfo Guard = Host.GetField("guardActive", Fields);
        internal static bool IsX4 => Song != null;

        internal static bool ValidRequest(object host, int index)
        {
            return index >= 0 && (!(Entries?.GetValue(host) is IList entries) || index < entries.Count);
        }

        internal static bool Busy(AvatarDanceHandler host)
        {
            return host.IsPlaying || Transition?.GetValue(host) is true || Guard?.GetValue(host) is true;
        }

        internal static void Acquire(AvatarDanceHandler host)
        {
            // Disabling the handler alone leaves the audio and loaded bundle alive.
            // X4 StopPlay on a disabled handler takes the synchronous unload path.
            bool stop = IsX4 && Busy(host);
            host.enabled = false;
            if (stop) host.StopPlay();
        }

        internal static void Merge(Dictionary<string, DanceDescriptor> library, Dictionary<string, string> paths)
        {
            if (!IsX4 || Entries == null) return;
            var host = UnityEngine.Object.FindFirstObjectByType<AvatarDanceHandler>(FindObjectsInactive.Include);
            if (!host || !(Entries.GetValue(host) is IList entries) || entries.Count == 0) return;
            var entryType = entries[0].GetType();
            var vmd = entryType.GetField("vmd", Fields);
            var motion = Song.GetField("MotionPath", Fields);
            var title = Song.GetField("Title", Fields);
            var audio = Song.GetField("AudioPath", Fields);
            var layers = Song.GetProperty("Overlays", Fields);
            if (vmd == null || motion == null) return;
            var byPath = new Dictionary<string, DanceDescriptor>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in library.Values)
                if (item.Format == "vmd") byPath[Path.GetFullPath(item.Path)] = item;
            var modsRoot = Path.GetFullPath(Path.Combine(Application.persistentDataPath, "Mods")) + Path.DirectorySeparatorChar;
            var extras = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                var song = vmd.GetValue(entry);
                if (song == null || !(motion.GetValue(song) is string file)) continue;
                string path = Path.GetFullPath(file);
                if (!byPath.TryGetValue(path, out var item))
                {
                    if (!path.StartsWith(modsRoot, StringComparison.OrdinalIgnoreCase)) continue;
                    string id = "@mate/" + path.Substring(modsRoot.Length).Replace('\\','/');
                    if (library.ContainsKey(id)) continue;
                    item = new DanceDescriptor { Id = id, Path = path, Format = "vmd", Author = "", Title = Path.GetFileNameWithoutExtension(path) };
                    library[id] = item;
                    paths[id] = path;
                    byPath[path] = item;
                }
                if (title?.GetValue(song) is string name && !string.IsNullOrWhiteSpace(name)) item.Title = name;
                item.MateAudio = audio?.GetValue(song) as string;
                if (layers?.GetValue(song) is IEnumerable<string> overlays)
                {
                    item.MateOverlays = overlays.Select(Path.GetFullPath).ToArray();
                    foreach (string overlay in item.MateOverlays) extras.Add(overlay);
                }
            }
            foreach (var path in extras)
                if (byPath.TryGetValue(path, out var extra))
                {
                    paths.Remove(extra.Id);
                    library.Remove(extra.Id);
                }
        }
    }
}
