using MediaLock.BrowserHost;
using Xunit;

namespace MediaLock.Browser.Tests;

public sealed class BrowserHostRelaySessionTests
{
    [Fact]
    public async Task DesktopDisconnectEndsSessionWhileBrowserInputRemainsIdle()
    {
        using var browserInput = new UncancellableReadStream();
        using var desktopInput = new MemoryStream([]);

        var session = BrowserHostRelaySession.RunAsync(
            browserInput,
            Stream.Null,
            desktopInput,
            Stream.Null,
            CancellationToken.None);

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => session.WaitAsync(TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task BrowserDisconnectEndsSessionWhileDesktopInputRemainsIdle()
    {
        using var browserInput = new MemoryStream([]);
        using var desktopInput = new UncancellableReadStream();

        var session = BrowserHostRelaySession.RunAsync(
            browserInput,
            Stream.Null,
            desktopInput,
            Stream.Null,
            CancellationToken.None);

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => session.WaitAsync(TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task MalformedFrameFailureIsReported()
    {
        using var browserInput = new MemoryStream(new byte[sizeof(uint)]);
        using var desktopInput = new UncancellableReadStream();

        var session = BrowserHostRelaySession.RunAsync(
            browserInput,
            Stream.Null,
            desktopInput,
            Stream.Null,
            CancellationToken.None);

        await Assert.ThrowsAsync<InvalidDataException>(() => session);
    }

    private sealed class UncancellableReadStream : Stream
    {
        private readonly TaskCompletionSource<int> pendingRead = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default) =>
            new(pendingRead.Task);

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }
}
