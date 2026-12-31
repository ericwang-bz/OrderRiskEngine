using OrderRiskEngine.Core.Enums;

namespace OrderRiskEngine.Core;

public sealed class Order
{
    public Order(
        string accountId,
        string symbol,
        MarketTypes.OrderSide side,
        MarketTypes.TimeInForce timeInForce,
        decimal limitPrice,
        decimal quantity,
        Guid? orderId = null)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            throw new ArgumentException("AccountId cannot be null or whitespace.", nameof(accountId));

        if (string.IsNullOrWhiteSpace(symbol))
            throw new ArgumentException("Symbol cannot be null or whitespace.", nameof(symbol));

        if (limitPrice <= 0m)
            throw new ArgumentOutOfRangeException(nameof(limitPrice), limitPrice, "LimitPrice must be greater than zero.");

        if (quantity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Quantity must be greater than zero.");

        OrderId = orderId.HasValue && orderId.Value != Guid.Empty
            ? orderId.Value
            : Guid.NewGuid();
        AccountId = accountId.Trim();
        Symbol = symbol.Trim().ToUpperInvariant();
        Side = side;
        TimeInForce = timeInForce;
        LimitPrice = limitPrice;
        Quantity = quantity;
        Status = MarketTypes.OrderStatus.PendingNew;
    }

    public Guid OrderId { get; }
    public string AccountId { get; }
    public string Symbol { get; }
    public MarketTypes.OrderSide Side { get; }
    public MarketTypes.TimeInForce TimeInForce { get; }
    public decimal LimitPrice { get; }
    public decimal Quantity { get; }

    public MarketTypes.OrderStatus Status { get; private set; }
    public decimal ReservedMargin { get; private set; }
    public decimal FilledQuantity { get; private set; }
    public decimal AverageFillPrice { get; private set; }
    public string? RejectReason { get; private set; }

    public decimal RemainingQuantity => Quantity - FilledQuantity;

    public void Accept(decimal reservedMargin)
    {
        if (Status != MarketTypes.OrderStatus.PendingNew)
            throw new InvalidOperationException($"Cannot accept order when status is {Status}.");

        if (reservedMargin < 0m)
            throw new ArgumentOutOfRangeException(nameof(reservedMargin), reservedMargin, "ReservedMargin cannot be negative.");

        ReservedMargin = reservedMargin;
        Status = MarketTypes.OrderStatus.Working;
    }

    public void Reject(string reason)
    {
        if (Status != MarketTypes.OrderStatus.PendingNew)
            throw new InvalidOperationException($"Cannot reject order when status is {Status}.");
        
        if (string.IsNullOrWhiteSpace(reason)) 
            throw new ArgumentException($"Reason cannot be null or whitespace.", nameof(reason));
        
        Status = MarketTypes.OrderStatus.Rejected;
        RejectReason = reason.Trim();
    }

    public void ApplyFill(decimal fillQuantity, decimal fillPrice)
    {
        if (Status != MarketTypes.OrderStatus.Working &&
            Status != MarketTypes.OrderStatus.PartiallyFilled)
            throw new InvalidOperationException($"Cannot apply fill when status is {Status}.");

        if (fillQuantity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(fillQuantity), fillQuantity,
                "FillQuantity must be greater than zero.");

        if (fillPrice <= 0m)
            throw new ArgumentOutOfRangeException(nameof(fillPrice), fillPrice, "FillPrice must be greater than zero.");

        if (RemainingQuantity < fillQuantity)
            throw new InvalidOperationException("FillQuantity exceeds remaining quantity.");

        var newTotalCost = AverageFillPrice * FilledQuantity + fillQuantity * fillPrice;
        
        FilledQuantity += fillQuantity;
        AverageFillPrice = newTotalCost /  FilledQuantity;
        
        Status = RemainingQuantity == 0m ? 
            MarketTypes.OrderStatus.Filled : MarketTypes.OrderStatus.PartiallyFilled;
    }

    public decimal Cancel()
    {
        if (Status != MarketTypes.OrderStatus.Working &&
            Status != MarketTypes.OrderStatus.PartiallyFilled)
            throw new InvalidOperationException($"Cannot cancel order when status is {Status}.");

        var releasedMargin = ReservedMargin * RemainingQuantity / Quantity;
        Status = MarketTypes.OrderStatus.Cancelled;

        return releasedMargin;
    }
}