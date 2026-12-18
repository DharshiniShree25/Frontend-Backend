using UnityEngine;
using SCADNav.UI.Screens;

namespace SCADNav.Managers
{
    public static class QRScannerBridge
    {
        public static void StartScan()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var bridge = new AndroidJavaClass("com.scadnav.qr.ScadNavQR"))
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    bridge.CallStatic("scan", activity);
            }
            catch (System.Exception e)
            {
                Overlays.Toast("QR scanner unavailable: " + e.Message, "qr_code_scanner");
            }
#else
            Overlays.Toast("QR scanning is available in the Android app build.", "qr_code_scanner");
#endif
        }
    }
}
