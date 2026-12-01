using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Common;

/// <summary>
/// Một gói tin ở tầng ứng dụng. Được tuần tự hóa thành JSON UTF-8:
/// { "type": "...", "requestId": "...", "token": "...", "data": { ... } }
/// </summary>
public sealed class Message
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,   // giữ nguyên tiếng Việt có dấu, không đổi thành \uXXXX
    };

    [JsonPropertyName("type")] public string Type { get; set; } = "";
    [JsonPropertyName("requestId")] public string? RequestId { get; set; }
    [JsonPropertyName("token")] public string? Token { get; set; }
    [JsonPropertyName("data")] public JsonElement? Data { get; set; }

    /// <summary>Tạo message; data là object bất kỳ (sẽ được chuyển thành JSON).</summary>
    public static Message Create(string type, object? data = null, string? requestId = null, string? token = null)
    {
        var m = new Message { Type = type, RequestId = requestId, Token = token };
        if (data != null)
            m.Data = JsonSerializer.SerializeToElement(data, Options);
        return m;
    }

    /// <summary>Message báo lỗi chuẩn: data = { code, message }.</summary>
    public static Message Error(string code, string message, string? requestId = null)
        => Create(MessageTypes.Error, new { code, message }, requestId);

    /// <summary>Đọc data thành kiểu mong muốn; trả về null nếu không có data.</summary>
    public T? GetData<T>()
        => Data is { ValueKind: not JsonValueKind.Null and not JsonValueKind.Undefined } d
            ? d.Deserialize<T>(Options)
            : default;

    public byte[] ToBytes() => JsonSerializer.SerializeToUtf8Bytes(this, Options);

    public static Message FromBytes(ReadOnlySpan<byte> bytes)
        => JsonSerializer.Deserialize<Message>(bytes, Options) ?? throw new InvalidDataException("Gói tin rỗng");

    public override string ToString() => System.Text.Encoding.UTF8.GetString(ToBytes());
}
