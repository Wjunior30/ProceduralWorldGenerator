namespace ProceduralWorld.Core;

// Climate coherence (WorldSettings.CoherentClimate, island style). Off: none of this runs and the output is bit-for-bit
// the earlier one. On: BiomeRules turns any hot biome that sits too close to a cold one into transition ground (no snow
// beside desert), then a desert grows where the climate puts one.
public sealed partial class TerrainGenerator
{
    /// <summary>Hot biomes too close to cold ones become transition ground: desert to bare rock on steep ground or steppe
    /// grass elsewhere, jungle to forest, savanna to grassland (Rock, Grassland and Forest are in no rule, so the repair
    /// never creates a new violation). Then, if little desert is left, a desert grows where the climate puts one.</summary>
    private const int MinimumDesertCells = 2500; // about 1 km² at 20 m cells: salt and copper ore live in desert rock
    private static void CoherentBiomes(SurfaceMap map)
    {
        var distances = new Dictionary<Biome, float[]>();
        foreach (var (cold, hot, meters) in BiomeRules.MinimumDistance)
        {
            if (!distances.TryGetValue(cold, out var distance)) distances[cold] = distance = BiomeRules.DistanceTo(map, i => map.Biomes[i] == cold);
            float limit = meters / map.CellSize;
            for (int i = 0; i < distance.Length; i++)
            {
                if (map.Biomes[i] != hot || distance[i] >= limit) continue;
                map.Biomes[i] = hot switch
                {
                    Biome.Desert => map.Slope[i] > .35f ? Biome.Rock : Biome.Grassland,
                    Biome.Jungle => Biome.Forest,
                    _ => Biome.Grassland,
                };
            }
        }
        GrowDesert(map, distances);
    }

    /// <summary>Desert from the climate: starting at the hottest, driest lowland cell, grows a single contiguous region over
    /// warm savanna or grassland (hottest and driest first) until the island has <see cref="MinimumDesertCells"/>. It keeps
    /// the BiomeRules distances to snow, tundra, taiga and swamp, plus 100 m of margin, so it never reopens a violation.</summary>
    private static void GrowDesert(SurfaceMap map, Dictionary<Biome, float[]> distances)
    {
        int existing = map.Biomes.Count(b => b == Biome.Desert), target = MinimumDesertCells - existing;
        if (target <= 0) return;
        float margin = 100 / map.CellSize;
        bool Allowed(int i)
        {
            if (map.Biomes[i] is not (Biome.Savanna or Biome.Grassland) || map.Slope[i] > .35f || map.Temperature[i] < 16) return false;
            foreach (var (cold, hot, meters) in BiomeRules.MinimumDistance)
            {
                if (hot != Biome.Desert) continue;
                if (distances.TryGetValue(cold, out var d) && d[i] < meters / map.CellSize + margin) return false;
            }
            return true;
        }
        float Score(int i) => map.Temperature[i] - map.Moisture[i] * 30;
        int start = -1;
        for (int i = 0; i < map.Biomes.Length; i++) if (Allowed(i) && (start < 0 || Score(i) > Score(start))) start = i;
        if (start < 0) return;
        // Frontier ordered hottest and driest first (ties by cell index, so the growth is deterministic).
        var queue = new SortedSet<(float Key, int Cell)>(); var seen = new bool[map.Biomes.Length];
        queue.Add((-Score(start), start)); seen[start] = true; int n = map.Size;
        while (target > 0 && queue.Count > 0)
        {
            var (_, cell) = queue.Min; queue.Remove(queue.Min);
            map.Biomes[cell] = Biome.Desert; target--;
            int x = cell % n, z = cell / n;
            for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
            {
                int nx = x + dx, nz = z + dz; if ((dx == 0 && dz == 0) || nx < 0 || nz < 0 || nx >= n || nz >= n) continue;
                int j = map.Index(nx, nz); if (seen[j]) continue; seen[j] = true;
                if (Allowed(j)) queue.Add((-Score(j), j));
            }
        }
    }
}
