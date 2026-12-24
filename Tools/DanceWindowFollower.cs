using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CustomDancePlayer
{
    public class DanceWindowFollower : MonoBehaviour
    {
        [Header("References")]
        private Camera targetCamera;
        public DanceAvatarHelper avatarHelper;
        public DancePlayerCore dancePlayerCore; 

        [Header("Control")]
        [Tooltip("Enable or disable the screen window follow functionality")]
        public bool isEnabled = true;

        [Header("Detection")]
        public float screenMarginFraction = 0.15f;
        public float checkInterval = 0.06f;
        public float minShiftPx = 2f;

        [Header("Movement / smoothing")]
        public float smoothTime = 0.10f;
        public float cameraMovementMultiplier = 1.0f;
        public float windowMovementMultiplier = 1.0f;

        [Header("Sign adjustments")]
        public bool invertCameraX = false;
        public bool invertCameraY = false;
        public bool invertWindowX = true;
        public bool invertWindowY = false;

        [Header("Safety")]
        public float maxCumulativeWindowShiftPx = 10000f;
        public bool enableVerticalCompensation = false;

        [Header("Additional Objects to Move")]
        [Tooltip("Names of other objects that must move with the main camera")]
        public string[] additionalObjectNames = new string[0];

        // Internal state
        private Vector3 cameraOriginalPos;
        private Vector2 windowOriginalPos;
        private bool haveOriginals = false;

        private List<Transform> additionalTransforms = new List<Transform>();
        private List<Vector3> additionalOriginalPos = new List<Vector3>();

        private Vector2 cumulativeWindowShift = Vector2.zero;
        private float lastShiftTime = -10f;
        private Coroutine activeShiftCoroutine = null;
        private Coroutine restoreCoroutine = null;
        private bool wasPlaying = false;
        private bool transitionActive = false;

        private IntPtr hWnd = IntPtr.Zero;

        private Kirurobo.UniWindowMoveHandle _windowMoveHandle;
        private bool _lastIsDragging = false;

        // Win32 constants
        const uint SWP_NOSIZE = 0x0001;
        const uint SWP_NOZORDER = 0x0004;
        const uint MONITOR_DEFAULTTONEAREST = 2;

        #region Win32 P/Invoke
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }
        #endregion

        private void Start()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null)
            {
                UnityEngine.Debug.LogError("[DanceScreenCompensator] No camera assigned and Camera.main is null. Disabled.");
                enabled = false;
                return;
            }

            if (avatarHelper == null)
            {
                UnityEngine.Debug.LogError("[DanceScreenCompensator] avatarHelper is not assigned. Disabled.");
                enabled = false;
                return;
            }

            // Find window move handle
            _windowMoveHandle = FindFirstObjectByType<Kirurobo.UniWindowMoveHandle>();
            if (_windowMoveHandle == null)
            {
                UnityEngine.Debug.LogWarning("[DanceScreenCompensator] UniWindowMoveHandle not found. Drag detection may not work properly.");
            }

            // Find additional objects
            foreach (var name in additionalObjectNames ?? new string[0])
            {
                var go = GameObject.Find(name);
                if (go != null)
                {
                    additionalTransforms.Add(go.transform);
                }
                else
                {
                    UnityEngine.Debug.LogWarning($"[DanceScreenCompensator] Additional object '{name}' not found.");
                }
            }

            // Cache originals
            cameraOriginalPos = targetCamera.transform.position;
            hWnd = Process.GetCurrentProcess().MainWindowHandle;
            windowOriginalPos = GetWindowPosition(hWnd);
            additionalOriginalPos = additionalTransforms.ConvertAll(t => t ? t.position : Vector3.zero);
            haveOriginals = true;

            StartCoroutine(CheckLoop());
        }

        // Public method to toggle the script's functionality externally
        public void SetEnabled(bool enable)
        {
            if (isEnabled != enable)
            {
                isEnabled = enable;
                if (!isEnabled && wasPlaying)
                {
                    // If disabling during play, trigger restore
                    wasPlaying = false;
                    StartRestore();
                }
            }
        }
        public void BeginDanceTransition()
        {
            var currentMain = Camera.main;
            if (currentMain != null) targetCamera = currentMain;
            if (targetCamera == null) return;
            if (activeShiftCoroutine != null) { StopCoroutine(activeShiftCoroutine); activeShiftCoroutine = null; }
            if (restoreCoroutine != null) { StopCoroutine(restoreCoroutine); restoreCoroutine = null; }
            if (hWnd == IntPtr.Zero) hWnd = Process.GetCurrentProcess().MainWindowHandle;
            cameraOriginalPos = targetCamera.transform.position;
            windowOriginalPos = GetWindowPosition(hWnd);
            additionalOriginalPos = additionalTransforms.ConvertAll(t => t ? t.position : Vector3.zero);
            cumulativeWindowShift = Vector2.zero;
            haveOriginals = true;
            wasPlaying = true;
            transitionActive = true;
        }
        public void RestoreForDanceTransition()
        {
            if(!transitionActive && !wasPlaying && activeShiftCoroutine==null && restoreCoroutine==null)return;
            if(activeShiftCoroutine!=null){StopCoroutine(activeShiftCoroutine);activeShiftCoroutine=null;}
            if(restoreCoroutine!=null){StopCoroutine(restoreCoroutine);restoreCoroutine=null;}
            if(haveOriginals)
            {
                if(targetCamera!=null)targetCamera.transform.position=cameraOriginalPos;
                SetWindowPosition(hWnd, windowOriginalPos);
                for(int i=0;i<additionalTransforms.Count;i++)if(additionalTransforms[i]!=null)additionalTransforms[i].position=additionalOriginalPos[i];
            }
            cumulativeWindowShift=Vector2.zero;wasPlaying=false;transitionActive=false;
        }

        private IEnumerator CheckLoop()
        {
            while (true)
            {
                yield return new WaitForSeconds(checkInterval);
                yield return new WaitForEndOfFrame(); // Observe the final native VMD pose.

                if (!isEnabled)
                {
                    // If disabled, check if we were playing and need to restore
                    if (wasPlaying)
                    {
                        wasPlaying = false;
                        StartRestore();
                    }
                    continue;
                }

                if (!avatarHelper.IsAvatarAvailable() || avatarHelper.CurrentAvatar == null)
                {
                    // if we were compensating and avatar disappears, restore
                    if (wasPlaying)
                    {
                        wasPlaying = false;
                        StartRestore();
                    }
                    continue;
                }

                if (dancePlayerCore != null && dancePlayerCore.IsLoading) continue;
                bool isPlaying = (dancePlayerCore != null && dancePlayerCore.IsPlaying);

                if (isPlaying)
                {
                    if (!wasPlaying)
                    {
                        BeginDanceTransition();
                    }

                    // Handle window drag using UniWindowMoveHandle
                    bool isDragging = (_windowMoveHandle != null && _windowMoveHandle.IsDragging);

                    if (isDragging)
                    {
                        _lastIsDragging = true;
                        continue; // Skip compensation during drag
                    }

                    if (_lastIsDragging && !isDragging)
                    {
                        // Drag just ended, update original window position
                        Vector2 currentWinPos = GetWindowPosition(hWnd);
                        windowOriginalPos = currentWinPos - cumulativeWindowShift;
                        UnityEngine.Debug.Log("[DanceScreenCompensator] Updated original window position after drag.");
                        _lastIsDragging = false;
                    }

                    // get hips
                    Transform hips = null;
                    try
                    {
                        hips = avatarHelper.CurrentAnimator.GetBoneTransform(HumanBodyBones.Hips);
                    }
                    catch
                    {
                        hips = null;
                    }
                    if (hips == null) continue;

                    Vector3 screenPos = targetCamera.WorldToScreenPoint(hips.position);

                    float marginX = Screen.width * screenMarginFraction;
                    float marginY = Screen.height * screenMarginFraction;

                    Vector2 deltaPixels = Vector2.zero;

                    // X
                    if (screenPos.x < marginX)
                    {
                        deltaPixels.x = marginX - screenPos.x; // positive value: push right
                    }
                    else if (screenPos.x > Screen.width - marginX)
                    {
                        deltaPixels.x = (Screen.width - marginX) - screenPos.x; // negative value: push left
                    }

                    // Y (Unity screen Y origin is bottom)
                    if (enableVerticalCompensation)
                    {
                        if (screenPos.y < marginY)
                        {
                            deltaPixels.y = marginY - screenPos.y; // positive: push up
                        }
                        else if (screenPos.y > Screen.height - marginY)
                        {
                            deltaPixels.y = (Screen.height - marginY) - screenPos.y; // negative: push down
                        }
                    }

                    // consider min shift threshold
                    if (Mathf.Abs(deltaPixels.x) < minShiftPx) deltaPixels.x = 0f;
                    if (Mathf.Abs(deltaPixels.y) < minShiftPx) deltaPixels.y = 0f;

                    if (deltaPixels.sqrMagnitude > 0f && Time.unscaledTime - lastShiftTime > 0f)
                    {
                        // compute effective camera pixel delta accounting for camera invert flags
                        Vector2 requestedCamPixelDelta = new Vector2(
                            deltaPixels.x * (invertCameraX ? -1f : 1f),
                            deltaPixels.y * (invertCameraY ? -1f : 1f)
                        );

                        // The authored MMD camera owns the host camera while its view is
                        // selected. Window follow may still move the desktop window, but
                        // must not offset the authored shot.
                        bool authoredCamera = dancePlayerCore?.uiManager?.CameraSync != null &&
                            dancePlayerCore.uiManager.CameraSync.IsUsingDanceView;
                        Vector2 effectiveCamPixelDelta = authoredCamera ? Vector2.zero : requestedCamPixelDelta;

                        // compute window pixel delta accounting for invert flags and multiplier
                        Vector2 effectiveWindowDelta = new Vector2(
                            requestedCamPixelDelta.x * (invertWindowX ? -1f : 1f) * windowMovementMultiplier,
                            requestedCamPixelDelta.y * (invertWindowY ? -1f : 1f) * windowMovementMultiplier
                        );

                        // clamp cumulative
                        Vector2 potentialTotal = cumulativeWindowShift + effectiveWindowDelta;
                        if (potentialTotal.magnitude > maxCumulativeWindowShiftPx)
                        {
                            // scale down to remain capacity
                            float remain = Mathf.Max(0f, maxCumulativeWindowShiftPx - cumulativeWindowShift.magnitude);
                            if (remain <= 0f) continue;
                            float factor = remain / effectiveWindowDelta.magnitude;
                            effectiveWindowDelta *= factor;
                            effectiveCamPixelDelta *= factor;
                        }

                        // start shift coroutine (smooth camera + window)
                        if (activeShiftCoroutine != null) StopCoroutine(activeShiftCoroutine);
                        activeShiftCoroutine = StartCoroutine(DoCameraAndWindowShift(effectiveCamPixelDelta, effectiveWindowDelta, smoothTime));
                        lastShiftTime = Time.unscaledTime;
                    }
                }
                else
                {
                    if (wasPlaying)
                    {
                        wasPlaying = false;
                        StartRestore();
                    }
                }
            }
        }

        private IEnumerator DoCameraAndWindowShift(Vector2 camPixelDelta, Vector2 windowPixelDelta, float duration)
        {
            if (targetCamera == null || !isEnabled) yield break;

            // compute camera world shift (accurate) based on hips projection
            // pick hips again (guard)
            var avatar = avatarHelper.CurrentAvatar;
            if (avatar == null || avatarHelper.CurrentAnimator == null) yield break;
            Transform hips = null;
            try { hips = avatarHelper.CurrentAnimator.GetBoneTransform(HumanBodyBones.Hips); } catch { hips = null; }
            if (hips == null) yield break;

            Vector3 screenP = targetCamera.WorldToScreenPoint(hips.position);
            Vector3 screenPprime = new Vector3(screenP.x + camPixelDelta.x, screenP.y + camPixelDelta.y, screenP.z);

            Vector3 worldAtP = targetCamera.ScreenToWorldPoint(screenP);
            Vector3 worldAtPprime = targetCamera.ScreenToWorldPoint(screenPprime);

            // camera should move by (worldAtP - worldAtPprime) to make the hips appear at screenPprime
            Vector3 cameraShift = (worldAtP - worldAtPprime) * cameraMovementMultiplier;

            // apply smoothing: lerp camera.position and window pos in unscaled time
            Vector3 camStart = targetCamera.transform.position;
            Vector3 camTarget = camStart + cameraShift;

            List<Vector3> addStarts = additionalTransforms.ConvertAll(t => t ? t.position : Vector3.zero);

            Vector2 winStart = GetWindowPosition(hWnd);
            Vector2 winTarget = winStart + windowPixelDelta;

            float elapsed = 0f;
            duration = Mathf.Max(0.0001f, duration);
            while (elapsed < duration)
            {
                if (!isEnabled) yield break; // Exit coroutine if disabled during execution

                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float easeT = Mathf.SmoothStep(0f, 1f, t);

                // camera
                targetCamera.transform.position = Vector3.Lerp(camStart, camTarget, easeT);

                // additional objects
                for (int i = 0; i < additionalTransforms.Count; i++)
                {
                    var trans = additionalTransforms[i];
                    if (trans)
                    {
                        Vector3 addTarget = addStarts[i] + cameraShift;
                        trans.position = Vector3.Lerp(addStarts[i], addTarget, easeT);
                    }
                }

                // window
                SetWindowPosition(hWnd, Vector2.Lerp(winStart, winTarget, easeT));

                yield return null;
            }

            // finalize
            targetCamera.transform.position = camTarget;
            for (int i = 0; i < additionalTransforms.Count; i++)
            {
                var trans = additionalTransforms[i];
                if (trans)
                {
                    Vector3 addTarget = addStarts[i] + cameraShift;
                    trans.position = addTarget;
                }
            }
            SetWindowPosition(hWnd, winTarget);

            // accumulate
            cumulativeWindowShift += windowPixelDelta;

            activeShiftCoroutine = null;
            yield break;
        }

        private void StartRestore()
        {
            if (activeShiftCoroutine != null) { StopCoroutine(activeShiftCoroutine); activeShiftCoroutine = null; }
            if (restoreCoroutine != null) { StopCoroutine(restoreCoroutine); restoreCoroutine = null; }
            restoreCoroutine = StartCoroutine(RestoreCoroutine(smoothTime * 2f));
        }

        private IEnumerator RestoreCoroutine(float duration)
        {
            if (!haveOriginals) yield break;

            Vector3 camStart = targetCamera.transform.position;
            Vector3 camTarget = cameraOriginalPos;

            List<Vector3> addStarts = additionalTransforms.ConvertAll(t => t ? t.position : Vector3.zero);

            Vector2 winStart = GetWindowPosition(hWnd);
            Vector2 winTarget = windowOriginalPos;

            float elapsed = 0f;
            duration = Mathf.Max(0.0001f, duration);
            while (elapsed < duration)
            {
                // Removed isEnabled check to allow restore to complete even if disabled

                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float easeT = Mathf.SmoothStep(0f, 1f, t);

                targetCamera.transform.position = Vector3.Lerp(camStart, camTarget, easeT);

                for (int i = 0; i < additionalTransforms.Count; i++)
                {
                    var trans = additionalTransforms[i];
                    if (trans && i < additionalOriginalPos.Count)
                    {
                        trans.position = Vector3.Lerp(addStarts[i], additionalOriginalPos[i], easeT);
                    }
                }

                SetWindowPosition(hWnd, Vector2.Lerp(winStart, winTarget, easeT));

                yield return null;
            }

            targetCamera.transform.position = camTarget;
            for (int i = 0; i < additionalTransforms.Count; i++)
            {
                var trans = additionalTransforms[i];
                if (trans && i < additionalOriginalPos.Count)
                {
                    trans.position = additionalOriginalPos[i];
                }
            }
            SetWindowPosition(hWnd, winTarget);

            cumulativeWindowShift = Vector2.zero;
            transitionActive = false;
            restoreCoroutine = null;
        }

        private Vector2 GetWindowPosition(IntPtr window)
        {
            if (window == IntPtr.Zero) return Vector2.zero;
            if (GetWindowRect(window, out RECT r))
            {
                return new Vector2(r.left, r.top);
            }
            return Vector2.zero;
        }

        private void SetWindowPosition(IntPtr window, Vector2 pos)
        {
            if (window == IntPtr.Zero) return;
            // fetch current size
            if (!GetWindowRect(window, out RECT r)) return;
            int w = r.right - r.left;
            int h = r.bottom - r.top;
            SetWindowPos(window, IntPtr.Zero, (int)pos.x, (int)pos.y, w, h, SWP_NOZORDER);
        }

        private void OnDisable()
        {
            // restore on disable to avoid leaving window moved
            if (haveOriginals && hWnd != IntPtr.Zero)
            {
                SetWindowPosition(hWnd, windowOriginalPos);
                if (targetCamera != null)
                    targetCamera.transform.position = cameraOriginalPos;
                for (int i = 0; i < additionalTransforms.Count; i++)
                {
                    var trans = additionalTransforms[i];
                    if (trans && i < additionalOriginalPos.Count)
                    {
                        trans.position = additionalOriginalPos[i];
                    }
                }
                cumulativeWindowShift = Vector2.zero;
            }
        }
    }
}
