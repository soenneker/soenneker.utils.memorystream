using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;
using Microsoft.IO;
using Soenneker.Utils.AsyncSingleton;
using Soenneker.Utils.MemoryStream.Abstract;
using System;
using System.Buffers;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Unicode;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Utils.MemoryStream;

public sealed class MemoryStreamUtil : IMemoryStreamUtil
{
    private static readonly Encoding _utf8 = Encoding.UTF8;

    private readonly AsyncSingleton<RecyclableMemoryStreamManager> _manager;

    public MemoryStreamUtil()
    {
        // No closure: method group to static method.
        _manager = new AsyncSingleton<RecyclableMemoryStreamManager>(CreateManager);
    }

    public Stream GetReadOnly(ReadOnlyMemory<byte> bytes) => new ReadOnlyMemoryStream(bytes);

    public Stream GetReadOnly(string str)
    {
        ArgumentNullException.ThrowIfNull(str);
        return new StringStream(str, _utf8);
    }

    public Stream GetReadOnly(ReadOnlyMemory<char> chars) => new StringStream(chars, _utf8);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static RecyclableMemoryStreamManager CreateManager() => new();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<RecyclableMemoryStreamManager> GetManager(CancellationToken cancellationToken = default) =>
        _manager.Get(cancellationToken);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public RecyclableMemoryStreamManager GetManagerSync(CancellationToken cancellationToken = default) =>
        _manager.GetSync(cancellationToken);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<System.IO.MemoryStream> Get(CancellationToken cancellationToken = default)
    {
        ValueTask<RecyclableMemoryStreamManager> vt = GetManager(cancellationToken);

        if (vt.IsCompletedSuccessfully)
            return new ValueTask<System.IO.MemoryStream>(vt.Result.GetStream());

        return GetSlow(vt);
    }

