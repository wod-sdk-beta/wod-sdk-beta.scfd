using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Mappers;

/// <summary>Maps an internal OLX.uz category to the OLX.uz categories it merges.</summary>
public sealed class OlxCategoryMapper : IPostSourceCategoryMapper<OlxInternalCategoryType, OlxExternalCategoryType>
{
    /// <inheritdoc />
    public IReadOnlyList<OlxExternalCategoryType> Map(OlxInternalCategoryType category)
    {
        return category switch
        {
            OlxInternalCategoryType.RealEstateApartmentsRental =>
            [
                OlxExternalCategoryType.RealEstateApartmentsLongTermRent,
            ],
            OlxInternalCategoryType.RealEstateApartmentsSale => [OlxExternalCategoryType.RealEstateApartmentsSale],
            OlxInternalCategoryType.RealEstateApartmentsExchange =>
            [
                OlxExternalCategoryType.RealEstateApartmentsExchange,
            ],
            OlxInternalCategoryType.RealEstateApartmentsDailyRental =>
            [
                OlxExternalCategoryType.RealEstateDailyRentApartments,
            ],
            OlxInternalCategoryType.RealEstateHousesRental => [OlxExternalCategoryType.RealEstateHousesLongTermRent],
            OlxInternalCategoryType.RealEstateHousesSale => [OlxExternalCategoryType.RealEstateHousesSale],
            OlxInternalCategoryType.RealEstateHousesExchange => [OlxExternalCategoryType.RealEstateHousesExchange],
            OlxInternalCategoryType.RealEstateHousesDailyRental =>
            [
                OlxExternalCategoryType.RealEstateDailyRentHousesDachas,
            ],
            OlxInternalCategoryType.RealEstateLandRental => [OlxExternalCategoryType.RealEstateLandRent],
            OlxInternalCategoryType.RealEstateLandSale => [OlxExternalCategoryType.RealEstateLandSale],
            OlxInternalCategoryType.RealEstateCommercialRental =>
            [
                OlxExternalCategoryType.RealEstateCommercialPremisesRent,
            ],
            OlxInternalCategoryType.RealEstateCommercialSale =>
            [
                OlxExternalCategoryType.RealEstateCommercialPremisesSale,
            ],
            OlxInternalCategoryType.RealEstateGaragesParkingRental =>
            [
                OlxExternalCategoryType.RealEstateGaragesParkingRent,
            ],
            OlxInternalCategoryType.RealEstateGaragesParkingSale =>
            [
                OlxExternalCategoryType.RealEstateGaragesParkingSale,
            ],
            OlxInternalCategoryType.RealEstateAccommodation =>
            [
                OlxExternalCategoryType.RealEstateDailyRentHostels,
                OlxExternalCategoryType.RealEstateDailyRentHotels,
                OlxExternalCategoryType.RealEstateDailyRentSanatoriumsResorts,
            ],
            OlxInternalCategoryType.TransportCars => [OlxExternalCategoryType.TransportCars],
            OlxInternalCategoryType.TransportMotorcycles => [OlxExternalCategoryType.TransportMoto],
            OlxInternalCategoryType.TransportCommercialVehicles =>
            [
                OlxExternalCategoryType.TransportBuses,
                OlxExternalCategoryType.TransportCargoVehicles,
                OlxExternalCategoryType.TransportTrailers,
            ],
            OlxInternalCategoryType.TransportSpecialMachinery =>
            [
                OlxExternalCategoryType.TransportSpecialMachinery,
                OlxExternalCategoryType.TransportFarmMachinery,
            ],
            OlxInternalCategoryType.TransportOtherVehicles =>
            [
                OlxExternalCategoryType.TransportOtherTransport,
                OlxExternalCategoryType.TransportWaterTransport,
            ],
            OlxInternalCategoryType.TransportPartsAccessories =>
            [
                OlxExternalCategoryType.TransportCarPartsAndAccessories,
                OlxExternalCategoryType.TransportTiresRimsWheels,
                OlxExternalCategoryType.TransportMotoPartsAndAccessories,
                OlxExternalCategoryType.TransportSpecialFarmMachineryParts,
                OlxExternalCategoryType.TransportOtherParts,
            ],
            OlxInternalCategoryType.ElectronicsPhones => [OlxExternalCategoryType.ElectronicsPhones],
            OlxInternalCategoryType.ElectronicsComputers => [OlxExternalCategoryType.ElectronicsComputers],
            OlxInternalCategoryType.ElectronicsPhotoVideo => [OlxExternalCategoryType.ElectronicsPhotoVideo],
            OlxInternalCategoryType.ElectronicsTvAudio =>
            [
                OlxExternalCategoryType.ElectronicsTvVideo,
                OlxExternalCategoryType.ElectronicsAudio,
            ],
            OlxInternalCategoryType.ElectronicsSmartDevices => [OlxExternalCategoryType.ElectronicsSmartDevices],
            OlxInternalCategoryType.ElectronicsGamesConsoles => [OlxExternalCategoryType.ElectronicsGamesAndConsoles],
            OlxInternalCategoryType.ElectronicsHomeAppliances =>
            [
                OlxExternalCategoryType.ElectronicsHomeAppliancesSmall,
                OlxExternalCategoryType.ElectronicsKitchenAppliances,
                OlxExternalCategoryType.ElectronicsClimateAppliances,
                OlxExternalCategoryType.ElectronicsPersonalCare,
            ],
            OlxInternalCategoryType.ElectronicsOther =>
            [
                OlxExternalCategoryType.ElectronicsAccessoriesAndComponents,
                OlxExternalCategoryType.ElectronicsOtherElectronics,
            ],
            OlxInternalCategoryType.HomeGardenFurniture => [OlxExternalCategoryType.HomeAndGardenFurniture],
            OlxInternalCategoryType.HomeGardenInterior => [OlxExternalCategoryType.HomeAndGardenInteriorItems],
            OlxInternalCategoryType.HomeGardenBuildingRepair =>
            [
                OlxExternalCategoryType.HomeAndGardenBuildingRepairSupplies,
            ],
            OlxInternalCategoryType.HomeGardenTools => [OlxExternalCategoryType.HomeAndGardenTools],
            OlxInternalCategoryType.HomeGardenGardenPlants =>
            [
                OlxExternalCategoryType.HomeAndGardenGarden,
                OlxExternalCategoryType.HomeAndGardenHouseplants,
                OlxExternalCategoryType.HomeAndGardenGardenTools,
                OlxExternalCategoryType.HomeAndGardenPools,
            ],
            OlxInternalCategoryType.HomeGardenHousehold =>
            [
                OlxExternalCategoryType.HomeAndGardenTablewareKitchenware,
                OlxExternalCategoryType.HomeAndGardenHouseholdGoodsChemicals,
                OlxExternalCategoryType.HomeAndGardenStationeryConsumables,
                OlxExternalCategoryType.HomeAndGardenOtherHomeGoods,
            ],
            OlxInternalCategoryType.HomeGardenFoodDrinks => [OlxExternalCategoryType.HomeAndGardenFoodDrinks],
            OlxInternalCategoryType.FashionClothingFootwear =>
            [
                OlxExternalCategoryType.FashionAndStyleClothingFootwear,
                OlxExternalCategoryType.FashionAndStyleFashionMisc,
            ],
            OlxInternalCategoryType.FashionAccessoriesWatches =>
            [
                OlxExternalCategoryType.FashionAndStyleWristwatches,
                OlxExternalCategoryType.FashionAndStyleAccessories,
            ],
            OlxInternalCategoryType.FashionWedding => [OlxExternalCategoryType.FashionAndStyleForWeddings],
            OlxInternalCategoryType.FashionBeautyHealth => [OlxExternalCategoryType.FashionAndStyleBeautyHealth],
            OlxInternalCategoryType.FashionGifts => [OlxExternalCategoryType.FashionAndStyleGifts],
            OlxInternalCategoryType.KidsClothingFootwear =>
            [
                OlxExternalCategoryType.KidsWorldKidsClothing,
                OlxExternalCategoryType.KidsWorldKidsShoes,
            ],
            OlxInternalCategoryType.KidsToys => [OlxExternalCategoryType.KidsWorldToys],
            OlxInternalCategoryType.KidsBabyGear =>
            [
                OlxExternalCategoryType.KidsWorldStrollers,
                OlxExternalCategoryType.KidsWorldCarSeats,
                OlxExternalCategoryType.KidsWorldKidsFurniture,
                OlxExternalCategoryType.KidsWorldKidsTransport,
                OlxExternalCategoryType.KidsWorldFeeding,
                OlxExternalCategoryType.KidsWorldOtherKidsGoods,
            ],
            OlxInternalCategoryType.KidsSchoolSupplies => [OlxExternalCategoryType.KidsWorldSchoolSupplies],
            OlxInternalCategoryType.AnimalsPets =>
            [
                OlxExternalCategoryType.AnimalsDogs,
                OlxExternalCategoryType.AnimalsCats,
                OlxExternalCategoryType.AnimalsAquaristics,
                OlxExternalCategoryType.AnimalsBirds,
                OlxExternalCategoryType.AnimalsRodents,
                OlxExternalCategoryType.AnimalsBreeding,
                OlxExternalCategoryType.AnimalsOtherAnimals,
                OlxExternalCategoryType.AnimalsFreeAnimals,
            ],
            OlxInternalCategoryType.AnimalsFarmAnimals => [OlxExternalCategoryType.AnimalsFarmAnimals],
            OlxInternalCategoryType.AnimalsPetSupplies => [OlxExternalCategoryType.AnimalsPetSupplies],
            OlxInternalCategoryType.AnimalsLostAndFound => [OlxExternalCategoryType.AnimalsLostAndFound],
            OlxInternalCategoryType.HobbiesSportSportLeisure =>
            [
                OlxExternalCategoryType.HobbiesLeisureSportSportLeisure,
            ],
            OlxInternalCategoryType.HobbiesSportMusicalInstruments =>
            [
                OlxExternalCategoryType.HobbiesLeisureSportMusicalInstruments,
            ],
            OlxInternalCategoryType.HobbiesSportCollectibles =>
            [
                OlxExternalCategoryType.HobbiesLeisureSportAntiquesCollections,
            ],
            OlxInternalCategoryType.HobbiesSportBooksMedia =>
            [
                OlxExternalCategoryType.HobbiesLeisureSportBooksMagazines,
                OlxExternalCategoryType.HobbiesLeisureSportCdDvdVinylCassettes,
            ],
            OlxInternalCategoryType.HobbiesSportTickets => [OlxExternalCategoryType.HobbiesLeisureSportTickets],
            OlxInternalCategoryType.HobbiesSportOther => [OlxExternalCategoryType.HobbiesLeisureSportOther],
            OlxInternalCategoryType.ServicesAuto => [OlxExternalCategoryType.BusinessAndServicesAutoMotoServices],
            OlxInternalCategoryType.ServicesBeautyHealth => [OlxExternalCategoryType.BusinessAndServicesBeautyHealth],
            OlxInternalCategoryType.ServicesHome =>
            [
                OlxExternalCategoryType.BusinessAndServicesCleaningWasteDisinfection,
                OlxExternalCategoryType.BusinessAndServicesHouseholdServices,
                OlxExternalCategoryType.BusinessAndServicesApplianceRepair,
                OlxExternalCategoryType.BusinessAndServicesConstructionRepairFinishing,
            ],
            OlxInternalCategoryType.ServicesCare =>
            [
                OlxExternalCategoryType.BusinessAndServicesNannyCaregiverServices,
                OlxExternalCategoryType.BusinessAndServicesPetServices,
            ],
            OlxInternalCategoryType.ServicesTransport =>
            [
                OlxExternalCategoryType.BusinessAndServicesTransportVehicleRental,
            ],
            OlxInternalCategoryType.ServicesRental => [OlxExternalCategoryType.BusinessAndServicesGoodsRental],
            OlxInternalCategoryType.ServicesBusiness =>
            [
                OlxExternalCategoryType.BusinessAndServicesBusinessServicesMarketing,
                OlxExternalCategoryType.BusinessAndServicesAccountingFinancialServices,
                OlxExternalCategoryType.BusinessAndServicesTranslationTypingServices,
                OlxExternalCategoryType.BusinessAndServicesLegalServices,
            ],
            OlxInternalCategoryType.ServicesEducation =>
            [
                OlxExternalCategoryType.BusinessAndServicesEducationCoursesTutoringSport,
            ],
            OlxInternalCategoryType.ServicesEventsPhoto =>
            [
                OlxExternalCategoryType.BusinessAndServicesEventsPhotoVideo,
            ],
            OlxInternalCategoryType.ServicesTourism => [OlxExternalCategoryType.BusinessAndServicesTourism],
            OlxInternalCategoryType.ServicesOther =>
            [
                OlxExternalCategoryType.BusinessAndServicesFoodDelivery,
                OlxExternalCategoryType.BusinessAndServicesSportsComplexes,
                OlxExternalCategoryType.BusinessAndServicesOtherServices,
            ],
            OlxInternalCategoryType.BusinessEquipment => [OlxExternalCategoryType.BusinessAndServicesEquipmentForSale],
            OlxInternalCategoryType.BusinessBusinessForSale =>
            [
                OlxExternalCategoryType.BusinessAndServicesBusinessForSale,
            ],
            OlxInternalCategoryType.BusinessRawMaterials => [OlxExternalCategoryType.BusinessAndServicesRawMaterials],
            OlxInternalCategoryType.JobsVacancies => [OlxExternalCategoryType.Jobs],
            OlxInternalCategoryType.OtherGiveaways => [OlxExternalCategoryType.FreeGiveaway],
            OlxInternalCategoryType.OtherBarter => [OlxExternalCategoryType.Exchange],
            _ => [],
        };
    }
}
