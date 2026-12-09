using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Names one internal category of OLX.uz, the curated set a product picks from; each member's summary is its English
/// label.</summary>
/// <remarks>A member's parent is declared in <c>OlxCategories.Internal.cs</c> and its OLX categories in
/// <c>OlxCategories.Map.cs</c>. A deal is a child, such as <c>RealEstateApartmentsRental</c>. Stored and sent by name.</remarks>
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
    RealEstateApartments,

    /// <summary>Apartments: rental</summary>
    RealEstateApartmentsRental,

    /// <summary>Apartments: sale</summary>
    RealEstateApartmentsSale,

    /// <summary>Apartments: exchange</summary>
    RealEstateApartmentsExchange,

    /// <summary>Apartments: daily rental</summary>
    RealEstateApartmentsDailyRental,

    /// <summary>Houses and dachas</summary>
    RealEstateHouses,

    /// <summary>Houses and dachas: rental</summary>
    RealEstateHousesRental,

    /// <summary>Houses and dachas: sale</summary>
    RealEstateHousesSale,

    /// <summary>Houses and dachas: exchange</summary>
    RealEstateHousesExchange,

    /// <summary>Houses and dachas: daily rental</summary>
    RealEstateHousesDailyRental,

    /// <summary>Land</summary>
    RealEstateLand,

    /// <summary>Land: rental</summary>
    RealEstateLandRental,

    /// <summary>Land: sale</summary>
    RealEstateLandSale,

    /// <summary>Commercial premises</summary>
    RealEstateCommercial,

    /// <summary>Commercial premises: rental</summary>
    RealEstateCommercialRental,

    /// <summary>Commercial premises: sale</summary>
    RealEstateCommercialSale,

    /// <summary>Garages and parking</summary>
    RealEstateGaragesParking,

    /// <summary>Garages and parking: rental</summary>
    RealEstateGaragesParkingRental,

    /// <summary>Garages and parking: sale</summary>
    RealEstateGaragesParkingSale,

    /// <summary>Hostels, hotels and resorts</summary>
    RealEstateAccommodation,

    /// <summary>Cars</summary>
    TransportCars,

    /// <summary>Motorcycles and scooters</summary>
    TransportMotorcycles,

    /// <summary>Trucks, buses and trailers</summary>
    TransportCommercialVehicles,

    /// <summary>Special and farm machinery</summary>
    TransportSpecialMachinery,

    /// <summary>Boats and other vehicles</summary>
    TransportOtherVehicles,

    /// <summary>Parts, tyres and accessories</summary>
    TransportPartsAccessories,

    /// <summary>Phones</summary>
    ElectronicsPhones,

    /// <summary>Computers</summary>
    ElectronicsComputers,

    /// <summary>Cameras and optics</summary>
    ElectronicsPhotoVideo,

    /// <summary>TV, video and audio</summary>
    ElectronicsTvAudio,

    /// <summary>Smart devices</summary>
    ElectronicsSmartDevices,

    /// <summary>Games and consoles</summary>
    ElectronicsGamesConsoles,

    /// <summary>Home appliances</summary>
    ElectronicsHomeAppliances,

    /// <summary>Other electronics</summary>
    ElectronicsOther,

    /// <summary>Furniture</summary>
    HomeGardenFurniture,

    /// <summary>Interior and decor</summary>
    HomeGardenInterior,

    /// <summary>Building and repair supplies</summary>
    HomeGardenBuildingRepair,

    /// <summary>Tools</summary>
    HomeGardenTools,

    /// <summary>Garden, plants and pools</summary>
    HomeGardenGardenPlants,

    /// <summary>Household goods</summary>
    HomeGardenHousehold,

    /// <summary>Food and drinks</summary>
    HomeGardenFoodDrinks,

    /// <summary>Clothing and footwear</summary>
    FashionClothingFootwear,

    /// <summary>Accessories, jewellery and watches</summary>
    FashionAccessoriesWatches,

    /// <summary>Wedding</summary>
    FashionWedding,

    /// <summary>Beauty and health goods</summary>
    FashionBeautyHealth,

    /// <summary>Gifts</summary>
    FashionGifts,

    /// <summary>Kids' clothing and shoes</summary>
    KidsClothingFootwear,

    /// <summary>Toys</summary>
    KidsToys,

    /// <summary>Strollers, car seats, furniture and feeding</summary>
    KidsBabyGear,

    /// <summary>School supplies</summary>
    KidsSchoolSupplies,

    /// <summary>Pets</summary>
    AnimalsPets,

    /// <summary>Farm animals</summary>
    AnimalsFarmAnimals,

    /// <summary>Pet supplies</summary>
    AnimalsPetSupplies,

    /// <summary>Lost and found</summary>
    AnimalsLostAndFound,

    /// <summary>Sport and leisure</summary>
    HobbiesSportSportLeisure,

    /// <summary>Musical instruments</summary>
    HobbiesSportMusicalInstruments,

    /// <summary>Antiques and collections</summary>
    HobbiesSportCollectibles,

    /// <summary>Books and media</summary>
    HobbiesSportBooksMedia,

    /// <summary>Tickets</summary>
    HobbiesSportTickets,

    /// <summary>Other hobby goods</summary>
    HobbiesSportOther,

    /// <summary>Car and motorbike services</summary>
    ServicesAuto,

    /// <summary>Beauty and health services</summary>
    ServicesBeautyHealth,

    /// <summary>Home, repair and cleaning services</summary>
    ServicesHome,

    /// <summary>Nannies, caregivers and pet care</summary>
    ServicesCare,

    /// <summary>Transport, moving and vehicle hire</summary>
    ServicesTransport,

    /// <summary>Goods hire</summary>
    ServicesRental,

    /// <summary>Business, finance, legal and translation</summary>
    ServicesBusiness,

    /// <summary>Courses, tutoring and sport classes</summary>
    ServicesEducation,

    /// <summary>Event organisation, photo and video</summary>
    ServicesEventsPhoto,

    /// <summary>Tourism and visas</summary>
    ServicesTourism,

    /// <summary>Other services</summary>
    ServicesOther,

    /// <summary>Equipment</summary>
    BusinessEquipment,

    /// <summary>Businesses for sale</summary>
    BusinessBusinessForSale,

    /// <summary>Raw materials</summary>
    BusinessRawMaterials,

    /// <summary>Vacancies</summary>
    JobsVacancies,

    /// <summary>Giveaways</summary>
    OtherGiveaways,

    /// <summary>Barter</summary>
    OtherBarter,
}
