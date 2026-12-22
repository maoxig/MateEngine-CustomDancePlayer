using System;
using System.Reflection;
using UnityEngine;

namespace Maoxig.RuntimeVmd
{
    // Unity strips different AudioSource accessors from the X3 and X4 players.
    // Bind once without emitting a direct reference to either optional property.
    public static class DanceAudioPosition
    {
        private static readonly PropertyInfo Samples = FindPosition("timeSamples");
        private static readonly PropertyInfo Seconds = FindPosition("time");
        private static readonly MethodInfo ResumeMethod = typeof(AudioSource).GetMethod("UnPause", Type.EmptyTypes);

        private static PropertyInfo FindPosition(string name)
        {
            var property = typeof(AudioSource).GetProperty(name);
            return property != null && property.CanRead && property.CanWrite ? property : null;
        }

        public static float Read(AudioSource source)
        {
            if (source == null || source.clip == null) return 0f;
            if (Samples != null)
                return (int)Samples.GetValue(source) / (float)Math.Max(1, source.clip.frequency);
            if (Seconds != null) return (float)Seconds.GetValue(source);
            throw new MissingMemberException("Unity AudioSource has no playback position API.");
        }

        public static void Seek(AudioSource source, float seconds)
        {
            if (source == null || source.clip == null) return;
            var clip = source.clip;
            if (Samples != null)
            {
                if (clip.samples <= 0 || clip.frequency <= 0) return;
                var index = Math.Round((double)seconds * clip.frequency);
                Samples.SetValue(source, (int)Math.Max(0, Math.Min(clip.samples - 1, index)));
            }
            else if (Seconds != null)
                Seconds.SetValue(source, Mathf.Clamp(seconds, 0f, Mathf.Max(0f, clip.length - 0.001f)));
            else throw new MissingMemberException("Unity AudioSource has no playback position API.");
        }

        public static void Resume(AudioSource source, float pausedTime)
        {
            if (ResumeMethod != null) ResumeMethod.Invoke(source, null);
            else
            {
                source.Play();
                Seek(source, pausedTime);
            }
        }
    }
}
