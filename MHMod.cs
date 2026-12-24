using Terraria.ModLoader;

namespace MHMod;

public sealed class MHMod : Mod
{
    public static ModKeybind Special { get; private set; } = null!;

    public override void Load() =>
        Special = KeybindLoader.RegisterKeybind(this, "Special", "Mouse4");

    public override void Unload() => Special = null!;
}
