using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassIsland.Suite.Protocol.Rpc;

public sealed record JsonRpcEnvelope
{
    [JsonPropertyName("jsonrpc")]
    public string JsonRpc { get; init; } = "2.0";

    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("method")]
    public string? Method { get; init; }

    [JsonPropertyName("params")]
    public JsonElement? Params { get; init; }

    [JsonPropertyName("result")]
    public JsonElement? Result { get; init; }

    [JsonPropertyName("error")]
    public JsonRpcError? Error { get; init; }
}

public sealed record JsonRpcError(
    int Code,
    string Message,
    JsonElement? Data = null);

public sealed class SuiteRpcException : Exception
{
    public int Code { get; }
    public JsonElement? ErrorData { get; }

    public SuiteRpcException(int code, string message, JsonElement? errorData = null, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
        ErrorData = errorData;
    }
}
