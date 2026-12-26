/// <summary>
/// One thing a brain can decide to do. The Brain asks its behaviours in
/// priority order; the first that starts something wins.
/// (A utility-scoring AI would add a Score() here instead of a fixed order.)
/// </summary>
public interface IBrainBehaviour
{
    /// Start the behaviour if it applies now. True if something was started.
    bool TryStart();
}
