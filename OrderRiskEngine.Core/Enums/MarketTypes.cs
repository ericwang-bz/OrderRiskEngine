namespace OrderRiskEngine.Core.Enums;

public class MarketTypes
{
    public enum OrderSide{Buy,Sell}
    public enum TimeInForce{Day,IOC}
    public enum OrderStatus{PendingNew,Working,PartiallyFilled,Filled,Cancelled,Rejected}
    public enum RiskLevel{Safe,Warning,MarginCall,ForcedLiquidation}
}