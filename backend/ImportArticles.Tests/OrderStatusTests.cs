using ImportArticles.Api.Domain;
using Xunit;

namespace ImportArticles.Tests;

public class OrderStatusTests
{
    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Paid, OrderStatus.Processing)]
    [InlineData(OrderStatus.Paid, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Processing, OrderStatus.Shipped)]
    [InlineData(OrderStatus.Processing, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Delivered)]
    public void AllowsForwardMovesAndCancellationBeforeShipping(string from, string to)
    {
        Assert.True(OrderStatus.CanMove(from, to));
    }

    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Paid)]
    [InlineData(OrderStatus.Paid, OrderStatus.Shipped)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Processing, OrderStatus.Paid)]
    public void RejectsSkippedOrBackwardMoves(string from, string to)
    {
        Assert.False(OrderStatus.CanMove(from, to));
    }

    [Theory]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void TerminalStatesCannotMove(string from)
    {
        foreach (var to in new[] { OrderStatus.Pending, OrderStatus.Paid, OrderStatus.Processing, OrderStatus.Shipped, OrderStatus.Delivered, OrderStatus.Cancelled })
        {
            Assert.False(OrderStatus.CanMove(from, to));
        }
    }
}
