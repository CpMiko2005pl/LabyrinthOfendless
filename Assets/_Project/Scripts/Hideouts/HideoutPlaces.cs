using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Save;
using UnityEngine;

namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>Hangs one door in each doorway the world reports.</summary>
    public static class HideoutPlaces
    {
        private static readonly Dictionary<long, HideoutDoor> s_byId = new Dictionary<long, HideoutDoor>();
        private static readonly List<long> s_stale = new List<long>();

        // "Kontynuuj" bars the saved door, which may not hang yet when the player is placed.
        private static long s_barWhenHung;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            WorldEvents.AreaChanged -= Sync;
            WorldEvents.AreaChanged += Sync;
            WorldEvents.Unloaded -= Clear;
            WorldEvents.Unloaded += Clear;
            SaveContinue.BarSavedDoor = Bar;
        }

        private static void Bar(long hideoutId)
        {
            IReadOnlyList<HideoutDoor> doors = HideoutDoor.All;
            for (int i = 0; i < doors.Count; i++)
            {
                HideoutDoor door = doors[i];
                if (door != null && door.HideoutId == hideoutId)
                {
                    if (door.State != HideoutDoorState.Barred)
                    {
                        door.Apply(HideoutDoorState.Barred);
                    }

                    s_barWhenHung = 0;
                    return;
                }
            }

            s_barWhenHung = hideoutId;
        }

        public static void Sync()
        {
            IWorld world = WorldEvents.Current;
            if (world == null)
            {
                return;
            }

            IReadOnlyList<WorldHideout> hideouts = world.Hideouts;
            s_stale.Clear();
            foreach (KeyValuePair<long, HideoutDoor> pair in s_byId)
            {
                s_stale.Add(pair.Key);
            }

            for (int i = 0; i < hideouts.Count; i++)
            {
                WorldHideout hideout = hideouts[i];
                long id = hideout.Spot.Id;
                s_stale.Remove(id);
                // A door destroyed with its scene (a new run) is hung again.
                if (s_byId.TryGetValue(id, out HideoutDoor hung) && hung != null)
                {
                    continue;
                }

                HideoutDoor door = Hang(hideout);
                s_byId[id] = door;
                if (id == s_barWhenHung && id != 0)
                {
                    door.Apply(HideoutDoorState.Barred);
                    s_barWhenHung = 0;
                }
            }

            for (int i = 0; i < s_stale.Count; i++)
            {
                long id = s_stale[i];
                if (s_byId.TryGetValue(id, out HideoutDoor door) && door != null)
                {
                    Object.Destroy(door.gameObject);
                }

                s_byId.Remove(id);
            }
        }

        public static void Clear()
        {
            foreach (HideoutDoor door in s_byId.Values)
            {
                if (door != null)
                {
                    Object.Destroy(door.gameObject);
                }
            }

            s_byId.Clear();
        }

        private static HideoutDoor Hang(WorldHideout hideout)
        {
            Vector3 outward = hideout.DoorOutward;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.0001f)
            {
                outward = Vector3.forward;
            }

            outward.Normalize();
            // The door stands in the middle of the opening; it puts its own hinge on the right jamb.
            return HideoutDoor.Create(hideout.DoorPosition, Quaternion.LookRotation(outward, Vector3.up),
                hideout.Spot.Id, hideout.DoorWidth, hideout.DoorHeight);
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_byId.Clear();
            s_stale.Clear();
            s_barWhenHung = 0;
        }
    }
}
