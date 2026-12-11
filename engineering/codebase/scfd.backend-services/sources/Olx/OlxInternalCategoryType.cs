using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Attributes;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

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
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstate)]
    RealEstateApartments,

    /// <summary>Apartments: rental</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateApartments)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateApartmentsLongTermRent)]
    RealEstateApartmentsRental,

    /// <summary>Apartments: sale</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateApartments)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateApartmentsSale)]
    RealEstateApartmentsSale,

    /// <summary>Apartments: exchange</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateApartments)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateApartmentsExchange)]
    RealEstateApartmentsExchange,

    /// <summary>Apartments: daily rental</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateApartments)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateDailyRentApartments)]
    RealEstateApartmentsDailyRental,

    /// <summary>Houses and dachas</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstate)]
    RealEstateHouses,

    /// <summary>Houses and dachas: rental</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateHouses)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateHousesLongTermRent)]
    RealEstateHousesRental,

    /// <summary>Houses and dachas: sale</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateHouses)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateHousesSale)]
    RealEstateHousesSale,

    /// <summary>Houses and dachas: exchange</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateHouses)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateHousesExchange)]
    RealEstateHousesExchange,

    /// <summary>Houses and dachas: daily rental</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateHouses)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateDailyRentHousesDachas)]
    RealEstateHousesDailyRental,

    /// <summary>Land</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstate)]
    RealEstateLand,

    /// <summary>Land: rental</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateLand)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateLandRent)]
    RealEstateLandRental,

    /// <summary>Land: sale</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateLand)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateLandSale)]
    RealEstateLandSale,

    /// <summary>Commercial premises</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstate)]
    RealEstateCommercial,

    /// <summary>Commercial premises: rental</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateCommercial)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateCommercialPremisesRent)]
    RealEstateCommercialRental,

    /// <summary>Commercial premises: sale</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateCommercial)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateCommercialPremisesSale)]
    RealEstateCommercialSale,

    /// <summary>Garages and parking</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstate)]
    RealEstateGaragesParking,

    /// <summary>Garages and parking: rental</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateGaragesParking)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateGaragesParkingRent)]
    RealEstateGaragesParkingRental,

    /// <summary>Garages and parking: sale</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstateGaragesParking)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.RealEstateGaragesParkingSale)]
    RealEstateGaragesParkingSale,

    /// <summary>Hostels, hotels and resorts</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.RealEstate)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.RealEstateDailyRentHostels,
        OlxExternalCategoryType.RealEstateDailyRentHotels,
        OlxExternalCategoryType.RealEstateDailyRentSanatoriumsResorts)]
    RealEstateAccommodation,

    /// <summary>Cars</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Transport)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.TransportCars)]
    TransportCars,

    /// <summary>Motorcycles and scooters</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Transport)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.TransportMoto)]
    TransportMotorcycles,

    /// <summary>Trucks, buses and trailers</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Transport)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.TransportBuses,
        OlxExternalCategoryType.TransportCargoVehicles,
        OlxExternalCategoryType.TransportTrailers)]
    TransportCommercialVehicles,

    /// <summary>Special and farm machinery</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Transport)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.TransportSpecialMachinery,
        OlxExternalCategoryType.TransportFarmMachinery)]
    TransportSpecialMachinery,

    /// <summary>Boats and other vehicles</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Transport)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.TransportOtherTransport,
        OlxExternalCategoryType.TransportWaterTransport)]
    TransportOtherVehicles,

    /// <summary>Parts, tyres and accessories</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Transport)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.TransportCarPartsAndAccessories,
        OlxExternalCategoryType.TransportTiresRimsWheels,
        OlxExternalCategoryType.TransportMotoPartsAndAccessories,
        OlxExternalCategoryType.TransportSpecialFarmMachineryParts,
        OlxExternalCategoryType.TransportOtherParts)]
    TransportPartsAccessories,

    /// <summary>Phones</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Electronics)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.ElectronicsPhones)]
    ElectronicsPhones,

    /// <summary>Computers</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Electronics)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.ElectronicsComputers)]
    ElectronicsComputers,

    /// <summary>Cameras and optics</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Electronics)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.ElectronicsPhotoVideo)]
    ElectronicsPhotoVideo,

    /// <summary>TV, video and audio</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Electronics)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.ElectronicsTvVideo, OlxExternalCategoryType.ElectronicsAudio)]
    ElectronicsTvAudio,

    /// <summary>Smart devices</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Electronics)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.ElectronicsSmartDevices)]
    ElectronicsSmartDevices,

    /// <summary>Games and consoles</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Electronics)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.ElectronicsGamesAndConsoles)]
    ElectronicsGamesConsoles,

    /// <summary>Home appliances</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Electronics)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.ElectronicsHomeAppliancesSmall,
        OlxExternalCategoryType.ElectronicsKitchenAppliances,
        OlxExternalCategoryType.ElectronicsClimateAppliances,
        OlxExternalCategoryType.ElectronicsPersonalCare)]
    ElectronicsHomeAppliances,

    /// <summary>Other electronics</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Electronics)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.ElectronicsAccessoriesAndComponents,
        OlxExternalCategoryType.ElectronicsOtherElectronics)]
    ElectronicsOther,

    /// <summary>Furniture</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HomeGarden)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.HomeAndGardenFurniture)]
    HomeGardenFurniture,

    /// <summary>Interior and decor</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HomeGarden)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.HomeAndGardenInteriorItems)]
    HomeGardenInterior,

    /// <summary>Building and repair supplies</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HomeGarden)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.HomeAndGardenBuildingRepairSupplies)]
    HomeGardenBuildingRepair,

    /// <summary>Tools</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HomeGarden)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.HomeAndGardenTools)]
    HomeGardenTools,

    /// <summary>Garden, plants and pools</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HomeGarden)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.HomeAndGardenGarden,
        OlxExternalCategoryType.HomeAndGardenHouseplants,
        OlxExternalCategoryType.HomeAndGardenGardenTools,
        OlxExternalCategoryType.HomeAndGardenPools)]
    HomeGardenGardenPlants,

    /// <summary>Household goods</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HomeGarden)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.HomeAndGardenTablewareKitchenware,
        OlxExternalCategoryType.HomeAndGardenHouseholdGoodsChemicals,
        OlxExternalCategoryType.HomeAndGardenStationeryConsumables,
        OlxExternalCategoryType.HomeAndGardenOtherHomeGoods)]
    HomeGardenHousehold,

    /// <summary>Food and drinks</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HomeGarden)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.HomeAndGardenFoodDrinks)]
    HomeGardenFoodDrinks,

    /// <summary>Clothing and footwear</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Fashion)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.FashionAndStyleClothingFootwear,
        OlxExternalCategoryType.FashionAndStyleFashionMisc)]
    FashionClothingFootwear,

    /// <summary>Accessories, jewellery and watches</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Fashion)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.FashionAndStyleWristwatches,
        OlxExternalCategoryType.FashionAndStyleAccessories)]
    FashionAccessoriesWatches,

    /// <summary>Wedding</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Fashion)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.FashionAndStyleForWeddings)]
    FashionWedding,

    /// <summary>Beauty and health goods</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Fashion)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.FashionAndStyleBeautyHealth)]
    FashionBeautyHealth,

    /// <summary>Gifts</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Fashion)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.FashionAndStyleGifts)]
    FashionGifts,

    /// <summary>Kids' clothing and shoes</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Kids)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.KidsWorldKidsClothing, OlxExternalCategoryType.KidsWorldKidsShoes)]
    KidsClothingFootwear,

    /// <summary>Toys</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Kids)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.KidsWorldToys)]
    KidsToys,

    /// <summary>Strollers, car seats, furniture and feeding</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Kids)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.KidsWorldStrollers,
        OlxExternalCategoryType.KidsWorldCarSeats,
        OlxExternalCategoryType.KidsWorldKidsFurniture,
        OlxExternalCategoryType.KidsWorldKidsTransport,
        OlxExternalCategoryType.KidsWorldFeeding,
        OlxExternalCategoryType.KidsWorldOtherKidsGoods)]
    KidsBabyGear,

    /// <summary>School supplies</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Kids)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.KidsWorldSchoolSupplies)]
    KidsSchoolSupplies,

    /// <summary>Pets</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Animals)]
    [ContentSourceCategoryExternals(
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
    [ContentSourceCategoryParent(OlxInternalCategoryType.Animals)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.AnimalsFarmAnimals)]
    AnimalsFarmAnimals,

    /// <summary>Pet supplies</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Animals)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.AnimalsPetSupplies)]
    AnimalsPetSupplies,

    /// <summary>Lost and found</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Animals)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.AnimalsLostAndFound)]
    AnimalsLostAndFound,

    /// <summary>Sport and leisure</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HobbiesSport)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.HobbiesLeisureSportSportLeisure)]
    HobbiesSportSportLeisure,

    /// <summary>Musical instruments</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HobbiesSport)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.HobbiesLeisureSportMusicalInstruments)]
    HobbiesSportMusicalInstruments,

    /// <summary>Antiques and collections</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HobbiesSport)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.HobbiesLeisureSportAntiquesCollections)]
    HobbiesSportCollectibles,

    /// <summary>Books and media</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HobbiesSport)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.HobbiesLeisureSportBooksMagazines,
        OlxExternalCategoryType.HobbiesLeisureSportCdDvdVinylCassettes)]
    HobbiesSportBooksMedia,

    /// <summary>Tickets</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HobbiesSport)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.HobbiesLeisureSportTickets)]
    HobbiesSportTickets,

    /// <summary>Other hobby goods</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.HobbiesSport)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.HobbiesLeisureSportOther)]
    HobbiesSportOther,

    /// <summary>Car and motorbike services</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.BusinessAndServicesAutoMotoServices)]
    ServicesAuto,

    /// <summary>Beauty and health services</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.BusinessAndServicesBeautyHealth)]
    ServicesBeautyHealth,

    /// <summary>Home, repair and cleaning services</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.BusinessAndServicesCleaningWasteDisinfection,
        OlxExternalCategoryType.BusinessAndServicesHouseholdServices,
        OlxExternalCategoryType.BusinessAndServicesApplianceRepair,
        OlxExternalCategoryType.BusinessAndServicesConstructionRepairFinishing)]
    ServicesHome,

    /// <summary>Nannies, caregivers and pet care</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.BusinessAndServicesNannyCaregiverServices,
        OlxExternalCategoryType.BusinessAndServicesPetServices)]
    ServicesCare,

    /// <summary>Transport, moving and vehicle hire</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.BusinessAndServicesTransportVehicleRental)]
    ServicesTransport,

    /// <summary>Goods hire</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.BusinessAndServicesGoodsRental)]
    ServicesRental,

    /// <summary>Business, finance, legal and translation</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.BusinessAndServicesBusinessServicesMarketing,
        OlxExternalCategoryType.BusinessAndServicesAccountingFinancialServices,
        OlxExternalCategoryType.BusinessAndServicesTranslationTypingServices,
        OlxExternalCategoryType.BusinessAndServicesLegalServices)]
    ServicesBusiness,

    /// <summary>Courses, tutoring and sport classes</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.BusinessAndServicesEducationCoursesTutoringSport)]
    ServicesEducation,

    /// <summary>Event organisation, photo and video</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.BusinessAndServicesEventsPhotoVideo)]
    ServicesEventsPhoto,

    /// <summary>Tourism and visas</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.BusinessAndServicesTourism)]
    ServicesTourism,

    /// <summary>Other services</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Services)]
    [ContentSourceCategoryExternals(
        OlxExternalCategoryType.BusinessAndServicesFoodDelivery,
        OlxExternalCategoryType.BusinessAndServicesSportsComplexes,
        OlxExternalCategoryType.BusinessAndServicesOtherServices)]
    ServicesOther,

    /// <summary>Equipment</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Business)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.BusinessAndServicesEquipmentForSale)]
    BusinessEquipment,

    /// <summary>Businesses for sale</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Business)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.BusinessAndServicesBusinessForSale)]
    BusinessBusinessForSale,

    /// <summary>Raw materials</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Business)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.BusinessAndServicesRawMaterials)]
    BusinessRawMaterials,

    /// <summary>Vacancies</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Jobs)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.Jobs)]
    JobsVacancies,

    /// <summary>Giveaways</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Other)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.FreeGiveaway)]
    OtherGiveaways,

    /// <summary>Barter</summary>
    [ContentSourceCategoryParent(OlxInternalCategoryType.Other)]
    [ContentSourceCategoryExternals(OlxExternalCategoryType.Exchange)]
    OtherBarter,
}
