using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Refers to an internal category of OLX.uz, which products query by.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OlxInternalCategoryType>))]
public enum OlxInternalCategoryType
{
    /// <summary>Refers to property offered for rent, sale, exchange or daily rent.</summary>
    [EnumDisplayName("Real estate")]
    RealEstate,

    /// <summary>Refers to vehicles, their parts and accessories.</summary>
    [EnumDisplayName("Transport")]
    Transport,

    /// <summary>Refers to phones, computers, audio and video equipment and appliances.</summary>
    [EnumDisplayName("Electronics")]
    Electronics,

    /// <summary>Refers to furniture, interior, building supplies, tools, garden and household goods.</summary>
    [EnumDisplayName("Home and garden")]
    HomeGarden,

    /// <summary>Refers to clothing, accessories, beauty goods and gifts for adults.</summary>
    [EnumDisplayName("Fashion and beauty")]
    Fashion,

    /// <summary>Refers to goods for children, from clothing and toys to strollers and school supplies.</summary>
    [EnumDisplayName("Kids")]
    Kids,

    /// <summary>Refers to pets, farm animals and goods for them.</summary>
    [EnumDisplayName("Animals")]
    Animals,

    /// <summary>Refers to sport and leisure goods, collectibles, instruments, books and tickets.</summary>
    [EnumDisplayName("Hobbies and sport")]
    HobbiesSport,

    /// <summary>Refers to services offered by people and companies.</summary>
    [EnumDisplayName("Services")]
    Services,

    /// <summary>Refers to equipment, businesses and raw materials for trade and industry.</summary>
    [EnumDisplayName("Business and industry")]
    Business,

    /// <summary>Refers to work offered by employers.</summary>
    [EnumDisplayName("Jobs")]
    Jobs,

    /// <summary>Refers to items given away for free.</summary>
    [EnumDisplayName("Giveaways")]
    [MapsFrom(OlxExternalCategoryType.FreeGiveaway)]
    Giveaways,

    /// <summary>Refers to items offered in exchange for other items.</summary>
    [EnumDisplayName("Barter")]
    [MapsFrom(OlxExternalCategoryType.Exchange)]
    Barter,

