using System.Buffers;
using System.Buffers.Binary;

namespace ClassIsland.Suite.Protocol.Rpc;

/// <summary>
/// 长度前缀二进制帧编解码：[4 字节小端 UInt32 长度][UTF-8 JSON-RPC 2.0 报文]。
/// </summary>
public static class SuiteFrameCodec
{
    public static byte[] EncodeFrame(ReadOnlySpan<byte> payload)
    {
        if (payload.Length > SuiteProtocolConstants.MaxFrameBytes)
        {
            throw new InvalidDataException(
                $"Frame payload ({payload.Length} bytes) exceeds maximum limit ({SuiteProtocolConstants.MaxFrameBytes} bytes).");
        }

        var buffer = new byte[4 + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(0, 4), (uint)payload.Length);
        payload.CopyTo(buffer.AsSpan(4));
        return buffer;
    }

    public static async ValueTask WriteEncodedFrameAsync(
        Stream stream,
        ReadOnlyMemory<byte> encodedFrame,
        CancellationToken cancellationToken)
    {
        await stream.WriteAsync(encodedFrame, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 读取下一帧报文；对端正常关闭返回 <c>null</c>。
    /// </summary>
    public static async ValueTask<byte[]?> ReadPayloadAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        var header = new byte[4];
        var headerRead = await ReadExactOrEofAsync(stream, header, cancellationToken).ConfigureAwait(false);
        if (!headerRead)
        {
            return null;
        }

        var length = BinaryPrimitives.ReadUInt32LittleEndian(header);
        if (length == 0 || length > SuiteProtocolConstants.MaxFrameBytes)
        {
            throw new InvalidDataException(
                $"Invalid suite frame length {length} (allowed 1..{SuiteProtocolConstants.MaxFrameBytes}).");
        }

        var payload = new byte[length];
        await stream.ReadExactlyAsync(payload, cancellationToken).ConfigureAwait(false);
        return payload;
    }

    private static async ValueTask<bool> ReadExactOrEofAsync(
        Stream stream,
        Memory<byte> buffer,
        CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer[total..], cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                if (total == 0)
                {
                    return false;
                }

                throw new EndOfStreamException("Unexpected EOF while reading frame header.");
            }

            total += read;
        }

        return true;
    }
}
