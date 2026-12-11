using UnityEngine;

namespace TaxiDriver
{
    public static class Haptics
    {
        public static void Pulse()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
