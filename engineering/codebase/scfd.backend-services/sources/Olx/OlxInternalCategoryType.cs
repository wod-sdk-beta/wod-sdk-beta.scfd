using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Names one internal category of OLX.uz; each member's summary is its English label.</summary>
/// <remarks>A deal is a child category, such as <c>RealEstateApartmentsRental</c>.</remarks>
[JsonConverter(typeof(JsonStringEnumConverter<OlxInternalCategoryType>))]
public enum OlxInternalCategoryType
{
    /// <summary>Real estate</summary>
    RealEstate,

    /// <summary>Transport</summary>
    Transport,

    /// <summary>Electronics</summary>
    Electronics,

    /// <summary>Home and garden</summary>
    HomeGarden,

    /// <summary>Fashion and beauty</summary>
    Fashion,

    /// <summary>Kids</summary>
    Kids,

    /// <summary>Animals</summary>
    Animals,

    /// <summary>Hobbies and sport</summary>
    HobbiesSport,

    /// <summary>Services</summary>
    Services,

    /// <summary>Business and industry</summary>
    Business,

    /// <summary>Jobs</summary>
    Jobs,

    /// <summary>Giveaways and barter</summary>
    Other,

    /// <summary>Apartments</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstate)]
    RealEstateApartments,

    /// <summary>Apartments: rental</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateApartments)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateApartmentsLongTermRent)]
    RealEstateApartmentsRental,

    /// <summary>Apartments: sale</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateApartments)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateApartmentsSale)]
    RealEstateApartmentsSale,

    /// <summary>Apartments: exchange</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateApartments)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateApartmentsExchange)]
    RealEstateApartmentsExchange,

    /// <summary>Apartments: daily rental</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateApartments)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateDailyRentApartments)]
    RealEstateApartmentsDailyRental,

    /// <summary>Houses and dachas</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstate)]
    RealEstateHouses,

    /// <summary>Houses and dachas: rental</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateHouses)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateHousesLongTermRent)]
    RealEstateHousesRental,

    /// <summary>Houses and dachas: sale</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateHouses)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateHousesSale)]
    RealEstateHousesSale,

    /// <summary>Houses and dachas: exchange</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateHouses)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateHousesExchange)]
    RealEstateHousesExchange,

    /// <summary>Houses and dachas: daily rental</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateHouses)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateDailyRentHousesDachas)]
    RealEstateHousesDailyRental,

    /// <summary>Land</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstate)]
    RealEstateLand,

    /// <summary>Land: rental</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateLand)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateLandRent)]
    RealEstateLandRental,

    /// <summary>Land: sale</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateLand)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateLandSale)]
    RealEstateLandSale,

    /// <summary>Commercial premises</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstate)]
    RealEstateCommercial,

    /// <summary>Commercial premises: rental</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateCommercial)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateCommercialPremisesRent)]
    RealEstateCommercialRental,

    /// <summary>Commercial premises: sale</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateCommercial)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateCommercialPremisesSale)]
    RealEstateCommercialSale,

    /// <summary>Garages and parking</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstate)]
    RealEstateGaragesParking,

    /// <summary>Garages and parking: rental</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateGaragesParking)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateGaragesParkingRent)]
    RealEstateGaragesParkingRental,

    /// <summary>Garages and parking: sale</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstateGaragesParking)]
    [PostSourceExternalCategories(OlxExternalCategoryType.RealEstateGaragesParkingSale)]
    RealEstateGaragesParkingSale,

