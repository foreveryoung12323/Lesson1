namespace BlockChainP33.Models
{
    public class TicketOrder
    {
        public int OrderId { get; set; }
        public string BuyerName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal Fee { get; set; }
        public string TransactionId { get; set; } = string.Empty;
        public string? TicketNumber { get; set; }
    }
}