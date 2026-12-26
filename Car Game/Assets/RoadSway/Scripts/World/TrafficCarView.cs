using System.Collections.Generic;
using UnityEngine;

namespace RoadSway
{
    /// <summary>One pooled traffic car: follows its simulated position, leans into lane changes
    /// and brightens its rear lamps when braking. (Cars have no blinking turn signals.)</summary>
    public sealed class TrafficCarView : MonoBehaviour
    {
        /// <summary>Width and length of the car's body (metres).</summary>
        public Vector2 Dimensions { get; private set; }

        /// <summary>A truck or a bus.</summary>
        public bool Heavy { get; private set; }

        /// <summary>The same number for cars that look the same (same model and colour).</summary>
        public int Look { get; private set; }

        /// <summary>Crash: brake lamps off for every car.</summary>
        public bool LampsOff;

        /// <summary>Crash: extra yaw (degrees) for a car that was hit.</summary>
        public float CrashYaw;
        Transform body;
        float heading;
        int lastId = -1;
        Quaternion bodyRotation;
        Vector3 bodyPosition;

        // The rear lamps: every part of the model that uses the tail-lamp material.
        readonly List<Renderer> lampRenderers = new List<Renderer>();
        readonly List<int> lampSlots = new List<int>();
        Material tailLamp;
        Material brakeLamp;
        bool brakeLampsOn;

        public void Build(Vector2 size, bool heavy, int look, Material tail, Material brake)
        {
            Dimensions = size;
            Heavy = heavy;
            Look = look;
            tailLamp = tail;
            brakeLamp = brake;
            body = transform.GetChild(0);
            bodyRotation = body.localRotation;
            bodyPosition = body.localPosition;
            foreach (var renderer in body.GetComponentsInChildren<Renderer>(true))
            {
                int slot = System.Array.IndexOf(renderer.sharedMaterials, tail);
                if (slot < 0)
                    continue;
                lampRenderers.Add(renderer);
                lampSlots.Add(slot);
            }
            Clear();
        }

        public void Sync(TrafficCar car, bool paused)
        {
            if (lastId != car.Id)
            {
                Clear();
                lastId = car.Id;
            }
            transform.localPosition = new Vector3(car.X, 0, car.Z);
            float dt = paused ? 0 : Time.unscaledDeltaTime;
            float wanted = car.State == CarState.Changing ? Mathf.Clamp(car.Heading, -12, 12) : 0;
            heading = Mathf.Lerp(heading, wanted, 1 - Mathf.Exp(-dt * 12));
            body.localRotation =
                Quaternion.Euler(0, heading + CrashYaw, -heading * .06f) * bodyRotation;
            ShowBrakeLamps(car.Braking && !LampsOff);
        }

        /// <summary>Swaps the rear lamps between their normal red and the bright braking red.</summary>
        void ShowBrakeLamps(bool on)
        {
            if (on == brakeLampsOn)
                return;
            brakeLampsOn = on;
            for (int i = 0; i < lampRenderers.Count; i++)
            {
                var slots = lampRenderers[i].sharedMaterials;
                slots[lampSlots[i]] = on ? brakeLamp : tailLamp;
                lampRenderers[i].sharedMaterials = slots;
            }
        }

        public void Clear()
        {
            heading = CrashYaw = 0;
            LampsOff = false;
            ShowBrakeLamps(false);
            if (body != null)
            {
                body.localRotation = bodyRotation;
                body.localPosition = bodyPosition;
            }
        }
    }
}
