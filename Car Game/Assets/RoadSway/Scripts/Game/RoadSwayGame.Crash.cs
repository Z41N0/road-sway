using System;
using System.Collections;
using UnityEngine;

namespace RoadSway
{
    /// <summary>Near misses and the crash: slow motion, sparks, spin, then the results card.</summary>
    public sealed partial class RoadSwayGame
    {
        void OnNearMiss(NearMissEvent e)
        {
            Haptics.NearMiss(e.Combo);
        }

        void OnCrash()
        {
            shake = impactShake;
            sound.Crash();
            Haptics.Crash();
        }

        /// <summary>The hit: a moment of slow motion, sparks and debris at the point of contact, the
        /// car is knocked sideways into a spin (spring-damped, a little overshoot) with a small hop,
        /// the car that was hit is shunted on and slews the other way, and every driver brakes
        /// while the camera swings round to look at the wreck.</summary>
        void BeginCrash()
        {
            ScreenState = "Crashing";
            crashTime = 0;
            crashSpeed = SpeedKmh;
            crashX = crashRoad = 0;
            crashYaw = crashYawVelocity = 0;
            steeringRebound.Reset();
            ApplySteeringFeedback(0);
            crashEffects.SetNight(world.NightAmount);
            int slot = Simulation.CrashSlot;
            var hit = slot >= 0 ? Simulation.Cars[slot] : null;
            float dx = hit != null ? Simulation.PlayerX - hit.X : 0;
            crashSide = dx >= 0 ? 1 : -1;
            if (Mathf.Abs(dx) < .15f)
                crashSide = UnityEngine.Random.value < .5f ? -1 : 1;
            crashFront = hit == null || hit.Z > 0;
            // Square rear-end hits spin less than glancing ones.
            float glance = Mathf.Clamp01(Mathf.Abs(dx) / 2.2f);
            crashSpinTarget = crashSide * Mathf.Lerp(38, 72, glance) * (crashFront ? 1 : -1);
            crashYawVelocity = crashSpinTarget * 2.2f;
            crashSlide = crashSide * (3.2f + 2.6f * glance);
            crashHitYaw = -Mathf.Sign(crashSpinTarget) * Mathf.Lerp(9, 22, glance);
            if (hit != null)
            {
                // The car in front is shunted forward by the impact.
                if (crashFront)
                    hit.Speed = Mathf.Max(hit.Speed, crashSpeed * .85f);
                float contactZ = Mathf.Clamp(
                    hit.Z - Mathf.Sign(hit.Z) * hit.Length * .5f,
                    -TrafficSimulation.PlayerLength * .5f,
                    TrafficSimulation.PlayerLength * .5f
                );
                var point = new Vector3((Simulation.PlayerX + hit.X) * .5f, .55f, contactZ);
                crashEffects.Impact(
                    point,
                    new Vector3(crashSide, 0, crashFront ? -.4f : .4f).normalized
                );
            }
            // Lamps go dark for the crash: no blinking, and nothing left hanging beside a car
            // that slews round.
            foreach (var v in visuals)
                v.LampsOff = true;
            ui.Show("Crashing");
        }

        /// <summary>No car ends up inside the spinning wreck: the car that was hit (or any car level
        /// with it) is moved clear ahead, and cars arriving from behind stop short of it.</summary>
        void KeepClear(float x)
        {
            float yaw = crashYaw * Mathf.Deg2Rad;
            float cos = Mathf.Abs(Mathf.Cos(yaw));
            float sin = Mathf.Abs(Mathf.Sin(yaw));
            float halfX =
                (TrafficSimulation.PlayerWidth * cos + TrafficSimulation.PlayerLength * sin) * .5f;
            float halfZ =
                (TrafficSimulation.PlayerWidth * sin + TrafficSimulation.PlayerLength * cos) * .5f;
            foreach (var c in Simulation.Cars)
            {
                if (!c.Active || Mathf.Abs(c.X - x) >= halfX + c.Width * .5f + .1f)
                    continue;
                float reach = halfZ + c.Length * .5f + .15f;
                if (c.Z >= 0 && c.Z < reach)
                    c.Z = reach;
                else if (c.Z < 0 && c.Z > -reach)
                {
                    c.Z = -reach;
                    c.Speed = 0;
                }
            }
        }

