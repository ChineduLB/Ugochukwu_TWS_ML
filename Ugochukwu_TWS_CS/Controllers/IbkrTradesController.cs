using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.Drawing.Diagrams;
using DocumentFormat.OpenXml.Office2013.Excel;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Wordprocessing;
using log4net;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json;
using OfficeOpenXml.Packaging.Ionic.Zlib;
using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.CoinbaseConnector;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.MarketDataHandler;
using Ugochukwu_TWS_CS.ML.Models;
using Ugochukwu_TWS_CS.ML.Services;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.RobinhoodConnector;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;
using static System.Runtime.InteropServices.JavaScript.JSType;

// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace Ugochukwu_TWS_CS.Controllers
{
    //[Route("api/[controller]")]
    [Route("/")]
    [ApiController]
    [ApiExplorerSettings(IgnoreApi = true)]
    public class IbkrTradesController : ControllerBase
    {
        private static ILog logger = LogManager.GetLogger(typeof(IbkrTradesController));
        public IConfiguration Configuration { get; }

        private readonly IbkrService IbkrSvc;

        private readonly LabelingJob _labelingJob;   // <-- inject here


        public IbkrTradesController(IConfiguration configuration, IbkrService ibkrService, LabelingJob labelingJob)
        {
            Configuration = configuration;
            //logger.Info(Configuration["TradeSettings:passphrase"]);
            IbkrSvc = ibkrService;
            _labelingJob = labelingJob;
        }


        // POST api/IbkrTrades
        [HttpPost]
        public async Task<string> Post([FromBody] object json)
        {
            TradeAlert tradeAlert = new TradeAlert();
            try
            {
                tradeAlert = TradeAlert.DeserializeTradeAlert(json);

                if (tradeAlert.Passphrase != Configuration["TradeSettings:passphrase"])
                {
                    logger.Info($"Invalid passphrase specified. for {tradeAlert.Ticker}");
                    return "Invalid passphrase specified.";
                }

                // Send all Crypto Requests to Coinbase Server
                if (tradeAlert.SecType == Constants.CRYPTO)
                {
                    await new RobinhoodHandlerClient().SendReqquest(json);
                    logger.Info($"Recieved Non Stock Request: {tradeAlert.SecType} received for: {tradeAlert.Ticker}");
                    return string.Empty;
                }

                logger.Info($"TradingView _tradeAlert Raw: {tradeAlert.ToString()}");


                if (tradeAlert.Ticker == "IBKR_START")
                {
                    string signal = $"Kick Started IBKR Service with Dummy _tradeAlert";
                    logger.Info(signal);
                    return signal;
                }
                else
                {
                    //IbkrSvc.EnqueueTradeEntryCheck(tradeAlert.Ticker, tradeAlert);
                    //_pipeline.Handle(tradeAlert);
                    logger.Info($"Trade Alerts Now handled from IBKR _tradeAlert Gen... ignoring TradingView _tradeAlert: \n{tradeAlert}");
                }

                return tradeAlert.ToString();
            }
            catch (Exception ex)
            {
                logger.Error($"Error Processing {tradeAlert.Bias} Request for {tradeAlert.Ticker}. Exception:= {ex}");
                LogError(TimeHelper.EstNow, tradeAlert.ToString(), ex.ToString());
                return ex.Message;
            }

        }

        /// <summary>
        /// Base Labeling Run
        /// </summary>
        /// <param name="req"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        // POST /ml/labeling/run
        [HttpPost("ml/labeling/run")]
        public async Task<IActionResult> RunLabeling([FromBody] LabelingRequest req, CancellationToken ct)
        {
            var outFile = await _labelingJob.RunAsync(
                req.Symbols ?? Array.Empty<string>(),
                req.StartEst,
                req.EndEst,
                req.OutputCsv,
                ct);

            return Ok(new { Output = outFile });
        }


        /// <summary>
        /// Weekly/high-RVOL (e.g., last 14 days, RVOL ≥ 1.2):
        /// </summary>
        /// <param name="req"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        // POST /ml/labeling/run
        [HttpPost("ml/labeling/runweekly")]
        public async Task<IActionResult> RunWeeklyLabeling([FromBody] LabelingRequest req, CancellationToken ct)
        {
            var outFile = await _labelingJob.RunHighRvolAsync(
                req.Symbols ?? Array.Empty<string>(),
                req.DaysBack,
                req.MinAvgRvol,
                null,
                ct);

            return Ok(new { Output = outFile });
        }


        /// <summary>
        /// Top 10 high-RVOL days per symbol over last 180 days:
        /// </summary>
        /// <param name="req"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        // POST /ml/labeling/run
        [HttpPost("ml/labeling/topNrvol")]
        public async Task<IActionResult> RunHighRvolAsync([FromBody] LabelingRequest req, CancellationToken ct)
        {
            var outFile = await _labelingJob.RunHighRvolAsync(
                req.Symbols ?? Array.Empty<string>(),
                req.DaysBack > 0 ? req.DaysBack : 180,
                null,
                (int?)(req.TopNPerSymbol > 0 ? req.TopNPerSymbol : 16),
                ct);

            return Ok(new { Output = outFile });
        }


        // GET: api/IbkrTrades
        [HttpGet]
        public IEnumerable<string> Get()
        {
            return new string[] { "value1 One", "value2 Two" };
        }

        // GET api/IbkrTrades/5
        [HttpGet("{id}")]
        public string Get(int id)
        {
            return "value";
        }


        // PUT api/IbkrTrades/5
        [HttpPut("{id}")]
        public void Put(int id, [FromBody] string value)
        {
        }

        // DELETE api/IbkrTrades/5
        [HttpDelete("{id}")]
        public void Delete(int id)
        {
        }

        public void LogError(DateTime errordate, string tradedetail, string errormsg)
        {
            try
            {
                IbkrUtils.LogCurrentCallStack("IbkrTradesController");
                //DataAccessHandler dh = new DataAccessHandler();
                //dh.LogException(errordate, tradedetail, errormsg);
            }
            catch (Exception ex)
            {
                logger.Error("Error in Error Logger !!! " + ex.ToString());
            }
        }


    }
}
