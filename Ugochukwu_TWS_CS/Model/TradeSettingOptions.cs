namespace Ugochukwu_TWS_CS.Model
{
    public sealed class TradeSettingOptions
    {
        /*
         * "TradeSettings": {
                            "Passphrase": "Obinna@20009",
                            "PAPER_ACCT_ID": "DU4960545",
                            "LIVE_ACCT_ID": "U8086425",
                            "ACTIVE_ACCT": "IBKR_PAPER"
                          },
         */

        public string Passphrase { get; set; }
        public string PAPER_ACCT_ID { get; set; }
        public string LIVE_ACCT_ID { get; set; }
        public string ACTIVE_ACCT { get; set; }
    }
}
