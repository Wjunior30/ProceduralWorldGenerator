namespace ProceduralWorld.Core;

// Island landmarks (with WorldSettings.Regions): one per region, chosen to be seen from afar. On the massif, its
// summit; elsewhere the cell that stands highest above its surroundings (600 m around), off the range crests, at
// least 300 m from towns, on ground no steeper than 0.6. The game gives each relief its own form (an old tower on
// the plains, a stone arch on the plateau, spires on rugged hills, a monolith ring on rolling hills, a cairn on the summit).
public sealed partial class TerrainGenerator
{
    private const int LandmarkSiteClearance = 15, LandmarkWindow = 15;

    private void GenerateLandmarks(SurfaceMap map)
    {
        map.Landmarks.Clear();
        if (map.Region == null) return;
        int n = map.Size;
        // Mean height in a window (summed-area table): prominence = height above the surroundings.
        var sum = new double[(n + 1) * (n + 1)];
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
            sum[(z + 1) * (n + 1) + x + 1] = map.Height[map.Index(x, z)] + sum[z * (n + 1) + x + 1] + sum[(z + 1) * (n + 1) + x] - sum[z * (n + 1) + x];
        double Mean(int x, int z)
        {
            int x0 = Math.Max(0, x - LandmarkWindow), z0 = Math.Max(0, z - LandmarkWindow), x1 = Math.Min(n, x + LandmarkWindow + 1), z1 = Math.Min(n, z + LandmarkWindow + 1);
            return (sum[z1 * (n + 1) + x1] - sum[z0 * (n + 1) + x1] - sum[z1 * (n + 1) + x0] + sum[z0 * (n + 1) + x0]) / ((x1 - x0) * (z1 - z0));
        }
        foreach (var region in map.RegionList)
        {
            int best = -1; double bestScore = double.MinValue;
            for (int z = 3; z < n - 3; z++) for (int x = 3; x < n - 3; x++)
            {
                int i = map.Index(x, z);
                if (map.Region[i] != region.Id || map.Ocean[i] || map.WaterDepth[i] > 0 || map.Slope[i] > .6f) continue;
                if (region.Id != 0 && map.RangeCrest != null && map.RangeCrest[i] > .25f) continue;
                if (map.Sites.Any(s => (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < (s.Radius + LandmarkSiteClearance) * (s.Radius + LandmarkSiteClearance))) continue;
                double score = region.Id == 0 ? map.Height[i] : map.Height[i] - Mean(x, z);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            if (best >= 0) map.Landmarks.Add(new Landmark(region.Id, region.Relief, best % n, best / n));
        }
    }
}
