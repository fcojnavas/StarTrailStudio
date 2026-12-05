namespace StarTrailStudio.Tests;

internal static class Numeric
{
    // Numerical assertions allow rounding well below one 16-bit output code value.
    public static bool NearlyEqual(double actual, double expected) => Math.Abs(actual - expected) <= 1e-8;
}
