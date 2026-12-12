using UnityEngine;

namespace LabyrinthOfEndless.Notes
{
    /// <summary>
    /// One place in a region that may hold a page. Everything here is in region space and is
    /// worked out from the region's plan alone, so the same world seed gives the same places
    /// however the region is streamed in and wherever the origin lies.
    /// </summary>
    public readonly struct NoteSite
    {
        public NoteSite(long id, NoteSiteKind kind, Vector2Int region, Vector2Int fragment, Vector3[] candidates, float yaw)
        {
            Id = id;
            Kind = kind;
            Region = region;
            Fragment = fragment;
            Candidates = candidates;
            Yaw = yaw;
        }

        /// <summary>Stable identity: the region in the same bit layout as <c>WorldSpot.Id</c>, kind 3 for notes.</summary>
        public long Id { get; }

        public NoteSiteKind Kind { get; }

        public Vector2Int Region { get; }

        /// <summary>The fragment whose ground and props the page lies on.</summary>
        public Vector2Int Fragment { get; }

        /// <summary>Region-space ground points to try in order; the first clear one is used.</summary>
        public Vector3[] Candidates { get; }

        /// <summary>Turn of the sheet around the vertical, degrees.</summary>
        public float Yaw { get; }

        /// <summary>Region depth for choosing the page: gates passed toward the Beacon.</summary>
        public int Depth => Mathf.Max(0, Region.y);
    }
}
