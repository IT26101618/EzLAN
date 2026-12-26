using System.Drawing;
using System.Windows.Forms;

namespace EzLAN;

public interface IBackgroundProvider
{
    // Return a control that fills the window.
    // The app puts ALL of its UI inside this control.
    Control CreateRoot();
}

// Default background: solid black panel.
public class BackgroundRoot : Panel
{
    public BackgroundRoot()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.Black;
        DoubleBuffered = true;
    }
}

public class BlackBackgroundProvider : IBackgroundProvider
{
    public Control CreateRoot()
    {
        return new BackgroundRoot();
    }
}

public static class BackgroundSettings
{
    // TO SWAP THE BACKGROUND LATER, change only this one line, for example:
    //   public static IBackgroundProvider Current { get; set; } = new MyInteractiveBackgroundProvider();
    //
    // Notes for the future interactive background:
    //  - Make a class that inherits BackgroundRoot and override OnPaint.
    //  - Child controls swallow mouse events, so do not rely on MouseMove of the root.
    //    Instead use a System.Windows.Forms.Timer (about 16 ms) that reads
    //    Control.MousePosition, converts it with PointToClient(...), stores it, and calls Invalidate().
    //  - Labels and layout panels in this app already use a transparent BackColor,
    //    so they will draw on top of whatever the root paints.
    public static IBackgroundProvider Current { get; set; } = new BlackBackgroundProvider();
}
