using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public class ApiUsageDailyConfiguration : IEntityTypeConfiguration<ApiUsageDaily>
{
    public void Configure(EntityTypeBuilder<ApiUsageDaily> builder)
    {
        builder.ToTable("api_usage_dailies", "guidance");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.ApiName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.Date)
            .IsRequired();

        builder.Property(e => e.RequestCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.HasIndex(e => new { e.ApiName, e.Date })
            .IsUnique()
            .HasDatabaseName("uq_api_usage_dailies_api_name_date");
    }
}