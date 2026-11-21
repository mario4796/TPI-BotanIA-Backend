using System.Text;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Infrastructure.Plants;
using SkiaSharp;

namespace BotanIA.Integration.Tests.Plants;

public sealed class QuestPdfPlantTimelineExporterTests
{
    [Fact]
    public void Export_GeneratesValidPdfDocumentWithImagesAndAllMilestoneTypes()
    {
        var exporter = new QuestPdfPlantTimelineExporter();
        var imageBytes = CreateSamplePng();
        var now = new DateTimeOffset(2026, 11, 20, 17, 30, 0, TimeSpan.FromHours(-3));

        var document = new PlantTimelinePdfDocument(
            PlantName: "Jazmín Chino",
            ScientificName: "Jasminum polyanthum",
            Location: "Balcón · En maceta",
            CurrentStatus: "attention",
            ProfilePhotoBytes: imageBytes,
            FilterCode: "all",
            FilterLabel: "Todos",
            GeneratedAtLocal: now,
            TotalCount: 3,
            AssessmentCount: 1,
            CareAndTaskCount: 2,
            ObservationCount: 1,
            Milestones:
            [
                new PlantTimelinePdfMilestone(
                    Guid.NewGuid(),
                    now.AddHours(-1),
                    "care",
                    "healthy",
                    "Cuidado registrado (Riego)",
                    "Cuidado manual",
                    "350 ml",
                    "Tarea cumplida",
                    "Se registró un riego de 350 ml. Completó la tarea «Regar jazmín».",
                    new PlantTimelineProtocolDto("Tarea: Regar jazmín", "Regar de forma gradual."),
                    null,
                    null,
                    null,
                    [],
                    null,
                    null,
                    null),
                new PlantTimelinePdfMilestone(
                    Guid.NewGuid(),
                    now.AddHours(-3),
                    "task",
                    "healthy",
                    "Tarea cumplida (Diagnóstico)",
                    "Tarea programada",
                    "Diagnóstico",
                    "Cumplida",
                    "Se completó la tarea «Revisar brotes nuevos».",
                    null,
                    null,
                    null,
                    null,
                    [],
                    null,
                    null,
                    null),
                new PlantTimelinePdfMilestone(
                    Guid.NewGuid(),
                    now.AddDays(-1),
                    "assessment",
                    "attention",
                    "Atención (Estrés leve)",
                    "Diagnóstico por foto",
                    "1 Alerta preventiva",
                    null,
                    "Se observan puntas levemente secas.",
                    new PlantTimelineProtocolDto("Alerta preventiva", "Revisar humedad antes de regar."),
                    imageBytes,
                    "Evidencia fotográfica",
                    new PlantTimelineTelemetryDto(32m, 65m, 23.5m),
                    [new PlantTimelinePdfObservation("Fede", now.AddHours(-20), "Hojas firmes tras moverla 🌿")],
                    "Evaluado teniendo en cuenta riegos recientes.",
                    ["Esperar 48 h antes de volver a regar", "Evitar sol directo al mediodía"],
                    "Utilidad: Útil · Se aplicaron todas las sugerencias")
            ]);

        var pdf = exporter.Export(document);

        Assert.NotNull(pdf);
        Assert.True(pdf.Length > 1000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
    }

    [Fact]
    public void Export_WithZeroMilestones_GeneratesValidEmptyStatePdf()
    {
        var exporter = new QuestPdfPlantTimelineExporter();
        var now = new DateTimeOffset(2026, 11, 20, 17, 30, 0, TimeSpan.FromHours(-3));

        var document = new PlantTimelinePdfDocument(
            PlantName: "Potus",
            ScientificName: "Epipremnum aureum",
            Location: "Living · En maceta",
            CurrentStatus: "healthy",
            ProfilePhotoBytes: null,
            FilterCode: "critical",
            FilterLabel: "Alertas críticas",
            GeneratedAtLocal: now,
            TotalCount: 0,
            AssessmentCount: 0,
            CareAndTaskCount: 0,
            ObservationCount: 0,
            Milestones: []);

        var pdf = exporter.Export(document);

        Assert.NotNull(pdf);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
    }

    private static byte[] CreateSamplePng()
    {
        using var bitmap = new SKBitmap(64, 64);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(46, 125, 50));
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 90);
        return encoded.ToArray();
    }
}
