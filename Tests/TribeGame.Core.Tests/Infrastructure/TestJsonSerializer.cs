using System.IO;
using System.Text;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// IJsonSerializer for tests. Uses public fields by name, ignores unknown
    /// keys and writes enums as numbers, like Unity's JsonUtility.
    /// On .NET (dotnet test) it uses System.Text.Json; on Mono/.NET Framework
    /// runners it falls back to DataContractJsonSerializer, which is stricter:
    /// every field of a class must appear in the JSON. Inside Unity's Test
    /// Runner, prefer UnityJsonSerializer (JsonUtility) instead.
    /// </summary>
    public class TestJsonSerializer : IJsonSerializer
    {
#if NETCOREAPP
        static readonly System.Text.Json.JsonSerializerOptions Options = new System.Text.Json.JsonSerializerOptions
        {
            IncludeFields = true,
            ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
#endif

        public T FromJson<T>(string json) where T : class
        {
#if NETCOREAPP
            return System.Text.Json.JsonSerializer.Deserialize<T>(json, Options);
#else
            var serializer = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(T));
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return (T)serializer.ReadObject(stream);
#endif
        }

        public string ToJson(object value)
        {
#if NETCOREAPP
            return System.Text.Json.JsonSerializer.Serialize(value, value.GetType(), Options);
#else
            var serializer = new System.Runtime.Serialization.Json.DataContractJsonSerializer(value.GetType());
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
#endif
        }
    }
}
