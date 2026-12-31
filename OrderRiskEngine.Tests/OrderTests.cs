using OrderRiskEngine.Core;
using OrderRiskEngine.Core.Enums;

namespace OrderRiskEngine.Tests;

public sealed class OrderTests
{
    private static Order CreatePendingOrder(decimal limitPrice = 500m, decimal quantity = 100m) =>
        new(
            accountId: "ACC-001",
            symbol: "00700.hk",
            side: MarketTypes.OrderSide.Buy,
            timeInForce: MarketTypes.TimeInForce.Day,
            limitPrice: limitPrice,
            quantity: quantity);

    public static IEnumerable<object[]> InvalidPriceOrQuantityCases() =>
    [
        [0m, 100m, "limitPrice"],
        [-1m, 100m, "limitPrice"],
        [500m, 0m, "quantity"],
        [500m, -10m, "quantity"]
    ];

    [Fact]
    public void Constructor_ValidInputs_InitializesPendingNewAndNormalizesFields()
    {
        var fixedId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        var order = new Order(
            accountId: "  ACC-001  ",
            symbol: " 00700.hk ",
            side: MarketTypes.OrderSide.Buy,
            timeInForce: MarketTypes.TimeInForce.IOC,
            limitPrice: 500.50m,
            quantity: 100m,
            orderId: fixedId);

        Assert.Equal(fixedId, order.OrderId);
        Assert.Equal("ACC-001", order.AccountId);
        Assert.Equal("00700.HK", order.Symbol);
        Assert.Equal(MarketTypes.OrderSide.Buy, order.Side);
        Assert.Equal(MarketTypes.TimeInForce.IOC, order.TimeInForce);
        Assert.Equal(500.50m, order.LimitPrice);
        Assert.Equal(100m, order.Quantity);
        Assert.Equal(100m, order.RemainingQuantity);
        Assert.Equal(0m, order.ReservedMargin);
        Assert.Equal(0m, order.FilledQuantity);
        Assert.Equal(0m, order.AverageFillPrice);
        Assert.Equal(MarketTypes.OrderStatus.PendingNew, order.Status);
    }

    [Theory]
    [InlineData("", "00700.HK")]
    [InlineData("   ", "00700.HK")]
    [InlineData(null!, "00700.HK")]
    [InlineData("ACC-001", "")]
    [InlineData("ACC-001", "   ")]
    [InlineData("ACC-001", null!)]
    public void Constructor_InvalidAccountOrSymbol_ThrowsArgumentException(string accountId, string symbol)
    {
        Assert.Throws<ArgumentException>(() =>
            new Order(
                accountId: accountId,
                symbol: symbol,
                side: MarketTypes.OrderSide.Buy,
                timeInForce: MarketTypes.TimeInForce.Day,
                limitPrice: 500m,
                quantity: 100m));
    }

