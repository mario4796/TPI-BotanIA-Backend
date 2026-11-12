using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Domain.Entities
{
    public class Order
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = "pending"; // pending, approved, rejected, shipped
        public string? MpPaymentId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<OrderItem> Items { get; set; } = [];
    }
}