    private static async ValueTask<System.IO.MemoryStream> GetSlow(ValueTask<RecyclableMemoryStreamManager> mgrTask)
    {
        RecyclableMemoryStreamManager mgr = await mgrTask.NoSync();
        return mgr.GetStream();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public System.IO.MemoryStream GetSync(CancellationToken cancellationToken = default) =>
        GetManagerSync(cancellationToken)
            .GetStream();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<System.IO.MemoryStream> Get(byte[] bytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        ValueTask<RecyclableMemoryStreamManager> vt = GetManager(cancellationToken);

        if (vt.IsCompletedSuccessfully)
            return new ValueTask<System.IO.MemoryStream>(vt.Result.GetStream(bytes));

        return GetBytesSlow(vt, bytes);
    }

    private static async ValueTask<System.IO.MemoryStream> GetBytesSlow(ValueTask<RecyclableMemoryStreamManager> mgrTask, byte[] b)
    {
        RecyclableMemoryStreamManager mgr = await mgrTask.NoSync();
        return mgr.GetStream(b);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public System.IO.MemoryStream GetSync(byte[] bytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        return GetManagerSync(cancellationToken)
            .GetStream(bytes);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<System.IO.MemoryStream> Get(string str, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(str);

        ValueTask<RecyclableMemoryStreamManager> vt = GetManager(cancellationToken);

        if (vt.IsCompletedSuccessfully)
            return new ValueTask<System.IO.MemoryStream>(GetStreamFromString(vt.Result, str));

        return GetStringSlow(vt, str);
    }

    private static async ValueTask<System.IO.MemoryStream> GetStringSlow(ValueTask<RecyclableMemoryStreamManager> mgrTask, string s)
    {
        RecyclableMemoryStreamManager mgr = await mgrTask.NoSync();
        return GetStreamFromString(mgr, s);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public System.IO.MemoryStream GetSync(string str, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(str);

        return GetStreamFromString(GetManagerSync(cancellationToken), str);
    }

    private static System.IO.MemoryStream GetStreamFromString(RecyclableMemoryStreamManager mgr, string str) =>
        GetStreamFromChars(mgr, str.AsSpan());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<byte[]> GetBytesFromStream(Stream stream, bool keepOpen = false, CancellationToken cancellationToken = default)
    {
        if (stream is not null && stream.GetType() == typeof(System.IO.MemoryStream))
        {
            var memory = (System.IO.MemoryStream)stream;
            if (memory.CanRead)
            {
                long position = memory.Position;
                if (position <= memory.Length)
                {
                    if (!keepOpen)
                        return CopyAndClose(memory, (int)position);

                    return ValueTask.FromResult(position == 0 ? memory.ToArray() : CopyRemaining(memory, (int)position));
                }
            }
        }

        return ReadAndDispose(stream, keepOpen, cancellationToken);
    }

    private static byte[] CopyRemaining(System.IO.MemoryStream memory, int position)
    {
        int remaining = (int)memory.Length - position;
        if (remaining == 0)
            return Array.Empty<byte>();

        byte[] result = GC.AllocateUninitializedArray<byte>(remaining);
        if (memory.TryGetBuffer(out ArraySegment<byte> segment))
        {
            segment.AsSpan(position).CopyTo(result);
            return result;
        }

        try
        {
            memory.ReadExactly(result);
            return result;
        }
        finally
        {
            memory.Position = position;
        }
    }

    private static ValueTask<byte[]> CopyAndClose(System.IO.MemoryStream memory, int position)
    {
        using (memory)
            return ValueTask.FromResult(position == 0 ? memory.ToArray() : CopyRemaining(memory, position));
    }

    private async ValueTask<byte[]> ReadAndDispose(Stream? stream, bool keepOpen, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);

        try
        {
            if (stream is System.IO.MemoryStream memStream)
                return GetBytesFromMemoryStream(memStream);

            if (stream is ReadOnlyMemoryStream { CanRead: true } readOnly && !cancellationToken.IsCancellationRequested)
            {
                // The sealed byte-backed stream has a fixed length and consumes its input.
                long remaining = readOnly.Length - readOnly.Position;
                if (remaining <= 0)
                    return Array.Empty<byte>();

                byte[] bytes = GC.AllocateUninitializedArray<byte>((int)remaining);
                readOnly.ReadExactly(bytes);
                return bytes;
            }

            return await GetBytesFromNonMemoryStream(stream, cancellationToken)
                .NoSync();
        }
        finally
        {
            if (!keepOpen)
                await stream.DisposeAsync()
                            .NoSync();
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static byte[] GetBytesFromMemoryStream(System.IO.MemoryStream memStream)
    {
        long pos64 = memStream.CanSeek ? memStream.Position : 0;
        long len64 = memStream.Length;

        if ((ulong)pos64 > (ulong)len64)
            throw new InvalidOperationException("Stream position is out of bounds.");

        int remaining = checked((int)(len64 - pos64));

        if (remaining == 0)
            return Array.Empty<byte>();

        if (memStream is RecyclableMemoryStream recyclable)
        {
            byte[] result = GC.AllocateUninitializedArray<byte>(remaining);
            // SafeRead advances a local cursor without moving the stream's position.
            if (recyclable.SafeRead(result, ref pos64) != remaining)
                throw new EndOfStreamException();

            return result;
        }

        if (memStream.TryGetBuffer(out ArraySegment<byte> seg))
        {
            byte[] result = GC.AllocateUninitializedArray<byte>(remaining);
            int srcOffset = checked(seg.Offset + (int)pos64);
            Buffer.BlockCopy(seg.Array!, srcOffset, result, 0, remaining);
            return result;
        }

        // Fallback (position-aware) without copying the entire stream (MemoryStream.ToArray()).
        // Preserve caller's Position semantics.
        long originalPos = memStream.CanSeek ? memStream.Position : 0;
        byte[] resultFallback = GC.AllocateUninitializedArray<byte>(remaining);

        try
        {
            if (memStream.CanSeek)
                memStream.Position = pos64;

            var totalRead = 0;

            while (totalRead < remaining)
            {
                int read = memStream.Read(resultFallback, totalRead, remaining - totalRead);
                if (read == 0)
                    break;
                totalRead += read;
            }

            if (totalRead != remaining)
            {
                // Extremely defensive: if stream length changed mid-read (shouldn't happen for MemoryStream),
                // return the bytes we did read.
                byte[] truncated = new byte[totalRead];
                Buffer.BlockCopy(resultFallback, 0, truncated, 0, totalRead);
                return truncated;
            }

            return resultFallback;
        }
        finally
        {
            if (memStream.CanSeek)
                memStream.Position = originalPos;
        }
    }

    private async ValueTask<byte[]> GetBytesFromNonMemoryStream(Stream stream, CancellationToken cancellationToken)
    {
        int initialSize = GetRemainingSizeHint(stream);
        byte[]? prefix = null;
        if (initialSize > 0 && initialSize <= Array.MaxLength && stream.GetType() == typeof(FileStream))
        {
            cancellationToken.ThrowIfCancellationRequested();
            byte[] bytes = GC.AllocateUninitializedArray<byte>(initialSize);
            int read = await stream.ReadAtLeastAsync(bytes, initialSize, throwOnEndOfStream: false, cancellationToken).NoSync();
            if (read < initialSize)
                return bytes.AsSpan(0, read).ToArray();

            if (stream.Position >= stream.Length)
                return bytes;

            // A concurrent append extended the file. Retain the prefix and consume the rest to EOF.
            prefix = bytes;
        }

        RecyclableMemoryStreamManager mgr = await GetManager(cancellationToken)
            .NoSync();

        if (stream is StringStream text && (!cancellationToken.CanBeCanceled || ReferenceEquals(text.Encoding, _utf8)))
            return ReadText(text, cancellationToken);

        System.IO.MemoryStream buffer = initialSize > 0 ? mgr.GetStream(tag: null, requiredSize: initialSize) : mgr.GetStream();

        try
        {
            if (prefix is not null)
                buffer.Write(prefix);
            await stream.CopyToAsync(buffer, cancellationToken)
                        .NoSync();

            int length = checked((int)buffer.Length);
            if (length == 0)
                return Array.Empty<byte>();

            // RecyclableMemoryStream.ToArray copies its blocks directly into the required result array.
            return buffer.ToArray();
        }
        finally
        {
            await buffer.DisposeAsync()
                        .NoSync();
        }
    }

    private static byte[] ReadText(StringStream text, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        byte[] chunk = ArrayPool<byte>.Shared.Rent(128 * 1024);
        try
        {
            int read = text.ReadAtLeast(chunk, chunk.Length, throwOnEndOfStream: false);
            cancellationToken.ThrowIfCancellationRequested();
            if (read == 0)
                return Array.Empty<byte>();

            if (read < chunk.Length)
            {
                byte[] result = GC.AllocateUninitializedArray<byte>(read);
                chunk.AsSpan(0, read).CopyTo(result);
                return result;
            }

            return ReadLongText(text, chunk, cancellationToken);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
        }
    }

    // Each block is encoded once and copied only into the final array. The caller owns the first block.
    private static byte[] ReadLongText(StringStream text, byte[] first, CancellationToken cancellationToken)
    {
        byte[][] blocks = ArrayPool<byte[]>.Shared.Rent(16);
        int count = 0;
        int length = first.Length;
        try
        {
            int read;
            do
            {
                if (count == blocks.Length)
                {
                    byte[][] larger = ArrayPool<byte[]>.Shared.Rent(count * 2);
                    blocks.CopyTo(larger, 0);
                    ArrayPool<byte[]>.Shared.Return(blocks, clearArray: true);
                    blocks = larger;
                }

                byte[] block = ArrayPool<byte>.Shared.Rent(first.Length);
                blocks[count++] = block;
                read = text.ReadAtLeast(block.AsSpan(0, first.Length), first.Length, throwOnEndOfStream: false);
                cancellationToken.ThrowIfCancellationRequested();
                length = checked(length + read);
            } while (read == first.Length);

            byte[] result = GC.AllocateUninitializedArray<byte>(length);
            first.CopyTo(result.AsSpan());
            int offset = first.Length;
            for (int i = 0; i < count; i++)
            {
                int size = Math.Min(first.Length, length - offset);
                blocks[i].AsSpan(0, size).CopyTo(result.AsSpan(offset));
                offset += size;
            }

            return result;
        }
        finally
        {
            for (int i = 0; i < count; i++)
                ArrayPool<byte>.Shared.Return(blocks[i]);

            ArrayPool<byte[]>.Shared.Return(blocks, clearArray: true);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetRemainingSizeHint(Stream stream)
    {
        if (!stream.CanSeek)
            return 0;

        long remaining = stream.Length - stream.Position;
        if (remaining <= 0 || (ulong)remaining > int.MaxValue)
            return 0;

        return (int)remaining;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public System.IO.MemoryStream GetSync(ReadOnlySpan<byte> bytes, CancellationToken cancellationToken = default)
    {
        RecyclableMemoryStreamManager mgr = GetManagerSync(cancellationToken);

        if (bytes.Length == 0)
            return mgr.GetStream();

        return GetStreamFromBytes(mgr, bytes);
    }

    private static System.IO.MemoryStream GetStreamFromBytes(RecyclableMemoryStreamManager mgr, ReadOnlySpan<byte> span) =>
        mgr.GetStream(span);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<System.IO.MemoryStream> Get(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
    {
        ValueTask<RecyclableMemoryStreamManager> vt = GetManager(cancellationToken);

        if (vt.IsCompletedSuccessfully)
            return new ValueTask<System.IO.MemoryStream>(GetStreamFromBytes(vt.Result, bytes.Span));

        return GetBytesMemorySlow(vt, bytes);
    }

    private static async ValueTask<System.IO.MemoryStream> GetBytesMemorySlow(ValueTask<RecyclableMemoryStreamManager> mgrTask, ReadOnlyMemory<byte> b)
    {
        RecyclableMemoryStreamManager mgr = await mgrTask.NoSync();
        return GetStreamFromBytes(mgr, b.Span);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public System.IO.MemoryStream GetSync(ReadOnlySpan<char> chars, CancellationToken cancellationToken = default)
    {
        RecyclableMemoryStreamManager mgr = GetManagerSync(cancellationToken);

        return GetStreamFromChars(mgr, chars);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static System.IO.MemoryStream GetStreamFromChars(RecyclableMemoryStreamManager mgr, ReadOnlySpan<char> charsSpan)
    {
        if (charsSpan.Length == 0)
            return mgr.GetStream();

        // The character count is a lower bound. For large inputs that start with
        // non-ASCII text, size the block list up front to avoid repeated growth.
        int size = charsSpan.Length;
        if (size > mgr.Settings.BlockSize / 3 && !System.Text.Ascii.IsValid(charsSpan[..Math.Min(size, 128)]))
            size = _utf8.GetByteCount(charsSpan);

        RecyclableMemoryStream ms = mgr.GetStream(tag: null, requiredSize: size);

        try
        {
            Span<byte> boundaryBuffer = stackalloc byte[4];
            while (!charsSpan.IsEmpty)
            {
                Span<byte> destination = ms.GetSpan(1);
                // A four-byte scalar might straddle the next block. Write through
                // the stream only at such boundaries, keeping all other writes direct.
                if (destination.Length < 4)
                {
                    Utf8.FromUtf16(charsSpan, boundaryBuffer, out int consumed, out int written);
                    ms.Write(boundaryBuffer[..written]);
                    charsSpan = charsSpan[consumed..];
                }
                else
                {
                    Utf8.FromUtf16(charsSpan, destination, out int consumed, out int written);
                    ms.Advance(written);
                    charsSpan = charsSpan[consumed..];
                }
            }
            ms.Position = 0;
            return ms;
        }
        catch
        {
            ms.Dispose();
            throw;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<System.IO.MemoryStream> Get(ReadOnlyMemory<char> chars, CancellationToken cancellationToken = default)
    {
        ValueTask<RecyclableMemoryStreamManager> vt = GetManager(cancellationToken);

        if (vt.IsCompletedSuccessfully)
            return new ValueTask<System.IO.MemoryStream>(GetStreamFromChars(vt.Result, chars.Span));

        return GetCharsMemorySlow(vt, chars);
    }

    private static async ValueTask<System.IO.MemoryStream> GetCharsMemorySlow(ValueTask<RecyclableMemoryStreamManager> mgrTask, ReadOnlyMemory<char> c)
    {
        RecyclableMemoryStreamManager mgr = await mgrTask.NoSync();
        return GetStreamFromChars(mgr, c.Span);
    }

    public ValueTask DisposeAsync() => _manager.DisposeAsync();
}
