using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Domain.Entities
{
    public class Order
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public decimal SubtotalAmount { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string ShippingAddress { get; set; } = string.Empty;
        public string ShippingPostalCode { get; set; } = string.Empty;
        public decimal? ShippingDistanceKm { get; set; }
        public decimal ShippingAmount { get; set; }
        public string Status { get; set; } = "pending"; // pending, approved, rejected, shipped
        public string? MpPaymentId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<OrderItem> Items { get; set; } = [];
    }
}
