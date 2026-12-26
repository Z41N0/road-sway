using System;
using System.Collections.Generic;

namespace RoadSway
{
    /// <summary>Endless highway traffic in the style of an overtaking rider: the player's car
    /// changes lanes one at a time (tilt-steered), every other car drives on its own at its own
    /// speed, follows the car ahead and changes lanes at random after signalling. A road guard
    /// keeps a way through open (it never removes the need to steer, only impossible walls).</summary>
    public sealed partial class TrafficSimulation
    {
        public const int LaneCount = 3;
        public const float LaneWidth = 3.6f;
        public const float PlayerWidth = 1.9f;
        public const float PlayerLength = 4.45f;
        public const float SpawnNear = 300;
        public const float SpawnFar = 360;
        public const float DespawnBehind = -30;

        /// <summary>Side clearance (metres) that counts as a near miss.</summary>
        public const float NearMissClearance = .9f;
        public const float ComboWindow = 3.5f;

        /// <summary>The guard only touches distant cars: at least this far ahead, or this many seconds
        /// from the player, where a correction reads as ordinary driving.</summary>
        public const float GuardReach = 75;
        public const float GuardTime = 3.2f;

        public bool IsFar(TrafficCar c)
        {
            if (c.Z >= GuardReach)
                return true;
            float closing = (PlayerSpeed - c.Speed) / 3.6f;
            return c.Z > 25 && closing > .1f && c.Z / closing >= GuardTime;
        }

        /// <summary>Seconds the player's car takes to move one lane over.</summary>
        public float PlayerChangeDuration = .32f;

        /// <summary>A request into a lane that is still occupied waits this long for it to clear.</summary>
        public const float SteeringGrace = .15f;
        public readonly List<TrafficCar> Cars = new List<TrafficCar>(48);
        public float PlayerX;
        public float PlayerLateralVelocity;
        public float PlayerSpeed = Difficulty.LaunchSpeed;

        /// <summary>The player's lane (the destination while a lane change is under way).</summary>
        public int PlayerLane = 1;
        public bool PlayerChanging { get; private set; }
        public float PlayerTargetX
        {
            get { return LaneX(PlayerLane); }
        }
        public PlayerMove LastHeroMove;
        public int PlayerMoves;

        /// <summary>A lane change was refused because the lane beside stayed occupied (direction).</summary>
        public Action<int> PlayerMoveRefused;

        /// <summary>A lane change of the player's car actually started (direction).</summary>
        public Action<int> PlayerMoveStarted;
        float playerStartX;
        float playerChangeTime;
        float playerGrace;
        int queuedDirection;

        /// <summary>A lane change held to run after the current one (-1/0/1).</summary>
        public int QueuedDirection
        {
            get { return queuedDirection; }
        }

        /// <summary>Drops a held lane change (the player no longer wants it).</summary>
        public void CancelQueuedLaneChange()
        {
            queuedDirection = 0;
        }

        public float Elapsed;
        public float Distance;
        public float TopSpeed;
        public long Score;
        public int NearMisses;
        public int Combo;
        public int BestCombo;
        public int Overtakes;
        public int CrashSlot = -1;
        public float ComboTime;
        public bool Running;
        public bool Crashed;

        /// <summary>Statistics for tests and captures.</summary>
        public int LaneChanges;
        public int GuardFixes;
        public int GuardFailures;
        public int Spawns;
        public int Pairs;
        public Action<NearMissEvent> NearMiss;
        public Action Crash;

        /// <summary>Tests can freeze the speed ramp.</summary>
        public float? FixedHeroSpeed;
        public float Pressure
        {
            get { return Difficulty.Pressure(Elapsed); }
        }
        public int ActiveCars
        {
            get
            {
                int n = 0;
                foreach (var c in Cars)
                    if (c.Active)
                        n++;
                return n;
            }
        }

        Random random = new Random(1);
        int nextId;
        float guardTimer;
        float spawnTimer;
        float scoreCarry;

        /// <summary>The guard demands more room than a player needs (slower lane change, wider
        /// berth), so a road it accepts still has slack for real reactions.</summary>
        readonly RoutePlanner guardPlanner = new RoutePlanner
        {
            LaneChangeTime = .5f,
            Margin = 1.4f,
        };

        public static float LaneX(int lane)
        {
            return (lane - 1) * LaneWidth;
        }

        public static int NearestLane(float x)
        {
            return Math.Max(0, Math.Min(LaneCount - 1, (int)Math.Round(x / LaneWidth) + 1));
        }

        public void Configure(IList<CarFootprint> slots)
        {
            Cars.Clear();
            for (int i = 0; i < slots.Count; i++)
                Cars.Add(
                    new TrafficCar
                    {
                        Slot = i,
                        Width = slots[i].Width,
                        Length = slots[i].Length,
                        Heavy = slots[i].Heavy,
                        Look = slots[i].Look,
                    }
                );
        }

