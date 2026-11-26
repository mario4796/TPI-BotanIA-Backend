using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace BotanIA.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BotanIADbContext))]
[Migration("20261126000000_PremiumSubscriptions")]
public partial class PremiumSubscriptions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE accounts.app_user
                ADD COLUMN IF NOT EXISTS premium_expires_at timestamptz;

            CREATE TABLE IF NOT EXISTS accounts.plan_subscription (
                id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
                user_id uuid NOT NULL REFERENCES accounts.app_user(id) ON DELETE RESTRICT,
                plan_code varchar(50) NOT NULL DEFAULT 'premium_monthly',
                duration_days integer NOT NULL DEFAULT 30 CHECK (duration_days > 0),
                amount decimal(10, 2) NOT NULL CHECK (amount >= 0),
                status varchar(50) NOT NULL DEFAULT 'pending',
                mp_payment_id varchar(100),
                starts_at timestamptz,
                expires_at timestamptz,
                created_at timestamptz NOT NULL DEFAULT now(),
                CONSTRAINT ck_plan_subscription_status
                    CHECK (status IN ('pending', 'approved', 'rejected'))
            );

            CREATE INDEX IF NOT EXISTS ix_plan_subscription_user_created
                ON accounts.plan_subscription(user_id, created_at DESC);

            CREATE INDEX IF NOT EXISTS ix_plan_subscription_status
                ON accounts.plan_subscription(status);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS accounts.plan_subscription;
            ALTER TABLE accounts.app_user DROP COLUMN IF EXISTS premium_expires_at;
            """);
    }
}
