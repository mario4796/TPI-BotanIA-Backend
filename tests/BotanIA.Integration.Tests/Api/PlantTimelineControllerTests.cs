using System.Net;
using BotanIA.Application.Plants.DTOs;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class PlantTimelineControllerTests
{
    [Fact]
    public async Task ExportPdf_WithoutSession_ReturnsUnauthorized()
    {
        using var app = new ApiTestFactory();
        var response = await app.Client().GetAsync($"/api/plants/{Guid.NewGuid()}/timeline/pdf");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        app.PlantTimeline.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExportPdf_WithValidFilter_ReturnsPdfFile()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        byte[] pdfBytes = [0x25, 0x50, 0x44, 0x46, 0x2D];

        app.PlantTimeline
            .Setup(s => s.ExportPdfAsync(plantId, user, "care", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantTimelinePdfExportResult(
                PlantTimelinePdfExportStatus.Success,
                pdfBytes,
                "botania-historial-jazmin-20261120.pdf"));

        using var client = app.AuthenticatedClient(user);
        var response = await client.GetAsync($"/api/plants/{plantId}/timeline/pdf?filter=care");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            "botania-historial-jazmin-20261120.pdf",
            response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal(pdfBytes, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task ExportPdf_WithInvalidFilter_ReturnsBadRequest()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        app.PlantTimeline
            .Setup(s => s.ExportPdfAsync(plantId, user, "invalid", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantTimelinePdfExportResult(
                PlantTimelinePdfExportStatus.InvalidFilter,
                ErrorDetail: "Filtro inválido."));

        using var client = app.AuthenticatedClient(user);
        var response = await client.GetAsync($"/api/plants/{plantId}/timeline/pdf?filter=invalid");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ExportPdf_ForSeedOrSeedling_ReturnsConflict()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        app.PlantTimeline
            .Setup(s => s.ExportPdfAsync(plantId, user, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantTimelinePdfExportResult(
                PlantTimelinePdfExportStatus.UnsupportedLifecycle,
                ErrorDetail: "La exportación en PDF está disponible solo para plantas."));

        using var client = app.AuthenticatedClient(user);
        var response = await client.GetAsync($"/api/plants/{plantId}/timeline/pdf");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
