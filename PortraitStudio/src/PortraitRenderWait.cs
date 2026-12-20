namespace PortraitStudio;

internal struct PortraitRenderWait
{
    private nint model;
    private long firstTick;
    private int observations;

    // A drawable actor can precede its first completed portrait texture.
    public bool Observe(nint readyModel, long tick)
    {
        if (readyModel == 0 || readyModel != model)
        {
            model = readyModel;
            firstTick = tick;
            observations = 0;
        }
        if (model == 0) return false;
        observations = Math.Min(3, observations + 1);
        return observations == 3 && tick - firstTick >= 150;
    }
}
