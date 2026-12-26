/// <summary>
/// Converts the [Serializable] config and save classes to and from JSON.
/// Unity uses JsonUtility (UnityJsonSerializer); tests use a .NET serializer.
/// Implementations must use public fields by name, ignore unknown keys
/// (e.g. "_comment"), and write enums as numbers.
/// </summary>
public interface IJsonSerializer
{
    T FromJson<T>(string json) where T : class;
    string ToJson(object value);
}
