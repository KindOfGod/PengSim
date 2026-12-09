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

    /// <summary>
    /// Gets the unit vectors from a cell center to its six neighbor centers, in the fixed neighbor order of
    /// <see cref="GetNeighbors"/>. East is the first component and north the second.
    /// </summary>
    IReadOnlyList<(double East, double North)> NeighborDirections { get; }

    /// <summary>
    /// Writes the up to six neighbors of a cell that lie on the map into <paramref name="neighbors"/>, which must
    /// hold at least six cells, and returns their count. The order is fixed: counterclockwise from the east.
    /// </summary>
    int GetNeighbors(PenguinPosition position, Span<PenguinPosition> neighbors);

    /// <summary>
    /// Writes every on-map cell whose distance to <paramref name="position"/> lies between 1 and
    /// <paramref name="radius"/> into <paramref name="cells"/> and returns their count. The cell itself is left out.
    /// Cells come ring by ring, nearest first, each ring counterclockwise from the east, so radius 1 gives the
    /// order of <see cref="GetNeighbors"/>. <paramref name="cells"/> must hold <see cref="CountCellsInRadius"/> cells.
    /// </summary>
    int GetCellsInRadius(PenguinPosition position, int radius, Span<PenguinPosition> cells);

    /// <summary>
    /// Returns how many cells lie at a distance between 1 and <paramref name="radius"/> from a cell when none are
    /// cut off by the map's edge, which is 3 · radius · (radius + 1).
    /// </summary>
    int CountCellsInRadius(int radius);

    /// <summary>
    /// Returns the cell nearest to the mean position of <paramref name="positions"/>, which must not be empty.
    /// </summary>
    PenguinPosition GetCentroid(ReadOnlySpan<PenguinPosition> positions);

    /// <summary>
    /// Returns the cell whose center is nearest to the fractional axial coordinates (<paramref name="q"/>,
    /// <paramref name="r"/>). Throws an <see cref="ArgumentOutOfRangeException"/> when that cell is not on the map.
    /// </summary>
    PenguinPosition RoundToCell(double q, double r);

    /// <summary>
    /// Returns the straight-line vector from the center of <paramref name="from"/> to the center of
    /// <paramref name="to"/>, in neighbor spacings, with east as the first component and north as the second.
    /// </summary>
    (double East, double North) GetCartesianOffset(PenguinPosition from, PenguinPosition to);

    /// <summary>Returns a uniformly random cell on the map, drawn from <paramref name="random"/>.</summary>
    PenguinPosition GetRandomPosition(Random random);
}
