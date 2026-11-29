using Avalonia.Controls.Primitives;

namespace GedcomChecker.App.Views;

public sealed class SegmentButton : ToggleButton
{
    protected override Type StyleKeyOverride => typeof(ToggleButton);

    // Kommandoen vælger segmentet. Et klik på det aktive segment fjerner ikke markeringen.
    protected override void Toggle()
    {
    }
}
