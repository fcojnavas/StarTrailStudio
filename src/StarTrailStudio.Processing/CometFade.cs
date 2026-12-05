namespace StarTrailStudio.Processing;

public static class CometFade
{
    // Weight by included-frame order. The last frame is the head; with two
    // faded ends the central frame(s) retain full brightness.
    public static double Weight(int index, int count, double length, bool bothEnds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (index < 0 || index >= count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        if (!double.IsFinite(length))
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        if (count == 1 || (bothEnds && count == 2))
        {
            return 1;
        }

        double position = bothEnds ? (double)Math.Min(index, count - 1 - index) / ((count - 1) / 2) : (double)index / (count - 1);
        // Center the control on a linear fade. Above 50%, preserve more of
        // the trail instead of always applying an exponent greater than one.
        // At 100% the complete trail has full brightness (ordinary Lighten).
        double fraction = Math.Clamp(length, 1, 100) / 100;
        return fraction >= 1 ? 1 : Math.Pow(position, (1 - fraction) / fraction);
    }
}
