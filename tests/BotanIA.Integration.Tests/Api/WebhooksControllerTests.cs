using System.Text.Json;
using BotanIA.Api.Controllers;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Store;
using BotanIA.Application.Store.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class WebhooksControllerTests
{
    [Fact]
    public async Task queAlRecibirWebhookSinFirmaRetorneUnauthorized()
    {
        // Given
        var checkoutService = new Mock<ICheckoutService>(MockBehavior.Strict);
        var subscriptionService = new Mock<ISubscriptionService>(MockBehavior.Strict);
        var gateway = new Mock<IMercadoPagoGateway>(MockBehavior.Strict);
        var validator = new Mock<IMercadoPagoWebhookValidator>(MockBehavior.Strict);
        validator
            .Setup(v => v.Validate(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>()))
            .Returns(false);

        var controller = new WebhooksController(
            checkoutService.Object,
            subscriptionService.Object,
            gateway.Object,
            validator.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        // When - POST sin encabezados de firma
        var result = await controller.MercadoPago(
            body: null,
            typeQuery: null,
            topicQuery: null,
            dataIdQuery: null,
            idQuery: null,
            xSignature: null,
            xRequestId: null,
            cancellationToken: default);

        // Then - Debe responder 401 Unauthorized
        Assert.IsType<UnauthorizedResult>(result);
        checkoutService.Verify(
            s => s.ProcessPaymentNotificationAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task queAlRecibirWebhookConFirmaValidaParaEventoPaymentDeTiendaProceseOrdenYRetorneOk()
    {
        // Given
        var orderId = Guid.NewGuid();
        var paymentDetails = new MpPaymentDetails("123456", "approved", orderId.ToString());

        var checkoutService = new Mock<ICheckoutService>(MockBehavior.Strict);
        checkoutService
            .Setup(s => s.ProcessPaymentNotificationAsync(123456, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var subscriptionService = new Mock<ISubscriptionService>(MockBehavior.Strict);

        var gateway = new Mock<IMercadoPagoGateway>(MockBehavior.Strict);
        gateway
            .Setup(g => g.GetPaymentDetailsAsync(123456, It.IsAny<CancellationToken>()))
            .ReturnsAsync(paymentDetails);

        var validator = new Mock<IMercadoPagoWebhookValidator>(MockBehavior.Strict);
        validator
            .Setup(v => v.Validate("ts=1,v1=hash", "req-123", "123456"))
            .Returns(true);

        var controller = new WebhooksController(
            checkoutService.Object,
            subscriptionService.Object,
            gateway.Object,
            validator.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var jsonBody = JsonDocument.Parse("{\"type\": \"payment\", \"data\": {\"id\": 123456}}").RootElement;

        // When
        var result = await controller.MercadoPago(
            body: jsonBody,
            typeQuery: null,
            topicQuery: null,
            dataIdQuery: null,
            idQuery: null,
            xSignature: "ts=1,v1=hash",
            xRequestId: "req-123",
            cancellationToken: default);

        // Then
        Assert.IsType<OkResult>(result);
        checkoutService.Verify(
            s => s.ProcessPaymentNotificationAsync(123456, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task queAlRecibirWebhookConFirmaValidaParaSuscripcionProceseSuscripcionYRetorneOk()
    {
        // Given
        var subscriptionId = Guid.NewGuid();
        var paymentDetails = new MpPaymentDetails("987654", "approved", $"sub:{subscriptionId}");

        var checkoutService = new Mock<ICheckoutService>(MockBehavior.Strict);
        var subscriptionService = new Mock<ISubscriptionService>(MockBehavior.Strict);
        subscriptionService
            .Setup(s => s.ProcessSubscriptionPaymentAsync(subscriptionId, paymentDetails, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var gateway = new Mock<IMercadoPagoGateway>(MockBehavior.Strict);
        gateway
            .Setup(g => g.GetPaymentDetailsAsync(987654, It.IsAny<CancellationToken>()))
            .ReturnsAsync(paymentDetails);

        var validator = new Mock<IMercadoPagoWebhookValidator>(MockBehavior.Strict);
        validator
            .Setup(v => v.Validate("ts=1,v1=hash", "req-456", "987654"))
            .Returns(true);

        var controller = new WebhooksController(
            checkoutService.Object,
            subscriptionService.Object,
            gateway.Object,
            validator.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var jsonBody = JsonDocument.Parse("{\"type\": \"payment\", \"data\": {\"id\": 987654}}").RootElement;

        // When
        var result = await controller.MercadoPago(
            body: jsonBody,
            typeQuery: null,
            topicQuery: null,
            dataIdQuery: null,
            idQuery: null,
            xSignature: "ts=1,v1=hash",
            xRequestId: "req-456",
            cancellationToken: default);

        // Then
        Assert.IsType<OkResult>(result);
        subscriptionService.Verify(
            s => s.ProcessSubscriptionPaymentAsync(subscriptionId, paymentDetails, It.IsAny<CancellationToken>()),
            Times.Once);
        checkoutService.Verify(
            s => s.ProcessPaymentNotificationAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task queAlRecibirWebhookConFirmaValidaParaEventoDistintoAPaymentNoProcesePagoYRetorneOk()
    {
        // Given
        var checkoutService = new Mock<ICheckoutService>(MockBehavior.Strict);
        var subscriptionService = new Mock<ISubscriptionService>(MockBehavior.Strict);
        var gateway = new Mock<IMercadoPagoGateway>(MockBehavior.Strict);
        var validator = new Mock<IMercadoPagoWebhookValidator>(MockBehavior.Strict);
        validator
            .Setup(v => v.Validate("ts=1,v1=hash", "req-123", "123456"))
            .Returns(true);

        var controller = new WebhooksController(
            checkoutService.Object,
            subscriptionService.Object,
            gateway.Object,
            validator.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        // When - Evento distinto a "payment" (por ejemplo "merchant_order")
        var result = await controller.MercadoPago(
            body: null,
            typeQuery: "merchant_order",
            topicQuery: null,
            dataIdQuery: "123456",
            idQuery: null,
            xSignature: "ts=1,v1=hash",
            xRequestId: "req-123",
            cancellationToken: default);

        // Then - Retorna 200 OK para confirmar recepción a MP pero no procesa como pago
        Assert.IsType<OkResult>(result);
        checkoutService.Verify(
            s => s.ProcessPaymentNotificationAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}