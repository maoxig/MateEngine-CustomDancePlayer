using System;
using System.Reflection;
using Maoxig.RuntimeVmd;
using UnityEngine;

namespace CustomDancePlayer
{
    // The core owns audio, UI, switching and the host rig. A motion source
    // supplies a fresh base pose before MateEngine applies gaze and physics.
    internal interface IDanceMotion : IDisposable
    {
        float Duration { get; }
        float Position { get; }
        void Start();
        void Pause();
        bool Resume(float seconds);
        bool Seek(float seconds, bool paused);
        void SamplePose(bool paused);
    }

    internal sealed class AnimatorMotion : IDanceMotion
    {
        // Some Unity builds strip the setter even though the getter exists.
        internal static readonly MethodInfo SpeedSetter = typeof(Animator).GetProperty("speed")?.GetSetMethod();
        private static readonly FieldInfo AnimatorFullPathHashField =
            typeof(AnimatorStateInfo).GetField("m_FullPath", BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly Animator actor;
        public float Duration { get; }
        public float Position => Mathf.Max(0, Time.time - DanceSettingsHandler.Instance.data.audioStartTime);

        public AnimatorMotion(Animator actor, AnimationClip clip)
        {
            this.actor = actor;
            Duration = clip.length;
        }

        internal static void SetRunning(Animator actor, bool running)
        {
            if (!actor) return;
            if (SpeedSetter != null) SpeedSetter.Invoke(actor, new object[] { running ? 1f : 0f });
            else actor.enabled = running;
        }

        public void Start() => SetRunning(actor, true);
        public void Pause() => SetRunning(actor, false);
        public bool Resume(float seconds)
        {
            // Re-enabling a stripped Animator can reset its state on Unity 6.
            if (SpeedSetter == null) return Seek(seconds, false);
            Start();
            return true;
        }
        public void SamplePose(bool paused)
        {
            if (paused && SpeedSetter == null && actor && !actor.enabled && actor.gameObject.activeInHierarchy)
                actor.Update(0f);
        }
        public void Dispose() { } // The core restores the original controller.

        public bool Seek(float seconds, bool paused)
        {
            if (!actor) return false;
            SetRunning(actor, true);
            try
            {
                if (SpeedSetter == null) actor.Update(0f);
                // The controller state is not guaranteed to be named like its
                // override clip. Seek the active state hash so old .unity3d and
                // official .me packages follow the progress bar consistently.
                AnimatorStateInfo state = actor.IsInTransition(0)
                    ? actor.GetNextAnimatorStateInfo(0)
                    : actor.GetCurrentAnimatorStateInfo(0);
                int stateHash = state.shortNameHash;
                if (AnimatorFullPathHashField != null)
                {
                    object fullPathHash = AnimatorFullPathHashField.GetValue(state);
                    if (fullPathHash is int value && value != 0) stateHash = value;
                }
                if (stateHash == 0) return false;
                actor.CrossFadeInFixedTime(stateHash, 0f, 0, seconds, 0f);
                // A tiny evaluation step commits a zero-duration cross-fade in
                // the stripped MateEngine Animator API before we freeze again.
                actor.Update(0.0001f);
                return true;
            }
            finally
            {
                if (paused) SetRunning(actor, false);
            }
        }
    }

    internal sealed class VmdMotion : IDanceMotion
    {
        private readonly VmdNativePmxPlayer player;
        public VmdMotion(VmdNativePmxPlayer player) { this.player = player; }
        public float Duration => player.Duration;
        public float Position => player.PlaybackTime;
        public void Start()
        {
            player.ExternalPoseDriver = true;
            player.Play();
        }
        public void Pause() => player.Pause();
        public bool Resume(float seconds) { player.Play(); return true; }
        public bool Seek(float seconds, bool paused)
        {
            player.Seek(seconds, true);
            if (!paused && !player.IsPlaying && seconds < Duration) player.Play();
            return true;
        }
        public void SamplePose(bool paused)
        {
            if (player && player.isActiveAndEnabled) player.SampleCurrentPose();
        }
        public void Dispose()
        {
            if (!player) return;
            player.ExternalPoseDriver = false;
            player.Stop();
            player.Unload();
            player.enabled = false;
            player.CameraOverrideAllowed = null;
        }
    }
}
