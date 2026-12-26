/// <summary>
/// 2D noise source for world generation. Unity uses Mathf.PerlinNoise (so
/// worlds look the same as before); tests and headless runs use PerlinNoise.
/// </summary>
public interface INoise2D
{
    /// Smooth noise, roughly in [0, 1].
    float Sample(float x, float y);
}
