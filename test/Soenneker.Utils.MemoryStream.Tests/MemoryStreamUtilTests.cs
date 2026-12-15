using AwesomeAssertions;
using Microsoft.IO;
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Utils.MemoryStream.Tests;

public class MemoryStreamUtilTests : System.IAsyncDisposable
{
    private readonly MemoryStreamUtil _util;

    public MemoryStreamUtilTests()
    {
        _util = new MemoryStreamUtil();
    }

    [Test]
    public async ValueTask FileReadStartsAtCurrentPositionAndLeavesOpen(CancellationToken cancellationToken)
    {
        string path = Path.GetTempFileName();
        try
        {
            await System.IO.File.WriteAllBytesAsync(path, new byte[] { 1, 2, 3, 4 }, cancellationToken);
            await using var file = System.IO.File.OpenRead(path);
            file.Position = 1;
            byte[] result = await _util.GetBytesFromStream(file, keepOpen: true, cancellationToken);
            result.Should().Equal((byte)2, (byte)3, (byte)4);
            file.Position.Should().Be(4);
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [Test]
    public async ValueTask GetManager_ShouldReturnRecyclableMemoryStreamManager(CancellationToken cancellationToken)
    {
        RecyclableMemoryStreamManager manager = await _util.GetManager(cancellationToken: cancellationToken);

        manager.Should().NotBeNull();
    }

    [Test]
    public void GetManagerSync_ShouldReturnRecyclableMemoryStreamManager()
    {
        RecyclableMemoryStreamManager manager = _util.GetManagerSync();

        manager.Should().NotBeNull();
    }

    [Test]
    public async ValueTask GetManager_ShouldReturnSameInstance(CancellationToken cancellationToken)
    {
        RecyclableMemoryStreamManager manager1 = await _util.GetManager(cancellationToken: cancellationToken);
        RecyclableMemoryStreamManager manager2 = await _util.GetManager(cancellationToken: cancellationToken);

        manager1.Should().BeSameAs(manager2);
    }

    [Test]
    public void GetManagerSync_ShouldReturnSameInstance()
    {
        RecyclableMemoryStreamManager manager1 = _util.GetManagerSync();
        RecyclableMemoryStreamManager manager2 = _util.GetManagerSync();

        manager1.Should().BeSameAs(manager2);
    }

    [Test]
    public async ValueTask GetManager_WithCancellationToken_ShouldComplete(CancellationToken cancellationToken)
    {
        using CancellationTokenSource cts = new();

        RecyclableMemoryStreamManager manager = await _util.GetManager(cts.Token);

        manager.Should().NotBeNull();
    }

    [Test]
    public void GetManagerSync_WithCancellationToken_ShouldComplete()
    {
        using CancellationTokenSource cts = new();

        RecyclableMemoryStreamManager manager = _util.GetManagerSync(cts.Token);

        manager.Should().NotBeNull();
    }

    [Test]
    public async ValueTask Get_Empty_ShouldReturnMemoryStream(CancellationToken cancellationToken)
    {
        System.IO.MemoryStream stream = await _util.Get(cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
        stream.Position.Should().Be(0);
        stream.CanRead.Should().BeTrue();
        stream.CanWrite.Should().BeTrue();
        stream.CanSeek.Should().BeTrue();
    }

    [Test]
    public void GetSync_Empty_ShouldReturnMemoryStream()
    {
        System.IO.MemoryStream stream = _util.GetSync();

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
        stream.Position.Should().Be(0);
        stream.CanRead.Should().BeTrue();
        stream.CanWrite.Should().BeTrue();
        stream.CanSeek.Should().BeTrue();
    }

    [Test]
    public async ValueTask Get_Empty_WithCancellationToken_ShouldReturnMemoryStream(CancellationToken cancellationToken)
    {
        System.IO.MemoryStream stream = await _util.Get(cancellationToken);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
    }

    [Test]
    public void GetSync_Empty_WithCancellationToken_ShouldReturnMemoryStream()
    {
        using CancellationTokenSource cts = new();

        System.IO.MemoryStream stream = _util.GetSync(cts.Token);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
    }

    [Test]
    public async ValueTask Get_WithByteArray_ShouldReturnMemoryStreamWithData(CancellationToken cancellationToken)
    {
        byte[] data = [1, 2, 3, 4, 5];

        System.IO.MemoryStream stream = await _util.Get(data, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(5);
        stream.Position.Should().Be(0);
        byte[] result = stream.ToArray();
        result.Should().BeEquivalentTo(data);
    }

    [Test]
    public void GetSync_WithByteArray_ShouldReturnMemoryStreamWithData()
    {
        byte[] data = [1, 2, 3, 4, 5];

        System.IO.MemoryStream stream = _util.GetSync(data);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(5);
        stream.Position.Should().Be(0);
        byte[] result = stream.ToArray();
        result.Should().BeEquivalentTo(data);
    }

    [Test]
    public async ValueTask Get_WithEmptyByteArray_ShouldReturnEmptyMemoryStream(CancellationToken cancellationToken)
    {
        byte[] data = [];

        System.IO.MemoryStream stream = await _util.Get(data, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
    }

    [Test]
    public void GetSync_WithEmptyByteArray_ShouldReturnEmptyMemoryStream()
    {
        byte[] data = [];

        System.IO.MemoryStream stream = _util.GetSync(data);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
    }

    [Test]
    public async ValueTask Get_WithNullByteArray_ShouldThrowArgumentNullException(CancellationToken cancellationToken)
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _util.Get((byte[])null!, cancellationToken: cancellationToken).AsTask());
    }

    [Test]
    public void GetSync_WithNullByteArray_ShouldThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _util.GetSync((byte[])null!));
    }

    [Test]
    public async ValueTask Get_WithLargeByteArray_ShouldReturnMemoryStreamWithData(CancellationToken cancellationToken)
    {
        byte[] data = new byte[10000];
        new System.Random().NextBytes(data);

        System.IO.MemoryStream stream = await _util.Get(data, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(10000);
        byte[] result = stream.ToArray();
        result.Should().BeEquivalentTo(data);
    }

    [Test]
    public void GetSync_WithLargeByteArray_ShouldReturnMemoryStreamWithData()
    {
        byte[] data = new byte[10000];
        new System.Random().NextBytes(data);

        System.IO.MemoryStream stream = _util.GetSync(data);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(10000);
        byte[] result = stream.ToArray();
        result.Should().BeEquivalentTo(data);
    }

    [Test]
    public async ValueTask Get_WithByteArray_WithCancellationToken_ShouldReturnMemoryStream(CancellationToken cancellationToken)
    {
        byte[] data = [1, 2, 3];
        using CancellationTokenSource cts = new();

        System.IO.MemoryStream stream = await _util.Get(data, cts.Token);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(3);
    }

    [Test]
    public void GetSync_WithByteArray_WithCancellationToken_ShouldReturnMemoryStream()
    {
        byte[] data = [1, 2, 3];
        using CancellationTokenSource cts = new();

        System.IO.MemoryStream stream = _util.GetSync(data, cts.Token);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(3);
    }

    [Test]
    public async ValueTask Get_WithString_ShouldReturnMemoryStreamWithUtf8Data(CancellationToken cancellationToken)
    {
        string text = "Hello, World!";

        System.IO.MemoryStream stream = await _util.Get(text, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Position.Should().Be(0);
        byte[] result = stream.ToArray();
        byte[] expected = Encoding.UTF8.GetBytes(text);
        result.Should().BeEquivalentTo(expected);
    }

    [Test]
    public void GetSync_WithString_ShouldReturnMemoryStreamWithUtf8Data()
    {
        string text = "Hello, World!";

        System.IO.MemoryStream stream = _util.GetSync(text);

        stream.Should().NotBeNull();
        stream.Position.Should().Be(0);
        byte[] result = stream.ToArray();
        byte[] expected = Encoding.UTF8.GetBytes(text);
        result.Should().BeEquivalentTo(expected);
    }

    [Test]
    public async ValueTask Get_WithEmptyString_ShouldReturnEmptyMemoryStream(CancellationToken cancellationToken)
    {
        string text = "";

        System.IO.MemoryStream stream = await _util.Get(text, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
    }

    [Test]
    public void GetSync_WithEmptyString_ShouldReturnEmptyMemoryStream()
    {
        string text = "";

        System.IO.MemoryStream stream = _util.GetSync(text);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
    }

    [Test]
    public async ValueTask Get_WithNullString_ShouldThrowArgumentNullException(CancellationToken cancellationToken)
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _util.Get((string)null!, cancellationToken: cancellationToken).AsTask());
    }

    [Test]
    public void GetSync_WithNullString_ShouldThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _util.GetSync((string)null!));
    }

