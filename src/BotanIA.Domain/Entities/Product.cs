using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Domain.Entities
{
    public class Product
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int Stock { get; set; }
        public decimal Price { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<ProductImage> Images { get; set; } = [];
    }
}
