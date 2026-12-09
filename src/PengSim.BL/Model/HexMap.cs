using PengSim.BL.Contracts;

namespace PengSim.BL.Model;

/// <inheritdoc />
public sealed class HexMap : IHexMap
{
    /// <summary>The axial (Q, R) offsets from a cell to its six neighbors, counterclockwise from the right.</summary>
    private static readonly (int Q, int R)[] NeighborOffsets =
        [(1, 0), (1, 1), (0, 1), (-1, 0), (-1, -1), (0, -1)];

    /// <summary>
    /// How many places further in <see cref="NeighborOffsets"/> the direction lies that walks along a ring's side.
    /// A ring starts at its east corner and walks north-west first, so radius 1 keeps the neighbor order.
    /// </summary>
    private const int RingSideDirectionShift = 2;

    /// <summary>The vertical distance between two rows of cell centers, in neighbor spacings: sqrt(3) / 2.</summary>
    private const double RowSpacing = 0.86602540378443864676;

    /// <summary>The unit vectors of <see cref="NeighborOffsets"/>, east first and north second.</summary>
    private static readonly IReadOnlyList<(double East, double North)> NeighborUnitVectors =
        Array.AsReadOnly(NeighborOffsets.Select(offset => ToCartesian(offset.Q, offset.R)).ToArray());

    /// <inheritdoc />
    public ushort SideA { get; }

    /// <inheritdoc />
    public ushort SideB { get; }

    /// <inheritdoc />
    public ushort SideC { get; }

    /// <inheritdoc />
    public ushort MaxQ { get; }

    /// <inheritdoc />
    public ushort MaxR { get; }

    /// <inheritdoc />
    public long CellCount { get; }

    /// <inheritdoc />
    /// <remarks>The hexagon is point-symmetric, so its center is the midpoint of the Q and R ranges.</remarks>
    public PenguinPosition Center { get; }

    /// <inheritdoc />
    public IReadOnlyList<(double East, double North)> NeighborDirections => NeighborUnitVectors;

    /// <summary>
    /// Creates the map for the given side lengths. Throws an <see cref="ArgumentOutOfRangeException"/>
    /// when a side has no cells or when A + C - 2 or B + C - 2 exceeds <see cref="ISimulationEngine.MaxCoordinate"/>.
    /// </summary>
    public HexMap(ushort sideA, ushort sideB, ushort sideC)
    {
        ArgumentOutOfRangeException.ThrowIfZero(sideA);
        ArgumentOutOfRangeException.ThrowIfZero(sideB);
        ArgumentOutOfRangeException.ThrowIfZero(sideC);
        var maxQ = sideA + sideC - 2;
        var maxR = sideB + sideC - 2;
        ThrowIfCoordinateTooLarge(maxQ, "A + C - 2");
        ThrowIfCoordinateTooLarge(maxR, "B + C - 2");

        SideA = sideA;
        SideB = sideB;
        SideC = sideC;
        MaxQ = (ushort)maxQ;
        MaxR = (ushort)maxR;
        CellCount = CountCells(sideA, sideB, sideC);
        Center = new PenguinPosition((ushort)(maxQ / 2), (ushort)(maxR / 2));
    }

    /// <inheritdoc />
    /// <remarks>Each pair of opposite sides bounds one axial value: R for A, Q for B, and R - Q for C.</remarks>
    public bool Contains(int q, int r)
    {
        var isBetweenSidesA = r >= 0 && r <= MaxR;
        var isBetweenSidesB = q >= 0 && q <= MaxQ;
        var rowMinusDiagonal = r - q;
        var isBetweenSidesC = rowMinusDiagonal >= -(SideA - 1) && rowMinusDiagonal <= SideB - 1;
        return isBetweenSidesA && isBetweenSidesB && isBetweenSidesC;
    }

    /// <inheritdoc />
    public int Distance(PenguinPosition from, PenguinPosition to)
    {
        var deltaQ = to.Q - from.Q;
        var deltaR = to.R - from.R;
        return Math.Max(Math.Max(Math.Abs(deltaQ), Math.Abs(deltaR)), Math.Abs(deltaQ - deltaR));
    }

    /// <inheritdoc />
    /// <remarks>A cell center lies at x = q - r / 2 and y = r * sqrt(3) / 2, which gives dq² - dq·dr + dr².</remarks>
    public long SquaredEuclideanDistance(PenguinPosition from, PenguinPosition to)
    {
        long deltaQ = to.Q - from.Q;
        long deltaR = to.R - from.R;
        return deltaQ * deltaQ - deltaQ * deltaR + deltaR * deltaR;
    }

    /// <inheritdoc />
    public int GetNeighbors(PenguinPosition position, Span<PenguinPosition> neighbors)
    {
        return GetCellsInRadius(position, 1, neighbors);
    }