    /// <summary>Hostels, hotels and resorts</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.RealEstate)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.RealEstateDailyRentHostels,
        OlxExternalCategoryType.RealEstateDailyRentHotels,
        OlxExternalCategoryType.RealEstateDailyRentSanatoriumsResorts)]
    RealEstateAccommodation,

    /// <summary>Cars</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Transport)]
    [PostSourceExternalCategories(OlxExternalCategoryType.TransportCars)]
    TransportCars,

    /// <summary>Motorcycles and scooters</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Transport)]
    [PostSourceExternalCategories(OlxExternalCategoryType.TransportMoto)]
    TransportMotorcycles,

    /// <summary>Trucks, buses and trailers</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Transport)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.TransportBuses,
        OlxExternalCategoryType.TransportCargoVehicles,
        OlxExternalCategoryType.TransportTrailers)]
    TransportCommercialVehicles,

    /// <summary>Special and farm machinery</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Transport)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.TransportSpecialMachinery,
        OlxExternalCategoryType.TransportFarmMachinery)]
    TransportSpecialMachinery,

    /// <summary>Boats and other vehicles</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Transport)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.TransportOtherTransport,
        OlxExternalCategoryType.TransportWaterTransport)]
    TransportOtherVehicles,

    /// <summary>Parts, tyres and accessories</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Transport)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.TransportCarPartsAndAccessories,
        OlxExternalCategoryType.TransportTiresRimsWheels,
        OlxExternalCategoryType.TransportMotoPartsAndAccessories,
        OlxExternalCategoryType.TransportSpecialFarmMachineryParts,
        OlxExternalCategoryType.TransportOtherParts)]
    TransportPartsAccessories,

    /// <summary>Phones</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Electronics)]
    [PostSourceExternalCategories(OlxExternalCategoryType.ElectronicsPhones)]
    ElectronicsPhones,

    /// <summary>Computers</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Electronics)]
    [PostSourceExternalCategories(OlxExternalCategoryType.ElectronicsComputers)]
    ElectronicsComputers,

    /// <summary>Cameras and optics</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Electronics)]
    [PostSourceExternalCategories(OlxExternalCategoryType.ElectronicsPhotoVideo)]
    ElectronicsPhotoVideo,

    /// <summary>TV, video and audio</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Electronics)]
    [PostSourceExternalCategories(OlxExternalCategoryType.ElectronicsTvVideo, OlxExternalCategoryType.ElectronicsAudio)]
    ElectronicsTvAudio,

    /// <summary>Smart devices</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Electronics)]
    [PostSourceExternalCategories(OlxExternalCategoryType.ElectronicsSmartDevices)]
    ElectronicsSmartDevices,

    /// <summary>Games and consoles</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Electronics)]
    [PostSourceExternalCategories(OlxExternalCategoryType.ElectronicsGamesAndConsoles)]
    ElectronicsGamesConsoles,

    /// <summary>Home appliances</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Electronics)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.ElectronicsHomeAppliancesSmall,
        OlxExternalCategoryType.ElectronicsKitchenAppliances,
        OlxExternalCategoryType.ElectronicsClimateAppliances,
        OlxExternalCategoryType.ElectronicsPersonalCare)]
    ElectronicsHomeAppliances,

    /// <summary>Other electronics</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Electronics)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.ElectronicsAccessoriesAndComponents,
        OlxExternalCategoryType.ElectronicsOtherElectronics)]
    ElectronicsOther,

    /// <summary>Furniture</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HomeGarden)]
    [PostSourceExternalCategories(OlxExternalCategoryType.HomeAndGardenFurniture)]
    HomeGardenFurniture,

    /// <summary>Interior and decor</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HomeGarden)]
    [PostSourceExternalCategories(OlxExternalCategoryType.HomeAndGardenInteriorItems)]
    HomeGardenInterior,

    /// <summary>Building and repair supplies</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HomeGarden)]
    [PostSourceExternalCategories(OlxExternalCategoryType.HomeAndGardenBuildingRepairSupplies)]
    HomeGardenBuildingRepair,

    /// <summary>Tools</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HomeGarden)]
    [PostSourceExternalCategories(OlxExternalCategoryType.HomeAndGardenTools)]
    HomeGardenTools,

    /// <summary>Garden, plants and pools</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HomeGarden)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.HomeAndGardenGarden,
        OlxExternalCategoryType.HomeAndGardenHouseplants,
        OlxExternalCategoryType.HomeAndGardenGardenTools,
        OlxExternalCategoryType.HomeAndGardenPools)]
    HomeGardenGardenPlants,

    /// <summary>Household goods</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HomeGarden)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.HomeAndGardenTablewareKitchenware,
        OlxExternalCategoryType.HomeAndGardenHouseholdGoodsChemicals,
        OlxExternalCategoryType.HomeAndGardenStationeryConsumables,
        OlxExternalCategoryType.HomeAndGardenOtherHomeGoods)]
    HomeGardenHousehold,

    /// <summary>Food and drinks</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HomeGarden)]
    [PostSourceExternalCategories(OlxExternalCategoryType.HomeAndGardenFoodDrinks)]
    HomeGardenFoodDrinks,

    /// <summary>Clothing and footwear</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Fashion)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.FashionAndStyleClothingFootwear,
        OlxExternalCategoryType.FashionAndStyleFashionMisc)]
    FashionClothingFootwear,

    /// <summary>Accessories, jewellery and watches</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Fashion)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.FashionAndStyleWristwatches,
        OlxExternalCategoryType.FashionAndStyleAccessories)]
    FashionAccessoriesWatches,

    /// <summary>Wedding</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Fashion)]
    [PostSourceExternalCategories(OlxExternalCategoryType.FashionAndStyleForWeddings)]
    FashionWedding,

    /// <summary>Beauty and health goods</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Fashion)]
    [PostSourceExternalCategories(OlxExternalCategoryType.FashionAndStyleBeautyHealth)]
    FashionBeautyHealth,

    /// <summary>Gifts</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Fashion)]
    [PostSourceExternalCategories(OlxExternalCategoryType.FashionAndStyleGifts)]
    FashionGifts,

    /// <summary>Kids' clothing and shoes</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Kids)]
    [PostSourceExternalCategories(OlxExternalCategoryType.KidsWorldKidsClothing, OlxExternalCategoryType.KidsWorldKidsShoes)]
    KidsClothingFootwear,

    /// <summary>Toys</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Kids)]
    [PostSourceExternalCategories(OlxExternalCategoryType.KidsWorldToys)]
    KidsToys,

    /// <summary>Strollers, car seats, furniture and feeding</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Kids)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.KidsWorldStrollers,
        OlxExternalCategoryType.KidsWorldCarSeats,
        OlxExternalCategoryType.KidsWorldKidsFurniture,
        OlxExternalCategoryType.KidsWorldKidsTransport,
        OlxExternalCategoryType.KidsWorldFeeding,
        OlxExternalCategoryType.KidsWorldOtherKidsGoods)]
    KidsBabyGear,

    /// <summary>School supplies</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Kids)]
    [PostSourceExternalCategories(OlxExternalCategoryType.KidsWorldSchoolSupplies)]
    KidsSchoolSupplies,

    /// <summary>Pets</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Animals)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.AnimalsDogs,
        OlxExternalCategoryType.AnimalsCats,
        OlxExternalCategoryType.AnimalsAquaristics,
        OlxExternalCategoryType.AnimalsBirds,
        OlxExternalCategoryType.AnimalsRodents,
        OlxExternalCategoryType.AnimalsBreeding,
        OlxExternalCategoryType.AnimalsOtherAnimals,
        OlxExternalCategoryType.AnimalsFreeAnimals)]
    AnimalsPets,

    /// <summary>Farm animals</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Animals)]
    [PostSourceExternalCategories(OlxExternalCategoryType.AnimalsFarmAnimals)]
    AnimalsFarmAnimals,

    /// <summary>Pet supplies</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Animals)]
    [PostSourceExternalCategories(OlxExternalCategoryType.AnimalsPetSupplies)]
    AnimalsPetSupplies,

    /// <summary>Lost and found</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Animals)]
    [PostSourceExternalCategories(OlxExternalCategoryType.AnimalsLostAndFound)]
    AnimalsLostAndFound,

    /// <summary>Sport and leisure</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [PostSourceExternalCategories(OlxExternalCategoryType.HobbiesLeisureSportSportLeisure)]
    HobbiesSportSportLeisure,

    /// <summary>Musical instruments</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [PostSourceExternalCategories(OlxExternalCategoryType.HobbiesLeisureSportMusicalInstruments)]
    HobbiesSportMusicalInstruments,

    /// <summary>Antiques and collections</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [PostSourceExternalCategories(OlxExternalCategoryType.HobbiesLeisureSportAntiquesCollections)]
    HobbiesSportCollectibles,

    /// <summary>Books and media</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.HobbiesLeisureSportBooksMagazines,
        OlxExternalCategoryType.HobbiesLeisureSportCdDvdVinylCassettes)]
    HobbiesSportBooksMedia,

    /// <summary>Tickets</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [PostSourceExternalCategories(OlxExternalCategoryType.HobbiesLeisureSportTickets)]
    HobbiesSportTickets,

    /// <summary>Other hobby goods</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [PostSourceExternalCategories(OlxExternalCategoryType.HobbiesLeisureSportOther)]
    HobbiesSportOther,

    /// <summary>Car and motorbike services</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(OlxExternalCategoryType.BusinessAndServicesAutoMotoServices)]
    ServicesAuto,

    /// <summary>Beauty and health services</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(OlxExternalCategoryType.BusinessAndServicesBeautyHealth)]
    ServicesBeautyHealth,

    /// <summary>Home, repair and cleaning services</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.BusinessAndServicesCleaningWasteDisinfection,
        OlxExternalCategoryType.BusinessAndServicesHouseholdServices,
        OlxExternalCategoryType.BusinessAndServicesApplianceRepair,
        OlxExternalCategoryType.BusinessAndServicesConstructionRepairFinishing)]
    ServicesHome,

    /// <summary>Nannies, caregivers and pet care</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.BusinessAndServicesNannyCaregiverServices,
        OlxExternalCategoryType.BusinessAndServicesPetServices)]
    ServicesCare,

    /// <summary>Transport, moving and vehicle hire</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(OlxExternalCategoryType.BusinessAndServicesTransportVehicleRental)]
    ServicesTransport,

    /// <summary>Goods hire</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(OlxExternalCategoryType.BusinessAndServicesGoodsRental)]
    ServicesRental,

    /// <summary>Business, finance, legal and translation</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.BusinessAndServicesBusinessServicesMarketing,
        OlxExternalCategoryType.BusinessAndServicesAccountingFinancialServices,
        OlxExternalCategoryType.BusinessAndServicesTranslationTypingServices,
        OlxExternalCategoryType.BusinessAndServicesLegalServices)]
    ServicesBusiness,

    /// <summary>Courses, tutoring and sport classes</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(OlxExternalCategoryType.BusinessAndServicesEducationCoursesTutoringSport)]
    ServicesEducation,

    /// <summary>Event organisation, photo and video</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(OlxExternalCategoryType.BusinessAndServicesEventsPhotoVideo)]
    ServicesEventsPhoto,

    /// <summary>Tourism and visas</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(OlxExternalCategoryType.BusinessAndServicesTourism)]
    ServicesTourism,

    /// <summary>Other services</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Services)]
    [PostSourceExternalCategories(
        OlxExternalCategoryType.BusinessAndServicesFoodDelivery,
        OlxExternalCategoryType.BusinessAndServicesSportsComplexes,
        OlxExternalCategoryType.BusinessAndServicesOtherServices)]
    ServicesOther,

    /// <summary>Equipment</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Business)]
    [PostSourceExternalCategories(OlxExternalCategoryType.BusinessAndServicesEquipmentForSale)]
    BusinessEquipment,

    /// <summary>Businesses for sale</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Business)]
    [PostSourceExternalCategories(OlxExternalCategoryType.BusinessAndServicesBusinessForSale)]
    BusinessBusinessForSale,

    /// <summary>Raw materials</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Business)]
    [PostSourceExternalCategories(OlxExternalCategoryType.BusinessAndServicesRawMaterials)]
    BusinessRawMaterials,

    /// <summary>Vacancies</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Jobs)]
    [PostSourceExternalCategories(OlxExternalCategoryType.Jobs)]
    JobsVacancies,

    /// <summary>Giveaways</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Other)]
    [PostSourceExternalCategories(OlxExternalCategoryType.FreeGiveaway)]
    OtherGiveaways,

    /// <summary>Barter</summary>
    [PostSourceParentCategory(OlxInternalCategoryType.Other)]
    [PostSourceExternalCategories(OlxExternalCategoryType.Exchange)]
    OtherBarter,
}
