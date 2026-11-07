namespace ProceduralWorld.Core;

/// <summary>Climate coherence: biome pairs that cannot sit side by side (snow beside desert, tundra beside jungle).
/// Each pair needs a minimum distance of transition ground between them. The generator enforces this table when
/// <see cref="WorldSettings.CoherentClimate"/> is on; tests and tools check any map against it.</summary>
public static class BiomeRules
{
    public static readonly (Biome Cold, Biome Hot, float Meters)[] MinimumDistance =
    {
        (Biome.Snow, Biome.Desert, 800), (Biome.Snow, Biome.Jungle, 800), (Biome.Snow, Biome.Savanna, 600),
        (Biome.Tundra, Biome.Desert, 600), (Biome.Tundra, Biome.Jungle, 600), (Biome.Tundra, Biome.Savanna, 400),
        (Biome.Taiga, Biome.Desert, 400), (Biome.Taiga, Biome.Jungle, 400), (Biome.Taiga, Biome.Savanna, 200),
        (Biome.Swamp, Biome.Desert, 200),
    };

    /// <summary>One line per broken pair: closest distance found and how many cells of the second biome are too close.</summary>
    public static List<string> Violations(SurfaceMap map)
    {
        var result = new List<string>();
        var cache = new Dictionary<Biome, float[]>();
        foreach (var (a, b, meters) in MinimumDistance)
        {
            if (!cache.TryGetValue(a, out var distance)) cache[a] = distance = DistanceTo(map, i => map.Biomes[i] == a);
            float limit = meters / map.CellSize, closest = float.MaxValue; int close = 0;
            for (int i = 0; i < distance.Length; i++)
                if (map.Biomes[i] == b) { closest = Math.Min(closest, distance[i]); if (distance[i] < limit) close++; }
            if (close > 0) result.Add($"{a}-{b} closest={closest * map.CellSize:0}m need={meters:0}m cells={close}");
        }
        return result;
    }

    /// <summary>Chamfer distance, in cells, to the nearest cell where <paramref name="source"/> holds (1e6 when none).</summary>
    public static float[] DistanceTo(SurfaceMap map, Func<int, bool> source)
    {
        int n = map.Size; var d = new float[n * n];
        for (int i = 0; i < d.Length; i++) d[i] = source(i) ? 0 : 1e6f;
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) Relax(x, z, -1);
        for (int z = n - 1; z >= 0; z--) for (int x = n - 1; x >= 0; x--) Relax(x, z, 1);
        return d;
        void Relax(int x, int z, int s)
        {
            int i = map.Index(x, z);
            Take(x + s, z, 1); Take(x, z + s, 1); Take(x + s, z + s, 1.41421356f); Take(x - s, z + s, 1.41421356f);
            void Take(int nx, int nz, float cost) { if (nx >= 0 && nz >= 0 && nx < n && nz < n) d[i] = Math.Min(d[i], d[map.Index(nx, nz)] + cost); }
        }
    }
}
