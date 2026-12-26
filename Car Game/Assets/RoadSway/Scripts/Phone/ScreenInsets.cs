using System;
using UnityEngine;

namespace RoadSway
{
    /// <summary>How much of the top of the screen belongs to the notch and the status bar.
    /// New Android versions make every app draw behind that strip, so the game paints it black
    /// itself (see GameUI and LoadingScreen). On a PC the strip is empty.</summary>
    public static class ScreenInsets
    {
        /// <summary>Height of the notch / status-bar strip as a share of the screen height (0..1).</summary>
        public static float TopShare { get; private set; }

        /// <summary>Asks Android again (cheap; call when the screen size may have changed).</summary>
        public static void Refresh()
        {
            // Unity's own safe area already covers the notch on most phones.
            float unityShare =
                Screen.height > 0 ? (Screen.height - Screen.safeArea.yMax) / Screen.height : 0;
            TopShare = Mathf.Clamp(
                Mathf.Max(Mathf.Max(unityShare, AndroidTopShare()), FakeNotch),
                0,
                .2f
            );
        }

        /// <summary>Testing on a PC: <c>-fakeNotch 0.05</c> pretends the top 5% is a notch.</summary>
        static readonly float FakeNotch = ReadFakeNotch();

        static float ReadFakeNotch()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-fakeNotch");
            return
                i >= 0
                && i + 1 < args.Length
                && float.TryParse(
                    args[i + 1],
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out float share
                )
                ? share
                : 0;
        }

        static float AndroidTopShare()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var activity = UnityEngine.Android.AndroidApplication.currentActivity;
                if (activity == null)
                    return 0;
                using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                {
                    int height = decor.Call<int>("getHeight");
                    if (height <= 0)
                        return 0;
                    using (var insets = decor.Call<AndroidJavaObject>("getRootWindowInsets"))
                    {
                        if (insets == null)
                            return 0;
                        int top = 0;
                        int sdk;
                        using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                            sdk = version.GetStatic<int>("SDK_INT");
                        if (sdk >= 30)
                        {
                            // The status bar height even while it is hidden, plus the camera cutout.
                            using (
                                var type = new AndroidJavaClass("android.view.WindowInsets$Type")
                            )
                            {
                                int mask =
                                    type.CallStatic<int>("statusBars")
                                    | type.CallStatic<int>("displayCutout");
                                using (
                                    var area = insets.Call<AndroidJavaObject>(
                                        "getInsetsIgnoringVisibility",
                                        mask
                                    )
                                )
                                    top = area.Get<int>("top");
                            }
                        }
                        else
                        {
                            top = insets.Call<int>("getStableInsetTop");
                            if (sdk >= 28)
                                using (
                                    var cutout = insets.Call<AndroidJavaObject>("getDisplayCutout")
                                )
                                    if (cutout != null)
                                        top = Math.Max(top, cutout.Call<int>("getSafeInsetTop"));
                        }
                        return (float)top / height;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("SCREEN_INSETS " + e.Message);
                return 0;
            }
#else
            return 0;
#endif
        }
    }
}
