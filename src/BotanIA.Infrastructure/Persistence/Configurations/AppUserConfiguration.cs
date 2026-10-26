using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable("app_user", "accounts");
        builder.HasKey(x => x.Id);
        
        builder.Property(x => x.TemperatureUnit).HasDefaultValue("celsius");
        builder.Property(x => x.PlanTier).HasDefaultValue("freemium");
        builder.Property(x => x.TimeZone).HasDefaultValue("America/Argentina/Buenos_Aires");
        
        builder.HasCheckConstraint("ck_app_user_email_not_blank", "btrim(email) <> ''");
        builder.HasCheckConstraint("ck_app_user_password_hash_not_blank", "btrim(password_hash) <> ''");
        builder.HasCheckConstraint("ck_app_user_display_name_not_blank", "btrim(display_name) <> ''");
        builder.HasCheckConstraint("ck_app_user_plan_tier", "plan_tier IN ('freemium', 'premium')");
        builder.HasCheckConstraint("ck_app_user_temperature_unit", "temperature_unit IN ('celsius', 'fahrenheit')");
        builder.HasIndex(x => x.Email)
            .IsUnique()
            .HasDatabaseName("ux_app_user_email_normalized");
    }
}
