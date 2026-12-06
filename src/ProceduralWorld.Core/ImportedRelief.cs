namespace ProceduralWorld.Core;

// Imported relief (WorldSettings.ImportedHeight): a real place instead of the generated island. The heights come from
// a terrain model, so erosion, slope relaxation and the carved island river are skipped; the sites are still chosen
// and levelled, the rivers follow the real valleys (Hydrology), and the climate is that of the Brazilian Cerrado
// (warm, wet valleys, drier ridges). A ring of dense forest closes the map edge.
// Optional real layers: ImportedLandCover (ESA WorldCover classes) decides biomes and vegetation density, and
// ImportedWater (mapped streams, rivers, lakes, wetlands) replaces the channels the drainage would choose.
public sealed partial class TerrainGenerator
{
    private bool IsImported => _settings.ImportedHeight != null;

    private const byte CoverTrees = 10, CoverShrub = 20, CoverGrass = 30, CoverCrop = 40, CoverBuilt = 50, CoverBare = 60, CoverWater = 80, CoverWetland = 90, CoverMangrove = 95;
    private const byte WaterStream = 1, WaterRiver = 2, WaterLake = 3, WaterWetland = 4;

    private SurfaceMap FinishImported(SurfaceMap map, double massBefore, Action<string> stage)
    {
        stage("imported");
        var water = _settings.ImportedWater;
        if (water != null) for (int i = 0; i < water.Length; i++) if (water[i] is WaterStream or WaterRiver or WaterLake) _riverBed[i] = true; // sites keep off mapped water
        FlattenSites(map);
        stage("sites");
        Hydrology.Apply(map, _settings, null);
        if (water != null) ApplyImportedWater(map, water);
        stage("hydrology");
        SettleSites(map);
        map.ErosionMassDelta = map.Height.Sum(x => (double)x) - massBefore;
        CalculateSlopes(map);
        CalculateCurvature(map, .78f);
        ClassifyLandforms(map);
        ClassifyClimate(map);
        stage("classification");
        return map;
    }

    /// <summary>Mapped water replaces the drainage's own channels: streams (0.8 m) and rivers (1.6 m) sit in a bed cut
    /// below the real ground, each lake gets one flat surface (its lowest shore cell) over a 2 m deep bed. Flow and
    /// drainage directions stay from the hydrology (they follow the same valleys).</summary>
    private static void ApplyImportedWater(SurfaceMap map, byte[] water)
    {
        int n = map.Size;
        Array.Clear(map.RiverChannel, 0, map.RiverChannel.Length);
        Array.Clear(map.MainRiverChannel, 0, map.MainRiverChannel.Length);
        Array.Clear(map.WaterDepth, 0, map.WaterDepth.Length);
        for (int i = 0; i < water.Length; i++)
        {
            if (water[i] is not (WaterStream or WaterRiver)) continue;
            float depth = water[i] == WaterRiver ? 1.6f : .8f;
            map.Height[i] -= depth; map.WaterDepth[i] = depth; map.RiverChannel[i] = true;
            if (water[i] == WaterRiver) map.MainRiverChannel[i] = true;
        }
        var seen = new bool[water.Length]; var queue = new Queue<int>(); var lake = new List<int>();
        for (int start = 0; start < water.Length; start++)
        {
            if (seen[start] || water[start] != WaterLake) continue;
            lake.Clear(); seen[start] = true; queue.Enqueue(start); float surface = float.MaxValue;
            while (queue.Count > 0)
            {
                int c = queue.Dequeue(); lake.Add(c); surface = Math.Min(surface, map.Height[c]);
                int cx = c % n, cz = c / n;
                for (int k = 0; k < 4; k++)
                {
                    int x = cx + (k == 0 ? 1 : k == 1 ? -1 : 0), z = cz + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (x < 0 || z < 0 || x >= n || z >= n) continue;
                    int j = map.Index(x, z); if (seen[j] || water[j] != WaterLake) continue;
                    seen[j] = true; queue.Enqueue(j);
                }
            }
            foreach (int c in lake) { map.Height[c] = surface - 2; map.WaterDepth[c] = 2; map.LagoonBasin[c] = true; map.LagoonSurface[c] = surface; }
        }
    }