    /// <inheritdoc />
    public int GetCellsInRadius(PenguinPosition position, int radius, Span<PenguinPosition> cells)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cells.Length, CountCellsInRadius(radius), nameof(cells));

        var count = 0;
        for (var ring = 1; ring <= radius; ring++)
        {
            count = AddRing(position, ring, cells, count);
        }

        return count;
    }

    /// <inheritdoc />
    public int CountCellsInRadius(int radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        return 3 * radius * (radius + 1);
    }

    /// <inheritdoc />
    public PenguinPosition GetCentroid(ReadOnlySpan<PenguinPosition> positions)
    {
        if (positions.IsEmpty)
        {
            throw new ArgumentException("The centroid needs at least one position.", nameof(positions));
        }

        long sumQ = 0;
        long sumR = 0;
        foreach (var position in positions)
        {
            sumQ += position.Q;
            sumR += position.R;
        }

        return RoundToCell((double)sumQ / positions.Length, (double)sumR / positions.Length);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Rounds Q, R and R - Q separately, then recomputes the one that moved furthest from the others,
    /// so the result is a valid cell (standard cube rounding).
    /// </remarks>
    public PenguinPosition RoundToCell(double q, double r)
    {
        var difference = r - q;
        var roundedQ = Math.Round(q);
        var roundedR = Math.Round(r);
        var roundedDifference = Math.Round(difference);
        var qError = Math.Abs(roundedQ - q);
        var rError = Math.Abs(roundedR - r);
        var differenceError = Math.Abs(roundedDifference - difference);

        if (qError > rError && qError > differenceError)
        {
            return ToOnMapCell(roundedR - roundedDifference, roundedR);
        }

        if (rError > differenceError)
        {
            return ToOnMapCell(roundedQ, roundedQ + roundedDifference);
        }

        return ToOnMapCell(roundedQ, roundedR);
    }

    /// <inheritdoc />
    public (double East, double North) GetCartesianOffset(PenguinPosition from, PenguinPosition to)
    {
        return ToCartesian(to.Q - from.Q, to.R - from.R);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Draws from the two narrowest of the q, r and r - q ranges and retries cells outside the hexagon.
    /// At least 75% of the draws hit the map in worst case.
    /// </remarks>
    public PenguinPosition GetRandomPosition(Random random)
    {
        var qWidth = MaxQ + 1;
        var rWidth = MaxR + 1;
        var dWidth = SideA + SideB - 1;

        while (true)
        {
            int q;
            int r;
            
            if (dWidth >= qWidth && dWidth >= rWidth)
            {
                q = random.Next(qWidth);
                r = random.Next(rWidth);
            }
            else if (qWidth >= rWidth)
            {
                r = random.Next(rWidth);
                q = r - random.Next(-(SideA - 1), SideB);
            }
            else
            {
                q = random.Next(qWidth);
                r = q + random.Next(-(SideA - 1), SideB);
            }

            if (Contains(q, r))
            {
                return new PenguinPosition((ushort)q, (ushort)r);
            }
        }
    }

    /// <summary>
    /// Adds the on-map cells of the ring at distance <paramref name="ring"/> around <paramref name="center"/> to
    /// <paramref name="cells"/> from index <paramref name="count"/>, and returns the new count.
    /// </summary>
    private int AddRing(PenguinPosition center, int ring, Span<PenguinPosition> cells, int count)
    {
        var q = center.Q + ring * NeighborOffsets[0].Q;
        var r = center.R + ring * NeighborOffsets[0].R;
        for (var side = 0; side < NeighborOffsets.Length; side++)
        {
            var (stepQ, stepR) = NeighborOffsets[(side + RingSideDirectionShift) % NeighborOffsets.Length];
            for (var step = 0; step < ring; step++)
            {
                count = AddIfOnMap(q, r, cells, count);
                q += stepQ;
                r += stepR;
            }
        }

        return count;
    }

    /// <summary>Adds the cell (q, r) to <paramref name="cells"/> at index <paramref name="count"/> when it lies on the map.</summary>
    private int AddIfOnMap(int q, int r, Span<PenguinPosition> cells, int count)
    {
        if (!Contains(q, r))
        {
            return count;
        }

        cells[count] = new PenguinPosition((ushort)q, (ushort)r);
        return count + 1;
    }

    /// <summary>Converts whole axial coordinates to a cell, or throws when they lie outside the map.</summary>
    private PenguinPosition ToOnMapCell(double q, double r)
    {
        var wholeQ = (int)q;
        var wholeR = (int)r;
        if (!Contains(wholeQ, wholeR))
        {
            throw new ArgumentOutOfRangeException(nameof(q), (wholeQ, wholeR), "The nearest cell lies outside the map.");
        }

        return new PenguinPosition((ushort)wholeQ, (ushort)wholeR);
    }

    /// <summary>Converts an axial offset to a vector in neighbor spacings, east first and north second.</summary>
    private static (double East, double North) ToCartesian(int deltaQ, int deltaR)
    {
        return (deltaQ - deltaR / 2.0, deltaR * RowSpacing);
    }

    /// <summary>Returns the number of cells in a hexagon with the given side lengths.</summary>
    private static long CountCells(long sideA, long sideB, long sideC)
    {
        var edgesA = sideA - 1;
        var edgesB = sideB - 1;
        var edgesC = sideC - 1;
        return edgesA * edgesB + edgesB * edgesC + edgesC * edgesA + edgesA + edgesB + edgesC + 1;
    }

    /// <summary>
    /// Throws an <see cref="ArgumentOutOfRangeException"/> naming <paramref name="expression"/>
    /// when <paramref name="largestCoordinate"/> exceeds <see cref="ISimulationEngine.MaxCoordinate"/>.
    /// </summary>
    private static void ThrowIfCoordinateTooLarge(int largestCoordinate, string expression)
    {
        if (largestCoordinate > ISimulationEngine.MaxCoordinate)
        {
            throw new ArgumentOutOfRangeException(expression, largestCoordinate,
                $"{expression} must be at most {ISimulationEngine.MaxCoordinate}.");
        }
    }
}
