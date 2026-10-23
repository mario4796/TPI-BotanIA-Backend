using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Tests
{
    using BotanIA.Application.Interfaces;
    using BotanIA.Application.Locations;
    using BotanIA.Application.Plants;
    using BotanIA.Domain.Entities;
    using Moq;
    using Xunit;

    public class PlantServiceTests
    {
        private readonly Mock<IPlantRepository> _plantRepoMock;
        private readonly Mock<IUnitOfWork> _uowMock;
        private readonly PlantService _plantService;

        public PlantServiceTests()
        {
            _plantRepoMock = new Mock<IPlantRepository>();
            _uowMock = new Mock<IUnitOfWork>();

            _plantService = new PlantService(
                _plantRepoMock.Object,
                new Mock<ISpeciesRepository>().Object,
                new Mock<ILocationRepository>().Object,
                new Mock<IPlantPhotoRepository>().Object,
                new Mock<IPlantPhotoStorage>().Object,
                _uowMock.Object
            );
        }

        [Fact]
        public async Task Given_PlantaValida_When_ConfirmSeedWateringAsync_Then_RetornaTrueYGuardaEvento()
        {
            // Given
            var plantId = Guid.NewGuid();
            var userId = Guid.NewGuid();
            var plant = new Plant { Id = plantId, OwnerUserId = userId, ArchivedAt = null };

            _plantRepoMock.Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(plant);

            CareEvent? eventoGuardado = null;
            _plantRepoMock.Setup(r => r.AddCareEventAsync(It.IsAny<CareEvent>(), It.IsAny<CancellationToken>()))
                .Callback<CareEvent, CancellationToken>((ce, _) => eventoGuardado = ce)
                .Returns(Task.CompletedTask);

            // When
            var result = await _plantService.ConfirmSeedWateringAsync(plantId, userId);

            // Then
            Assert.True(result);
            Assert.NotNull(eventoGuardado);
            Assert.Equal("watering", eventoGuardado.CareType);
            _plantRepoMock.Verify(r => r.AddCareEventAsync(It.IsAny<CareEvent>(), It.IsAny<CancellationToken>()), Times.Once);
            _uowMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Given_PlantaArchivadaOAjena_When_ConfirmSeedWateringAsync_Then_RetornaFalseYNoGuardaEvento()
        {
            // Given
            var plantId = Guid.NewGuid();
            var userId = Guid.NewGuid();
            var wrongUserId = Guid.NewGuid();
            var plant = new Plant { Id = plantId, OwnerUserId = wrongUserId, ArchivedAt = null };

            _plantRepoMock.Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(plant);

            // When
            var result = await _plantService.ConfirmSeedWateringAsync(plantId, userId);

            // Then
            Assert.False(result);
            _plantRepoMock.Verify(r => r.AddCareEventAsync(It.IsAny<CareEvent>(), It.IsAny<CancellationToken>()), Times.Never);
            _uowMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
