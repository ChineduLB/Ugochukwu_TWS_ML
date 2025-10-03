namespace Ugochukwu_TWS_CS.Model
{
    using System;
    using System.ComponentModel.DataAnnotations;
    using System.ComponentModel.DataAnnotations.Schema;

    [Table("TickPriceRecord")]
    public class TickPriceRecord
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string Symbol { get; set; }

        public int Field { get; set; }         // e.g., BID=1, ASK=2, LAST=4

        [Column(TypeName = "decimal(18,6)")]
        public double Price { get; set; }

        public double Size { get; set; }

        public DateTime TimestampUtc { get; set; }

        public DateTime TimestampEst { get; set; }
    }

}
