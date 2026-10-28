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

        var september = new DateTimeOffset(2026, 9, 12, 15, 0, 0, TimeSpan.Zero);
        var october = new DateTimeOffset(2026, 10, 2, 18, 30, 0, TimeSpan.Zero);

        builder.HasData(
            Review(NurseryCatalog.ReviewEcoSemillaMariana, NurseryCatalog.EcoSemilla, "Mariana R.", 5, "Buena variedad de plantas de interior y sustratos. Me ayudaron a elegir una planta para un ambiente con poca luz.", october),
            Review(NurseryCatalog.ReviewEcoSemillaLucas, NurseryCatalog.EcoSemilla, "Lucas P.", 4, "Buen asesoramiento y precios claros. El sábado estaba lleno, pero atendieron rápido.", september),
            Review(NurseryCatalog.ReviewLaRaizSofia, NurseryCatalog.LaRaiz, "Sofía M.", 5, "Maceta y planta salieron sanas. Volvería a comprar el sustrato.", october),
            Review(NurseryCatalog.ReviewJardinAna, NurseryCatalog.JardinSuministros, "Ana G.", 5, "Conseguí plantines de huerta y tierra en el mismo lugar.", september),
            Review(NurseryCatalog.ReviewJardinDiego, NurseryCatalog.JardinSuministros, "Diego F.", 4, "Buena semilla de estación. El local cierra puntual.", october),
            Review(NurseryCatalog.ReviewCordobaValentina, NurseryCatalog.NuevaCordoba, "Valentina S.", 5, "Tienen plantas chicas para balcón y explican el riego.", october),
            Review(NurseryCatalog.ReviewRosarioMartin, NurseryCatalog.Pichincha, "Martín L.", 4, "Buena atención y macetas de varios tamaños.", september));
    }

    private static NurseryReview Review(
        Guid id,
        Guid nurseryId,
        string author,
        int rating,
        string comment,
        DateTimeOffset createdAt) => new()
        {
            Id = id,
            NurseryId = nurseryId,
            AuthorName = author,
            Rating = rating,
            Comment = comment,
            CreatedAt = createdAt
        };
}