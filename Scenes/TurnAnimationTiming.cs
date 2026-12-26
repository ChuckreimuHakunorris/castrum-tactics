using System;
using System.Globalization;

internal static class TurnAnimationTiming
{
    internal const double Minimum = 1;
    internal const double Maximum = 3;
    internal const double Increment = 0.1;
    internal const double Default = 1;

    internal static double Normalize(double speed) =>
        double.IsFinite(speed) && speed is >= Minimum and <= Maximum
            ? Math.Round(speed * 10, MidpointRounding.AwayFromZero) / 10
            : Default;

    internal static string Label(double speed) =>
        Normalize(speed).ToString("F1", CultureInfo.InvariantCulture) + "×";
}
