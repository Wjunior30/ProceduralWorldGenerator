namespace ProceduralWorld.Core;

// Island regions (WorldSettings.Regions). Mountain ranges radiate like spokes from the central massif toward the coast
// and split the island into 5-6 regions; the main river runs down the middle of one of them. Every range keeps one low
// pass, and each region has its own relief: plains, a stepped plateau, rugged hills or rolling hills (the river's region
// stays rolling, so its valley and canyon keep their earlier shape). Off: none of this runs and the output is the earlier
// one bit for bit. Coordinates are normalised island units (nx, nz in -.5..+.5; r = distance from the centre).
public sealed partial class TerrainGenerator
{
    private const double MassifRadius = .13, RangeWidth = .032, PassWidth = .036, RangeWarp = .12;
    private double[] _regionBounds = Array.Empty<double>(), _regionPass = Array.Empty<double>(), _boundPhase = Array.Empty<double>(), _rangeScale = Array.Empty<double>();
    private RegionRelief[] _regionRelief = Array.Empty<RegionRelief>();
    private int _riverRegion;

    private double Unit(ulong salt) => (PositionalHash.Mix(_seed ^ PositionalHash.Mix(salt)) % 1000000) / 999999.0;

    /// <summary>Sector boundaries (angles), passes and reliefs; needs the river bearing, so it runs at the end of PrepareIsland.</summary>
    private void PrepareRegions()
    {
        int count = 5 + (int)(Sub(61) % 2);
        double span = Math.PI * 2 / count;
        _regionBounds = new double[count]; _regionPass = new double[count]; _boundPhase = new double[count]; _rangeScale = new double[count];
        for (int k = 0; k < count; k++)
        {
            // The river bearing sits in the middle of sector 0, away from every range.
            _regionBounds[k] = _riverBearing + (k + .5) * span + (Unit(6200 + (ulong)k) - .5) * span * .3;
            _regionPass[k] = .17 + Unit(6300 + (ulong)k) * .12;
            _boundPhase[k] = Unit(6400 + (ulong)k) * Math.PI * 2;
            _rangeScale[k] = .85 + Unit(6600 + (ulong)k) * .4; // each range its own height
        }
        // Region 1 + s lies between bound s-1 and bound s (sector 0 = the river's, from bound count-1 to bound 0).
        var palette = new[] { RegionRelief.Plains, RegionRelief.Plateau, RegionRelief.Rugged, RegionRelief.Rolling, RegionRelief.Plains, RegionRelief.Plateau };
        var order = Enumerable.Range(0, palette.Length).OrderBy(i => Unit(6500 + (ulong)i)).Select(i => palette[i]).ToList();
        _regionRelief = new RegionRelief[count];
        _regionRelief[0] = RegionRelief.Rolling; _riverRegion = 1;
        for (int s = 1; s < count; s++)
        {
            int pick = order.FindIndex(r => r != _regionRelief[s - 1] && (s < count - 1 || r != _regionRelief[0]));
            _regionRelief[s] = order[pick < 0 ? 0 : pick]; order.RemoveAt(pick < 0 ? 0 : pick);
        }
    }

    // Angle of range k at distance r: it bends gently as it runs toward the coast.
    private double BoundAt(int k, double r) => _regionBounds[k] + RangeWarp * Math.Sin(r * 10 + _boundPhase[k]) + RangeWarp * .4 * Math.Sin(r * 23 + _boundPhase[k] * 2);

    private static double AngleGap(double a, double b) { double d = Math.Abs(a - b) % (Math.PI * 2); return d > Math.PI ? Math.PI * 2 - d : d; }

    /// <summary>Sector (0-based, sector 0 holds the river) and the distance, in island units, to the nearest range line.</summary>
    private int SectorAt(double nx, double nz, out double lateral, out int nearestRange)
    {
        double r = Math.Sqrt(nx * nx + nz * nz), angle = Math.Atan2(nz, nx); int count = _regionBounds.Length;
        lateral = double.MaxValue; nearestRange = 0; int sector = 0; double best = double.MaxValue;
        for (int k = 0; k < count; k++)
        {
            double gap = AngleGap(angle, BoundAt(k, r));
            if (gap < best) { best = gap; nearestRange = k; }
        }
        lateral = best * Math.Max(r, .02);
        // Counter-clockwise from range k-1 to range k is sector k (mod count): find the range just ahead of the angle.
        double ahead = double.MaxValue;
        for (int k = 0; k < count; k++)
        {
            double d = (BoundAt(k, r) - angle) % (Math.PI * 2); if (d < 0) d += Math.PI * 2;
            if (d < ahead) { ahead = d; sector = k; }
        }
        return sector;
    }