        public void Start(int seed)
        {
            random = new Random(seed);
            foreach (var c in Cars)
            {
                c.Active = false;
                c.Id = -1;
            }
            nextId = 0;
            PlayerX = PlayerLateralVelocity = 0;
            PlayerLane = 1;
            PlayerChanging = false;
            queuedDirection = 0;
            PlayerMoves = 0;
            playerStartX = playerChangeTime = playerGrace = 0;
            LastHeroMove = PlayerMove.Accepted;
            PlayerSpeed = FixedHeroSpeed ?? Difficulty.LaunchSpeed;
            Elapsed = Distance = TopSpeed = ComboTime = scoreCarry = 0;
            Score = 0;
            NearMisses = Combo = BestCombo = Overtakes = 0;
            CrashSlot = -1;
            LaneChanges = GuardFixes = GuardFailures = Spawns = Pairs = 0;
            guardTimer = spawnTimer = 0;
            Running = true;
            Crashed = false;
        }

        /// <summary>The opening road: a handful of cars spread out ahead, the first one in the
        /// player's lane a few seconds away so the run starts with a decision.</summary>
        public void Populate(int count)
        {
            // The first car sits in the player's lane a few seconds ahead (the run opens with a
            // decision); then the steady flow is laid out up to the haze.
            if (TrySpawn(1, 70, false) < 0)
                return;
            for (int i = 0; i < 40 && ActiveCars < count + 12; i++)
                if (!SpawnRow(false))
                    break;
        }

        /// <summary>Move the player's car one lane left (-1) or right (1). During a lane change the
        /// request is held and runs straight after; into an occupied lane it waits a moment for
        /// the lane to clear, then is refused (<see cref="PlayerMoveRefused"/>).</summary>
        public bool RequestLaneChange(int direction)
        {
            if (!Running || Math.Abs(direction) != 1)
            {
                LastHeroMove = PlayerMove.Unavailable;
                return false;
            }
            int destination = PlayerLane + direction;
            if (destination < 0 || destination >= LaneCount)
            {
                LastHeroMove = PlayerMove.Edge;
                return false;
            }
            if (queuedDirection != 0)
            {
                LastHeroMove = PlayerMove.Queued;
                return false;
            }
            if (PlayerChanging)
            {
                queuedDirection = direction;
                playerGrace = SteeringGrace;
                LastHeroMove = PlayerMove.Queued;
                return true;
            }
            if (LaneChangeSafe(direction, 0))
            {
                StartHeroChange(direction);
                LastHeroMove = PlayerMove.Accepted;
                return true;
            }
            if (LaneChangeSafe(direction, SteeringGrace))
            {
                queuedDirection = direction;
                playerGrace = SteeringGrace;
                LastHeroMove = PlayerMove.Queued;
                return true;
            }
            LastHeroMove = PlayerMove.Occupied;
            return false;
        }

        void StartHeroChange(int direction)
        {
            PlayerLane += direction;
            playerStartX = PlayerX;
            playerChangeTime = 0;
            PlayerChanging = true;
            PlayerMoves++;
            PlayerMoveStarted?.Invoke(direction);
        }

        /// <summary>True if moving one lane over (starting after <paramref name="delay"/> seconds)
        /// would not run into a car in or entering that lane. Cars in the current lane are the
        /// player's own to dodge.</summary>
        public bool LaneChangeSafe(int direction, float delay)
        {
            int destination = PlayerLane + direction;
            if (destination < 0 || destination >= LaneCount)
                return false;
            float target = LaneX(destination);
            float window = delay + PlayerChangeDuration + .1f;
            const int samples = 24;
            foreach (var c in Cars)
            {
                if (!c.Active || Math.Abs(c.Z) > 140 || !Occupies(c, destination))
                    continue;
                float closing = (c.Speed - PlayerSpeed) / 3.6f;
                float halfWidth = (PlayerWidth + c.Width) * .5f + .15f;
                float halfLength = (PlayerLength + c.Length) * .5f + .7f;
                float previousX = PlayerX - c.X;
                float previousZ = -c.Z;
                for (int s = 1; s <= samples; s++)
                {
                    float t = window * s / samples;
                    float x =
                        Lerp(PlayerX, target, Ease((t - delay) / PlayerChangeDuration))
                        - FutureX(c, t);
                    float z = -(c.Z + closing * t);
                    if (RoadMath.SweptHit(previousX, previousZ, x, z, halfWidth, halfLength))
                        return false;
                    previousX = x;
                    previousZ = z;
                }
            }
            return true;
        }

        static float FutureX(TrafficCar c, float t)
        {
            if (c.State == CarState.Changing)
                return Lerp(
                    c.StartX,
                    LaneX(c.TargetLane),
                    Ease((c.ChangeTime + t) / c.ChangeDuration)
                );
            if (c.State == CarState.Signaling && t > c.SignalTime)
                return Lerp(c.X, LaneX(c.TargetLane), Ease((t - c.SignalTime) / c.ChangeDuration));
            return c.X;
        }

        public void Step(float seconds)
        {
            if (!Running || float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0)
                return;
            while (seconds > 1e-6f && Running)
            {
                float h = Math.Min(seconds, 1f / 120);
                seconds -= h;
                StepOnce(h);
            }
        }

