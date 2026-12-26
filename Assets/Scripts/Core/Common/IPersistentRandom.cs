/// <summary>
/// An IRandom whose position in its sequence can be saved and restored,
/// so a loaded game draws the same numbers the original would have.
/// </summary>
public interface IPersistentRandom : IRandom
{
    string SaveState();
    void   LoadState(string state);
}
