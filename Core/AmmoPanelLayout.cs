namespace MHMod.Core;

/// <summary>Where the ammo panel sits, in interface pixels, so it stays put at any UI scale.</summary>
public static class AmmoPanelLayout
{
    public const int Left = 16;
    public const int Width = 190;
    public const int RowHeight = 24;
    public const int Padding = 6;
    /// <summary>Room for the hotbar and two rows of buffs above, and for the chat below.</summary>
    public const int ClearTop = 180;
    public const int ClearBottom = 60;

    public static int Height(int rows) => rows * RowHeight + Padding * 2;

    /// <summary>Halfway down the screen, moved only as far as a small screen needs.</summary>
    public static int Top(int screenHeight, int rows)
    {
        int lowest = screenHeight - ClearBottom - Height(rows);
        return System.Math.Max(0, System.Math.Min(System.Math.Max((screenHeight - Height(rows)) / 2, ClearTop), lowest));
    }
}