    /// <summary>Refers to apartments offered for long-term rent.</summary>
    [EnumDisplayName("Apartments for rent")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateApartmentsLongTermRent)]
    RealEstateApartmentsRental,

    /// <summary>Refers to apartments offered for sale.</summary>
    [EnumDisplayName("Apartments for sale")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateApartmentsSale)]
    RealEstateApartmentsSale,

    /// <summary>Refers to apartments offered in exchange for other property.</summary>
    [EnumDisplayName("Apartment exchange")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateApartmentsExchange)]
    RealEstateApartmentsExchange,

    /// <summary>Refers to apartments offered for rent by the day.</summary>
    [EnumDisplayName("Apartments for daily rent")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateDailyRentApartments)]
    RealEstateApartmentsDailyRental,

    /// <summary>Refers to houses and dachas offered for long-term rent.</summary>
    [EnumDisplayName("Houses and dachas for rent")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateHousesLongTermRent)]
    RealEstateHousesRental,

    /// <summary>Refers to houses and dachas offered for sale.</summary>
    [EnumDisplayName("Houses and dachas for sale")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateHousesSale)]
    RealEstateHousesSale,

    /// <summary>Refers to houses and dachas offered in exchange for other property.</summary>
    [EnumDisplayName("House and dacha exchange")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateHousesExchange)]
    RealEstateHousesExchange,

    /// <summary>Refers to houses and dachas offered for rent by the day.</summary>
    [EnumDisplayName("Houses and dachas for daily rent")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateDailyRentHousesDachas)]
    RealEstateHousesDailyRental,

    /// <summary>Refers to land plots offered for rent.</summary>
    [EnumDisplayName("Land for rent")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateLandRent)]
    RealEstateLandRental,

    /// <summary>Refers to land plots offered for sale.</summary>
    [EnumDisplayName("Land for sale")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateLandSale)]
    RealEstateLandSale,

    /// <summary>Refers to premises for business use offered for rent.</summary>
    [EnumDisplayName("Commercial premises for rent")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateCommercialPremisesRent)]
    RealEstateCommercialRental,

    /// <summary>Refers to premises for business use offered for sale.</summary>
    [EnumDisplayName("Commercial premises for sale")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateCommercialPremisesSale)]
    RealEstateCommercialSale,

    /// <summary>Refers to garages and parking places offered for rent.</summary>
    [EnumDisplayName("Garages and parking for rent")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateGaragesParkingRent)]
    RealEstateGaragesParkingRental,

    /// <summary>Refers to garages and parking places offered for sale.</summary>
    [EnumDisplayName("Garages and parking for sale")]
    [Parent(RealEstate)]
    [MapsFrom(OlxExternalCategoryType.RealEstateGaragesParkingSale)]
    RealEstateGaragesParkingSale,

    /// <summary>Refers to places in hostels, hotels and resorts booked by the day.</summary>
    [EnumDisplayName("Hostels, hotels and resorts")]
    [Parent(RealEstate)]
    [MapsFrom(
        OlxExternalCategoryType.RealEstateDailyRentHostels,
        OlxExternalCategoryType.RealEstateDailyRentHotels,
        OlxExternalCategoryType.RealEstateDailyRentSanatoriumsResorts)]
    RealEstateAccommodation,

    /// <summary>Refers to passenger cars.</summary>
    [EnumDisplayName("Cars")]
    [Parent(Transport)]
    [MapsFrom(OlxExternalCategoryType.TransportCars)]
    TransportCars,

    /// <summary>Refers to motorcycles, scooters and mopeds.</summary>
    [EnumDisplayName("Motorcycles and scooters")]
    [Parent(Transport)]
    [MapsFrom(OlxExternalCategoryType.TransportMoto)]
    TransportMotorcycles,

    /// <summary>Refers to vehicles that carry cargo or passengers for work, with their trailers.</summary>
    [EnumDisplayName("Trucks, buses and trailers")]
    [Parent(Transport)]
    [MapsFrom(
        OlxExternalCategoryType.TransportBuses,
        OlxExternalCategoryType.TransportCargoVehicles,
        OlxExternalCategoryType.TransportTrailers)]
    TransportCommercialVehicles,

    /// <summary>Refers to construction, special-purpose and agricultural machinery.</summary>
    [EnumDisplayName("Special and farm machinery")]
    [Parent(Transport)]
    [MapsFrom(
        OlxExternalCategoryType.TransportSpecialMachinery,
        OlxExternalCategoryType.TransportFarmMachinery)]
    TransportSpecialMachinery,

    /// <summary>Refers to water transport and other vehicles that fit no other transport category.</summary>
    [EnumDisplayName("Boats and other vehicles")]
    [Parent(Transport)]
    [MapsFrom(
        OlxExternalCategoryType.TransportOtherTransport,
        OlxExternalCategoryType.TransportWaterTransport)]
    TransportOtherVehicles,

    /// <summary>Refers to spare parts, tyres, wheels and accessories for vehicles.</summary>
    [EnumDisplayName("Parts, tyres and accessories")]
    [Parent(Transport)]
    [MapsFrom(
        OlxExternalCategoryType.TransportCarPartsAndAccessories,
        OlxExternalCategoryType.TransportTiresRimsWheels,
        OlxExternalCategoryType.TransportMotoPartsAndAccessories,
        OlxExternalCategoryType.TransportSpecialFarmMachineryParts,
        OlxExternalCategoryType.TransportOtherParts)]
    TransportPartsAccessories,

    /// <summary>Refers to mobile phones and phone accessories.</summary>
    [EnumDisplayName("Phones")]
    [Parent(Electronics)]
    [MapsFrom(OlxExternalCategoryType.ElectronicsPhones)]
    ElectronicsPhones,

    /// <summary>Refers to computers, laptops and computer peripherals.</summary>
    [EnumDisplayName("Computers")]
    [Parent(Electronics)]
    [MapsFrom(OlxExternalCategoryType.ElectronicsComputers)]
    ElectronicsComputers,

    /// <summary>Refers to cameras, lenses and other photo and video equipment.</summary>
    [EnumDisplayName("Cameras and optics")]
    [Parent(Electronics)]
    [MapsFrom(OlxExternalCategoryType.ElectronicsPhotoVideo)]
    ElectronicsPhotoVideo,

    /// <summary>Refers to televisions, video players and audio equipment.</summary>
    [EnumDisplayName("TV, video and audio")]
    [Parent(Electronics)]
    [MapsFrom(OlxExternalCategoryType.ElectronicsTvVideo, OlxExternalCategoryType.ElectronicsAudio)]
    ElectronicsTvAudio,

    /// <summary>Refers to smart gadgets such as smart watches and smart-home devices.</summary>
    [EnumDisplayName("Smart devices")]
    [Parent(Electronics)]
    [MapsFrom(OlxExternalCategoryType.ElectronicsSmartDevices)]
    ElectronicsSmartDevices,

    /// <summary>Refers to game consoles and video games.</summary>
    [EnumDisplayName("Games and consoles")]
    [Parent(Electronics)]
    [MapsFrom(OlxExternalCategoryType.ElectronicsGamesAndConsoles)]
    ElectronicsGamesConsoles,

    /// <summary>Refers to small, kitchen and climate appliances and personal-care devices.</summary>
    [EnumDisplayName("Home appliances")]
    [Parent(Electronics)]
    [MapsFrom(
        OlxExternalCategoryType.ElectronicsHomeAppliancesSmall,
        OlxExternalCategoryType.ElectronicsKitchenAppliances,
        OlxExternalCategoryType.ElectronicsClimateAppliances,
        OlxExternalCategoryType.ElectronicsPersonalCare)]
    ElectronicsHomeAppliances,

    /// <summary>Refers to electronics accessories, components and devices that fit no other electronics category.</summary>
    [EnumDisplayName("Other electronics")]
    [Parent(Electronics)]
    [MapsFrom(
        OlxExternalCategoryType.ElectronicsAccessoriesAndComponents,
        OlxExternalCategoryType.ElectronicsOtherElectronics)]
    ElectronicsOther,

    /// <summary>Refers to furniture for the home.</summary>
    [EnumDisplayName("Furniture")]
    [Parent(HomeGarden)]
    [MapsFrom(OlxExternalCategoryType.HomeAndGardenFurniture)]
    HomeGardenFurniture,

    /// <summary>Refers to decorative items and interior details for the home.</summary>
    [EnumDisplayName("Interior and decor")]
    [Parent(HomeGarden)]
    [MapsFrom(OlxExternalCategoryType.HomeAndGardenInteriorItems)]
    HomeGardenInterior,

    /// <summary>Refers to materials and supplies for building and repair.</summary>
    [EnumDisplayName("Building and repair supplies")]
    [Parent(HomeGarden)]
    [MapsFrom(OlxExternalCategoryType.HomeAndGardenBuildingRepairSupplies)]
    HomeGardenBuildingRepair,

    /// <summary>Refers to hand and power tools.</summary>
    [EnumDisplayName("Tools")]
    [Parent(HomeGarden)]
    [MapsFrom(OlxExternalCategoryType.HomeAndGardenTools)]
    HomeGardenTools,

    /// <summary>Refers to garden equipment, garden plants, houseplants and pool equipment.</summary>
    [EnumDisplayName("Garden, plants and pools")]
    [Parent(HomeGarden)]
    [MapsFrom(
        OlxExternalCategoryType.HomeAndGardenGarden,
        OlxExternalCategoryType.HomeAndGardenHouseplants,
        OlxExternalCategoryType.HomeAndGardenGardenTools,
        OlxExternalCategoryType.HomeAndGardenPools)]
    HomeGardenGardenPlants,

    /// <summary>Refers to tableware, kitchenware, household chemicals and stationery.</summary>
    [EnumDisplayName("Household goods")]
    [Parent(HomeGarden)]
    [MapsFrom(
        OlxExternalCategoryType.HomeAndGardenTablewareKitchenware,
        OlxExternalCategoryType.HomeAndGardenHouseholdGoodsChemicals,
        OlxExternalCategoryType.HomeAndGardenStationeryConsumables,
        OlxExternalCategoryType.HomeAndGardenOtherHomeGoods)]
    HomeGardenHousehold,

    /// <summary>Refers to food and drinks offered by sellers.</summary>
    [EnumDisplayName("Food and drinks")]
    [Parent(HomeGarden)]
    [MapsFrom(OlxExternalCategoryType.HomeAndGardenFoodDrinks)]
    HomeGardenFoodDrinks,

    /// <summary>Refers to clothing, shoes and other fashion goods for adults.</summary>
    [EnumDisplayName("Clothing and footwear")]
    [Parent(Fashion)]
    [MapsFrom(
        OlxExternalCategoryType.FashionAndStyleClothingFootwear,
        OlxExternalCategoryType.FashionAndStyleFashionMisc)]
    FashionClothingFootwear,

    /// <summary>Refers to fashion accessories, jewellery and wristwatches.</summary>
    [EnumDisplayName("Accessories, jewellery and watches")]
    [Parent(Fashion)]
    [MapsFrom(
        OlxExternalCategoryType.FashionAndStyleWristwatches,
        OlxExternalCategoryType.FashionAndStyleAccessories)]
    FashionAccessoriesWatches,

    /// <summary>Refers to dresses, suits and accessories for weddings.</summary>
    [EnumDisplayName("Wedding")]
    [Parent(Fashion)]
    [MapsFrom(OlxExternalCategoryType.FashionAndStyleForWeddings)]
    FashionWedding,

    /// <summary>Refers to cosmetics, perfume and personal health goods.</summary>
    [EnumDisplayName("Beauty and health goods")]
    [Parent(Fashion)]
    [MapsFrom(OlxExternalCategoryType.FashionAndStyleBeautyHealth)]
    FashionBeautyHealth,

    /// <summary>Refers to goods offered as gifts.</summary>
    [EnumDisplayName("Gifts")]
    [Parent(Fashion)]
    [MapsFrom(OlxExternalCategoryType.FashionAndStyleGifts)]
    FashionGifts,

    /// <summary>Refers to clothing and shoes for children.</summary>
    [EnumDisplayName("Kids' clothing and shoes")]
    [Parent(Kids)]
    [MapsFrom(OlxExternalCategoryType.KidsWorldKidsClothing, OlxExternalCategoryType.KidsWorldKidsShoes)]
    KidsClothingFootwear,

    /// <summary>Refers to toys and games for children.</summary>
    [EnumDisplayName("Toys")]
    [Parent(Kids)]
    [MapsFrom(OlxExternalCategoryType.KidsWorldToys)]
    KidsToys,

    /// <summary>Refers to strollers, car seats, children's furniture, transport and feeding goods.</summary>
    [EnumDisplayName("Strollers, car seats, furniture and feeding")]
    [Parent(Kids)]
    [MapsFrom(
        OlxExternalCategoryType.KidsWorldStrollers,
        OlxExternalCategoryType.KidsWorldCarSeats,
        OlxExternalCategoryType.KidsWorldKidsFurniture,
        OlxExternalCategoryType.KidsWorldKidsTransport,
        OlxExternalCategoryType.KidsWorldFeeding,
        OlxExternalCategoryType.KidsWorldOtherKidsGoods)]
    KidsBabyGear,

    /// <summary>Refers to supplies for school.</summary>
    [EnumDisplayName("School supplies")]
    [Parent(Kids)]
    [MapsFrom(OlxExternalCategoryType.KidsWorldSchoolSupplies)]
    KidsSchoolSupplies,

    /// <summary>Refers to dogs, cats, birds, fish, rodents and other pets, with breeding offers and giveaways.</summary>
    [EnumDisplayName("Pets")]
    [Parent(Animals)]
    [MapsFrom(
        OlxExternalCategoryType.AnimalsDogs,
        OlxExternalCategoryType.AnimalsCats,
        OlxExternalCategoryType.AnimalsAquaristics,
        OlxExternalCategoryType.AnimalsBirds,
        OlxExternalCategoryType.AnimalsRodents,
        OlxExternalCategoryType.AnimalsBreeding,
        OlxExternalCategoryType.AnimalsOtherAnimals,
        OlxExternalCategoryType.AnimalsFreeAnimals)]
    AnimalsPets,

    /// <summary>Refers to livestock and poultry kept on farms.</summary>
    [EnumDisplayName("Farm animals")]
    [Parent(Animals)]
    [MapsFrom(OlxExternalCategoryType.AnimalsFarmAnimals)]
    AnimalsFarmAnimals,

    /// <summary>Refers to food, accessories and care goods for pets.</summary>
    [EnumDisplayName("Pet supplies")]
    [Parent(Animals)]
    [MapsFrom(OlxExternalCategoryType.AnimalsPetSupplies)]
    AnimalsPetSupplies,

    /// <summary>Refers to notices about lost and found animals.</summary>
    [EnumDisplayName("Lost and found")]
    [Parent(Animals)]
    [MapsFrom(OlxExternalCategoryType.AnimalsLostAndFound)]
    AnimalsLostAndFound,

    /// <summary>Refers to sports equipment and leisure goods.</summary>
    [EnumDisplayName("Sport and leisure")]
    [Parent(HobbiesSport)]
    [MapsFrom(OlxExternalCategoryType.HobbiesLeisureSportSportLeisure)]
    HobbiesSportSportLeisure,

    /// <summary>Refers to musical instruments.</summary>
    [EnumDisplayName("Musical instruments")]
    [Parent(HobbiesSport)]
    [MapsFrom(OlxExternalCategoryType.HobbiesLeisureSportMusicalInstruments)]
    HobbiesSportMusicalInstruments,

    /// <summary>Refers to antiques and collectible items.</summary>
    [EnumDisplayName("Antiques and collections")]
    [Parent(HobbiesSport)]
    [MapsFrom(OlxExternalCategoryType.HobbiesLeisureSportAntiquesCollections)]
    HobbiesSportCollectibles,

    /// <summary>Refers to books, magazines, discs, vinyl records and cassettes.</summary>
    [EnumDisplayName("Books and media")]
    [Parent(HobbiesSport)]
    [MapsFrom(
        OlxExternalCategoryType.HobbiesLeisureSportBooksMagazines,
        OlxExternalCategoryType.HobbiesLeisureSportCdDvdVinylCassettes)]
    HobbiesSportBooksMedia,

    /// <summary>Refers to tickets to events.</summary>
    [EnumDisplayName("Tickets")]
    [Parent(HobbiesSport)]
    [MapsFrom(OlxExternalCategoryType.HobbiesLeisureSportTickets)]
    HobbiesSportTickets,

    /// <summary>Refers to hobby goods that fit no other hobby category.</summary>
    [EnumDisplayName("Other hobby goods")]
    [Parent(HobbiesSport)]
    [MapsFrom(OlxExternalCategoryType.HobbiesLeisureSportOther)]
    HobbiesSportOther,

    /// <summary>Refers to repair and other services for cars and motorbikes.</summary>
    [EnumDisplayName("Car and motorbike services")]
    [Parent(Services)]
    [MapsFrom(OlxExternalCategoryType.BusinessAndServicesAutoMotoServices)]
    ServicesAuto,

    /// <summary>Refers to beauty, health and wellness services.</summary>
    [EnumDisplayName("Beauty and health services")]
    [Parent(Services)]
    [MapsFrom(OlxExternalCategoryType.BusinessAndServicesBeautyHealth)]
    ServicesBeautyHealth,

    /// <summary>Refers to cleaning, household, appliance repair and construction services.</summary>
    [EnumDisplayName("Home, repair and cleaning services")]
    [Parent(Services)]
    [MapsFrom(
        OlxExternalCategoryType.BusinessAndServicesCleaningWasteDisinfection,
        OlxExternalCategoryType.BusinessAndServicesHouseholdServices,
        OlxExternalCategoryType.BusinessAndServicesApplianceRepair,
        OlxExternalCategoryType.BusinessAndServicesConstructionRepairFinishing)]
    ServicesHome,

    /// <summary>Refers to nanny, caregiver and pet care services.</summary>
    [EnumDisplayName("Nannies, caregivers and pet care")]
    [Parent(Services)]
    [MapsFrom(
        OlxExternalCategoryType.BusinessAndServicesNannyCaregiverServices,
        OlxExternalCategoryType.BusinessAndServicesPetServices)]
    ServicesCare,

    /// <summary>Refers to services that carry goods or people and hire out vehicles.</summary>
    [EnumDisplayName("Transport, moving and vehicle hire")]
    [Parent(Services)]
    [MapsFrom(OlxExternalCategoryType.BusinessAndServicesTransportVehicleRental)]
    ServicesTransport,

    /// <summary>Refers to services that hire out goods and equipment.</summary>
    [EnumDisplayName("Goods hire")]
    [Parent(Services)]
    [MapsFrom(OlxExternalCategoryType.BusinessAndServicesGoodsRental)]
    ServicesRental,

    /// <summary>Refers to marketing, accounting, financial, translation and legal services.</summary>
    [EnumDisplayName("Business, finance, legal and translation")]
    [Parent(Services)]
    [MapsFrom(
        OlxExternalCategoryType.BusinessAndServicesBusinessServicesMarketing,
        OlxExternalCategoryType.BusinessAndServicesAccountingFinancialServices,
        OlxExternalCategoryType.BusinessAndServicesTranslationTypingServices,
        OlxExternalCategoryType.BusinessAndServicesLegalServices)]
    ServicesBusiness,

    /// <summary>Refers to teaching services such as courses, tutoring and sport classes.</summary>
    [EnumDisplayName("Courses, tutoring and sport classes")]
    [Parent(Services)]
    [MapsFrom(OlxExternalCategoryType.BusinessAndServicesEducationCoursesTutoringSport)]
    ServicesEducation,

    /// <summary>Refers to event organisation, photography and video services.</summary>
    [EnumDisplayName("Event organisation, photo and video")]
    [Parent(Services)]
    [MapsFrom(OlxExternalCategoryType.BusinessAndServicesEventsPhotoVideo)]
    ServicesEventsPhoto,

    /// <summary>Refers to travel, tourism and visa services.</summary>
    [EnumDisplayName("Tourism and visas")]
    [Parent(Services)]
    [MapsFrom(OlxExternalCategoryType.BusinessAndServicesTourism)]
    ServicesTourism,

    /// <summary>Refers to food delivery, sports complexes and other services that fit no other service category.</summary>
    [EnumDisplayName("Other services")]
    [Parent(Services)]
    [MapsFrom(
        OlxExternalCategoryType.BusinessAndServicesFoodDelivery,
        OlxExternalCategoryType.BusinessAndServicesSportsComplexes,
        OlxExternalCategoryType.BusinessAndServicesOtherServices)]
    ServicesOther,

    /// <summary>Refers to equipment for business and industry offered for sale.</summary>
    [EnumDisplayName("Equipment")]
    [Parent(Business)]
    [MapsFrom(OlxExternalCategoryType.BusinessAndServicesEquipmentForSale)]
    BusinessEquipment,

    /// <summary>Refers to running businesses offered for sale.</summary>
    [EnumDisplayName("Businesses for sale")]
    [Parent(Business)]
    [MapsFrom(OlxExternalCategoryType.BusinessAndServicesBusinessForSale)]
    BusinessCompaniesSale,

    /// <summary>Refers to raw materials offered for trade.</summary>
    [EnumDisplayName("Raw materials")]
    [Parent(Business)]
    [MapsFrom(OlxExternalCategoryType.BusinessAndServicesRawMaterials)]
    BusinessRawMaterials,

    /// <summary>Refers to job vacancies offered by employers.</summary>
    [EnumDisplayName("Vacancies")]
    [Parent(Jobs)]
    [MapsFrom(OlxExternalCategoryType.Jobs)]
    JobsVacancies,
}
