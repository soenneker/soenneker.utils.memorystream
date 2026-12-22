using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using AwesomeAssertions;
using Microsoft.IO;
using System.Threading;

namespace Soenneker.Utils.MemoryStream.Tests;

public class SegmentedStreamRegressionTests
{
    [Test]
    public async ValueTask ByteSpanPreservesSegmentationAndPosition(CancellationToken cancellationToken)
    {
        await using var util = new MemoryStreamUtil();
        byte[] input = new byte[500_000];
        new System.Random(1).NextBytes(input);
        using System.IO.MemoryStream stream = util.GetSync(input.AsSpan(), cancellationToken: cancellationToken);
        stream.Position.Should().Be(0);
        stream.Length.Should().Be(input.Length);
        util.GetManagerSync(cancellationToken: cancellationToken).LargePoolInUseSize.Should().Be(0);
        stream.Position = 131_071;
        byte[] result = await util.GetBytesFromStream(stream, keepOpen: true, cancellationToken: cancellationToken);
        result.AsSpan().SequenceEqual(input.AsSpan(131_071)).Should().BeTrue();
        stream.Position.Should().Be(131_071);
        util.GetManagerSync(cancellationToken: cancellationToken).LargePoolInUseSize.Should().Be(0);
    }

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(32767)]
    [Arguments(43689)]
    [Arguments(200_000)]
    public async ValueTask CharactersRoundTripAcrossBuffers(int length, CancellationToken cancellationToken)
    {
        await using var util = new MemoryStreamUtil();
        string input = new string('界', length) + "😀\uD800";
        byte[] expected = Encoding.UTF8.GetBytes(input);
        using System.IO.MemoryStream fromString = util.GetSync(input, cancellationToken: cancellationToken);
        using System.IO.MemoryStream fromSpan = util.GetSync(input.AsSpan(), cancellationToken: cancellationToken);
        fromString.Position.Should().Be(0);
        fromSpan.Position.Should().Be(0);
        fromString.ToArray().Should().Equal(expected);
        fromSpan.ToArray().Should().Equal(expected);
        util.GetManagerSync(cancellationToken: cancellationToken).LargePoolInUseSize.Should().Be(0);
    }

    [Test]
    public async ValueTask ReadOnlyBytesAreConsumedFromTheCurrentPosition()
    {
        await using var util = new MemoryStreamUtil();
        byte[] source = [1, 2, 3, 4, 5];
        using Stream stream = util.GetReadOnly(source.AsMemory(1, 3));
        stream.Position = 1;
        byte[] bytes = await util.GetBytesFromStream(stream, keepOpen: true);
        source[2] = 99;
        bytes.Should().Equal(3, 4);
        stream.Position.Should().Be(3);
        (await util.GetBytesFromStream(stream)).Should().BeEmpty();
        stream.CanRead.Should().BeFalse();
    }

    [Test]
    [Arguments(0)]
    [Arguments(511)]
    [Arguments(512)]
    [Arguments(131583)]
    [Arguments(131584)]
    [Arguments(262143)]
    [Arguments(2228224)]
    public async ValueTask CancellableTextPreservesSplitCharacters(int length, CancellationToken cancellationToken)
    {
        await using var util = new MemoryStreamUtil();
        string value = new string('x', length) + "\U0001F680\u00E9";
        using Stream stream = util.GetReadOnly(value);
        byte[] bytes = await util.GetBytesFromStream(stream, keepOpen: true, cancellationToken);
        bytes.AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(value)).Should().BeTrue();
        stream.ReadByte().Should().Be(-1);
    }

    [Test]
    public async ValueTask CancelledTextDoesNotConsumeInput()
    {
        await using var util = new MemoryStreamUtil();
        using Stream stream = util.GetReadOnly("abc");
        Func<Task> read = async () => await util.GetBytesFromStream(stream, keepOpen: true, new CancellationToken(true));
        await read.Should().ThrowAsync<OperationCanceledException>();
        stream.ReadByte().Should().Be((int)'a');
    }

    [Test]
    [Arguments(131071)]
    [Arguments(131072)]
    [Arguments(131073)]
    [Arguments(300001)]
    public async ValueTask ReadOnlyTextPreservesUtf8AcrossChunks(int length)
    {
        await using var util = new MemoryStreamUtil();
        string value = new string('x', length) + "\U0001F680\u00E9";
        using Stream stream = util.GetReadOnly(value);
        stream.ReadByte().Should().Be((int)'x');
        byte[] bytes = await util.GetBytesFromStream(stream, keepOpen: true);
        bytes.AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(value[1..])).Should().BeTrue();
        stream.ReadByte().Should().Be(-1);
    }
}