    /// <summary>Region id of a point: 0 = central massif, 1 + sector elsewhere.</summary>
    private int RegionAt(double nx, double nz)
    {
        double r = Math.Sqrt(nx * nx + nz * nz);
        if (r < MassifRadius + .015 * Math.Sin(Math.Atan2(nz, nx) * 3 + _boundPhase[0])) return 0;
        return 1 + SectorAt(nx, nz, out _, out _);
    }

    /// <summary>Relief of the regions plus the ranges, applied to the island's land height before river carving.</summary>
    private double RegionHeight(double landHeight, double hills, double nx, double nz, double inland, double featureB)
    {
        double r = Math.Sqrt(nx * nx + nz * nz), sea = _settings.SeaLevel;
        int sector = SectorAt(nx, nz, out double lateral, out int range);
        double own = Smooth(.0, .07, lateral) * Smooth(MassifRadius - .02, MassifRadius + .04, r) * inland; // fades out at ranges and the massif
        switch (_regionRelief[sector])
        {
            case RegionRelief.Plains: landHeight -= hills * .6 * own; break;
            case RegionRelief.Rugged: landHeight += hills * 1.0 * own + Math.Abs(featureB) * 26 * own; break;
            case RegionRelief.Plateau:
                {
                    double plateau = landHeight + 34 * own, t = (plateau - sea) / 22;
                    double stepped = sea + (Math.Floor(t) + Smooth(.68, 1, t - Math.Floor(t))) * 22;
                    landHeight = plateau + (stepped - plateau) * own * .9;
                    break;
                }
        }
        // Range: a ridge along the spoke. It leaves the massif low (below the snow line, so the peak is no star), is
        // highest halfway to the coast, still stands near the shore, and keeps one low pass.
        double mountain = _settings.MountainHeight * _settings.ReliefStrength * _rangeScale[range];
        double radial = Smooth(.10, .21, r) * (1 - .35 * Smooth(.21, .34, r)) * Smooth(CoastRadius - .03, CoastRadius - .08, r);
        double pass = 1 - Math.Exp(-Math.Pow((r - _regionPass[range]) / PassWidth, 2));
        double crest = Math.Exp(-Math.Pow(lateral / RangeWidth, 2)) * (1 + .18 * Math.Sin(r * 37 + _boundPhase[range]));
        return landHeight + mountain * .28 * (.8 + .2 * featureB) * crest * radial * pass * inland;
    }

    /// <summary>Region of every cell, the region list (centres) and the pass of every range; after hydrology (needs the sea).</summary>
    private void AssignRegions(SurfaceMap map)
    {
        int n = map.Size; double extent = (n - 1) * map.CellSize; var region = new byte[n * n];
        int count = _regionBounds.Length + 1; var sumX = new double[count]; var sumZ = new double[count]; var cells = new int[count];
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
        {
            int i = map.Index(x, z);
            if (map.Ocean[i]) { region[i] = 255; continue; }
            int id = RegionAt(x * map.CellSize / extent - .5, z * map.CellSize / extent - .5);
            region[i] = (byte)id; sumX[id] += x; sumZ[id] += z; cells[id]++;
        }
        map.Region = region; map.RegionList.Clear(); map.Passes.Clear();
        // Crest strength for the route planner: high on a range, zero in its pass, the massif and the sea.
        var crest = new float[n * n];
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
        {
            int i = map.Index(x, z); if (region[i] == 255 || region[i] == 0) continue;
            double nx = x * map.CellSize / extent - .5, nz = z * map.CellSize / extent - .5, r = Math.Sqrt(nx * nx + nz * nz);
            SectorAt(nx, nz, out double lateral, out int range);
            double pass = 1 - Math.Exp(-Math.Pow((r - _regionPass[range]) / PassWidth, 2));
            crest[i] = (float)(Math.Exp(-Math.Pow(lateral / (RangeWidth * 1.3), 2)) * pass * Smooth(.10, .18, r));
        }
        map.RangeCrest = crest;
        for (int id = 0; id < count; id++)
            map.RegionList.Add(new IslandRegion(id, id == 0 ? RegionRelief.Massif : _regionRelief[id - 1],
                cells[id] > 0 ? (int)Math.Round(sumX[id] / cells[id]) : n / 2, cells[id] > 0 ? (int)Math.Round(sumZ[id] / cells[id]) : n / 2));
        for (int k = 0; k < _regionBounds.Length; k++)
        {
            double r = _regionPass[k], a = BoundAt(k, r);
            int x = Math.Max(0, Math.Min(n - 1, (int)Math.Round((Math.Cos(a) * r + .5) * extent / map.CellSize)));
            int z = Math.Max(0, Math.Min(n - 1, (int)Math.Round((Math.Sin(a) * r + .5) * extent / map.CellSize)));
            map.Passes.Add(map.Index(x, z));
        }
    }
}
