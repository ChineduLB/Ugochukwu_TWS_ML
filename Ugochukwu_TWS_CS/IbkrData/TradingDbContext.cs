using DocumentFormat.OpenXml.InkML;
using Microsoft.EntityFrameworkCore;
using Ugochukwu_TWS_CS.BackTest;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.IbkrData
{
    public class TradingDbContext : DbContext
    {
        public DbSet<HistoricalData> HistoricalData { get; set; }
        public DbSet<TickPriceRecord> TickPriceRecords { get; set; }
        public DbSet<TrailOrderAdjustment> TrailOrderAdjustments { get; set; }

        public DbSet<StockTradeEntryDetail> StockTradeEntryDetails { get; set; }


        public TradingDbContext(DbContextOptions<TradingDbContext> options)
        : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<HistoricalData>(e =>
            {
                e.ToTable("HistoricalData");
                e.HasKey(x => x.Id);

                e.Property(x => x.Symbol).IsRequired().HasMaxLength(16);
                e.Property(x => x.IsStale).HasMaxLength(8);

                e.Property(x => x.LiquidityTier).HasMaxLength(16);
                e.Property(x => x.OrderBookBias).HasMaxLength(16);

                // Helpful indexes for reads/analytics
                e.HasIndex(x => x.Symbol);
                e.HasIndex(x => x.BarTimeUtc);
                e.HasIndex(x => new { x.Symbol, x.BarTimeUtc });

                e.Property(p => p.SpreadFraction)
                 .HasComputedColumnSql(
                     "CASE WHEN [BestBidPrice] > 0 AND [BestAskPrice] > 0 AND ([BestBidPrice]+[BestAskPrice]) > 0 " +
                     "THEN ROUND(([BestAskPrice]-[BestBidPrice]) / NULLIF(([BestBidPrice]+[BestBidPrice]) / 2.0, 0), 6) " +
                     "ELSE 0.0 END",
                     stored: true);

            });

            modelBuilder.Entity<TickPriceRecord>().ToTable("TickPriceRecord").HasKey(t => t.Id);

            modelBuilder.Entity<TrailOrderAdjustment>().ToTable("TrailOrderAdjustment").HasKey(x => x.Id);
            modelBuilder.Entity<TrailOrderAdjustment>().HasIndex(x => new { x.Symbol, x.TimestampEst });

            modelBuilder.Ignore<TickSizeRecord>();
            modelBuilder.Ignore<MergedTickRecord>();

            // StockTradeEntryDetail mapping (as you have)
            modelBuilder.Entity<StockTradeEntryDetail>(e =>
            {
                e.ToTable("StockTradeEntryDetails");
                e.HasKey(x => x.Id);

                e.Property(x => x.Symbol).IsRequired().HasMaxLength(16);
                e.Property(x => x.AlertTime).HasMaxLength(32);

                e.Property(x => x.LiquidityTier).HasMaxLength(16);
                e.Property(x => x.OrderBookBias).HasMaxLength(32);
                e.Property(x => x.BboMessage).HasMaxLength(64);
                e.Property(x => x.ObiMessage).HasMaxLength(64);
                e.Property(x => x.GoodSpread).HasMaxLength(8);
                e.Property(x => x.HittingBid).HasMaxLength(8);
                e.Property(x => x.LiftingAsk).HasMaxLength(8);

                e.HasIndex(x => x.Symbol);
                e.HasIndex(x => x.AlertTime);
                e.HasIndex(x => new { x.Symbol, x.AlertTime });
            });
        }
    }
}
