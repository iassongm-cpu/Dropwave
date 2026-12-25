using System.Windows;
using System.Windows.Media;

namespace Dropwave
{
    internal static class SkinArt
    {
        static Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        internal static SolidColorBrush Paint(string hex) => new SolidColorBrush(ColorOf(hex));
        static GradientStopCollection Stops(string[] colors)
        {
            var stops = new GradientStopCollection();
            for(int i=0;i<colors.Length;i++) stops.Add(new GradientStop(ColorOf(colors[i]),(double)i/(colors.Length-1)));
            return stops;
        }
        internal static LinearGradientBrush Linear(params string[] colors) =>
            new LinearGradientBrush(Stops(colors),new Point(.5,0),new Point(.5,1));
    }
}
