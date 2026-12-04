using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Lizar
{
    // Thin wrapper over Unity's XR input devices (works with OpenXR on Quest).
    public static class XRIn
    {
        static InputDevice head, left, right;
        static readonly List<XRInputSubsystem> subs = new List<XRInputSubsystem>();
        static bool floorSet;

        public static bool Active => XRSettings.isDeviceActive;

        public static void Refresh()
        {
            if (!head.isValid) head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!left.isValid) left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (!right.isValid) right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (!floorSet)
            {
                SubsystemManager.GetSubsystems(subs);
                foreach (var s in subs)
                    if (s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor)) floorSet = true;
            }
        }

        static InputDevice Dev(bool isLeft) => isLeft ? left : right;

        public static bool HeadPose(out Vector3 p, out Quaternion r)
        {
            p = Vector3.zero; r = Quaternion.identity;
            if (!head.isValid) return false;
            bool a = head.TryGetFeatureValue(CommonUsages.centerEyePosition, out p) || head.TryGetFeatureValue(CommonUsages.devicePosition, out p);
            bool b = head.TryGetFeatureValue(CommonUsages.centerEyeRotation, out r) || head.TryGetFeatureValue(CommonUsages.deviceRotation, out r);
            return a && b;
        }

        public static bool HandPose(bool isLeft, out Vector3 p, out Quaternion r)
        {
            p = Vector3.zero; r = Quaternion.identity;
            var d = Dev(isLeft);
            if (!d.isValid) return false;
            return d.TryGetFeatureValue(CommonUsages.devicePosition, out p) & d.TryGetFeatureValue(CommonUsages.deviceRotation, out r);
        }

        public static Vector2 Stick(bool isLeft)
        {
            var d = Dev(isLeft);
            return d.isValid && d.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 v) ? v : Vector2.zero;
        }

        public static float Trigger(bool isLeft)
        {
            var d = Dev(isLeft);
            return d.isValid && d.TryGetFeatureValue(CommonUsages.trigger, out float v) ? v : 0f;
        }

        public static float Grip(bool isLeft)
        {
            var d = Dev(isLeft);
            return d.isValid && d.TryGetFeatureValue(CommonUsages.grip, out float v) ? v : 0f;
        }

        public static bool Button(bool isLeft, InputFeatureUsage<bool> u)
        {
            var d = Dev(isLeft);
            return d.isValid && d.TryGetFeatureValue(u, out bool v) && v;
        }

        public static void Haptic(bool isLeft, float amp, float seconds)
        {
            var d = Dev(isLeft);
            if (d.isValid) d.SendHapticImpulse(0, Mathf.Clamp01(amp), seconds);
        }
    }
}
