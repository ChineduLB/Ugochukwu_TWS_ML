using OfficeOpenXml;
using System.Globalization;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{
    public class MktDeptDataWriter
    {
        private readonly object fileLock = new();
        private readonly string filePath = Model.Constants.MktDeptDataWriterPath; 

        public MktDeptDataWriter()
        {
            ExcelPackage.License.SetNonCommercialOrganization("Ugochukwu");
        }

        // (int tickerId, int _position, int operation, int side, double price, decimal size, bool isSmartDepth, string marketMaker = "None" )
        // symbol, _position, price, size, side, sideName, operation, marketMaker, isSmartDepth
        public void WriteRow(string symbol, int position, double price, decimal size, int side, string sideName, int operation, string marketMaker, bool isSmartDepth)
        {
            lock (fileLock)
            {
                var file = new FileInfo(filePath);
                using var package = file.Exists ? new ExcelPackage(file) : new ExcelPackage();

                //var ws = package.Workbook.Worksheets.FirstOrDefault() ?? package.Workbook.Worksheets.Add("L2");

                var sheet = package.Workbook.Worksheets.FirstOrDefault(ws => ws.Name == symbol)
                   ?? package.Workbook.Worksheets.Add(symbol);

                int row = sheet.Dimension?.Rows + 1 ?? 1;

                sheet.Cells[row, 1].Value = TimeHelper.EstNow.ToString("yyyy-MM-dd HH:mm:ss.fff");
                sheet.Cells[row, 2].Value = symbol;
                sheet.Cells[row, 3].Value = position;
                sheet.Cells[row, 4].Value = price.ToString("F2", CultureInfo.InvariantCulture);
                sheet.Cells[row, 5].Value = size;
                sheet.Cells[row, 6].Value = side;
                sheet.Cells[row, 7].Value = sideName;
                sheet.Cells[row, 8].Value = operation;
                sheet.Cells[row, 9].Value = marketMaker;
                sheet.Cells[row, 10].Value = isSmartDepth;

                package.SaveAs(file);
            }
        }

        public void WriteHeaders(ExcelPackage package)
        {
            //using var package = file.Exists ? new ExcelPackage(file) : new ExcelPackage();
            foreach (var worksheet in package.Workbook.Worksheets)
            {
                if (worksheet.Dimension == null || worksheet.Dimension.Rows == 0)
                {
                    worksheet.Cells[1, 1].Value = "Timestamp";
                    worksheet.Cells[1, 2].Value = "symbol";
                    worksheet.Cells[1, 3].Value = "_position";
                    worksheet.Cells[1, 4].Value = "price";
                    worksheet.Cells[1, 5].Value = "size";
                    worksheet.Cells[1, 6].Value = "side";
                    worksheet.Cells[1, 7].Value = "sideName";
                    worksheet.Cells[1, 8].Value = "operation";
                    worksheet.Cells[1, 9].Value = "marketMaker";
                    worksheet.Cells[1, 10].Value = "isSmartDepth";
                }
            }
        }
    }
}
