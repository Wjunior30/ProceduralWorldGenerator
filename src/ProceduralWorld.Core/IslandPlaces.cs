namespace ProceduralWorld.Core;

// Island places of interest (with WorldSettings.Regions). Between the settlements the island gets about two hundred
// small places, at least 260 m apart and clear of towns: a fort at every range pass, then candidates on a jittered
// grid in seeded order, kept only on dry, gentle ground off the trail beds. The kind follows the ground: wrecks on the
// shore, watchtowers on range crests, lookouts on the heights, camps and ruins along the trails, shrines by rivers,
// dens and ruins in the wild.
public sealed partial class TerrainGenerator
{
    private const int PlaceSpacing = 13, PlaceSiteClearance = 11, PlaceGrid = 5, MaximumPlaces = 240;

    private void GeneratePlaces(SurfaceMap map)
    {
        map.Places.Clear();
        if (map.Region == null) return;
        int n = map.Size; float sea = _settings.SeaLevel;
        var route = new bool[n * n];
        foreach (var link in map.RoadLinks) if (link.Cells != null) foreach (int c in link.Cells) if (!map.Ocean[c]) route[c] = true;
        var routeDistance = Distance(map, i => route[i]);
        var coastDistance = Distance(map, i => map.Ocean[i]);
        var riverDistance = Distance(map, i => map.WaterDepth[i] > 0 && !map.Ocean[i]);
        var land = Enumerable.Range(0, n * n).Where(i => !map.Ocean[i]).Select(i => map.Height[i]).OrderBy(h => h).ToArray();
        float high = land.Length > 0 ? land[(int)(land.Length * .85)] : sea;
        var accepted = new List<(int X, int Z)>();
        foreach (var mark in map.Landmarks) accepted.Add((mark.X, mark.Z)); // places keep their spacing from the landmarks too

        bool NearSite(int x, int z) => map.Sites.Any(s => (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < (s.Radius + PlaceSiteClearance) * (s.Radius + PlaceSiteClearance));
        bool Crowded(int x, int z) => accepted.Any(a => (a.X - x) * (a.X - x) + (a.Z - z) * (a.Z - z) < PlaceSpacing * PlaceSpacing);
        bool Suitable(int i, float steepest = .45f)
        {
            int x = i % n, z = i / n;
            return x > 2 && z > 2 && x < n - 3 && z < n - 3 && !map.Ocean[i] && map.WaterDepth[i] <= 0 && map.Slope[i] < steepest
                && map.Height[i] > sea + 3 && routeDistance[i] >= 1.5f && map.Region[i] != 255 && !NearSite(x, z) && !Crowded(x, z);
        }
        void Add(PlaceKind kind, int i) { accepted.Add((i % n, i / n)); map.Places.Add(new PlaceOfInterest(kind, i % n, i / n, map.Region[i])); }

        // A fort beside every pass: the nearest suitable cell within 8 cells (a little steeper ground allowed), off the trail bed.
        foreach (int pass in map.Passes)
        {
            int px = pass % n, pz = pass / n, best = -1; float bestD = float.MaxValue;
            for (int z = Math.Max(0, pz - 8); z <= Math.Min(n - 1, pz + 8); z++)
                for (int x = Math.Max(0, px - 8); x <= Math.Min(n - 1, px + 8); x++)
                {
                    int i = map.Index(x, z); float d = (x - px) * (x - px) + (z - pz) * (z - pz);
                    if (d < bestD && Suitable(i, .6f)) { bestD = d; best = i; }
                }
            if (best >= 0) Add(PlaceKind.PassFort, best);
        }
        // Everything else: a jittered grid in seeded order.
        var candidates = new List<int>();
        for (int gz = 0; gz < n; gz += PlaceGrid) for (int gx = 0; gx < n; gx += PlaceGrid)
        {
            ulong h = PositionalHash.Mix(Sub(71) ^ (ulong)(gz * n + gx));
            int x = Math.Min(n - 1, gx + (int)(h % PlaceGrid)), z = Math.Min(n - 1, gz + (int)((h >> 8) % PlaceGrid));
            candidates.Add(map.Index(x, z));
        }
        foreach (int i in candidates.OrderBy(i => PositionalHash.Mix(Sub(72) ^ (ulong)i)))
        {
            if (map.Places.Count >= MaximumPlaces) break;
            if (!Suitable(i)) continue;
            double roll = (PositionalHash.Mix(Sub(73) ^ (ulong)i) % 1000) / 999.0;
            PlaceKind kind =
                coastDistance[i] <= 2.5f ? (roll < .6 ? PlaceKind.Wreck : PlaceKind.Ruin)
                : map.RangeCrest != null && map.RangeCrest[i] > .3f ? (roll < .65 ? PlaceKind.Watchtower : PlaceKind.Lookout)
                : map.Height[i] >= high ? (roll < .6 ? PlaceKind.Lookout : PlaceKind.Watchtower)
                : routeDistance[i] <= 4 ? (roll < .55 ? PlaceKind.Camp : PlaceKind.Ruin)
                : riverDistance[i] <= 3 ? (roll < .6 ? PlaceKind.Shrine : PlaceKind.Camp)
                : roll < .4 ? PlaceKind.Den : roll < .8 ? PlaceKind.Ruin : PlaceKind.Shrine;
            Add(kind, i);
        }
    }
}
