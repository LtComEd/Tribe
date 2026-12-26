using UnityEngine;

// Unity implementations of Core's small interfaces, plus type conversions.

/// <summary>Routes Core diagnostics to the Unity console.</summary>
public class UnityLog : ILog
{
    public void Info(string message)    { Debug.Log(message); }
    public void Warning(string message) { Debug.LogWarning(message); }
    public void Error(string message)   { Debug.LogError(message); }
}

/// <summary>Config and save-game JSON with Unity's built-in JsonUtility.</summary>
public class UnityJsonSerializer : IJsonSerializer
{
    public T FromJson<T>(string json) where T : class { return JsonUtility.FromJson<T>(json); }
    public string ToJson(object value) { return JsonUtility.ToJson(value); }
}

/// <summary>Mathf.PerlinNoise, so worlds keep their familiar look.</summary>
public class UnityPerlinNoise : INoise2D
{
    public float Sample(float x, float y) { return Mathf.PerlinNoise(x, y); }
}

public static class GridPosExtensions
{
    public static Vector2Int ToVector2Int(this GridPos p) { return new Vector2Int(p.x, p.y); }
    public static GridPos    ToGridPos(this Vector2Int v) { return new GridPos(v.x, v.y); }
}
