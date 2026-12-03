using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Common.Protocol
{
    public static class PacketFramer
    {
        // Giới hạn tối đa 5 MB mỗi gói để tránh lỗi tràn RAM nếu nhận gói hỏng
        public const int MaxPacketSize = 5 * 1024 * 1024;

        /// <summary>
        /// Ghi 1 Message xuống stream theo định dạng: [4 byte Length (Big-Endian)] + [JSON UTF-8].
        /// </summary>
        public static async Task WriteMessageAsync(Stream stream, Message message, CancellationToken ct = default)
        {
            byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(message, Message.JsonOptions);

            if (jsonBytes.Length > MaxPacketSize)
                throw new InvalidOperationException($"Gói tin vượt quá kích thước cho phép ({jsonBytes.Length} bytes).");

            byte[] packet = new byte[4 + jsonBytes.Length];
            BinaryPrimitives.WriteInt32BigEndian(packet.AsSpan(0, 4), jsonBytes.Length);
            Buffer.BlockCopy(jsonBytes, 0, packet, 4, jsonBytes.Length);

            await stream.WriteAsync(packet, 0, packet.Length, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Đọc trọn vẹn 1 Message từ stream. Trả về null nếu đầu bên kia đóng kết nối bình thường.
        /// </summary>
        public static async Task<Message?> ReadMessageAsync(Stream stream, CancellationToken ct = default)
        {
            // 1. Đọc đủ 4 byte header chứa độ dài
            byte[] lengthBuffer = new byte[4];
            bool gotHeader = await ReadExactAsync(stream, lengthBuffer, 4, ct).ConfigureAwait(false);
            if (!gotHeader)
                return null; // Đầu kia đã ngắt kết nối

            int payloadLength = BinaryPrimitives.ReadInt32BigEndian(lengthBuffer);
            if (payloadLength <= 0 || payloadLength > MaxPacketSize)
                throw new InvalidDataException($"Độ dài gói tin không hợp lệ: {payloadLength} bytes.");

            // 2. Đọc đủ payloadLength byte JSON
            byte[] payloadBuffer = new byte[payloadLength];
            bool gotPayload = await ReadExactAsync(stream, payloadBuffer, payloadLength, ct).ConfigureAwait(false);
            if (!gotPayload)
                throw new EndOfStreamException("Mất kết nối giữa chừng khi đang đọc dữ liệu gói tin.");

            string json = Encoding.UTF8.GetString(payloadBuffer);
            return JsonSerializer.Deserialize<Message>(json, Message.JsonOptions)
                ?? throw new InvalidDataException("Không thể giải mã JSON thành đối tượng Message.");
        }

        /// <summary>
        /// Vòng lặp đảm bảo đọc đủ chính xác số byte yêu cầu từ TCP stream.
        /// </summary>
        private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, int count, CancellationToken ct)
        {
            int offset = 0;
            while (offset < count)
            {
                int bytesRead = await stream.ReadAsync(buffer, offset, count - offset, ct).ConfigureAwait(false);
                if (bytesRead == 0)
                {
                    if (offset == 0) return false; // Đóng kết nối sạch giữa 2 gói tin
                    throw new EndOfStreamException("Kết nối bị đóng đột ngột khi chưa đọc đủ dữ liệu.");
                }
                offset += bytesRead;
            }
            return true;
        }
    }
}