using UnityEngine;

namespace FloodResponse.Core
{
    /// <summary>
    /// Gives gameplay scripts a rig-independent way to find the player's head and the "hands".
    /// Whichever rig is active (XR Origin or desktop fallback) registers itself here.
    /// </summary>
    public static class PlayerReference
    {
        public static Transform Head { get; private set; }
        public static Transform Root { get; private set; }
        public static bool IsVR { get; private set; }

        public static void Register(Transform root, Transform head, bool isVR)
        {
            Root = root;
            Head = head;
            IsVR = isVR;
        }

        public static Vector3 HeadPosition => Head != null ? Head.position : Vector3.zero;
        public static Vector3 FeetPosition
        {
            get
            {
                if (Root != null) return Root.position;
                return Head != null ? new Vector3(Head.position.x, 0f, Head.position.z) : Vector3.zero;
            }
        }
    }
}
