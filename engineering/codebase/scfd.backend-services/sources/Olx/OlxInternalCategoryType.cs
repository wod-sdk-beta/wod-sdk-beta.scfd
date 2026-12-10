using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Names one internal category of OLX.uz, the curated set a product picks from; each member's summary is its English
/// label.</summary>
/// <remarks>A member's parent and the OLX categories it merges are its <c>[ParentCategory]</c> and
/// <c>[ExternalCategories]</c>. A deal is a child, such as <c>RealEstateApartmentsRental</c>. Stored and sent by
/// name.</remarks>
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
    [ParentCategory(OlxInternalCategoryType.RealEstate)]
    RealEstateApartments,

    /// <summary>Apartments: rental</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateApartments)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateApartmentsLongTermRent)]
    RealEstateApartmentsRental,

    /// <summary>Apartments: sale</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateApartments)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateApartmentsSale)]
    RealEstateApartmentsSale,

    /// <summary>Apartments: exchange</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateApartments)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateApartmentsExchange)]
    RealEstateApartmentsExchange,

    /// <summary>Apartments: daily rental</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateApartments)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateDailyRentApartments)]
    RealEstateApartmentsDailyRental,

    /// <summary>Houses and dachas</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstate)]
    RealEstateHouses,

    /// <summary>Houses and dachas: rental</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateHouses)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateHousesLongTermRent)]
    RealEstateHousesRental,

    /// <summary>Houses and dachas: sale</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateHouses)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateHousesSale)]
    RealEstateHousesSale,

    /// <summary>Houses and dachas: exchange</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateHouses)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateHousesExchange)]
    RealEstateHousesExchange,

    /// <summary>Houses and dachas: daily rental</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateHouses)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateDailyRentHousesDachas)]
    RealEstateHousesDailyRental,

    /// <summary>Land</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstate)]
    RealEstateLand,

    /// <summary>Land: rental</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateLand)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateLandRent)]
    RealEstateLandRental,

    /// <summary>Land: sale</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateLand)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateLandSale)]
    RealEstateLandSale,

    /// <summary>Commercial premises</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstate)]
    RealEstateCommercial,

    /// <summary>Commercial premises: rental</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateCommercial)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateCommercialPremisesRent)]
    RealEstateCommercialRental,

    /// <summary>Commercial premises: sale</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateCommercial)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateCommercialPremisesSale)]
    RealEstateCommercialSale,

    /// <summary>Garages and parking</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstate)]
    RealEstateGaragesParking,

    /// <summary>Garages and parking: rental</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateGaragesParking)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateGaragesParkingRent)]
    RealEstateGaragesParkingRental,

    /// <summary>Garages and parking: sale</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstateGaragesParking)]
    [ExternalCategories(OlxExternalCategoryType.RealEstateGaragesParkingSale)]
    RealEstateGaragesParkingSale,

    /// <summary>Hostels, hotels and resorts</summary>
    [ParentCategory(OlxInternalCategoryType.RealEstate)]
    [ExternalCategories(
        OlxExternalCategoryType.RealEstateDailyRentHostels,
        OlxExternalCategoryType.RealEstateDailyRentHotels,
        OlxExternalCategoryType.RealEstateDailyRentSanatoriumsResorts)]
    RealEstateAccommodation,

    /// <summary>Cars</summary>
    [ParentCategory(OlxInternalCategoryType.Transport)]
    [ExternalCategories(OlxExternalCategoryType.TransportCars)]
    TransportCars,

    /// <summary>Motorcycles and scooters</summary>
    [ParentCategory(OlxInternalCategoryType.Transport)]
    [ExternalCategories(OlxExternalCategoryType.TransportMoto)]
    TransportMotorcycles,

    /// <summary>Trucks, buses and trailers</summary>
    [ParentCategory(OlxInternalCategoryType.Transport)]
    [ExternalCategories(
        OlxExternalCategoryType.TransportBuses,
        OlxExternalCategoryType.TransportCargoVehicles,
        OlxExternalCategoryType.TransportTrailers)]
    TransportCommercialVehicles,

    /// <summary>Special and farm machinery</summary>
    [ParentCategory(OlxInternalCategoryType.Transport)]
    [ExternalCategories(
        OlxExternalCategoryType.TransportSpecialMachinery,
        OlxExternalCategoryType.TransportFarmMachinery)]
    TransportSpecialMachinery,

    /// <summary>Boats and other vehicles</summary>
    [ParentCategory(OlxInternalCategoryType.Transport)]
    [ExternalCategories(
        OlxExternalCategoryType.TransportOtherTransport,
        OlxExternalCategoryType.TransportWaterTransport)]
    TransportOtherVehicles,

    /// <summary>Parts, tyres and accessories</summary>
    [ParentCategory(OlxInternalCategoryType.Transport)]
    [ExternalCategories(
        OlxExternalCategoryType.TransportCarPartsAndAccessories,
        OlxExternalCategoryType.TransportTiresRimsWheels,
        OlxExternalCategoryType.TransportMotoPartsAndAccessories,
        OlxExternalCategoryType.TransportSpecialFarmMachineryParts,
        OlxExternalCategoryType.TransportOtherParts)]
    TransportPartsAccessories,

    /// <summary>Phones</summary>
    [ParentCategory(OlxInternalCategoryType.Electronics)]
    [ExternalCategories(OlxExternalCategoryType.ElectronicsPhones)]
    ElectronicsPhones,

    /// <summary>Computers</summary>
    [ParentCategory(OlxInternalCategoryType.Electronics)]
    [ExternalCategories(OlxExternalCategoryType.ElectronicsComputers)]
    ElectronicsComputers,

    /// <summary>Cameras and optics</summary>
    [ParentCategory(OlxInternalCategoryType.Electronics)]
    [ExternalCategories(OlxExternalCategoryType.ElectronicsPhotoVideo)]
    ElectronicsPhotoVideo,

    /// <summary>TV, video and audio</summary>
    [ParentCategory(OlxInternalCategoryType.Electronics)]
    [ExternalCategories(OlxExternalCategoryType.ElectronicsTvVideo, OlxExternalCategoryType.ElectronicsAudio)]
    ElectronicsTvAudio,

    /// <summary>Smart devices</summary>
    [ParentCategory(OlxInternalCategoryType.Electronics)]
    [ExternalCategories(OlxExternalCategoryType.ElectronicsSmartDevices)]
    ElectronicsSmartDevices,

    /// <summary>Games and consoles</summary>
    [ParentCategory(OlxInternalCategoryType.Electronics)]
    [ExternalCategories(OlxExternalCategoryType.ElectronicsGamesAndConsoles)]
    ElectronicsGamesConsoles,

    /// <summary>Home appliances</summary>
    [ParentCategory(OlxInternalCategoryType.Electronics)]
    [ExternalCategories(
        OlxExternalCategoryType.ElectronicsHomeAppliancesSmall,
        OlxExternalCategoryType.ElectronicsKitchenAppliances,
        OlxExternalCategoryType.ElectronicsClimateAppliances,
        OlxExternalCategoryType.ElectronicsPersonalCare)]
    ElectronicsHomeAppliances,

    /// <summary>Other electronics</summary>
    [ParentCategory(OlxInternalCategoryType.Electronics)]
    [ExternalCategories(
        OlxExternalCategoryType.ElectronicsAccessoriesAndComponents,
        OlxExternalCategoryType.ElectronicsOtherElectronics)]
    ElectronicsOther,

    /// <summary>Furniture</summary>
    [ParentCategory(OlxInternalCategoryType.HomeGarden)]
    [ExternalCategories(OlxExternalCategoryType.HomeAndGardenFurniture)]
    HomeGardenFurniture,

    /// <summary>Interior and decor</summary>
    [ParentCategory(OlxInternalCategoryType.HomeGarden)]
    [ExternalCategories(OlxExternalCategoryType.HomeAndGardenInteriorItems)]
    HomeGardenInterior,

    /// <summary>Building and repair supplies</summary>
    [ParentCategory(OlxInternalCategoryType.HomeGarden)]
    [ExternalCategories(OlxExternalCategoryType.HomeAndGardenBuildingRepairSupplies)]
    HomeGardenBuildingRepair,

    /// <summary>Tools</summary>
    [ParentCategory(OlxInternalCategoryType.HomeGarden)]
    [ExternalCategories(OlxExternalCategoryType.HomeAndGardenTools)]
    HomeGardenTools,

    /// <summary>Garden, plants and pools</summary>
    [ParentCategory(OlxInternalCategoryType.HomeGarden)]
    [ExternalCategories(
        OlxExternalCategoryType.HomeAndGardenGarden,
        OlxExternalCategoryType.HomeAndGardenHouseplants,
        OlxExternalCategoryType.HomeAndGardenGardenTools,
        OlxExternalCategoryType.HomeAndGardenPools)]
    HomeGardenGardenPlants,

    /// <summary>Household goods</summary>
    [ParentCategory(OlxInternalCategoryType.HomeGarden)]
    [ExternalCategories(
        OlxExternalCategoryType.HomeAndGardenTablewareKitchenware,
        OlxExternalCategoryType.HomeAndGardenHouseholdGoodsChemicals,
        OlxExternalCategoryType.HomeAndGardenStationeryConsumables,
        OlxExternalCategoryType.HomeAndGardenOtherHomeGoods)]
    HomeGardenHousehold,

    /// <summary>Food and drinks</summary>
    [ParentCategory(OlxInternalCategoryType.HomeGarden)]
    [ExternalCategories(OlxExternalCategoryType.HomeAndGardenFoodDrinks)]
    HomeGardenFoodDrinks,

    /// <summary>Clothing and footwear</summary>
    [ParentCategory(OlxInternalCategoryType.Fashion)]
    [ExternalCategories(
        OlxExternalCategoryType.FashionAndStyleClothingFootwear,
        OlxExternalCategoryType.FashionAndStyleFashionMisc)]
    FashionClothingFootwear,

    /// <summary>Accessories, jewellery and watches</summary>
    [ParentCategory(OlxInternalCategoryType.Fashion)]
    [ExternalCategories(
        OlxExternalCategoryType.FashionAndStyleWristwatches,
        OlxExternalCategoryType.FashionAndStyleAccessories)]
    FashionAccessoriesWatches,

    /// <summary>Wedding</summary>
    [ParentCategory(OlxInternalCategoryType.Fashion)]
    [ExternalCategories(OlxExternalCategoryType.FashionAndStyleForWeddings)]
    FashionWedding,

    /// <summary>Beauty and health goods</summary>
    [ParentCategory(OlxInternalCategoryType.Fashion)]
    [ExternalCategories(OlxExternalCategoryType.FashionAndStyleBeautyHealth)]
    FashionBeautyHealth,

    /// <summary>Gifts</summary>
    [ParentCategory(OlxInternalCategoryType.Fashion)]
    [ExternalCategories(OlxExternalCategoryType.FashionAndStyleGifts)]
    FashionGifts,

    /// <summary>Kids' clothing and shoes</summary>
    [ParentCategory(OlxInternalCategoryType.Kids)]
    [ExternalCategories(OlxExternalCategoryType.KidsWorldKidsClothing, OlxExternalCategoryType.KidsWorldKidsShoes)]
    KidsClothingFootwear,

    /// <summary>Toys</summary>
    [ParentCategory(OlxInternalCategoryType.Kids)]
    [ExternalCategories(OlxExternalCategoryType.KidsWorldToys)]
    KidsToys,

    /// <summary>Strollers, car seats, furniture and feeding</summary>
    [ParentCategory(OlxInternalCategoryType.Kids)]
    [ExternalCategories(
        OlxExternalCategoryType.KidsWorldStrollers,
        OlxExternalCategoryType.KidsWorldCarSeats,
        OlxExternalCategoryType.KidsWorldKidsFurniture,
        OlxExternalCategoryType.KidsWorldKidsTransport,
        OlxExternalCategoryType.KidsWorldFeeding,
        OlxExternalCategoryType.KidsWorldOtherKidsGoods)]
    KidsBabyGear,

    /// <summary>School supplies</summary>
    [ParentCategory(OlxInternalCategoryType.Kids)]
    [ExternalCategories(OlxExternalCategoryType.KidsWorldSchoolSupplies)]
    KidsSchoolSupplies,

    /// <summary>Pets</summary>
    [ParentCategory(OlxInternalCategoryType.Animals)]
    [ExternalCategories(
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
    [ParentCategory(OlxInternalCategoryType.Animals)]
    [ExternalCategories(OlxExternalCategoryType.AnimalsFarmAnimals)]
    AnimalsFarmAnimals,

    /// <summary>Pet supplies</summary>
    [ParentCategory(OlxInternalCategoryType.Animals)]
    [ExternalCategories(OlxExternalCategoryType.AnimalsPetSupplies)]
    AnimalsPetSupplies,

    /// <summary>Lost and found</summary>
    [ParentCategory(OlxInternalCategoryType.Animals)]
    [ExternalCategories(OlxExternalCategoryType.AnimalsLostAndFound)]
    AnimalsLostAndFound,

    /// <summary>Sport and leisure</summary>
    [ParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [ExternalCategories(OlxExternalCategoryType.HobbiesLeisureSportSportLeisure)]
    HobbiesSportSportLeisure,

    /// <summary>Musical instruments</summary>
    [ParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [ExternalCategories(OlxExternalCategoryType.HobbiesLeisureSportMusicalInstruments)]
    HobbiesSportMusicalInstruments,

    /// <summary>Antiques and collections</summary>
    [ParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [ExternalCategories(OlxExternalCategoryType.HobbiesLeisureSportAntiquesCollections)]
    HobbiesSportCollectibles,

    /// <summary>Books and media</summary>
    [ParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [ExternalCategories(
        OlxExternalCategoryType.HobbiesLeisureSportBooksMagazines,
        OlxExternalCategoryType.HobbiesLeisureSportCdDvdVinylCassettes)]
    HobbiesSportBooksMedia,

    /// <summary>Tickets</summary>
    [ParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [ExternalCategories(OlxExternalCategoryType.HobbiesLeisureSportTickets)]
    HobbiesSportTickets,

    /// <summary>Other hobby goods</summary>
    [ParentCategory(OlxInternalCategoryType.HobbiesSport)]
    [ExternalCategories(OlxExternalCategoryType.HobbiesLeisureSportOther)]
    HobbiesSportOther,

    /// <summary>Car and motorbike services</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(OlxExternalCategoryType.BusinessAndServicesAutoMotoServices)]
    ServicesAuto,

    /// <summary>Beauty and health services</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(OlxExternalCategoryType.BusinessAndServicesBeautyHealth)]
    ServicesBeautyHealth,

    /// <summary>Home, repair and cleaning services</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(
        OlxExternalCategoryType.BusinessAndServicesCleaningWasteDisinfection,
        OlxExternalCategoryType.BusinessAndServicesHouseholdServices,
        OlxExternalCategoryType.BusinessAndServicesApplianceRepair,
        OlxExternalCategoryType.BusinessAndServicesConstructionRepairFinishing)]
    ServicesHome,

    /// <summary>Nannies, caregivers and pet care</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(
        OlxExternalCategoryType.BusinessAndServicesNannyCaregiverServices,
        OlxExternalCategoryType.BusinessAndServicesPetServices)]
    ServicesCare,

    /// <summary>Transport, moving and vehicle hire</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(OlxExternalCategoryType.BusinessAndServicesTransportVehicleRental)]
    ServicesTransport,

    /// <summary>Goods hire</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(OlxExternalCategoryType.BusinessAndServicesGoodsRental)]
    ServicesRental,

    /// <summary>Business, finance, legal and translation</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(
        OlxExternalCategoryType.BusinessAndServicesBusinessServicesMarketing,
        OlxExternalCategoryType.BusinessAndServicesAccountingFinancialServices,
        OlxExternalCategoryType.BusinessAndServicesTranslationTypingServices,
        OlxExternalCategoryType.BusinessAndServicesLegalServices)]
    ServicesBusiness,

    /// <summary>Courses, tutoring and sport classes</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(OlxExternalCategoryType.BusinessAndServicesEducationCoursesTutoringSport)]
    ServicesEducation,

    /// <summary>Event organisation, photo and video</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(OlxExternalCategoryType.BusinessAndServicesEventsPhotoVideo)]
    ServicesEventsPhoto,

    /// <summary>Tourism and visas</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(OlxExternalCategoryType.BusinessAndServicesTourism)]
    ServicesTourism,

    /// <summary>Other services</summary>
    [ParentCategory(OlxInternalCategoryType.Services)]
    [ExternalCategories(
        OlxExternalCategoryType.BusinessAndServicesFoodDelivery,
        OlxExternalCategoryType.BusinessAndServicesSportsComplexes,
        OlxExternalCategoryType.BusinessAndServicesOtherServices)]
    ServicesOther,

    /// <summary>Equipment</summary>
    [ParentCategory(OlxInternalCategoryType.Business)]
    [ExternalCategories(OlxExternalCategoryType.BusinessAndServicesEquipmentForSale)]
    BusinessEquipment,

    /// <summary>Businesses for sale</summary>
    [ParentCategory(OlxInternalCategoryType.Business)]
    [ExternalCategories(OlxExternalCategoryType.BusinessAndServicesBusinessForSale)]
    BusinessBusinessForSale,

    /// <summary>Raw materials</summary>
    [ParentCategory(OlxInternalCategoryType.Business)]
    [ExternalCategories(OlxExternalCategoryType.BusinessAndServicesRawMaterials)]
    BusinessRawMaterials,

    /// <summary>Vacancies</summary>
    [ParentCategory(OlxInternalCategoryType.Jobs)]
    [ExternalCategories(OlxExternalCategoryType.Jobs)]
    JobsVacancies,

    /// <summary>Giveaways</summary>
    [ParentCategory(OlxInternalCategoryType.Other)]
    [ExternalCategories(OlxExternalCategoryType.FreeGiveaway)]
    OtherGiveaways,

    /// <summary>Barter</summary>
    [ParentCategory(OlxInternalCategoryType.Other)]
    [ExternalCategories(OlxExternalCategoryType.Exchange)]
    OtherBarter,
}
