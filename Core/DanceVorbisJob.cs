using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace CustomDancePlayer
{
    // Unity's stripped player has no AudioClip.Create, SetData or streamAudio.
    // Supply PCM to the existing AudioSource without decoding Vorbis on the render thread.
    internal sealed class DanceVorbisJob : IDisposable
    {
        private const string Dll = "cdp_vorbis.dll";
        [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern IntPtr LoadLibraryW(string path);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern IntPtr cdp_open(string path, out int channels, out int rate, out int frames);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern int cdp_read(IntPtr handle, [Out] byte[] data, int samples);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern void cdp_close(IntPtr handle);

        private static readonly Lazy<bool> Available = new Lazy<bool>(() =>
            LoadLibraryW(Path.Combine(Path.GetDirectoryName(typeof(DanceVorbisJob).Assembly.Location),
                "Native", "x86_64", Dll)) != IntPtr.Zero);
        private readonly string output;
        private volatile bool cancelled;
        internal Task<bool> Ready { get; }
        internal string PathToWave => output;

        internal DanceVorbisJob(string source, string temp)
        {
            output = Path.Combine(temp, "cdp-" + Guid.NewGuid().ToString("N") + ".wav");
            Ready = Task.Run(() =>
            {
                try { return Decode(source); }
                catch (Exception) { return false; } // Fall back to Unity for unsupported input or an unwritable cache.
            });
        }

        private bool Decode(string source)
        {
            if (cancelled || !Available.Value || new FileInfo(source).Length > 64 * 1024 * 1024) return false;
            var decoder = cdp_open(source, out int channels, out int rate, out int frames);
            if (decoder == IntPtr.Zero) return false;
            try
            {
                int bytes = checked(frames * channels * 2);
                using (var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    65536, FileOptions.SequentialScan))
                using (var writer = new BinaryWriter(stream, Encoding.ASCII))
                {
                    writer.Write(0x46464952); // RIFF
                    writer.Write(bytes + 36);
                    writer.Write(0x45564157); // WAVE
                    writer.Write(0x20746d66); // fmt
                    writer.Write(16);
                    writer.Write((short)1);
                    writer.Write((short)channels);
                    writer.Write(rate);
                    writer.Write(rate * channels * 2);
                    writer.Write((short)(channels * 2));
                    writer.Write((short)16);
                    writer.Write(0x61746164); // data
                    writer.Write(bytes);
                    var buffer = new byte[65536];
                    while (bytes > 0 && !cancelled)
                    {
                        int capacity = Math.Min(bytes, buffer.Length) / 2;
                        int count = cdp_read(decoder, buffer, capacity);
                        if (count <= 0 || count > capacity) return false;
                        writer.Write(buffer, 0, count * 2);
                        bytes -= count * 2;
                    }
                    return !cancelled && bytes == 0;
                }
            }
            finally { cdp_close(decoder); }
        }

        public void Dispose()
        {
            cancelled = true;
            Ready.ContinueWith(_ =>
            {
                try { File.Delete(output); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }, TaskScheduler.Default);
        }
    }
}