    [Theory]
    [MemberData(nameof(InvalidPriceOrQuantityCases))]
    public void Constructor_NonPositivePriceOrQuantity_ThrowsArgumentOutOfRangeException(
        decimal limitPrice,
        decimal quantity,
        string expectedParamName)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Order(
                accountId: "ACC-001",
                symbol: "00700.HK",
                side: MarketTypes.OrderSide.Buy,
                timeInForce: MarketTypes.TimeInForce.Day,
                limitPrice: limitPrice,
                quantity: quantity));

        Assert.Equal(expectedParamName, ex.ParamName);
    }

    [Fact]
    public void Accept_PendingNewWithValidMargin_TransitionsToWorkingAndStoresReservedMargin()
    {
        var order = CreatePendingOrder(limitPrice: 500m, quantity: 100m);
        const decimal reservedMargin = 25000m;

        order.Accept(reservedMargin);

        Assert.Equal(MarketTypes.OrderStatus.Working, order.Status);
        Assert.Equal(25000m, order.ReservedMargin);
        Assert.Equal(100m, order.RemainingQuantity);
    }

    [Fact]
    public void Accept_ZeroReservedMargin_IsAllowed()
    {
        var order = CreatePendingOrder();

        order.Accept(0m);

        Assert.Equal(MarketTypes.OrderStatus.Working, order.Status);
        Assert.Equal(0m, order.ReservedMargin);
    }

    [Fact]
    public void Accept_NegativeReservedMargin_ThrowsArgumentOutOfRangeException()
    {
        var order = CreatePendingOrder();

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => order.Accept(-0.01m));

        Assert.Equal("reservedMargin", ex.ParamName);
        Assert.Equal(MarketTypes.OrderStatus.PendingNew, order.Status);
        Assert.Equal(0m, order.ReservedMargin);
    }

    [Fact]
    public void Accept_WhenAlreadyWorking_ThrowsInvalidOperationException()
    {
        var order = CreatePendingOrder();
        order.Accept(10000m);

        var ex = Assert.Throws<InvalidOperationException>(() => order.Accept(12000m));

        Assert.Contains("Working", ex.Message);
        Assert.Equal(MarketTypes.OrderStatus.Working, order.Status);
        Assert.Equal(10000m, order.ReservedMargin);
    }
    
    [Fact]
    public void Reject_ValidReason_IsAllowed()
    {
        var order = CreatePendingOrder();
        var reason = "Reject";
        order.Reject(reason);
        
        Assert.Equal(MarketTypes.OrderStatus.Rejected, order.Status);
        Assert.Equal(reason, order.RejectReason?.Trim());
    }
    
    [Fact]
    public void Reject_InvalidReason_ThrowsArgumentException()
    {
        var order = CreatePendingOrder();
        var reason = string.Empty;
        
        Assert.Throws<ArgumentException>(() => order.Reject(reason));
    }
    
    [Fact]
    public void Reject_InvalidStatus_ThrowsInvalidOperationException()
    {
        var order = CreatePendingOrder();
        var reason = "Reject";
        order.Reject(reason);
        
        Assert.Throws<InvalidOperationException>(() => order.Reject(reason));
    }
    
    [Fact]
    public void ApplyFill_TwoPartialFills_UpdatesWeightedAveragePriceAndStatus()
    {
        var order = CreatePendingOrder(limitPrice: 500m, quantity: 100m);
        order.Accept(reservedMargin: 50000m);

        order.ApplyFill(fillQuantity: 40m, fillPrice: 498m);
        Assert.Equal(MarketTypes.OrderStatus.PartiallyFilled, order.Status);
        Assert.Equal(40m, order.FilledQuantity);
        Assert.Equal(60m, order.RemainingQuantity);
        Assert.Equal(498m, order.AverageFillPrice);

        order.ApplyFill(fillQuantity: 60m, fillPrice: 500m);
        Assert.Equal(MarketTypes.OrderStatus.Filled, order.Status);
        Assert.Equal(100m, order.FilledQuantity);
        Assert.Equal(0m, order.RemainingQuantity);
        Assert.Equal(499.2m, order.AverageFillPrice);
    }

    [Fact]
    public void ApplyFill_ExceedingRemainingQuantity_ThrowsInvalidOperationException()
    {
        var order = CreatePendingOrder(limitPrice: 500m, quantity: 100m);
        order.Accept(reservedMargin: 50000m);
        order.ApplyFill(fillQuantity: 70m, fillPrice: 500m);

        Assert.Throws<InvalidOperationException>(() =>
            order.ApplyFill(fillQuantity: 31m, fillPrice: 500m));

        Assert.Equal(MarketTypes.OrderStatus.PartiallyFilled, order.Status);
        Assert.Equal(70m, order.FilledQuantity);
    }

    [Fact]
    public void Cancel_AfterPartialFill_ReleasesMarginByRemainingRatio()
    {
        var order = CreatePendingOrder(limitPrice: 500m, quantity: 100m);
        order.Accept(reservedMargin: 50000m);
        order.ApplyFill(fillQuantity: 40m, fillPrice: 498m);

        var releasedMargin = order.Cancel();

        Assert.Equal(MarketTypes.OrderStatus.Cancelled, order.Status);
        Assert.Equal(30000m, releasedMargin);
    }

    [Fact]
    public void Cancel_WhenFilled_ThrowsInvalidOperationException()
    {
        var order = CreatePendingOrder(limitPrice: 500m, quantity: 100m);
        order.Accept(reservedMargin: 50000m);
        order.ApplyFill(fillQuantity: 100m, fillPrice: 500m);

        Assert.Throws<InvalidOperationException>(() => order.Cancel());
        Assert.Equal(MarketTypes.OrderStatus.Filled, order.Status);
    }
}