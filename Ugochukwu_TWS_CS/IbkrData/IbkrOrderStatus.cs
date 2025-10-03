using Ugochukwu_TWS_CS.ibkr;

namespace Ugochukwu_TWS_CS.IbkrData
{
    public class IbkrOrderStatus
    {
        public int OrderId { get; set; }
        public string Status { get; set; }
        public double Filled { get; set; }
        public double Remaining { get; set; }
        public double AvgFillPrice { get; set; }
        public int PermId { get; set; }
        public int ParentId { get; set; }
        public double LastFillPrice { get; set; }
        public int ClientId { get; set; }
        public string WhyHeld { get; set; }
        public double MktCapPrice { get; set; }
        public DateTime StatusDateTime { get; set; }

        public OrderStore OpenOrderObj { get; set; }


        public IbkrOrderStatus(int orderId, string status, double filled, double remaining, double avgFillPrice, int permId, int parentId, double lastFillPrice, int clientId, string whyHeld, double mktCapPrice, DateTime dateTime)
        {
            this.OrderId = orderId;
            this.Status = status ?? throw new ArgumentNullException(nameof(status));
            this.Filled = filled;
            this.Remaining = remaining;
            this.AvgFillPrice = avgFillPrice;
            this.PermId = permId;
            this.ParentId = parentId;
            this.LastFillPrice = lastFillPrice;
            this.ClientId = clientId;
            this.WhyHeld = whyHeld ?? string.Empty;
            this.MktCapPrice = mktCapPrice;
            this.StatusDateTime = dateTime;
        }
    }
}
