using MHMod.Core;

static void Check(bool ok, string scenario)
{
    if (!ok) throw new System.Exception(scenario);
}

Check(Progression.Current(false, false) == Rank.Low, "early world");
Check(Progression.Current(true, false) == Rank.High, "hardmode");
Check(Progression.Current(true, true) == Rank.Master, "endgame");
for (int i = 1; i <= 6; i++)
    Check((int)Progression.RequiredRank(i) == (i - 1) / 2, "upgrade tier");

var hunt = new Hunt();
var spec = new HuntSpec(10, 20, Rank.High);
Check(!hunt.TryStart(spec, 10, 20, Rank.Low), "rank gate");
Check(!hunt.TryStart(spec, 11, 20, Rank.High), "wrong host");
Check(!hunt.TryStart(spec, 10, 21, Rank.High), "wrong item");
Check(hunt.TryStart(spec, 10, 20, Rank.High), "start");
Check(!hunt.TryStart(spec, 10, 20, Rank.High), "duplicate start");
Check(!hunt.TryComplete(), "early rewards");
hunt.Cancel();
Check(!hunt.BeginFight(), "cancelled intro");
Check(hunt.TryStart(spec, 10, 20, Rank.Master) && hunt.ActiveRank == Rank.Master, "refight");
Check(hunt.BeginFight() && hunt.TryComplete() && !hunt.TryComplete(), "single reward");
System.Console.WriteLine("Hunt smoke checks passed.");
