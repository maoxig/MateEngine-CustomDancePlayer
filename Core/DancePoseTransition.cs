using System.Collections.Generic;
using UnityEngine;

namespace CustomDancePlayer
{
    // A short visual handoff between two independent animation systems. The
    // destination is sampled live, without advancing or retiming either clip.
    internal sealed class DancePoseTransition
    {
        private const float Duration = .18f;
        private readonly List<(Transform bone, Quaternion rotation)> joints = new List<(Transform, Quaternion)>();
        private Transform hips;
        private Vector3 pelvis;
        private float elapsed;

        internal static DancePoseTransition Capture(Animator animator)
        {
            if (!animator || !animator.isHuman) return null;
            var pose = new DancePoseTransition();
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var key = (HumanBodyBones)i;
                if (key == HumanBodyBones.LeftEye || key == HumanBodyBones.RightEye || key == HumanBodyBones.Jaw) continue;
                var bone = animator.GetBoneTransform(key);
                if (!bone) continue;
                if (key == HumanBodyBones.Hips)
                {
                    pose.hips = bone;
                    pose.pelvis = bone.localPosition;
                }
                pose.joints.Add((bone, bone.localRotation));
            }
            return pose;
        }

        internal bool Apply()
        {
            if (!hips || elapsed >= Duration) return false;
            float t = elapsed / Duration;
            float weight = t * t * (3f - 2f * t);
            hips.localPosition = Vector3.Lerp(pelvis, hips.localPosition, weight);
            foreach (var joint in joints)
                if (joint.bone) joint.bone.localRotation = Quaternion.Slerp(joint.rotation, joint.bone.localRotation, weight);
            // Limit how much of the blend one late render can skip.
            elapsed += Mathf.Min(Time.unscaledDeltaTime, Duration / 8f);
            return true;
        }
    }
}
