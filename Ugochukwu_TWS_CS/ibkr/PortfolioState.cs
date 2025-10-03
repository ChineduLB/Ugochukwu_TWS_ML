using IBApi;
using log4net;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Transactions;
using System.Xml;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.TradeHandler;

namespace Ugochukwu_TWS_CS.ibkr
{
    
    public class SubmittedOrderTracker
    {
        public long PermId { get; set; }
        public int OrderId { get; set; }
        public string Ticker { get; set; }
        public DateTime SubmitTime { get; set; }
        public string Status { get; set; }

        public bool HasValues { get; private set; }


        public SubmittedOrderTracker(int orderId, string ticker, DateTime submitTime, 
            string status = "Submitted", long permId = 0)
        {
            OrderId = orderId;
            Ticker = ticker;
            SubmitTime = submitTime;
            Status = status;
            HasValues = true;
            PermId = permId;
        }

        public SubmittedOrderTracker()
        {
            HasValues = false;
        }

        public override string ToString()
        {
            StringBuilder result = new StringBuilder();
            result.Append("OrderId = ").Append(OrderId).AppendLine()
                .Append("_ticker = ").Append(Ticker).AppendLine()
                .Append("SubmitTime = ").Append(SubmitTime).AppendLine()
                .Append("Status = ").Append(Status).AppendLine()
                .Append("HasValues = ").Append(HasValues).AppendLine();
            return result.ToString();
        }
    }

}


