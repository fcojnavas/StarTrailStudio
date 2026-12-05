namespace StarTrailStudio.Core.Models;

public enum DevelopTarget { Full, Sky, Ground }

public sealed class DevelopLayers
{
    public DevelopSettings Full { get; set; } = new();
    public DevelopSettings Sky { get; set; } = new();
    public DevelopSettings Ground { get; set; } = new();
    public bool IsNeutral => Full.IsNeutral && Sky.IsNeutral && Ground.IsNeutral;
    public DevelopSettings Get(DevelopTarget target) => target switch
    {
        DevelopTarget.Sky => Sky, DevelopTarget.Ground => Ground, _ => Full
    };
    public void Set(DevelopTarget target, DevelopSettings settings)
    {
        switch (target)
        {
            case DevelopTarget.Sky: Sky = settings; break;
            case DevelopTarget.Ground: Ground = settings; break;
            default: Full = settings; break;
        }
    }
}
