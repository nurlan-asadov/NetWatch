using NetWatch.Contracts.Ipc;
using Xunit;

namespace NetWatch.SecurityTests.Ipc;

public sealed class ProtocolValidationTests
{
    [Fact]
    public void ValidV1Request_IsAccepted() => ProtocolValidation.Validate(new(1, Guid.NewGuid(), 0, PipeOperation.Hello));

    [Theory]
    [InlineData(0, 0, PipeOperation.Hello)]
    [InlineData(2, 0, PipeOperation.Hello)]
    [InlineData(1, -1, PipeOperation.Hello)]
    [InlineData(1, 0, (PipeOperation)999)]
    public void InvalidVersionSequenceOrOperation_IsRejected(int major, long sequence, PipeOperation operation) =>
        Assert.Throws<ArgumentException>(() => ProtocolValidation.Validate(new(major, Guid.NewGuid(), sequence, operation)));

    [Fact]
    public void EmptyRequestId_IsRejected() => Assert.Throws<ArgumentException>(() => ProtocolValidation.Validate(new(1, Guid.Empty, 0, PipeOperation.Status)));
}
