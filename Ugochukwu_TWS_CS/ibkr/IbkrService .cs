using IBApi;
using log4net;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.BackTest;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;

namespace Ugochukwu_TWS_CS.ibkr
{
    public partial class IbkrService : EWrapper, IHostedService, IDisposable
    {
        private static ILog logger = LogManager.GetLogger(typeof(IbkrService));

        private string paperActID { get; set; }
        private string liveAcctID { get; set; }
        public static bool _isConnected;

        // inside your IbkrService class
        public event Action<int, IBApi.Bar>? HistoricalBar;                // (reqId, bar)
        public event Action<int, string, string>? HistoricalDataEnded;     // (reqId, start, end)

        private Thread? _readerThread;
        private CancellationTokenSource? _cts;
        private Task? _connMonitorTask;

        public readonly EReaderSignal Signal;
        public EClientSocket ClientSocket { get; private set; }

        private readonly IConfiguration _configuration;
        private readonly IOrderIdProvider _orderIdProvider;

        public string BboExchange { get; private set; }

        public string CurrentActiveAccount { get; private set; }

        // Injected dependencies
        public OrderStore OrderManager { get; }
        public PositionStore PositionsManager { get; }
        public PnLTracker PnlTracker { get; }
        public ExecutionTracker ExecTracker { get; }
        public VwapTracker _vwapTrackerSvc { get; }
        public MarketDataIdGen _symbolsToReqIdMgr { get; }
        public IServiceScopeFactory _scopeFactory { get; }
        public IHistoricalDataQueue _historicalDataQueue { get; }
        public ExitTrendAnalyzer _exitTrendAnalyzer { get; }
        public ISymbolWorkQueueManager _workQueueManager { get; }
        public TrailingTakeProfitManager _trailingTPManager { get; }
        public ITickPriceQueue _tickPriceQueue { get; }
        public TakeProfitService _takeProfitService { get; }
        public StopLossManager _stopLossManager { get; }
        public L2UpdateCache _l2DataSvc { get; }
        public Dictionary<int, string> _l2TickerIdToSymbol { get; }
        public IServiceProvider _serviceProvider { get; }

        public IBboCache _bboCache { get; }

        private TradeSettingOptions _tradeSetting;

        public int NextOrderId
        {
            get => _orderIdProvider.GetNextOrderId();
            set => _orderIdProvider.SetNextOrderId(value);
        }

        public IbkrService(
            IConfiguration configuration,
            OrderStore orderStore,
            PositionStore positionMgr,
            PnLTracker pnlTracker,
            ExecutionTracker execTracker,
            VwapTracker vwapCalSvc,
            L2UpdateCache l2Datastore,
            MarketDataIdGen symbolsToReqIdManager,
            IServiceScopeFactory scopeFactory,
            IHistoricalDataQueue historicalDataQueue,
            ExitTrendAnalyzer exitTrendAnalyzer,
            ISymbolWorkQueueManager workQueueManager,
            IServiceProvider serviceProvider,
            TrailingTakeProfitManager trailingTakeProfitManager,
            ITickPriceQueue tickPriceQueue,
            TakeProfitService takeProfitService,
            IOrderIdProvider orderIdProvider,
            IBboCache bboCache
        )
        {
            _configuration = configuration;
            OrderManager = orderStore;
            PositionsManager = positionMgr;
            PnlTracker = pnlTracker;
            ExecTracker = execTracker;
            _vwapTrackerSvc = vwapCalSvc;
            _symbolsToReqIdMgr = symbolsToReqIdManager;
            _scopeFactory = scopeFactory;
            _historicalDataQueue = historicalDataQueue;
            _exitTrendAnalyzer = exitTrendAnalyzer;
            _workQueueManager = workQueueManager;
            _serviceProvider = serviceProvider;
            _trailingTPManager = trailingTakeProfitManager;
            _tickPriceQueue = tickPriceQueue;
            _takeProfitService = takeProfitService;
            _stopLossManager = _trailingTPManager.StopLossMgr;
            _l2DataSvc = l2Datastore;
            _l2TickerIdToSymbol = _symbolsToReqIdMgr.GetTickerMap();
            _orderIdProvider = orderIdProvider;
            _bboCache = bboCache;

            // set account
            var accountName = _configuration["TradeSettings:ACTIVE_ACCT"];
            paperActID = _configuration["TradeSettings:PAPER_ACCT_ID"];
            liveAcctID = _configuration["TradeSettings:LIVE_ACCT_ID"]; 
            
            CurrentActiveAccount = accountName switch
            {
                Model.Constants.IBKR_PAPER => paperActID,
                Model.Constants.IBKR_LIVE => liveAcctID,
                _ => throw new Exception("TradeSettings:ACTIVE_ACCT must be Paper or Live"),
            };

            // construct API objects only; no connect yet
            Signal = new EReaderMonitorSignal();
            ClientSocket = new EClientSocket(this, Signal);
        }

        // ---------------- IHostedService ----------------

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            logger.Info("IbkrService StartAsync: connecting to IBKR...");
            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            ConnectToIbkrApi(); // kicks off reader thread

