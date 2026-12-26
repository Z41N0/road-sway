using System;
using UnityEngine;

namespace RoadSway
{
    /// <summary>Phone vibration. Android talks to the system vibrator directly (exact JNI method
    /// signatures, so no overload guessing), with the classic vibrate(ms) call and Unity's
    /// Handheld.Vibrate as fallbacks. Basic vibration motors (no amplitude control) cannot render
    /// very short pulses, so those get at least <see cref="MinimumPulse"/> ms. iOS has no duration
    /// control without a plugin, so only strong events buzz there.</summary>
    public static class Haptics
    {
        public static bool Enabled = true;

        /// <summary>Shortest pulse sent to a motor without amplitude control (shorter ones are not felt).</summary>
        public const long MinimumPulse = 45;

        /// <summary>What the vibrator setup found (written to the log once; readable by captures).</summary>
        public static string Status { get; private set; } = "not started";

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static IntPtr effectClass;
        static IntPtr createOneShot;
        static IntPtr vibrateEffect;
        static IntPtr vibrateMilliseconds;
        static bool tried;
        static bool amplitude;
        static int sdk;
        static int failures;

        static IntPtr Method(IntPtr type, string name, string signature, bool isStatic)
        {
            if (type == IntPtr.Zero)
                return IntPtr.Zero;
            IntPtr id = isStatic
                ? AndroidJNI.GetStaticMethodID(type, name, signature)
                : AndroidJNI.GetMethodID(type, name, signature);
            return Cleared() ? IntPtr.Zero : id;
        }

        /// <summary>True (and the Java exception cleared) if the last JNI call threw.</summary>
        static bool Cleared()
        {
            if (AndroidJNI.ExceptionOccurred() == IntPtr.Zero)
                return false;
            AndroidJNI.ExceptionClear();
            return true;
        }

        static void Init()
        {
            tried = true;
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    sdk = version.GetStatic<int>("SDK_INT");
                var context =
                    UnityEngine.Android.AndroidApplication.currentContext
                    ?? UnityEngine.Android.AndroidApplication.currentActivity;
                if (context == null)
                {
                    Status = "no Android context";
                    return;
                }
                if (sdk >= 31)
                {
                    using (
                        var manager = context.Call<AndroidJavaObject>(
                            "getSystemService",
                            "vibrator_manager"
                        )
                    )
                        if (manager != null)
                            vibrator = manager.Call<AndroidJavaObject>("getDefaultVibrator");
                }
                if (vibrator == null)
                    vibrator = context.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrator == null)
                {
                    Status = "no vibrator service";
                    return;
                }
                if (!vibrator.Call<bool>("hasVibrator"))
                {
                    Status = "device reports no vibrator";
                    vibrator = null;
                    return;
                }
                IntPtr vibratorClass = AndroidJNI.FindClass("android/os/Vibrator");
                Cleared();
                vibrateMilliseconds = Method(vibratorClass, "vibrate", "(J)V", false);
                if (sdk >= 26)
                {
                    IntPtr local = AndroidJNI.FindClass("android/os/VibrationEffect");
                    if (!Cleared() && local != IntPtr.Zero)
                    {
                        effectClass = AndroidJNI.NewGlobalRef(local);
                        AndroidJNI.DeleteLocalRef(local);
                    }
                    createOneShot = Method(
                        effectClass,
                        "createOneShot",
                        "(JI)Landroid/os/VibrationEffect;",
                        true
                    );
                    vibrateEffect = Method(
                        vibratorClass,
                        "vibrate",
                        "(Landroid/os/VibrationEffect;)V",
                        false
                    );
                    amplitude = vibrator.Call<bool>("hasAmplitudeControl");
                }
                if (vibratorClass != IntPtr.Zero)
                    AndroidJNI.DeleteLocalRef(vibratorClass);
                Status =
                    $"ready (sdk {sdk}, amplitude {amplitude}, effects {createOneShot != IntPtr.Zero && vibrateEffect != IntPtr.Zero}, classic {vibrateMilliseconds != IntPtr.Zero})";
            }
            catch (Exception e)
            {
                Status = "setup failed: " + e.Message;
                vibrator = null;
            }
            finally
            {
                Debug.Log("HAPTICS " + Status);
            }
        }

        static void Pulse(long milliseconds, int strength)
        {
            if (!tried)
                Init();
            if (!amplitude)
                milliseconds = Math.Max(milliseconds, MinimumPulse);
            if (vibrator == null || failures > 4)
            {
                if (milliseconds >= 100)
                    Handheld.Vibrate();
                return;
            }
            IntPtr target = vibrator.GetRawObject();
            try
            {
                if (createOneShot != IntPtr.Zero && vibrateEffect != IntPtr.Zero)
                {
                    var args = new jvalue[2];
                    args[0].j = milliseconds;
                    args[1].i = amplitude ? Mathf.Clamp(strength, 1, 255) : -1;
                    IntPtr effect = AndroidJNI.CallStaticObjectMethod(
                        effectClass,
                        createOneShot,
                        args
                    );
                    if (!Cleared() && effect != IntPtr.Zero)
                    {
                        var call = new jvalue[1];
                        call[0].l = effect;
                        AndroidJNI.CallVoidMethod(target, vibrateEffect, call);
                        bool threw = Cleared();
                        AndroidJNI.DeleteLocalRef(effect);
                        if (!threw)
                            return;
                    }
                }
                if (vibrateMilliseconds != IntPtr.Zero)
                {
                    var call = new jvalue[1];
                    call[0].j = milliseconds;
                    AndroidJNI.CallVoidMethod(target, vibrateMilliseconds, call);
                    if (!Cleared())
                        return;
                }
                failures++;
                Debug.LogWarning("HAPTICS vibrator call failed");
                if (milliseconds >= 100)
                    Handheld.Vibrate();
            }
            catch (Exception e)
            {
                failures++;
                Debug.LogWarning("HAPTICS " + e.Message);
                if (milliseconds >= 100)
                    Handheld.Vibrate();
            }
        }
#elif UNITY_IOS && !UNITY_EDITOR
        static void Pulse(long milliseconds, int strength)
        {
            if (milliseconds >= 120)
                Handheld.Vibrate();
        }
#else
        static void Pulse(long milliseconds, int strength) { }
#endif

        /// <summary>Sets the vibrator up ahead of the first pulse (and logs what it found).</summary>
        public static void Prepare()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!tried)
                Init();
#endif
        }

        /// <summary>Count of pulses requested (test captures read it on desktop too).</summary>
        public static int Requests { get; private set; }

        static void Play(long milliseconds, int strength)
        {
            if (!Enabled)
                return;
            Requests++;
            Pulse(milliseconds, strength);
        }

        /// <summary>A close pass: short and light, a little stronger as the combo grows.</summary>
        public static void NearMiss(int combo)
        {
            Play(combo >= 3 ? 40 : 30, Mathf.Clamp(110 + combo * 25, 110, 230));
        }

        /// <summary>The test pulse when vibration is switched on in Settings.</summary>
        public static void TestPulse()
        {
            Play(150, 200);
        }

        /// <summary>The crash: one long, full-strength buzz.</summary>
        public static void Crash()
        {
            Play(450, 255);
        }

        /// <summary>A lane change.</summary>
        public static void Tap()
        {
            Play(25, 120);
        }
    }
}
