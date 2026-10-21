using System;

namespace BotanIA.Domain.Entities
{
    public class Notification
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid UserId { get; set; }
        public string Title { get; set; } = null!;
        public string Body { get; set; } = null!;
        public string Kind { get; set; } = null!;
        public Guid? TargetId { get; set; } // OJO: Es Guid?, no int
        public string Icon { get; set; } = null!;
        public string? ActionLabel { get; set; }
        public string SourceType { get; set; } = null!;
        public Guid SourceId { get; set; } // OJO: Es Guid, no int
        public string Priority { get; set; } = "normal";
        public DateTimeOffset? ReadAt { get; set; }
        public DateTimeOffset? ResolvedAt { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }
}