            // Wait bounded time for NextOrderId so we don't hang startup indefinitely
            var ok = await WaitForNextOrderIdAsync(TimeSpan.FromSeconds(30), _cts.Token);
            if (!ok)
            {
                logger.Error("Timed out waiting for NextOrderId from IBKR. Service will still run and retry.");
            }

            // Your initial requests/subscriptions
            StartMarketDataSubscriptions();
            RequestAllOpenOrders();
            RequestAllHelpdPositions();

            // Optional: run a periodic connection monitor
            _connMonitorTask = Task.Run(() => ConnectionMonitorLoop(_cts.Token), _cts.Token);

            // Any custom startup hooks
            var startup = new UgoChukwuStartupHandler();
            startup.OnStart();

            logger.Info("IbkrService StartAsync complete.");
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.Info("IbkrService StopAsync: cleaning up...");
            try
            {
                _cts?.Cancel();

                // stop periodic monitor
                if (_connMonitorTask is not null)
                {
                    try { _connMonitorTask.Wait(TimeSpan.FromSeconds(5)); } catch { /* ignore */ }
                }

                // cancel live subscriptions first
                CancelMarketDataSubscriptions();

                // stop reader loop & disconnect
                DisconnectApi();
            }
            catch (Exception ex)
            {
                logger.Error("Error during StopAsync", ex);
            }
            finally
            {
                _cts?.Dispose();
                _cts = null;
            }

            logger.Info("IbkrService StopAsync complete.");
            return Task.CompletedTask;
        }

        // ---------------- Connect / Reader ----------------

        private void ConnectToIbkrApi()
        {
            logger.Info("Connecting to IBKR...");
            if (CurrentActiveAccount == liveAcctID)
            {
                ClientSocket.eConnect("127.0.0.1", 7496, 0);
                logger.Info("Connected to IBKR LIVE Trading Account");
            }
            else
            {
                ClientSocket.eConnect("127.0.0.1", 7498, 0);
                logger.Info("Connected to IBKR PAPER Trading Account");
            }

            var reader = new EReader(ClientSocket, Signal);
            reader.Start();

            _readerThread = new Thread(() =>
            {
                try
                {
                    while (ClientSocket.IsConnected())
                    {
                        Signal.waitForSignal();
                        reader.processMsgs();
                    }
                }
                catch (ThreadAbortException) { /* shutting down */ }
                catch (Exception ex)
                {
                    logger.Error("EReader loop crashed", ex);
                }
            })
            { IsBackground = true };

            _readerThread.Start();
        }

        private async Task<bool> WaitForNextOrderIdAsync(TimeSpan timeout, CancellationToken ct)
        {
            var start = DateTime.UtcNow;
            while (NextOrderId <= 0 && (DateTime.UtcNow - start) < timeout)
            {
                ct.ThrowIfCancellationRequested();
                logger.Info("Waiting for NextOrderId...");
                await Task.Delay(250, ct);
            }
            return NextOrderId > 0;
        }

        private async Task ConnectionMonitorLoop(CancellationToken ct)
        {
            var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
            try
            {
                while (await timer.WaitForNextTickAsync(ct))
                {
                    CheckConnection(null);
                }
            }
            catch (OperationCanceledException) { /* normal */ }
            catch (Exception ex)
            {
                logger.Error("Connection monitor loop error", ex);
            }
        }

        public void DisconnectApi()
        {
            logger.Info("Disconnecting IBKR API...");
            try
            {
                if (ClientSocket.IsConnected())
                    ClientSocket.eDisconnect();
            }
            catch (Exception ex)
            {
                logger.Error("Error during eDisconnect", ex);
            }

            try
            {
                if (_readerThread is not null && _readerThread.IsAlive)
                {
                    // give the reader thread a moment to exit
                    if (!_readerThread.Join(2000))
                        _readerThread.Interrupt();
                }
            }
            catch { /* ignore */ }
            finally
            {
                _readerThread = null;
            }
        }

        // ---------------- Your existing public ops ----------------

        public void RequestAllOpenOrders() => ClientSocket.reqAllOpenOrders();
        public void RequestAllHelpdPositions() => ClientSocket.reqPositions();

        public void CheckConnection(object? state)
        {
            if (!IsConnected())
            {
                logger.Error("Lost connection. Reconnecting...");
                ConnectToIbkrApi();
            }
        }

        public bool IsConnected()
        {
            var result = ClientSocket.IsConnected() && _isConnected;
            return result;
        }

        public void ConnectApi()
        {
            logger.Info("Start Connection to IBKR to Complete !!!");

            // Connect API
            ConnectToIbkrApi();

            // Request Positions, _ordersMgr, L2 Order MarketDepth,  Account Details, 
            StartMarketDataSubscriptions();

            logger.Info("Connection to IBKR to Complete !!!");
        }

        //// Start subscriptions you already had (left as-is)
        //private void StartMarketDataSubscriptions()
        //{
        //    // Request Positions, L2, account details, realtime bars, etc.
        //    // (your existing implementation)
        //}

        //private void CancelMarketDataSubscriptions()
        //{
        //    // Your existing cancellation of market data / depth / bars etc.
        //}

        public void Dispose()
        {
            try { DisconnectApi(); } catch { /* ignore */ }
        }
    }
}
