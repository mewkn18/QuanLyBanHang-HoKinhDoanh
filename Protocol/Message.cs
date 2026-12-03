using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Common.Protocol
{
    public class Message
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;

        [JsonPropertyName("requestId")]
        public string? RequestId { get; set; }

        [JsonPropertyName("success")]
        public bool Success { get; set; } = true;

        [JsonPropertyName("error")]
        public string? ErrorMessage { get; set; }

        [JsonPropertyName("payload")]
        public JsonElement? Payload { get; set; }

        public static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// Tạo gói tin nhanh kèm dữ liệu bất kỳ.
        /// </summary>
        public static Message Create(
            string type,
            object? payload = null,
            string? requestId = null,
            bool success = true,
            string? errorMessage = null)
        {
            JsonElement? element = null;
            if (payload != null)
            {
                element = JsonSerializer.SerializeToElement(payload, JsonOptions);
            }

            return new Message
            {
                Type = type,
                RequestId = requestId,
                Success = success,
                ErrorMessage = errorMessage,
                Payload = element
            };
        }

        /// <summary>
        /// Tạo gói tin phản hồi giữ nguyên RequestId của client gửi lên.
        /// </summary>
        public static Message CreateResponse(Message request, string responseType, object? payload = null, bool success = true, string? errorMessage = null)
        {
            return Create(responseType, payload, request.RequestId, success, errorMessage);
        }

        /// <summary>
        /// Tạo gói tin báo lỗi nhanh.
        /// </summary>
        public static Message CreateError(string errorMessage, string? requestId = null)
        {
            return Create(MessageType.ERROR, null, requestId, false, errorMessage);
        }

        /// <summary>
        /// Giải mã Payload sang kiểu dữ liệu cụ thể (DTO/Model).
        /// </summary>
        public T? GetPayload<T>()
        {
            if (Payload == null || Payload.Value.ValueKind == JsonValueKind.Null)
                return default;

            return Payload.Value.Deserialize<T>(JsonOptions);
        }
    }
}