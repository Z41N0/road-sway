using System;
using System.Collections;
using UnityEngine;

namespace RoadSway
{
    /// <summary>Steering: reading the phone tilt (and keys) and moving the car one lane at a time.</summary>
    public sealed partial class RoadSwayGame
    {
        /// <summary>The car goes where the phone points: level = middle lane, tilted left = left
        /// lane, tilted right = right lane (see TiltSteering). Keyboard: A/D or the arrows move one lane
        /// per press.</summary>
        void ReadSteering(float dt)
        {
            if (KeysEnabled && (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)))
                MovePlayer(-1);
            if (
                KeysEnabled && (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
            )
                MovePlayer(1);
            if (!TiltActive)
                return;
            tilt.SideAngle = tiltEngageAngle;
            tilt.CentreAngle = Mathf.Min(tiltCentreAngle, tiltEngageAngle - 2);
            tilt.Smoothing = gyroTrust > 0 ? 30 : 16;
            SteerToward(1 + tilt.Step(SideTilt(dt), dt));
        }

        /// <summary>Tilt drives the car only on devices with a tilt sensor (or a capture's override).</summary>
        bool TiltActive
        {
            get { return TiltOverride.HasValue || SystemInfo.supportsAccelerometer; }
        }
        float lastRefusal = -10;

        /// <summary>Moves the car one lane at a time toward the lane the phone points at. A held
        /// tilt toward a blocked lane keeps asking and goes as soon as the lane clears; tilting
        /// toward the guardrail does nothing.</summary>
        void SteerToward(int desired)
        {
            var sim = Simulation;
            if (!sim.Running)
                return;
            int queued = sim.QueuedDirection;
            if (queued != 0 && Math.Sign(desired - sim.PlayerLane) != queued)
            {
                sim.CancelQueuedLaneChange();
                queued = 0;
            }
            int heading = sim.PlayerLane + queued;
            if (desired == heading)
                return;
            int direction = Math.Sign(desired - heading);
            if (sim.PlayerChanging)
            {
                if (queued == 0)
                    sim.RequestLaneChange(direction);
                return;
            }
            MovePlayer(direction, Time.unscaledTime - lastRefusal > .8f);
        }

        /// <summary>Sideways tilt in degrees (positive: right side down): the angle of the phone's
        /// left-right edge against the ground. Tipping the phone forward or back does not change
        /// it, and it is never boosted, so the same tilt always means the same thing.</summary>
        float SideTilt(float dt)
        {
            if (TiltOverride.HasValue)
                return Mathf.Asin(Mathf.Clamp(TiltOverride.Value, -1, 1)) * Mathf.Rad2Deg;
            if (!SystemInfo.supportsAccelerometer)
                return 0;
            Vector3 g = Input.acceleration;
            if (SystemInfo.supportsGyroscope && Input.gyro.enabled && gyroTrust >= 0)
            {
                Vector3 fused = Input.gyro.gravity;
                if (fused.sqrMagnitude > .25f && g.sqrMagnitude > .25f)
                {
                    gyroAgreement = Mathf.Lerp(
                        gyroAgreement,
                        Vector3.Dot(fused.normalized, g.normalized),
                        1 - Mathf.Exp(-dt * 2)
                    );
                    float sideways = fused.x * g.x;
                    if (gyroAgreement < .3f)
                        gyroTrust = gyroTrust > 0 ? 0 : gyroTrust;
                    // A clear sideways tilt seen by both: same sign trusts, opposite rejects for good.
                    if (Mathf.Abs(fused.x) > .15f && Mathf.Abs(g.x) > .15f)
                    {
                        if (sideways < 0)
                            gyroTrust = -1;
                        else if (gyroAgreement > .85f)
                            gyroTrust = 1;
                    }
                    if (gyroTrust > 0)
                        g = fused;
                }
            }
            if (float.IsNaN(g.x) || g.sqrMagnitude < .01f)
                return tilt.Angle;
            return Mathf.Asin(Mathf.Clamp(g.x / g.magnitude, -1, 1)) * Mathf.Rad2Deg;
        }

