namespace Ugochukwu_TWS_CS.Model
{
    public interface IMlScorer
    {
        MlDecision Score(TradeAlert alert, string ruleName, bool isLongContext);
    }

    public sealed record MlDecision(bool Pass, float PShort, float PFlat, float PLong, string Detail);

}
