using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class NurseryReviewConfiguration : IEntityTypeConfiguration<NurseryReview>
{
    public void Configure(EntityTypeBuilder<NurseryReview> builder)
    {
        builder.ToTable("nursery_review", "garden");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CreatedAt).HasDefaultValueSql("now()");

        builder.HasCheckConstraint("ck_nursery_review_author_not_blank", "btrim(author_name) <> ''");
        builder.HasCheckConstraint("ck_nursery_review_comment_not_blank", "btrim(comment) <> ''");
        builder.HasCheckConstraint("ck_nursery_review_rating", "rating BETWEEN 1 AND 5");

        builder.HasIndex(x => x.NurseryId).HasDatabaseName("ix_nursery_review_nursery");
    }
}
