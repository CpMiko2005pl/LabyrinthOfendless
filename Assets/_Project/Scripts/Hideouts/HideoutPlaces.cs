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
            WorldChanges.Register(WorldChangeKind.HideoutDoor, ApplyShared, HandleShared, CollectShared);
        }

        // ---- Co-op (docs/multiplayer.md): doors are shared. Empty in single player. ----

        // Last state each door got from the shared world, also for doors not hung here yet.
        private static readonly Dictionary<long, HideoutDoorState> s_shared = new Dictionary<long, HideoutDoorState>();

        /// <summary>A player or an enemy moved a door on this computer: tell the others (client: ask the host).</summary>
        public static void Report(HideoutDoor door, int player)
        {
            var change = new WorldChange(WorldChangeKind.HideoutDoor, door.HideoutId, (int)door.State, player: player);
            if (WorldChanges.Submit(change))
            {
                s_shared[door.HideoutId] = door.State;
                WorldChanges.Report(change);
            }
        }

        private static void ApplyShared(WorldChange change)
        {
            if (change.Value < (int)HideoutDoorState.Closed || change.Value > (int)HideoutDoorState.Barred)
            {
                return;
            }

            var state = (HideoutDoorState)change.Value;
            s_shared[change.Id] = state;
            if (s_byId.TryGetValue(change.Id, out HideoutDoor door) && door != null && door.State != state)
            {
                door.Apply(state);
            }
        }

        private static bool HandleShared(WorldChange request)
        {
            if (request.Value < (int)HideoutDoorState.Closed || request.Value > (int)HideoutDoorState.Barred)
            {
                return false;
            }

            ApplyShared(request);
            WorldChanges.Report(request);
            return true;
        }

        private static void CollectShared(List<WorldChange> into)
        {
            foreach (KeyValuePair<long, HideoutDoor> pair in s_byId)
            {
                if (pair.Value != null && pair.Value.State != HideoutDoorState.Closed)
                {
                    into.Add(new WorldChange(WorldChangeKind.HideoutDoor, pair.Key, (int)pair.Value.State));
                }
            }

            foreach (KeyValuePair<long, HideoutDoorState> pair in s_shared)
            {
                if (!s_byId.ContainsKey(pair.Key) && pair.Value != HideoutDoorState.Closed)
                {
                    into.Add(new WorldChange(WorldChangeKind.HideoutDoor, pair.Key, (int)pair.Value));
                }
            }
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
                if (s_shared.TryGetValue(id, out HideoutDoorState shared) && door.State != shared)
                {
                    door.Apply(shared);
                }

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
            s_shared.Clear();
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
