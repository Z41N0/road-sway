using System;
using System.Collections.Generic;

namespace RoadSway
{
    /// <summary>What a traffic car is doing: driving straight, blinking its indicator, or changing lane.</summary>
    public enum CarState
    {
        Cruising,
        Signaling,
        Changing,
    }

    /// <summary>What happened to the last lane-change request of the player's car.</summary>
    public enum PlayerMove
    {
        Accepted,
        Queued,
        Edge,
        Occupied,
        Unavailable,
    }

    /// <summary>One traffic car. Z is metres ahead of the player's car (negative: behind).</summary>
    public sealed class TrafficCar
    {
        /// <summary>This driver's own small offset from the lane speed (km/h).</summary>
        public float Drift;
        public int Slot;
        public int Id = -1;
        public int Lane;
        public int TargetLane;
        public int SignalDirection;
        public float X;
        public float Z;
        public float Speed;
        public float CruiseSpeed;
        public float Width;
        public float Length;
        public float StartX;
        public float ChangeTime;
        public float ChangeDuration;
        public float SignalTime;
        public float NextDecision;
        public float MinClearance;
        public bool Active;
        public bool Heavy;

        /// <summary>Which model and paint the car has (the same number looks the same; -1 unknown).</summary>
        public int Look = -1;
        public bool Passed;
        public CarState State;

        /// <summary>Current turn: the car leans into its lane change (degrees of yaw, for the view).</summary>
        public float Heading;

        /// <summary>True while the car is braking noticeably (for brake lights).</summary>
        public bool Braking;
    }

    /// <summary>The size of a car model, used to place it on the road.</summary>
    public readonly struct CarFootprint
    {
        public readonly float Width;
        public readonly float Length;
        public readonly bool Heavy;

        /// <summary>Which model and paint (cars with the same number look the same).</summary>
        public readonly int Look;

        public CarFootprint(float width, float length, bool heavy, int look = -1)
        {
            Width = width;
            Length = length;
            Heavy = heavy;
            Look = look;
        }
    }

    /// <summary>Sent when the player passes a car very closely.</summary>
    public readonly struct NearMissEvent
    {
        public readonly int Slot;
        public readonly int Combo;
        public readonly int Points;
        public readonly int Side;
        public readonly float Clearance;

        public NearMissEvent(int slot, int combo, int points, int side, float clearance)
        {
            Slot = slot;
            Combo = combo;
            Points = points;
            Side = side;
            Clearance = clearance;
        }
    }
}
