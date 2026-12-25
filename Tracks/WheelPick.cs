using System;
using System.Collections.Generic;

namespace Tracks
{
    // Picking a track's wheels. Wheels on one axle go in and out together: one of them stands in the list for all, and in flight the others join it (Track.AddBeside).
    internal static class WheelPick
    {
        // The entry of this wheel, or of one on its axle; below 0 if none is picked.
        public static int Find(IReadOnlyList<TrackWheel> wheels, int id, Func<int, int, bool> sameAxle)
        {
            int beside = -1;
            for (int i = 0; i < wheels.Count; i++)
            {
                if (wheels[i].Id == id) return i;
                if (beside < 0 && sameAxle(wheels[i].Id, id)) beside = i;
            }
            return beside;
        }

        // A click on a wheel, or on a point of its rim (side 0 to 3).
        public static void Click(List<TrackWheel> wheels, int id, int side, Func<int, int, bool> sameAxle)
        {
            int at = Find(wheels, id, sameAxle);
            if (side < 0)
            {
                if (at >= 0) wheels.RemoveAll(w => w.Id == id || sameAxle(w.Id, id));
                else wheels.Add(new TrackWheel { Id = id });
                return;
            }
            if (at < 0)
            {
                at = wheels.Count;
                wheels.Add(new TrackWheel { Id = id });
            }
            TrackWheel wheel = wheels[at];
            wheel.Touch ^= (TrackPath.Sides)(1 << side);
            wheels[at] = wheel;
        }
    }
}
