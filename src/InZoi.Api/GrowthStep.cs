namespace InZoi.Api;

public enum GrowthStep
{
    Unknown = 0,
    Infant = 1,
    Toddler = 2,
    Child = 4,
    LowTeen = 8,
    HighTeen = 16,
    Youth = 32,
    Adult = 64,
    Old = 128,
    Elderly = 256
}

public static class GrowthStepExtensions
{
    public static bool IsAdult(this GrowthStep step) =>
        step is GrowthStep.Youth or GrowthStep.Adult or GrowthStep.Old or GrowthStep.Elderly;
}
