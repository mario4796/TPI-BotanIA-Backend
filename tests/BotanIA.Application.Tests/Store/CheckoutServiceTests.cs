using BotanIA.Application.Interfaces;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Store;
using BotanIA.Application.Store.Interfaces;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests;

public sealed class CheckoutServiceTests
{
    [Fact]
    public async Task GivenAUser_WhenRequestingOrderHistory_ThenItReturnsOnlyTheRepositoryHistory()
    {
        // Given
        var userId = Guid.NewGuid();
        var orders = new List<Order>
        {
            new() { Id = Guid.NewGuid(), UserId = userId, Status = "approved", TotalAmount = 25000m }
        };
        var productRepository = new Mock<IProductRepository>(MockBehavior.Strict);
        var orderRepository = new Mock<IOrderRepository>(MockBehavior.Strict);
        orderRepository
            .Setup(repository => repository.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(orders);
        var gateway = new Mock<IMercadoPagoGateway>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var service = new CheckoutService(
            productRepository.Object,
            orderRepository.Object,
            gateway.Object,
            unitOfWork.Object);

        // When
        var result = await service.GetUserOrdersAsync(userId);

        // Then
        Assert.Single(result);
        Assert.Equal(orders[0].Id, result[0].Id);
        Assert.Equal("approved", result[0].Status);
        orderRepository.Verify(
            repository => repository.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenAValidCart_WhenCreatingCheckout_ThenItCreatesPendingOrderAndMercadoPagoPreference()
    {
        // Given
        var userId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var product = new Product
        {
            Id = productId,
            Title = "Smart pot",
            Price = 15000m,
            Stock = 4
        };
        var repository = new Mock<IProductRepository>(MockBehavior.Strict);
        repository
            .Setup(productRepository => productRepository.GetByIdsAsync(
                It.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == productId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([product]);
        var orderRepository = new Mock<IOrderRepository>(MockBehavior.Strict);
        Order? savedOrder = null;
        orderRepository
            .Setup(orderRepository => orderRepository.AddAsync(
                It.IsAny<Order>(),
                It.IsAny<CancellationToken>()))
            .Callback<Order, CancellationToken>((order, _) => savedOrder = order)
            .Returns(Task.CompletedTask);
        var gateway = new Mock<IMercadoPagoGateway>(MockBehavior.Strict);
        gateway
            .Setup(paymentGateway => paymentGateway.CreatePreferenceAsync(
                It.IsAny<Guid>(),
                "buyer@botania.com",
                It.Is<IReadOnlyList<MpPreferenceItem>>(items =>
                    items.Count == 1
                    && items[0].ProductId == productId.ToString()
                    && items[0].Quantity == 2
                    && items[0].UnitPrice == product.Price),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://www.mercadopago.com.ar/checkout/test");
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        var service = new CheckoutService(
            repository.Object,
            orderRepository.Object,
            gateway.Object,
            unitOfWork.Object);

        // When
        var result = await service.CreateOrderAndPreferenceAsync(
            userId,
            "buyer@botania.com",
            new CreateCheckoutRequest([new CheckoutItemDto(productId, 2)]));

        // Then
        Assert.NotEqual(Guid.Empty, result.OrderId);
        Assert.Equal("https://www.mercadopago.com.ar/checkout/test", result.InitPoint);
        Assert.NotNull(savedOrder);
        Assert.Equal(userId, savedOrder!.UserId);
        Assert.Equal("pending", savedOrder.Status);
        Assert.Equal(30000m, savedOrder.TotalAmount);
        Assert.Single(savedOrder.Items);
        Assert.Equal(2, savedOrder.Items[0].Quantity);
        orderRepository.Verify(
            orderRepository => orderRepository.AddAsync(savedOrder, It.IsAny<CancellationToken>()),
            Times.Once);
        gateway.Verify(
            paymentGateway => paymentGateway.CreatePreferenceAsync(
                savedOrder.Id,
                "buyer@botania.com",
                It.IsAny<IReadOnlyList<MpPreferenceItem>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenAnApprovedPayment_WhenProcessingNotification_ThenItApprovesOrderAndDecreasesStock()
    {
        // Given
        var orderId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var order = new Order
        {
            Id = orderId,
            Status = "pending",
            Items =
            [
                new OrderItem
                {
                    ProductId = productId,
                    Quantity = 2,
                    UnitPrice = 15000m
                }
            ]
        };
        var product = new Product { Id = productId, Stock = 5 };
        var productRepository = new Mock<IProductRepository>(MockBehavior.Strict);
        productRepository
            .Setup(productRepository => productRepository.GetByIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([product]);
        var orderRepository = new Mock<IOrderRepository>(MockBehavior.Strict);
        orderRepository
            .Setup(orderRepository => orderRepository.GetByIdWithItemsAsync(
                orderId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(order);
        var gateway = new Mock<IMercadoPagoGateway>(MockBehavior.Strict);
        gateway
            .Setup(paymentGateway => paymentGateway.GetPaymentDetailsAsync(
                12345,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MpPaymentDetails("12345", "approved", orderId.ToString()));
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        var service = new CheckoutService(
            productRepository.Object,
            orderRepository.Object,
            gateway.Object,
            unitOfWork.Object);

        // When
        await service.ProcessPaymentNotificationAsync(12345);

        // Then
        Assert.Equal("approved", order.Status);
        Assert.Equal("12345", order.MpPaymentId);
        Assert.Equal(3, product.Stock);
        unitOfWork.Verify(
            work => work.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenARejectedPayment_WhenProcessingNotification_ThenItRejectsOrderWithoutChangingStock()
    {
        // Given
        var orderId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var order = new Order
        {
            Id = orderId,
            Status = "pending",
            Items =
            [
                new OrderItem
                {
                    ProductId = productId,
                    Quantity = 2,
                    UnitPrice = 15000m
                }
            ]
        };
        var product = new Product { Id = productId, Stock = 5 };
        var productRepository = new Mock<IProductRepository>(MockBehavior.Strict);
        var orderRepository = new Mock<IOrderRepository>(MockBehavior.Strict);
        orderRepository
            .Setup(orderRepository => orderRepository.GetByIdWithItemsAsync(
                orderId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(order);
        var gateway = new Mock<IMercadoPagoGateway>(MockBehavior.Strict);
        gateway
            .Setup(paymentGateway => paymentGateway.GetPaymentDetailsAsync(
                12345,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MpPaymentDetails("12345", "rejected", orderId.ToString()));
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        var service = new CheckoutService(
            productRepository.Object,
            orderRepository.Object,
            gateway.Object,
            unitOfWork.Object);

        // When
        await service.ProcessPaymentNotificationAsync(12345);

        // Then
        Assert.Equal("rejected", order.Status);
        Assert.Equal("12345", order.MpPaymentId);
        Assert.Equal(5, product.Stock);
        productRepository.Verify(
            productRepository => productRepository.GetByIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        unitOfWork.Verify(
            work => work.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenAnAlreadyApprovedOrder_WhenProcessingTheSameNotificationAgain_ThenItDoesNotDecreaseStockAgain()
    {
        // Given
        var orderId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var order = new Order
        {
            Id = orderId,
            Status = "approved",
            Items =
            [
                new OrderItem { ProductId = productId, Quantity = 2 }
            ]
        };
        var productRepository = new Mock<IProductRepository>(MockBehavior.Strict);
        var orderRepository = new Mock<IOrderRepository>(MockBehavior.Strict);
        orderRepository
            .Setup(orderRepository => orderRepository.GetByIdWithItemsAsync(
                orderId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(order);
        var gateway = new Mock<IMercadoPagoGateway>(MockBehavior.Strict);
        gateway
            .Setup(paymentGateway => paymentGateway.GetPaymentDetailsAsync(
                12345,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MpPaymentDetails("12345", "approved", orderId.ToString()));
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var service = new CheckoutService(
            productRepository.Object,
            orderRepository.Object,
            gateway.Object,
            unitOfWork.Object);

        // When
        await service.ProcessPaymentNotificationAsync(12345);

        // Then
        productRepository.Verify(
            productRepository => productRepository.GetByIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        unitOfWork.Verify(
            work => work.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GivenAPremiumUser_WhenCreatingCheckout_ThenAppliesTenPercentDiscountToAllProductsOnlyAndPersistsAuditFields()
    {
        var userId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var product = new Product { Id = productId, Title = "Kit BotanIA", Price = 10000m, Stock = 3 };

        var productRepository = new Mock<IProductRepository>(MockBehavior.Strict);
        productRepository
            .Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([product]);

        var orderRepository = new Mock<IOrderRepository>(MockBehavior.Strict);
        Order? savedOrder = null;
        orderRepository
            .Setup(r => r.AddAsync(It.IsAny<Order>(), It.IsAny<CancellationToken>()))
            .Callback<Order, CancellationToken>((order, _) => savedOrder = order)
            .Returns(Task.CompletedTask);

        var gateway = new Mock<IMercadoPagoGateway>(MockBehavior.Strict);
        gateway
            .Setup(g => g.CreatePreferenceAsync(
                It.IsAny<Guid>(),
                "premium@botania.com",
                It.Is<IReadOnlyList<MpPreferenceItem>>(items =>
                    items.Count == 2
                    && items[0].ProductId == productId.ToString()
                    && items[0].Quantity == 2
                    && items[0].UnitPrice == 9000m
                    && items[1].ProductId == "botania-shipping"
                    && items[1].UnitPrice == 3000m),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://www.mercadopago.com.ar/checkout/premium");

        var shipping = new Mock<IShippingService>(MockBehavior.Strict);
        shipping
            .Setup(s => s.CalculateAsync(It.IsAny<ShippingAddress>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ShippingQuote(true, 3000m, 4.2m, string.Empty));

        var entitlements = new Mock<IPlanEntitlementService>(MockBehavior.Strict);
        entitlements
            .Setup(e => e.GetStoreDiscountPercentAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(10m);

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork.Setup(w => w.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new CheckoutService(
            productRepository.Object,
            orderRepository.Object,
            gateway.Object,
            unitOfWork.Object,
            shipping.Object,
            entitlements.Object);

        var result = await service.CreateOrderAndPreferenceAsync(
            userId,
            "premium@botania.com",
            new CreateCheckoutRequest([new CheckoutItemDto(productId, 2)], "Calle 123", "1425"));

        Assert.NotNull(savedOrder);
        Assert.Equal(20000m, savedOrder!.SubtotalAmount);
        Assert.Equal(10m, savedOrder.DiscountPercent);
        Assert.Equal(2000m, savedOrder.DiscountAmount);
        Assert.Equal(3000m, savedOrder.ShippingAmount);
        Assert.Equal(21000m, savedOrder.TotalAmount);
        Assert.Single(savedOrder.Items);
        Assert.Equal(10000m, savedOrder.Items[0].OriginalUnitPrice);
        Assert.Equal(9000m, savedOrder.Items[0].UnitPrice);
        Assert.Equal("https://www.mercadopago.com.ar/checkout/premium", result.InitPoint);
    }
}
