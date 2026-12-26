using System;
using System.Collections;
using UnityEngine;

namespace RoadSway
{
    /// <summary>The chase camera: follows the car, banks into lane changes, frames the crash.</summary>
    public sealed partial class RoadSwayGame
    {
        void PositionCamera(float dt, bool snap)
        {
            bool menu = ScreenState == "Menu";
            view.clearFlags = CameraClearFlags.Skybox;
            view.backgroundColor = new Color(.035f, .055f, .085f);
            Vector3 menuPosition =
                Screen.height > Screen.width
                    ? new Vector3(0, 1.35f, -8.4f)
                    : new Vector3(-3.8f, 2.7f, -7.5f);
            Vector3 menuTarget =
                Screen.height > Screen.width ? new Vector3(0, -.15f, 14) : new Vector3(1.5f, 1f, 8);
            // Racing chase view: close behind the car, looking down the road far enough to read the
            // next cars over the roofs of the nearer ones. The camera follows only part of each lane
            // change, so the road stays centred on screen while the car visibly moves across it.
            float follow = Simulation.PlayerX * cameraFollow;
            Vector3 position = new Vector3(follow, cameraHeight, -cameraDistance);
            Vector3 target = new Vector3(follow * .6f, lookHeight, lookAhead);
            if (ScreenState == "Crashing" || ScreenState == "Results")
            {
                // Crane up and swing a little toward the side the car slides to (away from the car
                // it hit, which could otherwise hide it), framing the wreck in the middle of the screen.
                float b = Mathf.SmoothStep(0, 1, crashTime / 1.2f);
                var pivot = new Vector3(Simulation.PlayerX + crashX, 0, 0);
                var offset =
                    Quaternion.Euler(0, -crashSide * 12 * b, 0)
                    * new Vector3(0, cameraHeight + 2.4f * b, -(cameraDistance - 1.2f * b));
                position = Vector3.Lerp(position, pivot + offset, b);
                target = Vector3.Lerp(target, pivot + new Vector3(0, .7f, 1.2f), b);
            }
            if (menu)
            {
                position = menuPosition;
                target = menuTarget;
            }
            if (ScreenState == "Launching")
            {
                float blend = Entrance.Camera;
                position = Vector3.Lerp(menuPosition, position, blend);
                target = Vector3.Lerp(menuTarget, target, blend);
            }
            Vector3 p = snap
                ? position
                : Vector3.SmoothDamp(
                    view.transform.localPosition,
                    position,
                    ref cameraVelocity,
                    cameraSmoothing,
                    float.PositiveInfinity,
                    dt
                );
            shake = Mathf.MoveTowards(shake, 0, dt * .3f);
            if (shake > 0)
                p +=
                    new Vector3(
                        Mathf.Sin(Time.unscaledTime * 69),
                        Mathf.Cos(Time.unscaledTime * 59),
                        0
                    ) * shake;
            // A slight bank into each lane change, as a racing camera swings with the car.
            float bankTarget =
                ScreenState == "Driving"
                    ? Mathf.Clamp(-Simulation.PlayerLateralVelocity * .16f, -2, 2)
                    : 0;
            cameraBank = snap
                ? bankTarget
                : Mathf.Lerp(cameraBank, bankTarget, 1 - Mathf.Exp(-dt * 8));
            view.transform.localPosition = p;
            view.transform.localRotation =
                Quaternion.LookRotation(target - p, Vector3.up)
                * Quaternion.Euler(0, 0, cameraBank);
            float boardFov = fieldOfView;
            if (Screen.height > Screen.width)
            {
                float portraitFov =
                    2
                    * Mathf.Atan(
                        Mathf.Tan(29 * Mathf.Deg2Rad) * (.5625f / Mathf.Max(.25f, view.aspect))
                    )
                    * Mathf.Rad2Deg;
                boardFov = Mathf.Max(boardFov, portraitFov);
            }
            // The view widens as speed builds so the pace reads on screen.
            float fov = menu
                ? 55
                : boardFov
                    + Mathf.InverseLerp(Difficulty.LaunchSpeed, Difficulty.TopSpeed, SpeedKmh) * 7;
            view.fieldOfView = snap
                ? fov
                : Mathf.Lerp(view.fieldOfView, fov, 1 - Mathf.Exp(-dt * 5));
        }
    }
}
