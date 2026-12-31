using System;

namespace MaterialScreen
{
    /// <summary>Decides whether a saved window rectangle is still usable on the current desktop.</summary>
    public static class WindowPlacementPolicy
    {
        public const double MinimumVisibleWidth = 96;
        public const double MinimumVisibleHeight = 48;

        public static bool TryRestore(
            double? savedLeft,
            double? savedTop,
            double? savedWidth,
            double? savedHeight,
            double defaultWidth,
            double defaultHeight,
            double minWidth,
            double minHeight,
            double virtualLeft,
            double virtualTop,
            double virtualWidth,
            double virtualHeight,
            out double left,
            out double top,
            out double width,
            out double height)
        {
            left = 0;
            top = 0;
            width = defaultWidth;
            height = defaultHeight;

            if (!IsFinite(savedLeft) || !IsFinite(savedTop) ||
                !IsFinite(virtualLeft) || !IsFinite(virtualTop) ||
                !IsFinite(virtualWidth) || !IsFinite(virtualHeight) ||
                virtualWidth <= 0 || virtualHeight <= 0)
            {
                return false;
            }

            double candidateLeft = savedLeft.Value;
            double candidateTop = savedTop.Value;
            double candidateWidth = IsFinite(savedWidth) && savedWidth.Value > 0
                ? savedWidth.Value
                : defaultWidth;
            double candidateHeight = IsFinite(savedHeight) && savedHeight.Value > 0
                ? savedHeight.Value
                : defaultHeight;

            candidateWidth = Clamp(candidateWidth, minWidth, Math.Max(minWidth, virtualWidth));
            candidateHeight = Clamp(candidateHeight, minHeight, Math.Max(minHeight, virtualHeight));

            double virtualRight = virtualLeft + virtualWidth;
            double virtualBottom = virtualTop + virtualHeight;
            double visibleWidth = Math.Min(candidateLeft + candidateWidth, virtualRight) -
                                  Math.Max(candidateLeft, virtualLeft);
            if (visibleWidth < Math.Min(MinimumVisibleWidth, candidateWidth))
            {
                return false;
            }

            // The top strip holds the drag area, so keep it inside the current virtual desktop.
            if (candidateTop < virtualTop ||
                candidateTop > virtualBottom - Math.Min(MinimumVisibleHeight, candidateHeight))
            {
                return false;
            }

            left = candidateLeft;
            top = candidateTop;
            width = candidateWidth;
            height = candidateHeight;
            return true;
        }

        private static bool IsFinite(double? value)
        {
            return value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value);
        }

        private static double Clamp(double value, double minimum, double maximum)
        {
            if (value < minimum)
            {
                return minimum;
            }

            if (value > maximum)
            {
                return maximum;
            }

            return value;
        }
    }
}
