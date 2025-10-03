using log4net;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{
    public class PnLWriterService : BackgroundService
    {
        private readonly PnLTracker _pnlTracker;
        private static ILog logger = LogManager.GetLogger(typeof(PnLWriterService));

        public PnLWriterService(PnLTracker pnlTracker)
        {
            _pnlTracker = pnlTracker;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var now = TimeHelper.EstNow;
                var nextRun = new DateTime(now.Year, now.Month, now.Day, 20, 0, 0);
                if (now > nextRun) nextRun = nextRun.AddDays(1);

                var delay = nextRun - now;
                logger.Info($"PnLWriterService will run in {delay.TotalMinutes} minutes");
                await Task.Delay(delay, stoppingToken);

                try
                {
                    var allPnL = _pnlTracker.GetAllPnL();
                    var folder = Path.Combine(AppContext.BaseDirectory, "Reports", "PnL");
                    Directory.CreateDirectory(folder);
                    var filePath = Path.Combine(folder, $"PnL_{TimeHelper.EstNow:yyyyMMdd}.xlsx");
                    //var filePath = $"PnL_{TimeHelper.EstNow:yyyyMMdd}.xlsx";

                    using var workbook = new ClosedXML.Excel.XLWorkbook();
                    var worksheet = workbook.Worksheets.Add("PnL");
                    worksheet.Cell(1, 1).Value = "Symbol";
                    worksheet.Cell(1, 2).Value = "RealizedPnL";
                    worksheet.Cell(1, 3).Value = "UnrealizedPnL";

                    int row = 2;
                    foreach (var entry in allPnL)
                    {
                        worksheet.Cell(row, 1).Value = entry.Key;
                        worksheet.Cell(row, 2).Value = entry.Value.RealizedPnL;
                        worksheet.Cell(row, 3).Value = entry.Value.UnrealizedPnL;
                        row++;
                    }

                    var tradesSheet = workbook.Worksheets.Add("Trades");
                    tradesSheet.Cell(1, 1).Value = "Timestamp";
                    tradesSheet.Cell(1, 2).Value = "Symbol";
                    tradesSheet.Cell(1, 3).Value = "Side";
                    tradesSheet.Cell(1, 4).Value = "Quantity";
                    tradesSheet.Cell(1, 5).Value = "Price";
                    tradesSheet.Cell(1, 6).Value = "IsCloseOfPosition";
                    tradesSheet.Cell(1, 7).Value = "RealizedPnL";

                    int tRow = 2;
                    foreach (var entry in allPnL)
                    {
                        var trades = _pnlTracker.GetTradeExecutions(entry.Key);
                        foreach (var trade in trades)
                        {
                            tradesSheet.Cell(tRow, 1).Value = trade.Timestamp;
                            tradesSheet.Cell(tRow, 2).Value = trade.Symbol;
                            tradesSheet.Cell(tRow, 3).Value = trade.Side;
                            tradesSheet.Cell(tRow, 4).Value = trade.Quantity;
                            tradesSheet.Cell(tRow, 5).Value = trade.Price;
                            tradesSheet.Cell(tRow, 6).Value = trade.IsCloseOfPosition;
                            tradesSheet.Cell(tRow, 7).Value = trade.RealizedPnL;
                            tRow++;
                        }
                    }

                    workbook.SaveAs(filePath);
                    logger.Info($"PnL written to {filePath}");
                }
                catch (Exception ex)
                {
                    logger.Error($"Error writing PnL to Excel file: \n{ex}");
                }
            }
        }
    }

}
