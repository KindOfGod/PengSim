using PengSim.BL.Model;

namespace PengSim.BL.Contracts;

/// <summary>
/// The hexagonal map of a simulation and all geometry on it, in axial coordinates.
/// </summary>
/// <remarks>
/// The hexagon's bottom-left corner is (0, 0). R counts rows upward from the bottom
/// side. Q counts the top-left-to-bottom-right diagonals to the right, starting with
/// the lower-left side, so every cell has non-negative coordinates. Neighbors differ by
/// (±1, 0), (0, ±1), or ±(1, 1). Side lengths count cells, including both corners, and
/// go clockwise from the top: A, B, C, A, B, C.
/// </remarks>
public interface IHexMap
{
    /// <summary>Gets the number of cells along the top and bottom sides.</summary>
    ushort SideA { get; }

    /// <summary>Gets the number of cells along the upper-right and lower-left sides.</summary>
    ushort SideB { get; }

    /// <summary>Gets the number of cells along the upper-left and lower-right sides.</summary>
    ushort SideC { get; }

    /// <summary>Gets the largest Q of any cell, which is A + C - 2.</summary>
    ushort MaxQ { get; }

    /// <summary>Gets the largest R of any cell, which is B + C - 2.</summary>
    ushort MaxR { get; }

    /// <summary>Gets the number of cells in the hexagon.</summary>
    long CellCount { get; }

    /// <summary>
    /// Gets the cell at the hexagon's geometric center. When the center falls between
    /// cells, Q and R are rounded down.
    /// </summary>
    PenguinPosition Center { get; }

    /// <summary>Checks whether a coordinate pair, which may be negative or too large, lies on the map.</summary>
    bool Contains(int q, int r);

    /// <summary>Returns the number of neighbor-to-neighbor steps on the shortest path between two cells.</summary>
    int Distance(PenguinPosition from, PenguinPosition to);

    /// <summary>
    /// Returns the squared straight-line distance between two cell centers, measured in
    /// neighbor spacings, so adjacent cells are 1 apart.
    /// </summary>
    long SquaredEuclideanDistance(PenguinPosition from, PenguinPosition to);

    /// <summary>Returns displacement along a compass bearing, in hex spacings, with north at zero degrees.</summary>
    double ProjectAlongBearing(PenguinPosition from, PenguinPosition to, double bearingDegrees);

    /// <summary>Returns the up to six neighbors of a cell that lie on the map.</summary>
    int GetNeighbors(PenguinPosition position, Span<PenguinPosition> neighbors);

    /// <summary>Returns the cell the given number of steps along a ray, or null beyond the boundary.
    /// Direction 0 points east and directions 1 through 5 follow counterclockwise.</summary>
    PenguinPosition? GetCellInDirection(PenguinPosition origin, int direction, ushort steps);

    /// <summary>Returns the cell on the given ray and its two immediate neighbors on the same positive-radius
    /// ring. Directions follow GetCellInDirection. Each off-map position is independently null.</summary>
    (PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) GetRingTriplet(
        PenguinPosition origin, int direction, ushort radius);

    /// <summary>Writes the on-map cells exactly radius steps from the origin. Radius must be positive
    /// and the buffer must have room for six times the radius. Returns the number of cells written.</summary>
    int GetRing(PenguinPosition origin, ushort radius, Span<PenguinPosition> cells);

    /// <summary>
    /// Writes every on-map cell at a distance from 1 to <paramref name="radius"/> from the origin, ring by ring
    /// and nearest first, each ring in the order of <see cref="GetRing"/>. The origin itself is left out. The
    /// buffer must have room for <see cref="CountCellsInRadius"/> cells. Returns the number of cells written.
    /// </summary>
    int GetCellsInRadius(PenguinPosition origin, ushort radius, Span<PenguinPosition> cells);

    /// <summary>
    /// Returns how many cells lie at a distance from 1 to <paramref name="radius"/> from a cell when the map's edge
    /// cuts none of them off, which is 3 · radius · (radius + 1).
    /// </summary>
    long CountCellsInRadius(ushort radius);

    /// <summary>Returns a uniformly random cell on the map, drawn from <paramref name="random"/>.</summary>
    PenguinPosition GetRandomPosition(Random random);
}
