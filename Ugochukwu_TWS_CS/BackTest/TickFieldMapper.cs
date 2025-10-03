using IBApi;

namespace Ugochukwu_TWS_CS.BackTest
{
    public static class TickFieldMapper
    {
        public static string getField(int tickType)
        {
            var fieldStr = TickType.getField(tickType);
            return string.IsNullOrEmpty(fieldStr) ? $"Unknown({tickType})" : fieldStr;
        }
    }
}
