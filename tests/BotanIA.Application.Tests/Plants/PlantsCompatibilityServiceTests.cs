using BotanIA.Application.Locations;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Plants
{
    public class PlantsCompatibilityServiceTests
    {
        private readonly Mock<IPlantReadRepository> _plantRepositoryMock;
        private readonly Mock<IPlantCompatibilityRepository> _compatibilityRepositoryMock;
        private readonly Mock<ILocationAreaRepository> _locationAreaRepositoryMock;
        private readonly Mock<ISpeciesRepository> _speciesRepositoryMock;
        private readonly PlantCompatibilityService _service;

        private readonly Guid _userId = Guid.NewGuid();
        private readonly Guid _locationId = Guid.NewGuid();
        private readonly Guid _tomateSpeciesId = Guid.NewGuid();
        private readonly Guid _albahacaSpeciesId = Guid.NewGuid();
        private readonly Guid _papaSpeciesId = Guid.NewGuid();
        private readonly Guid _lechugaSpeciesId = Guid.NewGuid();
        private readonly Guid _areaId = Guid.NewGuid();

        public PlantsCompatibilityServiceTests()
        {
            _plantRepositoryMock = new Mock<IPlantReadRepository>();
            _compatibilityRepositoryMock = new Mock<IPlantCompatibilityRepository>();
            _locationAreaRepositoryMock = new Mock<ILocationAreaRepository>();
            _speciesRepositoryMock = new Mock<ISpeciesRepository>();

            _service = new PlantCompatibilityService(
                _plantRepositoryMock.Object,
                _compatibilityRepositoryMock.Object,
                _locationAreaRepositoryMock.Object,
                _speciesRepositoryMock.Object);

            SetupBasicMocks();
        }

        private void SetupBasicMocks()
        {
            _speciesRepositoryMock.Setup(r => r.GetByScientificNameAsync("Solanum lycopersicum"))
                .ReturnsAsync(new Species { Id = _tomateSpeciesId, ScientificName = "Solanum lycopersicum" });

            _locationAreaRepositoryMock.Setup(r => r.GetAllByLocationIdAndUserIdAsync(_locationId, _userId))
                .ReturnsAsync(new List<LocationArea> { new LocationArea { Id = _areaId, Name = "Patio" } });

            _speciesRepositoryMock.Setup(r => r.GetByIdAsync(_albahacaSpeciesId))
                .ReturnsAsync(new Species { Id = _albahacaSpeciesId, ScientificName = "Ocimum basilicum" });

            _speciesRepositoryMock.Setup(r => r.GetByIdAsync(_papaSpeciesId))
                .ReturnsAsync(new Species { Id = _papaSpeciesId, ScientificName = "Solanum tuberosum" });
        }

        [Fact]
        public async Task queAlEvaluarEspeciesConSinergiaRetorneLaRelacionDeSinergia()
        {
            _compatibilityRepositoryMock.Setup(r => r.GetCompatibilitiesBySpeciesIdAsync(_tomateSpeciesId))
                .ReturnsAsync(new List<PlantCompatibility>
                {
                    new PlantCompatibility
                    {
                        SpeciesA_Id = _albahacaSpeciesId,
                        SpeciesB_Id = _tomateSpeciesId,
                        RelationshipType = "sinergia",
                        Reason = "Repele plagas"
                    }
                });

            _plantRepositoryMock.Setup(r => r.GetPlantsByLocationAreaId(_areaId))
                .ReturnsAsync(new List<Plant> { new Plant { SpeciesId = _albahacaSpeciesId } });

            var result = await _service.GetLocationAreaCompatibilityByScientificNameAsync("Solanum lycopersicum", _userId, _locationId);

            Assert.NotNull(result);
            Assert.Single(result);
            var area = result.First();
            Assert.Single(area.Details);
            Assert.Equal("sinergia", area.Details.First().RelationshipType);
            Assert.Equal("Ocimum basilicum", area.Details.First().CompanionPlantName);
        }

        [Fact]
        public async Task queAlEvaluarEspeciesIncompatiblesRetorneLaRelacionDeIncompatibilidad()
        {
            _compatibilityRepositoryMock.Setup(r => r.GetCompatibilitiesBySpeciesIdAsync(_tomateSpeciesId))
                .ReturnsAsync(new List<PlantCompatibility>
                {
                    new PlantCompatibility
                    {
                        SpeciesA_Id = _tomateSpeciesId,
                        SpeciesB_Id = _papaSpeciesId,
                        RelationshipType = "incompatible",
                        Reason = "Compiten por nutrientes"
                    }
                });

            _plantRepositoryMock.Setup(r => r.GetPlantsByLocationAreaId(_areaId))
                .ReturnsAsync(new List<Plant> { new Plant { SpeciesId = _papaSpeciesId } });

            var result = await _service.GetLocationAreaCompatibilityByScientificNameAsync("Solanum lycopersicum", _userId, _locationId);

            Assert.NotNull(result);
            var area = result.First();
            Assert.Single(area.Details);
            Assert.Equal("incompatible", area.Details.First().RelationshipType);
        }

        [Fact]
        public async Task queAlEvaluarEspeciesSinReglasRetorneDetallesVacios()
        {
            _compatibilityRepositoryMock.Setup(r => r.GetCompatibilitiesBySpeciesIdAsync(_tomateSpeciesId))
                .ReturnsAsync(new List<PlantCompatibility>());

            _plantRepositoryMock.Setup(r => r.GetPlantsByLocationAreaId(_areaId))
                .ReturnsAsync(new List<Plant> { new Plant { SpeciesId = _lechugaSpeciesId } });

            var result = await _service.GetLocationAreaCompatibilityByScientificNameAsync("Solanum lycopersicum", _userId, _locationId);

            Assert.NotNull(result);
            var area = result.First();
            Assert.Empty(area.Details);
        }

        [Fact]
        public async Task queAlEvaluarUnaEspecieDesconocidaRetorneNull()
        {
            _speciesRepositoryMock.Setup(r => r.GetByScientificNameAsync("Especie Falsa"))
                .ReturnsAsync((Species)null);

            var result = await _service.GetLocationAreaCompatibilityByScientificNameAsync("Especie Falsa", _userId, _locationId);

            Assert.Null(result);
        }

        [Fact]
        public async Task queAlEvaluarVariasAreasAgrupeLosResultadosPorArea()
        {
            var patioId = Guid.NewGuid();
            var balconId = Guid.NewGuid();
            var livingId = Guid.NewGuid();

            _locationAreaRepositoryMock.Setup(r => r.GetAllByLocationIdAndUserIdAsync(_locationId, _userId))
                .ReturnsAsync(new List<LocationArea>
                {
            new LocationArea { Id = patioId, Name = "Patio" },
            new LocationArea { Id = balconId, Name = "Balcón" },
            new LocationArea { Id = livingId, Name = "Living" }
                });

            _compatibilityRepositoryMock.Setup(r => r.GetCompatibilitiesBySpeciesIdAsync(_tomateSpeciesId))
                .ReturnsAsync(new List<PlantCompatibility>
                {
            new PlantCompatibility { SpeciesA_Id = _albahacaSpeciesId, SpeciesB_Id = _tomateSpeciesId, RelationshipType = "sinergia", Reason = "Repele plagas" },
            new PlantCompatibility { SpeciesA_Id = _tomateSpeciesId, SpeciesB_Id = _papaSpeciesId, RelationshipType = "incompatible", Reason = "Compiten por nutrientes" }
                });

            _plantRepositoryMock.Setup(r => r.GetPlantsByLocationAreaId(patioId))
                .ReturnsAsync(new List<Plant> { new Plant { SpeciesId = _albahacaSpeciesId } });

            _plantRepositoryMock.Setup(r => r.GetPlantsByLocationAreaId(balconId))
                .ReturnsAsync(new List<Plant> { new Plant { SpeciesId = _papaSpeciesId } });

            _plantRepositoryMock.Setup(r => r.GetPlantsByLocationAreaId(livingId))
                .ReturnsAsync(new List<Plant> { new Plant { SpeciesId = _lechugaSpeciesId } });

            var result = await _service.GetLocationAreaCompatibilityByScientificNameAsync("Solanum lycopersicum", _userId, _locationId);

            Assert.NotNull(result);
            Assert.Equal(3, result.Count);

            var patio = result.Single(a => a.LocationName == "Patio");
            Assert.Single(patio.Details);
            Assert.Equal("sinergia", patio.Details.First().RelationshipType);

            var balcon = result.Single(a => a.LocationName == "Balcón");
            Assert.Single(balcon.Details);
            Assert.Equal("incompatible", balcon.Details.First().RelationshipType);

            var living = result.Single(a => a.LocationName == "Living");
            Assert.Empty(living.Details);
        }

        [Fact]
        public async Task queAlEvaluarReglasMixtasEnUnaMismaAreaRetorneLosDetallesDeCadaRelacion()
        {
            var huertaId = Guid.NewGuid();

            _locationAreaRepositoryMock.Setup(r => r.GetAllByLocationIdAndUserIdAsync(_locationId, _userId))
                .ReturnsAsync(new List<LocationArea>
                {
            new LocationArea { Id = huertaId, Name = "Huerta" }
                });

            _compatibilityRepositoryMock.Setup(r => r.GetCompatibilitiesBySpeciesIdAsync(_tomateSpeciesId))
                .ReturnsAsync(new List<PlantCompatibility>
                {
            new PlantCompatibility { SpeciesA_Id = _albahacaSpeciesId, SpeciesB_Id = _tomateSpeciesId, RelationshipType = "sinergia", Reason = "Repele plagas" },
            new PlantCompatibility { SpeciesA_Id = _tomateSpeciesId, SpeciesB_Id = _papaSpeciesId, RelationshipType = "incompatible", Reason = "Compiten por nutrientes" }
                });

            _plantRepositoryMock.Setup(r => r.GetPlantsByLocationAreaId(huertaId))
                .ReturnsAsync(new List<Plant>
                {
            new Plant { SpeciesId = _albahacaSpeciesId },
            new Plant { SpeciesId = _papaSpeciesId }
                });

            var result = await _service.GetLocationAreaCompatibilityByScientificNameAsync("Solanum lycopersicum", _userId, _locationId);

            Assert.NotNull(result);
            Assert.Single(result);

            var huerta = result.First();
            Assert.Equal("Huerta", huerta.LocationName);
            Assert.Equal(2, huerta.Details.Count);

            Assert.Contains(huerta.Details, d => d.RelationshipType == "sinergia" && d.CompanionPlantName == "Ocimum basilicum");
            Assert.Contains(huerta.Details, d => d.RelationshipType == "incompatible" && d.CompanionPlantName == "Solanum tuberosum");
        }
    }
}