        /// <summary>Start of a run, or after a pause: reads how the phone is held right now. Level is
        /// always the real horizontal, so a phone already tilted to one side counts as that side.</summary>
        void ResetTilt()
        {
            if (TiltActive)
                tilt.Reset(SideTilt(0));
        }

        /// <summary>Menu and launch: keeps reading the phone, so the sensors are awake and up to
        /// date when the run starts.</summary>
        void KeepReadingTilt(float dt)
        {
            if (TiltActive)
                tilt.Reset(SideTilt(dt));
        }

        public bool MovePlayer(int direction)
        {
            return MovePlayer(direction, true);
        }

        bool MovePlayer(int direction, bool feedback)
        {
            if (ScreenState != "Driving" || !Simulation.Running)
                return false;
            bool moved = Simulation.RequestLaneChange(direction);
            if (moved)
            {
                if (LessonWaiting)
                    FinishLesson();
            }
            // Toward the guardrail nothing happens; toward a car beside, the car leans and settles back.
            else if (feedback && Simulation.LastHeroMove == PlayerMove.Occupied)
                BlockedSteering(direction);
            return moved;
        }

        /// <summary>The car leans toward a refused lane change and settles back.</summary>
        void BlockedSteering(int direction)
        {
            if (Simulation.PlayerChanging || !Simulation.Running || Mathf.Abs(direction) != 1)
                return;
            // A held tilt keeps asking: lean and sound at most once every 0.8 s.
            if (Time.unscaledTime - lastRefusal < .8f)
                return;
            lastRefusal = Time.unscaledTime;
            bool active = steeringRebound.Active;
            steeringRebound.Trigger(direction, ReboundTravel(direction));
            if (!active)
                sound.Reject(.35f);
        }

        float ReboundTravel(int direction)
        {
            float clearance = .5f;
            float x = Simulation.PlayerX;
            foreach (var car in Simulation.Cars)
            {
                if (
                    !car.Active
                    || Mathf.Abs(car.Z) > (TrafficSimulation.PlayerLength + car.Length) * .5f + 1
                )
                    continue;
                float side = (car.X - x) * direction;
                if (side > 0)
                    clearance = Mathf.Min(
                        clearance,
                        side - (TrafficSimulation.PlayerWidth + car.Width) * .5f
                    );
            }
            return Mathf.Clamp(clearance * .35f, 0, .16f);
        }

        void ApplySteeringFeedback(float dt)
        {
            if (playerBody == null)
                return;
            var pose = steeringRebound.Step(dt);
            playerBody.localPosition = playerBodyRest + Vector3.right * pose.Offset;
            playerBody.localRotation =
                playerBodyRotation * Quaternion.Euler(0, pose.Yaw, pose.Roll);
        }

        /// <summary>First run: when a car in the player's lane is about 1.7 s away, stop the road and
        /// ask for a tilt toward a lane that is free.</summary>
        void CheckLesson()
        {
            if (Simulation.PlayerMoves > 0)
            {
                FinishLesson();
                return;
            }
            if (Simulation.Elapsed > 30)
            {
                lessonPending = false;
                return;
            }
            if (Simulation.PlayerChanging)
                return;
            foreach (var c in Simulation.Cars)
            {
                if (
                    !c.Active
                    || c.Z < 8
                    || !(c.Lane == Simulation.PlayerLane || c.TargetLane == Simulation.PlayerLane)
                )
                    continue;
                float closing = (Simulation.PlayerSpeed - c.Speed) / 3.6f;
                if (closing <= .5f || c.Z / closing > 1.7f)
                    continue;
                int direction =
                    Simulation.LaneChangeSafe(-1, 0) ? -1
                    : Simulation.LaneChangeSafe(1, 0) ? 1
                    : 0;
                if (direction == 0)
                    return;
                LessonDirection = direction;
                LessonWaiting = true;
                ResetTilt();
                ui.Show("Driving");
                return;
            }
        }

        void FinishLesson()
        {
            LessonWaiting = lessonPending = false;
            PlayerPrefs.SetInt(LessonKey, 1);
            PlayerPrefs.Save();
        }
    }
}
