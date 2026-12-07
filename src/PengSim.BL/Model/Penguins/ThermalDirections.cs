namespace PengSim.BL.Model.Penguins;

/// <summary>Six sectors for the thermal penguin's directional perception, counterclockwise from east.</summary>
internal static class ThermalDirections
{
    internal static int Toward(PenguinPosition from, PenguinPosition to)
    {
        var dq = to.Q - from.Q;
        var dr = to.R - from.R;
        // Twice the physical dot product with each unit hex direction, in the map's axial coordinates.
        ReadOnlySpan<int> projections = [2 * dq - dr, dq + dr, 2 * dr - dq, dr - 2 * dq, -dq - dr, dq - 2 * dr];
        var best = 0;
        for (var index = 1; index < projections.Length; index++)
        {
            if (projections[index] > projections[best])
            {
                best = index;
            }
        }
        // On a sector boundary use the clockwise sector, including the wrap from SE to E.
        return best == 0 && projections[0] == projections[5] ? 5 : best;
    }

    internal static int Upwind(double windDirectionDegrees)
    {
        // Bearings of E, NE, NW, W, SW, SE are 90, 30, 330, 270, 210, 150 degrees.
        return (7 - (int)Math.Floor(windDirectionDegrees / 60) % 6) % 6;
    }
}
