using BotanIA.Application.Interests;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests;

public sealed class InterestServiceTests
{
    [Fact]
    public async Task queAlCrearUnInteresGuardeElDiagnosticoYLaFoto()
    {
        // Given
        var userId = Guid.NewGuid();
        var repository = new Mock<IInterestRepository>(MockBehavior.Strict);
        repository
            .Setup(itemRepository => itemRepository.ExistsAsync(
                userId,
                "Monstera",
                "Monstera deliciosa",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        InterestItem? savedItem = null;
        repository
            .Setup(itemRepository => itemRepository.AddAsync(
                It.IsAny<InterestItem>(),
                It.IsAny<CancellationToken>()))
            .Callback<InterestItem, CancellationToken>((item, _) => savedItem = item)
            .Returns(Task.CompletedTask);
        var photoStorage = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        photoStorage
            .Setup(storage => storage.SaveAsync(
                It.IsAny<Stream>(),
                "image/jpeg",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync("interest-photo.jpg");
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        var service = new InterestService(
            repository.Object,
            photoStorage.Object,
            unitOfWork.Object);

        // When
        var result = await service.CreateAsync(
            new CreateInterestCommand(
                userId,
                " Monstera ",
                "Monstera deliciosa",
                "Tropical",
                "alta",
                "Arbustiva",
                "Hojas sanas",
                "media",
                "Luz indirecta",
                "Sustrato drenante",
                "Regar cuando se seque la capa superior",
                ["  Mantener humedad  "],
                new MemoryStream([1, 2, 3]),
                "image/jpeg"));

        // Then
        Assert.NotNull(savedItem);
        Assert.Equal("Monstera", result.CommonName);
        Assert.Equal("interest-photo.jpg", result.PhotoStorageKey);
        Assert.Equal("Mantener humedad", result.Warnings.Single());
        Assert.Equal("Monstera", savedItem!.CommonName);
        repository.Verify(itemRepository => itemRepository.AddAsync(
            savedItem,
            It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlCrearUnInteresDuplicadoLanceLaExcepcionSinGuardarFoto()
    {
        // Given
        var userId = Guid.NewGuid();
        var repository = new Mock<IInterestRepository>(MockBehavior.Strict);
        repository
            .Setup(itemRepository => itemRepository.ExistsAsync(
                userId,
                "Monstera",
                null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var photoStorage = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var service = new InterestService(
            repository.Object,
            photoStorage.Object,
            unitOfWork.Object);

        // When
        var exception = await Record.ExceptionAsync(
            () => service.CreateAsync(
                new CreateInterestCommand(
                    userId,
                    "Monstera",
                    null,
                    null,
                    "baja",
                    null,
                    null,
                    "desconocida",
                    null,
                    null,
                    null,
                    [],
                    null,
                    null)));

        // Then
        Assert.IsType<InvalidOperationException>(exception);
        photoStorage.Verify(
            storage => storage.SaveAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        unitOfWork.Verify(
            work => work.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
