using System.Text.Json.Nodes;
using System.Text;
using log4net;

namespace Ugochukwu_TWS_CS.CoinbaseConnector
{
    public class CoinbaseHandlerClient
    {
        private static ILog logger = LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);
        public async Task  SendReqquest(object jsonObject)
        {
            using(System.Net.Http.HttpClient client = new System.Net.Http.HttpClient())
            {
                try
                {
                    var content = new StringContent(jsonObject.ToString(), Encoding.UTF8, "application/json");
                    var result = await client.PostAsync("http://localhost:32693", content);
                    logger.Info(result);
                }
                catch (Exception ex)
                {
                    logger.Error(ex);
                    throw;
                }
            }
        }

    }
}