        void StepOnce(float h)
        {
            Elapsed += h;
            PlayerSpeed = FixedHeroSpeed ?? Difficulty.PlayerSpeed(Elapsed);
            TopSpeed = Math.Max(TopSpeed, PlayerSpeed);
            StepHero(h);
            float pressure = Pressure;
            StepDrivers(h, pressure);
            StepFollowing(h);
            float playerDistance = PlayerSpeed / 3.6f * h;
            for (int i = 0; i < Cars.Count; i++)
            {
                var c = Cars[i];
                if (!c.Active)
                    continue;
                c.Z += c.Speed / 3.6f * h - playerDistance;
                if (c.State == CarState.Changing)
                {
                    c.ChangeTime += h;
                    float p = Ease(c.ChangeTime / c.ChangeDuration);
                    float previous = c.X;
                    c.X = Lerp(c.StartX, LaneX(c.TargetLane), p);
                    c.Heading = (float)(
                        Math.Atan2((c.X - previous) / h, Math.Max(3, c.Speed / 3.6f))
                        * 180
                        / Math.PI
                    );
                    if (c.ChangeTime >= c.ChangeDuration)
                    {
                        c.Lane = c.TargetLane;
                        c.X = LaneX(c.Lane);
                        c.State = CarState.Cruising;
                        c.SignalDirection = 0;
                        c.Heading = 0;
                        c.CruiseSpeed = Difficulty.LaneSpeed(c.Lane) + c.Drift;
                    }
                }
                if (Contact(c))
                {
                    Running = false;
                    Crashed = true;
                    CrashSlot = i;
                    Crash?.Invoke();
                    return;
                }
                TrackPass(i, c);
                if (c.Z < DespawnBehind)
                    c.Active = false;
            }
            Distance += playerDistance;
            if (ComboTime > 0)
            {
                ComboTime -= h;
                if (ComboTime <= 0)
                    Combo = 0;
            }
            // Points per metre grow with speed: risk at 250 km/h is worth twice the cruise.
            scoreCarry += playerDistance * (1 + Math.Max(0, PlayerSpeed - 150) / 100);
            if (scoreCarry >= 1)
            {
                long whole = (long)scoreCarry;
                Score += whole;
                scoreCarry -= whole;
            }
            if (!AutoTraffic)
                return;
            spawnTimer -= h;
            if (spawnTimer <= 0)
            {
                spawnTimer = .2f;
                SpawnTraffic();
            }
            guardTimer -= h;
            if (guardTimer <= 0)
            {
                guardTimer = .2f;
                Guard();
            }
        }

        void StepHero(float h)
        {
            float before = PlayerX;
            if (!PlayerChanging && queuedDirection != 0)
            {
                int direction = queuedDirection;
                int destination = PlayerLane + direction;
                if (destination < 0 || destination >= LaneCount)
                    queuedDirection = 0;
                else if (LaneChangeSafe(direction, 0))
                {
                    queuedDirection = 0;
                    StartHeroChange(direction);
                    LastHeroMove = PlayerMove.Accepted;
                }
                else
                {
                    playerGrace -= h;
                    if (playerGrace <= 0)
                    {
                        queuedDirection = 0;
                        LastHeroMove = PlayerMove.Occupied;
                        PlayerMoveRefused?.Invoke(direction);
                    }
                }
            }
            if (PlayerChanging)
            {
                playerChangeTime += h;
                PlayerX = Lerp(
                    playerStartX,
                    LaneX(PlayerLane),
                    Ease(playerChangeTime / PlayerChangeDuration)
                );
                if (playerChangeTime >= PlayerChangeDuration)
                {
                    PlayerChanging = false;
                    PlayerX = LaneX(PlayerLane);
                }
            }
            PlayerLateralVelocity = (PlayerX - before) / h;
        }

        bool Contact(TrafficCar c)
        {
            // A few centimetres of forgiveness: a visible gap always means survival.
            return Math.Abs(c.X - PlayerX) < (c.Width + PlayerWidth) * .5f - .08f
                && Math.Abs(c.Z) < (c.Length + PlayerLength) * .5f - .12f;
        }

        void TrackPass(int index, TrafficCar c)
        {
            float half = (c.Length + PlayerLength) * .5f;
            if (Math.Abs(c.Z) < half)
                c.MinClearance = Math.Min(
                    c.MinClearance,
                    Math.Abs(c.X - PlayerX) - (c.Width + PlayerWidth) * .5f
                );
            if (c.Passed || c.Z > -half)
                return;
            c.Passed = true;
            Overtakes++;
            if (c.MinClearance >= NearMissClearance)
                return;
            Combo = ComboTime > 0 ? Combo + 1 : 1;
            ComboTime = ComboWindow;
            BestCombo = Math.Max(BestCombo, Combo);
            NearMisses++;
            int points = (int)Math.Round(5 * Math.Min(Combo, 10) * PlayerSpeed / 100) * 10;
            Score += points;
            NearMiss?.Invoke(
                new NearMissEvent(
                    index,
                    Combo,
                    points,
                    c.X > PlayerX ? 1 : -1,
                    Math.Max(0, c.MinClearance)
                )
            );
        }

        internal static float Ease(float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }

        static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }
    }
}
