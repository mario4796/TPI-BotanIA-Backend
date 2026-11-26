using System.Collections.Concurrent;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Store.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Store;

public sealed class CheckoutService : ICheckoutService
{
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> OrderLocks = new();

    private readonly IProductRepository _productRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IMercadoPagoGateway _mercadoPagoGateway;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IShippingService? _shippingService;
    private readonly IPlanEntitlementService? _planEntitlements;

    public CheckoutService(
        IProductRepository productRepository,
        IOrderRepository orderRepository,
        IMercadoPagoGateway mercadoPagoGateway,
        IUnitOfWork unitOfWork,
        IShippingService? shippingService = null,
        IPlanEntitlementService? planEntitlements = null)
    {
        _productRepository = productRepository;
        _orderRepository = orderRepository;
        _mercadoPagoGateway = mercadoPagoGateway;
        _unitOfWork = unitOfWork;
        _shippingService = shippingService;
        _planEntitlements = planEntitlements;
    }

    public async Task<CheckoutResponse> CreateOrderAndPreferenceAsync(
        Guid userId,
        string userEmail,
        CreateCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items is null || request.Items.Count == 0)
            throw new InvalidOperationException("El carrito no puede estar vacío.");

        var shipping = string.IsNullOrWhiteSpace(request.Address) || string.IsNullOrWhiteSpace(request.PostalCode)
            ? new ShippingQuote(true, 0m, null, string.Empty)
            : await (_shippingService ?? throw new InvalidOperationException("El cálculo de envío no está configurado."))
                .CalculateAsync(new ShippingAddress(request.Address, request.PostalCode), cancellationToken);

        if (!shipping.Available || shipping.Cost is null)
            throw new InvalidOperationException(shipping.Message);

        var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _productRepository.GetByIdsAsync(productIds, cancellationToken);
        var discountPercent = _planEntitlements is not null
            ? Math.Clamp(await _planEntitlements.GetStoreDiscountPercentAsync(userId, cancellationToken), 0m, 100m)
            : 0m;

        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Status = "pending",
            ShippingAddress = request.Address?.Trim() ?? string.Empty,
            ShippingPostalCode = request.PostalCode?.Trim() ?? string.Empty,
            ShippingDistanceKm = shipping.DistanceKm,
            ShippingAmount = shipping.Cost.Value,
            CreatedAt = DateTime.UtcNow
        };

        var mpItems = new List<MpPreferenceItem>();
        decimal subtotalAmount = 0m;
        decimal discountedProductsTotal = 0m;

        foreach (var item in request.Items)
        {
            if (item.Quantity <= 0)
                throw new InvalidOperationException("La cantidad debe ser mayor a cero.");

            var product = products.FirstOrDefault(p => p.Id == item.ProductId)
                ?? throw new KeyNotFoundException($"Producto no encontrado: {item.ProductId}");

            if (product.Stock < item.Quantity)
                throw new InvalidOperationException($"Stock insuficiente para '{product.Title}'. Disponible: {product.Stock}");

            var originalUnitPrice = product.Price;
            var effectiveUnitPrice = discountPercent > 0m
                ? Math.Round(originalUnitPrice * (1m - discountPercent / 100m), 2, MidpointRounding.AwayFromZero)
                : originalUnitPrice;

            order.Items.Add(new OrderItem
            {
                Id = Guid.NewGuid(),
                OrderId = order.Id,
                ProductId = product.Id,
                Quantity = item.Quantity,
                OriginalUnitPrice = originalUnitPrice,
                UnitPrice = effectiveUnitPrice
            });

            var mpTitle = discountPercent > 0m
                ? $"{product.Title} ({discountPercent:0.##}% OFF Premium)"
                : product.Title;

            mpItems.Add(new MpPreferenceItem(
                product.Id.ToString(),
                mpTitle,
                item.Quantity,
                effectiveUnitPrice));

            subtotalAmount += originalUnitPrice * item.Quantity;
            discountedProductsTotal += effectiveUnitPrice * item.Quantity;
        }

        order.SubtotalAmount = subtotalAmount;
        order.DiscountPercent = discountPercent;
        order.DiscountAmount = Math.Max(0m, subtotalAmount - discountedProductsTotal);
        order.TotalAmount = discountedProductsTotal + shipping.Cost.Value;

        if (shipping.Cost.Value > 0)
        {
            mpItems.Add(new MpPreferenceItem(
                "botania-shipping",
                "Envío BotanIA",
                1,
                shipping.Cost.Value));
        }

        await _orderRepository.AddAsync(order, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var initPoint = await _mercadoPagoGateway.CreatePreferenceAsync(
            order.Id, userEmail, mpItems, cancellationToken);

        return new CheckoutResponse(order.Id, initPoint);
    }

    public async Task ProcessPaymentNotificationAsync(
        long paymentId,
        CancellationToken cancellationToken = default)
    {
        var payment = await _mercadoPagoGateway.GetPaymentDetailsAsync(paymentId, cancellationToken);

        if (payment is null || !Guid.TryParse(payment.ExternalReference, out var orderId))
            return;

        var semaphore = OrderLocks.GetOrAdd(orderId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            var order = await _orderRepository.GetByIdWithItemsAsync(orderId, cancellationToken);
            if (order is null)
                return;

            if (order.Status != "pending")
                return;

            if (payment.Status == "approved")
            {
                order.Status = "approved";
                order.MpPaymentId = payment.PaymentId;

                var productIds = order.Items.Select(i => i.ProductId).Distinct().ToList();
                var products = await _productRepository.GetByIdsAsync(productIds, cancellationToken);

                foreach (var item in order.Items)
                {
                    var product = products.FirstOrDefault(p => p.Id == item.ProductId);
                    if (product is not null)
                    {
                        product.Stock = Math.Max(0, product.Stock - item.Quantity);
                    }
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            else if (payment.Status is "rejected" or "cancelled")
            {
                order.Status = "rejected";
                order.MpPaymentId = payment.PaymentId;

                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }
        finally
        {
            semaphore.Release();
            if (OrderLocks.Count > 1000)
            {
                foreach (var kvp in OrderLocks)
                {
                    if (kvp.Value.CurrentCount > 0)
                        OrderLocks.TryRemove(kvp.Key, out _);
                }
            }
        }
    }

    public Task<IReadOnlyList<Order>> GetUserOrdersAsync(Guid userId, CancellationToken cancellationToken = default)
        => _orderRepository.GetByUserIdAsync(userId, cancellationToken);

    public Task<IReadOnlyList<Order>> GetAllOrdersAsync(string? status = null, CancellationToken cancellationToken = default)
        => _orderRepository.GetAllAsync(status, cancellationToken);

    public async Task<bool> MarkOrderAsShippedAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var semaphore = OrderLocks.GetOrAdd(orderId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            var order = await _orderRepository.GetByIdWithItemsAsync(orderId, cancellationToken);
            if (order is null || order.Status != "approved")
                return false;

            order.Status = "shipped";
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return true;
        }
        finally
        {
            semaphore.Release();
        }
    }
}