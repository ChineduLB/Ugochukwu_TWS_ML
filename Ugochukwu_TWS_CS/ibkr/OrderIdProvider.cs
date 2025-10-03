namespace Ugochukwu_TWS_CS.ibkr
{
    using log4net;
    using Newtonsoft.Json;
    using System;
    using System.IO;
    using System.Text.Json;

    public interface IOrderIdProvider
    {
        int GetNextOrderId();
        void SetNextOrderId(int orderId);
    }

    public class OrderIdProvider : IOrderIdProvider
    {
        private static readonly string FilePath = "orderid.json";
        private static readonly object LockObj = new object();
        private int _nextOrderId;
        private static ILog logger = LogManager.GetLogger(typeof(OrderIdProvider));

        public OrderIdProvider(int initialIdFromTws)
        {
            _nextOrderId = LoadLastOrderId() > initialIdFromTws ? LoadLastOrderId() + 1 : initialIdFromTws;
        }

        public int GetNextOrderId()
        {
           
                // Thread-safe atomic increment
                int idToUse = Interlocked.Increment(ref _nextOrderId);

                // Save the new incremented value immediately after generating
                SaveLastOrderId(idToUse);

                logger.Info($"Next Id to Use: {idToUse}");

                return idToUse;
        }

        public void SetNextOrderId(int value)
        {
            _nextOrderId = value;
            SaveLastOrderId(_nextOrderId);
        }

        private int LoadLastOrderId()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    string json = File.ReadAllText(FilePath);
                    return JsonConvert.DeserializeObject<int>(json);
                }
            }
            catch (Exception ex)
            {
                logger.Error($"Error loading OrderId: {ex.Message}");
            }
            return 0;
        }

        private void SaveLastOrderId(int id)
        {
            try
            {
                string json = JsonConvert.SerializeObject(id, Formatting.Indented);
                File.WriteAllText(FilePath, json);
            }
            catch (Exception ex)
            {
                logger.Error($"Error saving OrderId: {ex.Message}");
            }
        }
    }

}
