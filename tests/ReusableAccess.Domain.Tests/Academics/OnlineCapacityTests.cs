using ReusableAccess.Domain.Academics;
using Xunit;

namespace ReusableAccess.Domain.Tests.Academics;

public sealed class OnlineCapacityTests
{
    [Theory]
    [InlineData(100, 20L, 50L, 30, true)]
    [InlineData(100, 20L, 50L, 31, false)]
    [InlineData(100, 101L, 0L, 1, false)]
    [InlineData(100, 0L, 100L, 1, false)]
    [InlineData(100, 0L, 0L, 100, true)]
    [InlineData(100, 0L, -1L, 1, false)]
    [InlineData(100, long.MaxValue, long.MaxValue, 1, false)]
    [InlineData(0, 0L, 0L, 1, false)]
    [InlineData(100, 0L, 0L, 0, false)]
    public void AppliesObservedExternalLoadAndReservedSeats(int ceiling, long external, long reserved, int requested, bool expected)
        => Assert.Equal(expected, OnlineCapacity.Fits(ceiling, external, reserved, requested));
}
