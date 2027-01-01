using System.IO;
using MHMod.Common;
using Terraria.ModLoader;

namespace MHMod;

public sealed class MHMod : Mod
{
    public static ModKeybind Special { get; private set; } = null!;
    public static ModKeybind Dodge { get; private set; } = null!;

    public override void Load()
    {
        Special = KeybindLoader.RegisterKeybind(this, "Special", "Mouse4");
        Dodge = KeybindLoader.RegisterKeybind(this, "Dodge", "F");
    }

    public override void HandlePacket(BinaryReader reader, int whoAmI) => CoatingAilments.Receive(reader, whoAmI);

    public override void Unload() => Special = Dodge = null!;
}
