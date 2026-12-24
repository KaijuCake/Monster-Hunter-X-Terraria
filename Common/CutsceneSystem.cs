using Terraria.ModLoader;

namespace MHMod.Common;

public sealed class CutsceneSystem : ModSystem
{
    public int RemainingTicks { get; private set; }
    public void Start(int ticks) => RemainingTicks = System.Math.Max(0, ticks);
    public override void PostUpdateEverything()
    {
        if (RemainingTicks > 0) RemainingTicks--;
    }
    public override void OnWorldUnload() => RemainingTicks = 0;
}
