using System.Text.Json.Serialization;

namespace Mosfet.NeteaseMusic.Entities;

public class NeteaseCopyrightData
{
    public string Format { get; set; } = "";
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(NeteaseCopyrightData))]
internal partial class NcmJsonContext : JsonSerializerContext
{
}
