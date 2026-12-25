using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Dropwave
{
    public sealed partial class MainView
    {
        ResourceDictionary clubMenuParts;

        void FitClubMenus()
        {
            var parts = clubMenuParts ??= (ResourceDictionary)Load("ClubMenus.xaml");
            var family = new FontFamily("Segoe UI");

            // The gallery creates its tiles on first use. History recreates its
            // actions on each visit, looking up Small on the window itself.
            void ScopedResource(FrameworkElement scope, object key, object value)
            {
                var resources = scope.Resources;
                var previous = resources.Contains(key) ? resources[key] : null;
                resources[key] = value;
                restoreClub.Add(() => {
                    if (previous == null) resources.Remove(key);
                    else resources[key] = previous;
                });
            }
            var tiles = Element("SkinTiles");
            ScopedResource(tiles, typeof(Button), parts["Tile"]);
            ScopedResource(tiles, "Ink", SkinArt.Paint("#17191E"));
            ScopedResource(tiles, "KeyText", SkinArt.Paint("#F4F6FA"));
            ScopedResource(Window, "Small", parts["HistoryAction"]);
            ScopedResource(Element("HistoryScroll"), typeof(ScrollBar), parts["HistoryBar"]);

            foreach (var name in new[] { "Gallery", "ColourMenu", "Options", "Recents", "Busy", "Error", "Result" })
                Override(Element(name), TextBlock.FontFamilyProperty, family);
            foreach (var name in new[] { "Busy", "Error", "Result" })
            {
                var panel = Get<Border>(name);
                Override(panel, Border.BackgroundProperty, parts["Graphite"]);
                Override(panel, Border.BorderBrushProperty, parts["Rim"]);
                Override(panel, Border.BorderThicknessProperty, new Thickness(1));
                Override(panel, Border.CornerRadiusProperty, new CornerRadius(16));
            }

            foreach (var name in new[] { "UseColour", "Update", "Forget", "Another", "Reveal", "PlayFile", "Retry", "Cancel" })
            {
                var button = Button(name);
                Override(button, Control.TemplateProperty, parts["Action"]);
                Override(button, Control.FontFamilyProperty, family);
                Override(button, Control.FontWeightProperty, FontWeights.SemiBold);
                Override(button, Control.FontSizeProperty, 13d);
                if (name is "UseColour" or "Update" or "Retry" or "PlayFile")
                    Override(button, FrameworkElement.TagProperty, "Primary");
            }
            Override(Button("UseColour"), ContentControl.ContentProperty, "Use colour");
            foreach (var name in new[] { "AutoReveal", "Remember" })
            {
                var option = Get<CheckBox>(name);
                Override(option, Control.TemplateProperty, parts["Switch"]);
                var title = ((StackPanel)option.Content).Children[0];
                Override((TextBlock)title, TextBlock.FontWeightProperty, FontWeights.SemiBold);
            }
        }
    }
}