        /// <summary>Real time since the hit, warped: the first moments play in slow motion.</summary>
        float CrashWarp
        {
            get { return Mathf.Lerp(.22f, 1, Mathf.SmoothStep(0, 1, (crashTime - .06f) / .8f)); }
        }

        void StepCrash(float dt)
        {
            crashTime += dt;
            float warp = CrashWarp;
            float h = dt * warp;
            float before = crashSpeed;
            crashSpeed = Mathf.MoveTowards(crashSpeed, 0, h * 165);
            float playerTravel = (before + crashSpeed) * .5f / 3.6f * h;
            int hitSlot = Simulation.CrashSlot;
            for (int i = 0; i < Simulation.Cars.Count; i++)
            {
                var c = Simulation.Cars[i];
                if (!c.Active)
                    continue;
                bool isHit = c.Slot == hitSlot;
                c.Speed = Mathf.MoveTowards(c.Speed, 0, h * (isHit ? 26 : 55));
                c.Z += c.Speed / 3.6f * h - playerTravel;
                c.Braking = true;
                if (i < visuals.Length)
                {
                    if (isHit)
                        visuals[i].CrashYaw = Mathf.Lerp(
                            visuals[i].CrashYaw,
                            crashHitYaw,
                            1 - Mathf.Exp(-h * 5)
                        );
                }
            }
            roadOffset += playerTravel;
            crashRoad += playerTravel;
            world.Step(roadOffset + Simulation.Distance);
            SpeedKmh = crashSpeed;
            // Sideways slide away from the impact (stopped by the barriers), spring-damped spin.
            crashX += crashSlide * h;
            crashSlide *= Mathf.Exp(-h * 2.4f);
            float x = Mathf.Clamp(Simulation.PlayerX + crashX, -5.3f, 5.3f);
            crashX = x - Simulation.PlayerX;
            crashYawVelocity += (42 * (crashSpinTarget - crashYaw) - 8.5f * crashYawVelocity) * h;
            crashYaw += crashYawVelocity * h;
            KeepClear(x);
            float t = crashTime;
            float hop = t < .34f ? Mathf.Sin(t / .34f * Mathf.PI) * .13f : 0;
            float pitch = (crashFront ? -1 : 1) * 5 * Mathf.Exp(-t * 5) * Mathf.Cos(t * 15);
            float roll = -crashSide * 6 * Mathf.Exp(-t * 3) * Mathf.Sin(t * 13 + .3f);
            player.localPosition = new Vector3(x, hop, 0);
            player.localRotation = Quaternion.Euler(0, crashYaw, 0);
            playerBody.localRotation = playerBodyRotation * Quaternion.Euler(pitch, 0, roll);
            // Tyre smoke while the car is sliding and turning.
            float scrub =
                Mathf.Clamp01(Mathf.Abs(crashYawVelocity) / 90 + Mathf.Abs(crashSlide) / 4)
                * Mathf.Clamp01(crashSpeed / 40 + .3f);
            if (t < 1.4f && scrub > .05f)
            {
                var rear =
                    player.localPosition + player.localRotation * new Vector3(0, .25f, -1.5f);
                crashEffects.Smoke(rear, 70 * scrub, dt);
            }
            crashEffects.Follow(crashRoad, warp);
            // As the car comes to rest, grey smoke curls up from its bonnet.
            var bonnet = player.localPosition + player.localRotation * new Vector3(0, .85f, 1.25f);
            crashEffects.EngineSmoke(bonnet, t - .7f, dt);
            if (crashTime < CrashLength)
                return;
            NewRecord = Simulation.Distance > BestDistance;
            PlayerPrefs.SetFloat(
                Key + "BestDistance",
                Mathf.Max(BestDistance, Simulation.Distance)
            );
            PlayerPrefs.Save();
            OnlineLeaderboard.SubmitBest(BestDistance);
            ScreenState = "Results";
            ui.ShowResults(NewRecord);
            if (NewRecord)
                sound.Record();
        }
    }
}
