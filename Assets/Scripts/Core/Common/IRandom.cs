/// <summary>
/// Source of randomness for the simulation. Inject one seeded instance so a
/// run can be replayed; tests can pass a scripted fake.
/// </summary>
public interface IRandom
{
    /// Integer in [minInclusive, maxExclusive).
    int Range(int minInclusive, int maxExclusive);

    /// Float in [min, max).
    float Range(float min, float max);

    /// Float in [0, 1).
    float Value { get; }

    /// Double in [0, 1).
    double NextDouble();
}
