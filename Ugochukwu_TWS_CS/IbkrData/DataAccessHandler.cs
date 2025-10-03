using System.Data;
using Microsoft.Data.SqlClient;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.IbkrData
{
    public class DataAccessHandler
    {
        // =============== CURRENTLY NOT USING THIS CLASS - SUSPENDED DB UPDATES ==================
        public SqlConnection ConnectToDb()
        {
            SqlConnection conn = new SqlConnection();
            conn.ConnectionString = "Data Source=HOME-LENOVO-LEG;Initial Catalog=ibkrdb;Integrated Security=True";
            Console.WriteLine("Connection to DB successful!");
            return conn;
        }

        internal int LogException(DateTime errordate, string tradedetail, string errormsg)
        {
            return 0;
            //string sqlQuery = "INSERT INTO dbo.ugochukwu_runtime_errors (ErrorDate, TradeDetail, ErrorMsg) " +
            //    "VALUES (@ErrorDate, @TradeDetail, @ErrorMsg)";

            //using (SqlConnection conn = ConnectToDb())
            //{
            //    using (SqlCommand queryLogExeption = new SqlCommand(sqlQuery))
            //    {
            //        queryLogExeption.Connection = conn;
            //        queryLogExeption.Parameters.Add("@ErrorDate", SqlDbType.DateTime).Value = errordate;
            //        queryLogExeption.Parameters.Add("@TradeDetail", SqlDbType.NVarChar).Value = tradedetail;
            //        queryLogExeption.Parameters.Add("@ErrorMsg", SqlDbType.NVarChar).Value = errormsg;

            //        try
            //        {
            //            conn.Open();

            //            queryLogExeption.ExecuteNonQuery();
            //            return 200;
            //        }
            //        catch (Exception ex)
            //        {
            //            Console.WriteLine(ex.ToString());
            //            return -1;
            //        }
            //        finally
            //        {
            //            Disconnect(conn);
            //        }
            //    }
            //}
        }

        public void Disconnect(SqlConnection conn)
        {
            if (conn != null)
                conn.Close();
        }

       
        internal int InsertPnL(int orderID, ClosePositionDetail closeDetail)
        {
            try
            {
                string sqlQuery = "INSERT INTO dbo.ugochukwu_positions (OrderId, Symbol, PositionQty, PositionTotalCost, " +
                    "PositionIndividualCost, ClosePrice, CloseCost, CostsDiff, CloseAction, CloseTotalQty, CloseFee, _ticker, Status, Description, OpenDate) " +
                     "VALUES( @OrderId, @Symbol, @PositionQty, @PositionTotalCost, @PositionIndividualCost, @ClosePrice, @CloseCost, @CostsDiff, @CloseAction, " +
                     "@CloseTotalQty, @CloseFee, @_ticker, @Status, @Description, @OpenDate) ";

                using (SqlConnection conn = ConnectToDb())
                {
                    using (SqlCommand querySavePosition = new SqlCommand(sqlQuery))
                    {
                        querySavePosition.Connection = conn;
                        querySavePosition.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderID;
                        querySavePosition.Parameters.Add("@Symbol", SqlDbType.NVarChar, 50).Value = closeDetail.Ticker;
                        querySavePosition.Parameters.Add("@PositionQty", SqlDbType.Float).Value = closeDetail.PositionQty;
                        querySavePosition.Parameters.Add("@PositionTotalCost", SqlDbType.Float).Value = closeDetail.PositionTotalCost;
                        querySavePosition.Parameters.Add("@PositionIndividualCost", SqlDbType.Float).Value = closeDetail.PositionIndividualCost;
                        querySavePosition.Parameters.Add("@ClosePrice", SqlDbType.Float).Value = closeDetail.ClosePrice;
                        querySavePosition.Parameters.Add("@CloseCost", SqlDbType.Float).Value = closeDetail.CloseCost;
                        querySavePosition.Parameters.Add("@UnrelaizedPnL", SqlDbType.Float).Value = closeDetail.UnrelaizedPnL;
                        querySavePosition.Parameters.Add("@CloseAction", SqlDbType.NVarChar, 50).Value = closeDetail.CloseAction;
                        querySavePosition.Parameters.Add("@CloseTotalQty", SqlDbType.Float).Value = closeDetail.CloseTotalQty;
                        querySavePosition.Parameters.Add("@CloseFee", SqlDbType.Float).Value = closeDetail.CloseFee;
                        querySavePosition.Parameters.Add("@_ticker", SqlDbType.NVarChar, 50).Value = closeDetail.Ticker;
                        querySavePosition.Parameters.Add("@Status", SqlDbType.NVarChar, 50).Value = Constants.Submitted;
                        querySavePosition.Parameters.Add("@Description", SqlDbType.NVarChar, 50).Value = closeDetail.Description;
                        querySavePosition.Parameters.Add("@OpenDate", SqlDbType.DateTime).Value = closeDetail.OpenDate;

                        try
                        {
                            conn.Open();

                            querySavePosition.ExecuteNonQuery();
                            return 200;
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine(ex.ToString());
                            return -1;

                        }
                        finally
                        {
                            Disconnect(conn);

                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                return -1;

            }
        }

        private int UpdateFilledPosition(IbkrOrderStatus ibkrOrderStatus, OrderDetail openOrder)
        {
            // Called by Orderstatus updates for updating closed positions
            if (ibkrOrderStatus.Status != Constants.Filled)
            {
                Console.WriteLine("Can only insert Filled orders to DB. orderstatus supplied is  == " + ibkrOrderStatus.Status);
                return 500;
            }

            // Check for duplicate record
            if (PositionRecordExists(ibkrOrderStatus.OrderId, openOrder.Ticker, ibkrOrderStatus.Status) == false)
            {
                Console.WriteLine(string.Format("Starup Quantity Detail not foundin DB for  orderID ={0}, Symbol={1}", ibkrOrderStatus.OrderId, openOrder.Ticker));
                return 200;
            }

            string sqlQuery = "UPDATE dbo.ugochukwu_positions SET " +
                "Filled = @Filled, " +
                "Status = @Status, " +
                "Remaining = @Remaining, " +
                "AvgFillPrice = @AvgFillPrice, " +
                "CloseDate = @CloseDate, " +
                "CloseCost = @CloseCost " +
                "WHERE OrderID = @OrderId AND Symbol = @Symbol";


            using (SqlConnection conn = ConnectToDb())
            {
                using (SqlCommand querySavePosition = new SqlCommand(sqlQuery))
                {
                    querySavePosition.Connection = conn;
                    querySavePosition.Parameters.Add("@Filled", SqlDbType.Float).Value = ibkrOrderStatus.Filled;
                    querySavePosition.Parameters.Add("@Status", SqlDbType.NVarChar, 25).Value = ibkrOrderStatus.Status;
                    querySavePosition.Parameters.Add("@Remaining", SqlDbType.Float).Value = ibkrOrderStatus.Remaining;
                    querySavePosition.Parameters.Add("@AvgFillPrice", SqlDbType.Float).Value = ibkrOrderStatus.AvgFillPrice;
                    querySavePosition.Parameters.Add("@CloseDate", SqlDbType.DateTime).Value = ibkrOrderStatus.StatusDateTime;
                    querySavePosition.Parameters.Add("@CloseCost", SqlDbType.Float).Value = ibkrOrderStatus.Filled * ibkrOrderStatus.AvgFillPrice;
                    querySavePosition.Parameters.Add("@OrderId", SqlDbType.Int).Value = ibkrOrderStatus.OrderId;
                    querySavePosition.Parameters.Add("@Symbol", SqlDbType.NVarChar, 25).Value = openOrder.Ticker;

                    try
                    {
                        conn.Open();

                        querySavePosition.ExecuteNonQuery();
                        return 200;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(ex.ToString());
                        return -1;
                    }
                    finally
                    {
                        Disconnect(conn);
                    }
                }
            }
        }

        private bool PositionRecordExists(int OrderId, string symbol, string status)
        {
            // Check if this _position has already been written so it can be updated
            using (SqlConnection conn = ConnectToDb())
            {
                SqlCommand check_existing = new SqlCommand("select count(*) from dbo.ugochukwu_positions " +
                    "WHERE OrderId = @OrderId AND Symbol = @Symbol AND Status != 'Filled'", conn);
                check_existing.Parameters.AddWithValue("@orderId", OrderId);
                check_existing.Parameters.AddWithValue("@Symbol", symbol);

                try
                {
                    conn.Open();

                    int recordExist = (int)check_existing.ExecuteScalar();
                    if (recordExist > 0)
                        return true;
                    else
                        return false;
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    return false;
                }
                finally
                {
                    Disconnect(conn);
                }
            }

        }

        public void UpdateCancelOrderAsync(int orderid, string symbol)
        {
            return;
            //Task<int>.Factory.StartNew(() => UpdateCanceledOrder(orderid, symbol));
        }

        private int UpdateCanceledOrder(int orderid, string symbol)
        {
            string sqlQuery = "UPDATE dbo.ugochukwu_positions SET " +
                "Status = @Status, " +
                "CloseDate = @CloseDate " +
                "WHERE OrderID = @OrderId AND Symbol = @Symbol";


            using (SqlConnection conn = ConnectToDb())
            {
                using (SqlCommand queryCancelPosition = new SqlCommand(sqlQuery))
                {
                    queryCancelPosition.Connection = conn;
                    queryCancelPosition.Parameters.Add("@Status", SqlDbType.NVarChar, 25).Value = Constants.Cancelled;
                    queryCancelPosition.Parameters.Add("@CloseDate", SqlDbType.DateTime).Value = TimeHelper.EstNow;
                    queryCancelPosition.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderid;
                    queryCancelPosition.Parameters.Add("@Symbol", SqlDbType.NVarChar, 25).Value = symbol;

                    try
                    {
                        conn.Open();

                        queryCancelPosition.ExecuteNonQuery();
                        return 200;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(ex.ToString());
                        return -1;
                    }
                    finally
                    {
                        Disconnect(conn);
                    }
                }
            }
        }


        #region ===============   Legacy Position Update ===============
        // ===============   Legacy Quantity Update ===============
        public void SavePositionAsync(IbkrPosition ibkrPosition)
        {
            Console.WriteLine("Main Thread ==> " + Thread.CurrentThread.ManagedThreadId);
            Task<int>.Factory.StartNew(() => InsertPosition(ibkrPosition));
            Console.WriteLine("Main Thread  Continuing ==> " + Thread.CurrentThread.ManagedThreadId);
        }


        public int InsertPosition(IbkrPosition ibkrPosition)
        {
            Console.WriteLine("Worker Thread ==> " + Thread.CurrentThread.ManagedThreadId);
            string sqlQuery = "INSERT INTO dbo.ibkr_positions(DateTime, Symbol, Quantity, MarketPrice, MarketValue, AverageCost, UnrealizedPNL, RealizedPNL, AccountName)" +
                " VALUES(@DateTime, @Symbol, @Quantity, @MarketPrice, @MarketValue, @AverageCost, @UnrealizedPNL, @RealizedPNL, @AccountName)";

            using (SqlConnection conn = ConnectToDb())
            {
                using (SqlCommand querySavePosition = new SqlCommand(sqlQuery))
                {
                    querySavePosition.Connection = conn;
                    querySavePosition.Parameters.Add("@DateTime", SqlDbType.DateTime).Value = ibkrPosition.DateTime.ToString();
                    querySavePosition.Parameters.Add("@Symbol", SqlDbType.NVarChar, 5).Value = ibkrPosition.Symbol;
                    querySavePosition.Parameters.Add("@Quantity", SqlDbType.SmallInt).Value = ibkrPosition.Position;
                    querySavePosition.Parameters.Add("@MarketPrice", SqlDbType.Float).Value = ibkrPosition.MarketPrice;
                    querySavePosition.Parameters.Add("@MarketValue", SqlDbType.Float).Value = ibkrPosition.MarketValue;
                    querySavePosition.Parameters.Add("@AverageCost", SqlDbType.Float).Value = ibkrPosition.AverageCost;
                    querySavePosition.Parameters.Add("@UnrealizedPNL", SqlDbType.Float).Value = ibkrPosition.UnrealizedPNL;
                    querySavePosition.Parameters.Add("@RealizedPNL", SqlDbType.Float).Value = ibkrPosition.RealizedPNL;
                    querySavePosition.Parameters.Add("@AccountName", SqlDbType.NVarChar, 20).Value = ibkrPosition.AccountName;

                    try
                    {
                        conn.Open();

                        querySavePosition.ExecuteNonQuery();
                        return 200;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(ex.ToString());
                        return 500;
                    }
                    finally
                    {
                        Disconnect(conn);
                    }
                }
            }
        } 
        #endregion
    }
}
