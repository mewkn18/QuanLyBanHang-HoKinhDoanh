using System.Buffers.Binary;

namespace Common;

/// <summary>
/// Đọc/ghi gói tin trên luồng TCP.
/// Một gói = 4 byte độ dài N (big-endian) + N byte JSON UTF-8.
/// TCP là luồng byte, không có ranh giới gói, nên phải ghi độ dài trước và đọc đủ N byte.
/// </summary>
public static class FrameCodec
{
    public static async Task WriteAsync(Stream stream, Message message, CancellationToken ct = default)
    {
        byte[] body = message.ToBytes();
        if (body.Length > Protocol.MaxFrameSize)
            throw new InvalidDataException("Gói tin quá lớn");

        byte[] frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
        body.CopyTo(frame, 4);
        await stream.WriteAsync(frame, ct);   // một lần ghi để hai luồng không chen vào giữa gói
        await stream.FlushAsync(ct);
    }

    /// <summary>Đọc một gói tin. Trả về null nếu bên kia đã đóng kết nối.</summary>
    public static async Task<Message?> ReadAsync(Stream stream, CancellationToken ct = default)
    {
        byte[] header = new byte[4];
        if (!await ReadExactAsync(stream, header, ct)) return null;

        int length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length <= 0 || length > Protocol.MaxFrameSize)
            throw new InvalidDataException($"Độ dài gói tin không hợp lệ: {length}");

        byte[] body = new byte[length];
        if (!await ReadExactAsync(stream, body, ct)) return null;
        return Message.FromBytes(body);
    }

    private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        int read = 0;
        while (read < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(read), ct);
            if (n == 0) return false;   // đóng kết nối
            read += n;
        }
        return true;
    }
}