    [Test]
    public async ValueTask Get_WithUnicodeString_ShouldReturnMemoryStreamWithUtf8Data(CancellationToken cancellationToken)
    {
        string text = "Hello, 世界! 🌍";

        System.IO.MemoryStream stream = await _util.Get(text, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        byte[] result = stream.ToArray();
        byte[] expected = Encoding.UTF8.GetBytes(text);
        result.Should().BeEquivalentTo(expected);
    }

    [Test]
    public void GetSync_WithUnicodeString_ShouldReturnMemoryStreamWithUtf8Data()
    {
        string text = "Hello, 世界! 🌍";

        System.IO.MemoryStream stream = _util.GetSync(text);

        stream.Should().NotBeNull();
        byte[] result = stream.ToArray();
        byte[] expected = Encoding.UTF8.GetBytes(text);
        result.Should().BeEquivalentTo(expected);
    }

    [Test]
    public async ValueTask Get_WithString_WithCancellationToken_ShouldReturnMemoryStream(CancellationToken cancellationToken)
    {
        string text = "Test";
        using CancellationTokenSource cts = new();

        System.IO.MemoryStream stream = await _util.Get(text, cts.Token);

        stream.Should().NotBeNull();
        stream.Length.Should().BeGreaterThan(0);
    }

    [Test]
    public void GetSync_WithString_WithCancellationToken_ShouldReturnMemoryStream()
    {
        string text = "Test";
        using CancellationTokenSource cts = new();

        System.IO.MemoryStream stream = _util.GetSync(text, cts.Token);

        stream.Should().NotBeNull();
        stream.Length.Should().BeGreaterThan(0);
    }

    [Test]
    public async ValueTask Get_WithReadOnlyMemoryByte_ShouldReturnMemoryStreamWithData(CancellationToken cancellationToken)
    {
        byte[] data = [10, 20, 30, 40];
        ReadOnlyMemory<byte> memory = data;

        System.IO.MemoryStream stream = await _util.Get(memory, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(4);
        stream.Position.Should().Be(0);
        byte[] result = stream.ToArray();
        result.Should().BeEquivalentTo(data);
    }

    [Test]
    public async ValueTask Get_WithEmptyReadOnlyMemoryByte_ShouldReturnEmptyMemoryStream(CancellationToken cancellationToken)
    {
        ReadOnlyMemory<byte> memory = ReadOnlyMemory<byte>.Empty;

        System.IO.MemoryStream stream = await _util.Get(memory, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
    }

    [Test]
    public async ValueTask Get_WithReadOnlyMemoryByte_WithCancellationToken_ShouldReturnMemoryStream(CancellationToken cancellationToken)
    {
        byte[] data = [1, 2, 3];
        ReadOnlyMemory<byte> memory = data;
        using CancellationTokenSource cts = new();

        System.IO.MemoryStream stream = await _util.Get(memory, cts.Token);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(3);
    }

    [Test]
    public async ValueTask Get_WithLargeReadOnlyMemoryByte_ShouldReturnMemoryStreamWithData(CancellationToken cancellationToken)
    {
        byte[] data = new byte[5000];
        new System.Random().NextBytes(data);
        ReadOnlyMemory<byte> memory = data;

        System.IO.MemoryStream stream = await _util.Get(memory, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(5000);
        byte[] result = stream.ToArray();
        result.Should().BeEquivalentTo(data);
    }

    [Test]
    public void GetSync_WithReadOnlySpanByte_ShouldReturnMemoryStreamWithData()
    {
        byte[] data = [15, 25, 35, 45];
        ReadOnlySpan<byte> span = data;

        System.IO.MemoryStream stream = _util.GetSync(span);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(4);
        stream.Position.Should().Be(0);
        byte[] result = stream.ToArray();
        result.Should().BeEquivalentTo(data);
    }

    [Test]
    public void GetSync_WithEmptyReadOnlySpanByte_ShouldReturnEmptyMemoryStream()
    {
        ReadOnlySpan<byte> span = ReadOnlySpan<byte>.Empty;

        System.IO.MemoryStream stream = _util.GetSync(span);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
    }

    [Test]
    public void GetSync_WithReadOnlySpanByte_WithCancellationToken_ShouldReturnMemoryStream()
    {
        byte[] data = [5, 10, 15];
        ReadOnlySpan<byte> span = data;
        using CancellationTokenSource cts = new();

        System.IO.MemoryStream stream = _util.GetSync(span, cts.Token);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(3);
    }

    [Test]
    public void GetSync_WithLargeReadOnlySpanByte_ShouldReturnMemoryStreamWithData()
    {
        byte[] data = new byte[3000];
        new System.Random().NextBytes(data);
        ReadOnlySpan<byte> span = data;

        System.IO.MemoryStream stream = _util.GetSync(span);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(3000);
        byte[] result = stream.ToArray();
        result.Should().BeEquivalentTo(data);
    }

    [Test]
    public void GetSync_WithReadOnlySpanChar_ShouldReturnMemoryStreamWithUtf8Data()
    {
        string text = "Test String";
        ReadOnlySpan<char> span = text.AsSpan();

        System.IO.MemoryStream stream = _util.GetSync(span);

        stream.Should().NotBeNull();
        stream.Position.Should().Be(0);
        byte[] result = stream.ToArray();
        byte[] expected = Encoding.UTF8.GetBytes(text);
        result.Should().BeEquivalentTo(expected);
    }

    [Test]
    public void GetSync_WithEmptyReadOnlySpanChar_ShouldReturnEmptyMemoryStream()
    {
        ReadOnlySpan<char> span = ReadOnlySpan<char>.Empty;

        System.IO.MemoryStream stream = _util.GetSync(span);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
    }

    [Test]
    public void GetSync_WithReadOnlySpanChar_WithCancellationToken_ShouldReturnMemoryStream()
    {
        string text = "Span Test";
        ReadOnlySpan<char> span = text.AsSpan();
        using CancellationTokenSource cts = new();

        System.IO.MemoryStream stream = _util.GetSync(span, cts.Token);

        stream.Should().NotBeNull();
        stream.Length.Should().BeGreaterThan(0);
    }

    [Test]
    public void GetSync_WithUnicodeReadOnlySpanChar_ShouldReturnMemoryStreamWithUtf8Data()
    {
        string text = "Test 测试 🎉";
        ReadOnlySpan<char> span = text.AsSpan();

        System.IO.MemoryStream stream = _util.GetSync(span);

        stream.Should().NotBeNull();
        byte[] result = stream.ToArray();
        byte[] expected = Encoding.UTF8.GetBytes(text);
        result.Should().BeEquivalentTo(expected);
    }

    [Test]
    public async ValueTask Get_WithReadOnlyMemoryChar_ShouldReturnMemoryStreamWithUtf8Data(CancellationToken cancellationToken)
    {
        string text = "Memory Test";
        ReadOnlyMemory<char> memory = text.AsMemory();

        System.IO.MemoryStream stream = await _util.Get(memory, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Position.Should().Be(0);
        byte[] result = stream.ToArray();
        byte[] expected = Encoding.UTF8.GetBytes(text);
        result.Should().BeEquivalentTo(expected);
    }

    [Test]
    public async ValueTask Get_WithEmptyReadOnlyMemoryChar_ShouldReturnEmptyMemoryStream(CancellationToken cancellationToken)
    {
        ReadOnlyMemory<char> memory = ReadOnlyMemory<char>.Empty;

        System.IO.MemoryStream stream = await _util.Get(memory, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        stream.Length.Should().Be(0);
    }

    [Test]
    public async ValueTask Get_WithReadOnlyMemoryChar_WithCancellationToken_ShouldReturnMemoryStream(CancellationToken cancellationToken)
    {
        string text = "Test";
        ReadOnlyMemory<char> memory = text.AsMemory();
        using CancellationTokenSource cts = new();

        System.IO.MemoryStream stream = await _util.Get(memory, cts.Token);

        stream.Should().NotBeNull();
        stream.Length.Should().BeGreaterThan(0);
    }

    [Test]
    public async ValueTask Get_WithUnicodeReadOnlyMemoryChar_ShouldReturnMemoryStreamWithUtf8Data(CancellationToken cancellationToken)
    {
        string text = "Memory 测试 🚀";
        ReadOnlyMemory<char> memory = text.AsMemory();

        System.IO.MemoryStream stream = await _util.Get(memory, cancellationToken: cancellationToken);

        stream.Should().NotBeNull();
        byte[] result = stream.ToArray();
        byte[] expected = Encoding.UTF8.GetBytes(text);
        result.Should().BeEquivalentTo(expected);
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithMemoryStream_ShouldReturnByteArray(CancellationToken cancellationToken)
    {
        byte[] originalData = [1, 2, 3, 4, 5];
        using System.IO.MemoryStream inputStream = new(originalData);

        byte[] result = await _util.GetBytesFromStream(inputStream, cancellationToken: cancellationToken);

        result.Should().BeEquivalentTo(originalData);
        inputStream.CanRead.Should().BeFalse(); // Stream should be disposed
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithMemoryStreamAtPosition_ShouldReturnRemainingBytes(CancellationToken cancellationToken)
    {
        byte[] originalData = [1, 2, 3, 4, 5];
        using System.IO.MemoryStream inputStream = new(originalData);
        inputStream.Position = 2; // Skip first 2 bytes

        byte[] result = await _util.GetBytesFromStream(inputStream, cancellationToken: cancellationToken);

        result.Should().BeEquivalentTo([3, 4, 5]);
        inputStream.CanRead.Should().BeFalse(); // Stream should be disposed
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithMemoryStreamAtEnd_ShouldReturnEmptyArray(CancellationToken cancellationToken)
    {
        byte[] originalData = [1, 2, 3];
        using System.IO.MemoryStream inputStream = new(originalData);
        inputStream.Position = inputStream.Length; // At end

        byte[] result = await _util.GetBytesFromStream(inputStream, cancellationToken: cancellationToken);

        result.Should().BeEmpty();
        inputStream.CanRead.Should().BeFalse(); // Stream should be disposed
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithEmptyMemoryStream_ShouldReturnEmptyArray(CancellationToken cancellationToken)
    {
        using System.IO.MemoryStream inputStream = new();

        byte[] result = await _util.GetBytesFromStream(inputStream, cancellationToken: cancellationToken);

        result.Should().BeEmpty();
        inputStream.CanRead.Should().BeFalse(); // Stream should be disposed
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithKeepOpenTrue_ShouldNotDisposeStream(CancellationToken cancellationToken)
    {
        byte[] originalData = [1, 2, 3];
        using System.IO.MemoryStream inputStream = new(originalData);

        byte[] result = await _util.GetBytesFromStream(inputStream, keepOpen: true, cancellationToken: cancellationToken);

        result.Should().BeEquivalentTo(originalData);
        inputStream.CanRead.Should().BeTrue(); // Stream should still be open
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithKeepOpenFalse_ShouldDisposeStream(CancellationToken cancellationToken)
    {
        byte[] originalData = [1, 2, 3];
        using System.IO.MemoryStream inputStream = new(originalData);

        byte[] result = await _util.GetBytesFromStream(inputStream, keepOpen: false, cancellationToken: cancellationToken);

        result.Should().BeEquivalentTo(originalData);
        inputStream.CanRead.Should().BeFalse(); // Stream should be disposed
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithNullStream_ShouldThrowArgumentNullException(CancellationToken cancellationToken)
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _util.GetBytesFromStream(null!, cancellationToken: cancellationToken).AsTask());
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithFileStream_ShouldReturnByteArray(CancellationToken cancellationToken)
    {
        string tempFile = Path.GetTempFileName();
        try
        {
            byte[] originalData = [10, 20, 30, 40];
            await File.WriteAllBytesAsync(tempFile, originalData, cancellationToken: cancellationToken);

            using FileStream fileStream = new(tempFile, FileMode.Open, FileAccess.Read);

            byte[] result = await _util.GetBytesFromStream(fileStream, keepOpen: true, cancellationToken: cancellationToken);

            result.Should().BeEquivalentTo(originalData);
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithLargeMemoryStream_ShouldReturnByteArray(CancellationToken cancellationToken)
    {
        byte[] originalData = new byte[10000];
        new System.Random().NextBytes(originalData);
        using System.IO.MemoryStream inputStream = new(originalData);

        byte[] result = await _util.GetBytesFromStream(inputStream, cancellationToken: cancellationToken);

        result.Should().BeEquivalentTo(originalData);
        result.Length.Should().Be(10000);
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithCancellationToken_ShouldReturnByteArray(CancellationToken cancellationToken)
    {
        byte[] originalData = [1, 2, 3, 4];
        using System.IO.MemoryStream inputStream = new(originalData);
        using CancellationTokenSource cts = new();

        byte[] result = await _util.GetBytesFromStream(inputStream, cancellationToken: cts.Token);

        result.Should().BeEquivalentTo(originalData);
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithNonSeekableStream_ShouldReturnByteArray(CancellationToken cancellationToken)
    {
        byte[] originalData = [5, 10, 15, 20];
        using System.IO.MemoryStream baseStream = new(originalData);
        using NonSeekableStream nonSeekableStream = new(baseStream);

        byte[] result = await _util.GetBytesFromStream(nonSeekableStream, keepOpen: true, cancellationToken: cancellationToken);

        result.Should().BeEquivalentTo(originalData);
    }

    [Test]
    public async ValueTask GetBytesFromStream_WithMemoryStreamInvalidPosition_ShouldThrowInvalidOperationException(CancellationToken cancellationToken)
    {
        byte[] originalData = [1, 2, 3];
        using InvalidPositionStream invalidStream = new(originalData, 10); // Position 10, length 3

        await Assert.ThrowsAsync<InvalidOperationException>(() => _util.GetBytesFromStream(invalidStream, cancellationToken: cancellationToken).AsTask());
    }


    public ValueTask DisposeAsync() => _util.DisposeAsync();
}