    /// <summary>Mapped streets and districts: avenue cells (off the water) become Road, so the ground is clear, travel is
    /// cheaper and the map shows them; every street is kept in Streets for the trails; the districts become the map's regions (Region + RegionList) with their names.</summary>
    private void ApplyImportedStreets(SurfaceMap map)
    {
        map.Streets.Clear(); map.Districts.Clear();
        if (_settings.ImportedStreets != null)
            foreach (var street in _settings.ImportedStreets)
            {
                map.Streets.Add(street);
                // Only avenues (kind 1) claim their 20 m cells as Road: residential streets are a quarter of the cut and
                // would strip the vegetation off whole blocks; they stay drawn trails.
                if (street.Kind == 1) foreach (int c in street.Cells) if (c >= 0 && c < map.Road.Length && map.WaterDepth[c] <= 0 && !map.RiverChannel[c]) map.Road[c] = true;
            }
        if (_settings.ImportedBuildingHeight is float[] buildings)
        {
            // The game's own towns, villages and posts were placed without the real city: keep 2 radii around them clear.
            var keepClear = new bool[map.Height.Length]; int n = map.Size;
            foreach (var (cx, cz, radius) in map.Sites.Select(s => (s.X, s.Z, s.Radius)).Concat(map.Outposts.Select(o => (o.X, o.Z, o.Radius))))
            {
                int r = radius * 2;
                for (int z = Math.Max(0, cz - r); z <= Math.Min(n - 1, cz + r); z++) for (int x = Math.Max(0, cx - r); x <= Math.Min(n - 1, cx + r); x++)
                    if ((x - cx) * (x - cx) + (z - cz) * (z - cz) <= r * r) keepClear[map.Index(x, z)] = true;
            }
            int border = _settings.ImportedForestBorder;
            for (int i = 0; i < buildings.Length; i++)
                if (buildings[i] > 0 && !keepClear[i] && Math.Min(Math.Min(i % n, i / n), Math.Min(n - 1 - i % n, n - 1 - i / n)) >= border && !map.Road[i] && map.WaterDepth[i] <= 0 && !map.RiverChannel[i]) map.BuildingHeight[i] = buildings[i];
        }
        if (_settings.ImportedDistrictGrid != null && _settings.ImportedDistricts != null)
        {
            map.Region = (byte[])_settings.ImportedDistrictGrid.Clone();
            map.RegionList.Clear();
            foreach (var d in _settings.ImportedDistricts) { map.Districts.Add(d); map.RegionList.Add(new IslandRegion(d.Id, RegionRelief.Plains, d.CenterX, d.CenterZ)); }
        }
    }

    private void ApplyImportedBiomes(SurfaceMap map)
    {
        int n = map.Size, border = _settings.ImportedForestBorder;
        var cover = _settings.ImportedLandCover; var water = _settings.ImportedWater;
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
        {
            int i = map.Index(x, z);
            map.Temperature[i] = 24;
            if (map.Ocean[i]) { map.Biomes[i] = Biome.Lake; continue; }
            if (map.WaterDepth[i] > 0) { map.Biomes[i] = map.RiverChannel[i] ? Biome.River : Biome.Lake; continue; }
            int edge = Math.Min(Math.Min(x, z), Math.Min(n - 1 - x, n - 1 - z));
            float wet = map.Moisture[i];
            if (edge < border) { map.Biomes[i] = Biome.Forest; continue; }          // the closed forest at the map edge
            if (water != null && water[i] == WaterWetland) { map.Biomes[i] = Biome.Swamp; continue; }
            if (cover != null)
            {
                map.Biomes[i] = cover[i] switch
                {
                    CoverTrees or CoverMangrove => Biome.Forest,
                    CoverShrub => Biome.Savanna,                                      // cerrado scrub
                    CoverWetland or CoverWater => Biome.Swamp,                        // unmapped wet ground
                    CoverBare => Biome.Savanna,                                       // bare earth: works and empty lots, sparse dry cover (no desert sand or cacti)
                    _ => Biome.Grassland,                                             // grass, crops and the city's open ground
                };
                continue;
            }
            map.Biomes[i] = wet > .62f ? Biome.Forest                                 // gallery forest along the streams
                : wet < .45f ? Biome.Savanna                                          // dry cerrado on the ridges
                : Biome.Grassland;
        }
    }

    // After ComputeVegetation: the edge ring is as dense as the vegetation gets; with land cover, real trees are dense,
    // and the built-up city, crops and bare ground keep only sparse growth (open ground, no buildings).
    private void ThickenImportedBorder(SurfaceMap map)
    {
        int n = map.Size, border = _settings.ImportedForestBorder; var cover = _settings.ImportedLandCover;
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
        {
            int edge = Math.Min(Math.Min(x, z), Math.Min(n - 1 - x, n - 1 - z)), i = map.Index(x, z);
            if (map.WaterDepth[i] > 0 || map.RiverChannel[i]) continue;
            if (map.BuildingHeight[i] > 0) { map.Vegetation[i] = 0; continue; }   // nothing grows inside a building block
            if (edge < border) { map.Vegetation[i] = Math.Max(map.Vegetation[i], 1f); continue; }
            if (cover == null || map.Vegetation[i] <= 0) continue;
            map.Vegetation[i] = cover[i] switch
            {
                CoverTrees or CoverMangrove => Math.Max(map.Vegetation[i], .9f),
                CoverBuilt => map.Vegetation[i] * .25f,
                CoverCrop => map.Vegetation[i] * .4f,
                CoverBare => map.Vegetation[i] * .1f,
                _ => map.Vegetation[i],
            };
        }
    }
}
