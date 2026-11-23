using System.Globalization;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BotanIA.Infrastructure.Plants;

public sealed class QuestPdfPlantTimelineExporter : IPlantTimelinePdfExporter
{
    private static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

    private const string InkPrimary = "#16231B";
    private const string InkMuted = "#53665A";
    private const string BorderLight = "#D6E2D9";
    private const string SurfaceSoft = "#F4F8F5";
    private const string BrandGreen = "#1F4D32";
    private const string BrandAccent = "#4E8D3A";

    static QuestPdfPlantTimelineExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
    }

    public byte[] Export(PlantTimelinePdfDocument document)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.MarginHorizontal(32);
                page.MarginVertical(30);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style.FontSize(9.5f).FontColor(InkPrimary));

                page.Header().PaddingBottom(10).Element(c => ComposePageHeader(c, document));
                page.Content().Element(c => ComposeContent(c, document));
                page.Footer().PaddingTop(8).Element(ComposePageFooter);
            });
        }).GeneratePdf();
    }

    private static void ComposePageHeader(IContainer container, PlantTimelinePdfDocument document)
    {
        container.Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem().Column(left =>
                {
                    left.Item().Text(text =>
                    {
                        text.Span("Botan").FontSize(14).Bold().FontColor(BrandGreen);
                        text.Span("IA").FontSize(14).Bold().FontColor(BrandAccent);
                        text.Span("  ·  Historial de cuidados").FontSize(10.5f).SemiBold().FontColor(InkMuted);
                    });
                });

                row.ConstantItem(210).AlignRight().Column(right =>
                {
                    right.Item().AlignRight()
                        .Text($"Emitido: {document.GeneratedAtLocal.ToString("dd/MM/yyyy HH:mm", EsAr)} hs")
                        .FontSize(8.5f)
                        .FontColor(InkMuted);
                    right.Item().AlignRight()
                        .Text($"Filtro: {document.FilterLabel}")
                        .FontSize(8.5f)
                        .SemiBold()
                        .FontColor(BrandGreen);
                });
            });

            col.Item().PaddingTop(6).LineHorizontal(1).LineColor(BorderLight);
        });
    }

    private static void ComposeContent(IContainer container, PlantTimelinePdfDocument document)
    {
        container.Column(col =>
        {
            col.Spacing(12);
            col.Item().ShowEntire().Element(c => ComposePlantSummary(c, document));

            if (document.Milestones.Count == 0)
            {
                col.Item().Border(1).BorderColor(BorderLight).Background(SurfaceSoft).Padding(18)
                    .AlignCenter()
                    .Text($"No hay registros en el historial para el filtro «{document.FilterLabel}».")
                    .FontSize(10)
                    .FontColor(InkMuted);
                return;
            }

            foreach (var milestone in document.Milestones)
            {
                col.Item().Element(c => ComposeMilestone(c, milestone));
            }
        });
    }

    private static void ComposePlantSummary(IContainer container, PlantTimelinePdfDocument document)
    {
        var palette = PaletteFor(document.CurrentStatus);

        container
            .Border(1)
            .BorderColor(BorderLight)
            .Background(SurfaceSoft)
            .Padding(12)
            .Column(col =>
            {
                col.Spacing(8);
                col.Item().Row(row =>
                {
                    if (document.ProfilePhotoBytes is { Length: > 0 } profileBytes)
                    {
                        row.ConstantItem(64).Height(64).PaddingRight(10)
                            .Border(1).BorderColor(BorderLight).Background(Colors.White)
                            .Image(profileBytes).FitArea();
                    }

                    row.RelativeItem().Column(info =>
                    {
                        info.Spacing(3);
                        info.Item().Row(titleRow =>
                        {
                            titleRow.RelativeItem().Text(document.PlantName).FontSize(15).Bold().FontColor(InkPrimary);
                            titleRow.AutoItem().Background(palette.BadgeBg).Border(0.75f).BorderColor(palette.Border)
                                .PaddingHorizontal(8).PaddingVertical(3)
                                .Text(StatusLabel(document.CurrentStatus))
                                .FontSize(8.5f).SemiBold().FontColor(palette.Accent);
                        });

                        info.Item().Text(document.ScientificName).Italic().FontSize(9.5f).FontColor(InkMuted);
                        info.Item().Text($"Ubicación: {document.Location}").FontSize(9f).FontColor(InkPrimary);
                    });
                });

                col.Item().BorderTop(0.75f).BorderColor(BorderLight).PaddingTop(6).Row(stats =>
                {
                    stats.RelativeItem().Text($"Registros exportados: {document.TotalCount}")
                        .FontSize(8.5f).SemiBold().FontColor(InkPrimary);
                    stats.RelativeItem().Text($"Evaluaciones/alertas: {document.AssessmentCount}")
                        .FontSize(8.5f).FontColor(InkMuted);
                    stats.RelativeItem().Text($"Cuidados y tareas: {document.CareAndTaskCount}")
                        .FontSize(8.5f).FontColor(InkMuted);
                    stats.RelativeItem().AlignRight().Text($"Observaciones: {document.ObservationCount}")
                        .FontSize(8.5f).FontColor(InkMuted);
                });
            });
    }

    private static void ComposeMilestone(IContainer container, PlantTimelinePdfMilestone milestone)
    {
        var palette = PaletteFor(milestone.Status);

        container
            .Border(1)
            .BorderColor(palette.Border)
            .BorderLeft(3.5f)
            .Background(Colors.White)
            .Padding(11)
            .Column(col =>
            {
                col.Spacing(6);

                col.Item().ShowEntire().Row(head =>
                {
                    head.RelativeItem().Column(left =>
                    {
                        left.Item().Row(badges =>
                        {
                            badges.AutoItem().Background(palette.BadgeBg)
                                .PaddingHorizontal(7).PaddingVertical(2.5f)
                                .Text(milestone.Title)
                                .FontSize(9f).SemiBold().FontColor(palette.Accent);

                            if (!string.IsNullOrWhiteSpace(milestone.ActionBadge))
                            {
                                badges.AutoItem().PaddingLeft(5)
                                    .Border(0.75f).BorderColor(BorderLight).Background(SurfaceSoft)
                                    .PaddingHorizontal(6).PaddingVertical(2.5f)
                                    .Text(milestone.ActionBadge)
                                    .FontSize(8f).SemiBold().FontColor(InkPrimary);
                            }

                            if (!string.IsNullOrWhiteSpace(milestone.ExtraBadge))
                            {
                                badges.AutoItem().PaddingLeft(5)
                                    .Background("#E6F2E8")
                                    .PaddingHorizontal(6).PaddingVertical(2.5f)
                                    .Text(milestone.ExtraBadge)
                                    .FontSize(8f).SemiBold().FontColor("#24532C");
                            }
                        });
                    });

                    head.ConstantItem(175).AlignRight().Column(meta =>
                    {
                        meta.Item().AlignRight()
                            .Text(milestone.OccurredAtLocal.ToString("dd/MM/yyyy · HH:mm 'hs'", EsAr))
                            .FontSize(8.5f).SemiBold().FontColor(InkPrimary);
                        meta.Item().AlignRight()
                            .Text(milestone.Source)
                            .FontSize(8f).FontColor(InkMuted);
                    });
                });

                col.Item().Text(milestone.Description).FontSize(9.5f).LineHeight(1.35f).FontColor(InkPrimary);

                if (!string.IsNullOrWhiteSpace(milestone.ContextualSummary))
                {
                    col.Item().BorderLeft(2).BorderColor(BrandAccent).Background(SurfaceSoft)
                        .Padding(7).Column(ctx =>
                        {
                            ctx.Item().Text("Contexto del historial").FontSize(8f).SemiBold().FontColor(BrandGreen);
                            ctx.Item().Text(milestone.ContextualSummary).FontSize(8.5f).FontColor(InkPrimary);
                        });
                }

                var recommendations = milestone.ContextualRecommendations is { Count: > 0 }
                    ? milestone.ContextualRecommendations
                    : milestone.Protocol is not null && !string.IsNullOrWhiteSpace(milestone.Protocol.Body)
                        ? [milestone.Protocol.Body]
                        : [];

                if (recommendations.Count > 0)
                {
                    var protocolTitle = milestone.Protocol?.Title ?? "Qué podés hacer";
                    col.Item().Border(0.75f).BorderColor(palette.Border).Background(palette.SoftBg)
                        .Padding(8).Column(proto =>
                        {
                            proto.Spacing(3);
                            proto.Item().Text(protocolTitle).FontSize(8.5f).SemiBold().FontColor(palette.Accent);
                            foreach (var rec in recommendations)
                            {
                                var line = recommendations.Count > 1 ? $"• {rec}" : rec;
                                proto.Item().Text(line).FontSize(8.5f).LineHeight(1.3f).FontColor(InkPrimary);
                            }
                        });
                }

                if (milestone.PhotoBytes is { Length: > 0 } photoBytes)
                {
                    col.Item().ShowEntire().Border(0.75f).BorderColor(BorderLight).Background(SurfaceSoft)
                        .Padding(6).Column(photoCol =>
                        {
                            photoCol.Spacing(4);
                            photoCol.Item().AlignCenter().MaxHeight(165).Image(photoBytes).FitArea();
                            if (!string.IsNullOrWhiteSpace(milestone.PhotoCaption))
                            {
                                photoCol.Item().Text(milestone.PhotoCaption).FontSize(8f).Italic().FontColor(InkMuted);
                            }
                        });
                }

                if (milestone.Observations.Count > 0)
                {
                    col.Item().Border(0.75f).BorderColor(BorderLight).Background(SurfaceSoft)
                        .Padding(8).Column(notesCol =>
                        {
                            notesCol.Spacing(4);
                            notesCol.Item().Text($"Observaciones ({milestone.Observations.Count})")
                                .FontSize(8.5f).SemiBold().FontColor(InkPrimary);

                            foreach (var note in milestone.Observations)
                            {
                                notesCol.Item().ShowEntire().Column(noteItem =>
                                {
                                    noteItem.Item().Row(noteHead =>
                                    {
                                        noteHead.RelativeItem().Text(note.Author).FontSize(8f).SemiBold().FontColor(InkPrimary);
                                        noteHead.AutoItem().Text(note.CreatedAtLocal.ToString("dd/MM/yyyy HH:mm", EsAr))
                                            .FontSize(7.5f).FontColor(InkMuted);
                                    });
                                    noteItem.Item().Text($"«{note.Text}»").FontSize(8.5f).FontColor(InkMuted);
                                });
                            }
                        });
                }

                if (!string.IsNullOrWhiteSpace(milestone.FeedbackSummary))
                {
                    col.Item().Text($"Feedback del usuario: {milestone.FeedbackSummary}")
                        .FontSize(8f).FontColor(InkMuted);
                }

                if (milestone.Telemetry is not null
                    && (milestone.Telemetry.Humidity.HasValue
                        || milestone.Telemetry.LightPercent.HasValue
                        || milestone.Telemetry.Temperature.HasValue))
                {
                    var parts = new List<string>();
                    if (milestone.Telemetry.Humidity is decimal humidity)
                        parts.Add($"Humedad {humidity.ToString("0.#", EsAr)}%");
                    if (milestone.Telemetry.LightPercent is decimal light)
                        parts.Add($"Luz {light.ToString("0.#", EsAr)}%");
                    if (milestone.Telemetry.Temperature is decimal temp)
                        parts.Add($"Temperatura {temp.ToString("0.#", EsAr)} °C");

                    col.Item().Background(SurfaceSoft).PaddingHorizontal(7).PaddingVertical(4)
                        .Text($"Telemetría: {string.Join(" · ", parts)}")
                        .FontSize(8f).FontColor(InkMuted);
                }
            });
    }

    private static void ComposePageFooter(IContainer container)
    {
        container.Column(col =>
        {
            col.Item().LineHorizontal(0.75f).LineColor(BorderLight);
            col.Item().PaddingTop(5).Row(row =>
            {
                row.RelativeItem()
                    .Text("BotanIA · Historial orientativo de cuidados y evolución")
                    .FontSize(8f).FontColor(InkMuted);

                row.AutoItem().Text(text =>
                {
                    text.Span("Página ").FontSize(8f).FontColor(InkMuted);
                    text.CurrentPageNumber().FontSize(8f).SemiBold().FontColor(InkPrimary);
                    text.Span(" de ").FontSize(8f).FontColor(InkMuted);
                    text.TotalPages().FontSize(8f).SemiBold().FontColor(InkPrimary);
                });
            });
        });
    }

    private static string StatusLabel(string? status) => status switch
    {
        "critical" => "Crítico",
        "attention" => "Atención",
        "healthy" => "Saludable",
        _ => "Sin registros"
    };

    private static StatusPalette PaletteFor(string? status) => status switch
    {
        "critical" => new("#5A3E85", "#4B326E", "#F4EFFA", "#FAF8FD", "#D8CBEB"),
        "attention" => new("#8A6212", "#7A5A12", "#FCF3DF", "#FFFBF2", "#EAD7A8"),
        _ => new("#24532C", "#24532C", "#E4F0E5", "#F7FBF7", "#BFD8C2")
    };

    private sealed record StatusPalette(
        string Accent,
        string Text,
        string BadgeBg,
        string SoftBg,
        string Border);
}
