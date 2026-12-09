using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Names one category of OLX.uz's own tree; each member's summary is OLX's Russian label.</summary>
/// <remarks>A member's name is its English path in our words, such as <c>RealEstateApartmentsSale</c>; the route sits in
/// <c>OlxCategories.External.cs</c>. A member is never renamed once published; a sync is a hand edit of the enum and the
/// routes, matched by route. Stored and sent by name.</remarks>
[JsonConverter(typeof(JsonStringEnumConverter<OlxExternalCategoryType>))]
public enum OlxExternalCategoryType
{
    /// <summary>Электроника</summary>
    Electronics,

    /// <summary>Телефоны</summary>
    ElectronicsPhones,

    /// <summary>Аксессуары</summary>
    ElectronicsPhonesAccessories,

    /// <summary>Мобильные телефоны</summary>
    ElectronicsPhonesMobilePhones,

    /// <summary>Сим-карты / тарифы / номера</summary>
    ElectronicsPhonesSimCardsTariffsNumbers,

    /// <summary>Стационарные телефоны</summary>
    ElectronicsPhonesLandlinePhones,

    /// <summary>Рации</summary>
    ElectronicsPhonesWalkieTalkies,

    /// <summary>Прочие телефоны</summary>
    ElectronicsPhonesOtherPhones,

    /// <summary>Компьютеры</summary>
    ElectronicsComputers,

    /// <summary>Настольные</summary>
    ElectronicsComputersDesktops,

    /// <summary>Системный блок</summary>
    ElectronicsComputersDesktopsPcTowers,

    /// <summary>Моноблок</summary>
    ElectronicsComputersDesktopsAllInOnePc,

    /// <summary>Другое</summary>
    ElectronicsComputersDesktopsOther,

    /// <summary>Ноутбуки</summary>
    ElectronicsComputersLaptops,

    /// <summary>Планшетные компьютеры</summary>
    ElectronicsComputersTablets,

    /// <summary>Серверы</summary>
    ElectronicsComputersServers,

    /// <summary>Аксессуары</summary>
    ElectronicsComputersAccessories,

    /// <summary>Комплектующие</summary>
    ElectronicsComputersComponents,

    /// <summary>Периферийные устройства</summary>
    ElectronicsComputersPeripherals,

    /// <summary>Мониторы</summary>
    ElectronicsComputersMonitors,

    /// <summary>Внешние накопители</summary>
    ElectronicsComputersExternalStorage,

    /// <summary>Расходные материалы</summary>
    ElectronicsComputersConsumables,

    /// <summary>Другое</summary>
    ElectronicsComputersOther,

    /// <summary>Фото / видео</summary>
    ElectronicsPhotoVideo,

    /// <summary>Пленочные фотоаппараты</summary>
    ElectronicsPhotoVideoFilmCameras,

    /// <summary>Цифровые фотоаппараты</summary>
    ElectronicsPhotoVideoDigitalCameras,

    /// <summary>Видеокамеры</summary>
    ElectronicsPhotoVideoCamcorders,

    /// <summary>Объективы</summary>
    ElectronicsPhotoVideoLenses,

    /// <summary>Штативы / моноподы</summary>
    ElectronicsPhotoVideoTripodsMonopods,

    /// <summary>Фотовспышки</summary>
    ElectronicsPhotoVideoCameraFlashes,

    /// <summary>Аксессуары для фото / видеокамер</summary>
    ElectronicsPhotoVideoPhotoVideoCameraAccessories,

    /// <summary>Телескопы / бинокли</summary>
    ElectronicsPhotoVideoTelescopesBinoculars,

    /// <summary>Тв / видеотехника</summary>
    ElectronicsTvVideo,

    /// <summary>Медиа проигрыватели</summary>
    ElectronicsTvVideoMediaPlayers,

    /// <summary>Телевизоры</summary>
    ElectronicsTvVideoTvs,

    /// <summary>Аксессуары для ТВ/Видеотехники</summary>
    ElectronicsTvVideoTvVideoAccessories,

    /// <summary>Кронштейны</summary>
    ElectronicsTvVideoTvVideoAccessoriesBrackets,

    /// <summary>Кабели</summary>
    ElectronicsTvVideoTvVideoAccessoriesCables,

    /// <summary>Smart TV боксы</summary>
    ElectronicsTvVideoTvVideoAccessoriesSmartTvBoxes,

    /// <summary>Пульты</summary>
    ElectronicsTvVideoTvVideoAccessoriesRemoteControls,

    /// <summary>Другое</summary>
    ElectronicsTvVideoTvVideoAccessoriesOther,

    /// <summary>Спутниковое тв</summary>
    ElectronicsTvVideoSatelliteTv,

    /// <summary>Проекторы</summary>
    ElectronicsTvVideoProjectors,

    /// <summary>Прочая тв / видеотехника</summary>
    ElectronicsTvVideoOtherTvVideo,

    /// <summary>Аудиотехника</summary>
    ElectronicsAudio,

    /// <summary>Mp3 плееры</summary>
    ElectronicsAudioMp3Players,

    /// <summary>Магнитолы</summary>
    ElectronicsAudioCarStereos,

    /// <summary>Музыкальные центры</summary>
    ElectronicsAudioMusicCenters,

    /// <summary>Акустические системы</summary>
    ElectronicsAudioSpeakerSystems,

    /// <summary>Наушники</summary>
    ElectronicsAudioHeadphones,

    /// <summary>Радиоприемники</summary>
    ElectronicsAudioRadios,

    /// <summary>Портативная акустика</summary>
    ElectronicsAudioPortableSpeakers,

    /// <summary>Усилители / ресиверы</summary>
    ElectronicsAudioAmplifiersReceivers,

    /// <summary>Cd / md / виниловые проигрыватели</summary>
    ElectronicsAudioCdMdVinylPlayers,

    /// <summary>Прочая аудиотехника</summary>
    ElectronicsAudioOtherAudio,

    /// <summary>Умные устройства</summary>
    ElectronicsSmartDevices,

    /// <summary>Смарт часы</summary>
    ElectronicsSmartDevicesSmartwatches,

    /// <summary>Фитнес-браслеты</summary>
    ElectronicsSmartDevicesFitnessBands,

    /// <summary>Умный дом</summary>
    ElectronicsSmartDevicesSmartHome,

    /// <summary>Другое</summary>
    ElectronicsSmartDevicesOther,

    /// <summary>Игры и игровые приставки</summary>
    ElectronicsGamesAndConsoles,

    /// <summary>Игры для приставок</summary>
    ElectronicsGamesAndConsolesConsoleGames,

    /// <summary>Приставки</summary>
    ElectronicsGamesAndConsolesConsoles,

    /// <summary>Игры для PC</summary>
    ElectronicsGamesAndConsolesPcGames,

    /// <summary>Аксессуары</summary>
    ElectronicsGamesAndConsolesAccessories,

    /// <summary>Техника для дома</summary>
    ElectronicsHomeAppliancesSmall,

    /// <summary>Пылесосы</summary>
    ElectronicsHomeAppliancesSmallVacuumCleaners,

    /// <summary>Утюги</summary>
    ElectronicsHomeAppliancesSmallIrons,

    /// <summary>Стиральные машины</summary>
    ElectronicsHomeAppliancesSmallWashingMachines,

    /// <summary>Швейные машины и оверлоки</summary>
    ElectronicsHomeAppliancesSmallSewingMachinesOverlockers,

    /// <summary>Вязальные машины</summary>
    ElectronicsHomeAppliancesSmallKnittingMachines,

    /// <summary>Фильтры для воды</summary>
    ElectronicsHomeAppliancesSmallWaterFilters,

    /// <summary>Кулеры для воды</summary>
    ElectronicsHomeAppliancesSmallWaterFiltersWaterCoolers,

    /// <summary>Фильтры для воды</summary>
    ElectronicsHomeAppliancesSmallWaterFiltersWaterFilters,

    /// <summary>Другое</summary>
    ElectronicsHomeAppliancesSmallWaterFiltersOther,

    /// <summary>Стабилизаторы напряжения</summary>
    ElectronicsHomeAppliancesSmallVoltageStabilizers,

    /// <summary>Прочая техника для дома</summary>
    ElectronicsHomeAppliancesSmallOtherHomeAppliances,

    /// <summary>Техника для кухни</summary>
    ElectronicsKitchenAppliances,

    /// <summary>Микроволновые печи</summary>
    ElectronicsKitchenAppliancesMicrowaves,

    /// <summary>Холодильники</summary>
    ElectronicsKitchenAppliancesFridges,

    /// <summary>Плиты / печи</summary>
    ElectronicsKitchenAppliancesCookersOvens,

    /// <summary>Электрочайники</summary>
    ElectronicsKitchenAppliancesElectricKettles,

    /// <summary>Кофеварки / кофемолки</summary>
    ElectronicsKitchenAppliancesCoffeeMakersGrinders,

    /// <summary>Кухонные комбайны и измельчители</summary>
    ElectronicsKitchenAppliancesFoodProcessorsChoppers,

    /// <summary>Пароварки, мультиварки</summary>
    ElectronicsKitchenAppliancesSteamersMulticookers,

    /// <summary>Хлебопечки</summary>
    ElectronicsKitchenAppliancesBreadMakers,

    /// <summary>Посудомоечные машины</summary>
    ElectronicsKitchenAppliancesDishwashers,

    /// <summary>Вытяжки</summary>
    ElectronicsKitchenAppliancesRangeHoods,

    /// <summary>Тостеры, вафельницы, бутербродницы</summary>
    ElectronicsKitchenAppliancesToastersWaffleSandwichMakers,

    /// <summary>Аэрогрили, электрогрили</summary>
    ElectronicsKitchenAppliancesAirFryersElectricGrills,

    /// <summary>Фритюрницы</summary>
    ElectronicsKitchenAppliancesDeepFryers,

    /// <summary>Прочая техника для кухни</summary>
    ElectronicsKitchenAppliancesOtherKitchenAppliances,

    /// <summary>Климатическое оборудование</summary>
    ElectronicsClimateAppliances,

    /// <summary>Вентиляторы</summary>
    ElectronicsClimateAppliancesFans,

    /// <summary>Кондиционеры</summary>
    ElectronicsClimateAppliancesAirConditioners,

    /// <summary>Обогреватели</summary>
    ElectronicsClimateAppliancesHeaters,

    /// <summary>Очистители воздуха и озонаторы</summary>
    ElectronicsClimateAppliancesAirPurifiersOzonizers,

    /// <summary>Увлажнители воздуха</summary>
    ElectronicsClimateAppliancesHumidifiers,

    /// <summary>Термометры и гигрометры</summary>
    ElectronicsClimateAppliancesThermometersHygrometers,

    /// <summary>Запчасти и аксессуары</summary>
    ElectronicsClimateAppliancesPartsAndAccessories,

    /// <summary>Другое</summary>
    ElectronicsClimateAppliancesOther,

    /// <summary>Индивидуальный уход</summary>
    ElectronicsPersonalCare,

    /// <summary>Бритвы, эпиляторы, машинки для стрижки</summary>
    ElectronicsPersonalCareShaversEpilatorsClippers,

    /// <summary>Фены, укладка волос</summary>
    ElectronicsPersonalCareHairDryersStyling,

    /// <summary>Весы</summary>
    ElectronicsPersonalCareScales,

    /// <summary>Массажёры</summary>
    ElectronicsPersonalCareMassagers,

    /// <summary>Тонометры</summary>
    ElectronicsPersonalCareBloodPressureMonitors,

    /// <summary>Кислородные аппараты, концентраторы</summary>
    ElectronicsPersonalCareOxygenConcentrators,

    /// <summary>Ингаляторы</summary>
    ElectronicsPersonalCareInhalers,

    /// <summary>Прочая техника для индивидуального ухода</summary>
    ElectronicsPersonalCareOtherPersonalCareAppliances,

    /// <summary>Аксессуары и комплектующие</summary>
    ElectronicsAccessoriesAndComponents,

    /// <summary>Прочая электроника</summary>
    ElectronicsOtherElectronics,

    /// <summary>Недвижимость</summary>
    RealEstate,

    /// <summary>Посуточная аренда</summary>
    RealEstateDailyRent,

    /// <summary>Хостелы</summary>
    RealEstateDailyRentHostels,

    /// <summary>Гостиницы / Отели</summary>
    RealEstateDailyRentHotels,

    /// <summary>Квартиры</summary>
    RealEstateDailyRentApartments,

    /// <summary>Дома / Дачи</summary>
    RealEstateDailyRentHousesDachas,

    /// <summary>Санатории / Дома отдыха</summary>
    RealEstateDailyRentSanatoriumsResorts,

    /// <summary>Квартиры</summary>
    RealEstateApartments,

    /// <summary>Аренда долгосрочная</summary>
    RealEstateApartmentsLongTermRent,

    /// <summary>Квартиры</summary>
    RealEstateApartmentsLongTermRentApartments,

    /// <summary>Комнаты</summary>
    RealEstateApartmentsLongTermRentRooms,

    /// <summary>Продажа</summary>
    RealEstateApartmentsSale,

    /// <summary>Обмен</summary>
    RealEstateApartmentsExchange,

    /// <summary>Дома</summary>
    RealEstateHouses,

    /// <summary>Аренда долгосрочная</summary>
    RealEstateHousesLongTermRent,

    /// <summary>Продажа</summary>
    RealEstateHousesSale,

    /// <summary>Обмен</summary>
    RealEstateHousesExchange,

    /// <summary>Земля</summary>
    RealEstateLand,

    /// <summary>Аренда</summary>
    RealEstateLandRent,

    /// <summary>Продажа</summary>
    RealEstateLandSale,

    /// <summary>Гаражи / стоянки</summary>
    RealEstateGaragesParking,

    /// <summary>Аренда</summary>
    RealEstateGaragesParkingRent,

    /// <summary>Продажа</summary>
    RealEstateGaragesParkingSale,

    /// <summary>Коммерческие помещения</summary>
    RealEstateCommercialPremises,

    /// <summary>Аренда</summary>
    RealEstateCommercialPremisesRent,

    /// <summary>Продажа</summary>
    RealEstateCommercialPremisesSale,

    /// <summary>Транспорт</summary>
    Transport,

    /// <summary>Легковые автомобили</summary>
    TransportCars,

    /// <summary>Chevrolet</summary>
    TransportCarsChevrolet,

    /// <summary>Daewoo</summary>
    TransportCarsDaewoo,

    /// <summary>BYD</summary>
    TransportCarsByd,

    /// <summary>Kia</summary>
    TransportCarsKia,

    /// <summary>Hyundai</summary>
    TransportCarsHyundai,

    /// <summary>Mercedes</summary>
    TransportCarsMercedes,

    /// <summary>BMW</summary>
    TransportCarsBmw,

    /// <summary>Aito</summary>
    TransportCarsAito,

    /// <summary>Audi</summary>
    TransportCarsAudi,

    /// <summary>Avatr</summary>
    TransportCarsAvatr,

    /// <summary>Baic</summary>
    TransportCarsBaic,

    /// <summary>Baw</summary>
    TransportCarsBaw,

    /// <summary>Beijing</summary>
    TransportCarsBeijing,

    /// <summary>Bestune</summary>
    TransportCarsBestune,

    /// <summary>Buick</summary>
    TransportCarsBuick,

    /// <summary>Cadillac</summary>
    TransportCarsCadillac,

    /// <summary>Changan</summary>
    TransportCarsChangan,

    /// <summary>Chery</summary>
    TransportCarsChery,

    /// <summary>Citroen</summary>
    TransportCarsCitroen,

    /// <summary>Deepal</summary>
    TransportCarsDeepal,

    /// <summary>Denza</summary>
    TransportCarsDenza,

    /// <summary>Dongfeng</summary>
    TransportCarsDongfeng,

    /// <summary>Enovate</summary>
    TransportCarsEnovate,

    /// <summary>Faw</summary>
    TransportCarsFaw,

    /// <summary>Fiat</summary>
    TransportCarsFiat,

    /// <summary>Foton</summary>
    TransportCarsFoton,

    /// <summary>Ford</summary>
    TransportCarsFord,

    /// <summary>GAC</summary>
    TransportCarsGac,

    /// <summary>Geely</summary>
    TransportCarsGeely,

    /// <summary>Genesis</summary>
    TransportCarsGenesis,

    /// <summary>Great Wall</summary>
    TransportCarsGreatWall,

    /// <summary>Haval</summary>
    TransportCarsHaval,

    /// <summary>Honda</summary>
    TransportCarsHonda,

    /// <summary>Hongqi</summary>
    TransportCarsHongqi,

    /// <summary>Huawei</summary>
    TransportCarsHuawei,

    /// <summary>Infiniti</summary>
    TransportCarsInfiniti,

    /// <summary>Isuzu</summary>
    TransportCarsIsuzu,

    /// <summary>JAC</summary>
    TransportCarsJac,

    /// <summary>Jeep</summary>
    TransportCarsJeep,

    /// <summary>Jetour</summary>
    TransportCarsJetour,

    /// <summary>Kaiyi</summary>
    TransportCarsKaiyi,

    /// <summary>KGM</summary>
    TransportCarsKgm,

    /// <summary>Land Rover</summary>
    TransportCarsLandRover,

    /// <summary>Leapmotor</summary>
    TransportCarsLeapmotor,

    /// <summary>Lexus</summary>
    TransportCarsLexus,

    /// <summary>Li</summary>
    TransportCarsLiAuto,

    /// <summary>Lincoln</summary>
    TransportCarsLincoln,

    /// <summary>Lynk</summary>
    TransportCarsLynkCo,

    /// <summary>Mazda</summary>
    TransportCarsMazda,

    /// <summary>MG</summary>
    TransportCarsMg,

    /// <summary>Mitsubishi</summary>
    TransportCarsMitsubishi,

    /// <summary>Neta</summary>
    TransportCarsNeta,

    /// <summary>Nio</summary>
    TransportCarsNio,

    /// <summary>Nissan</summary>
    TransportCarsNissan,

    /// <summary>Opel</summary>
    TransportCarsOpel,

    /// <summary>ORA</summary>
    TransportCarsOra,

    /// <summary>Rang rover</summary>
    TransportCarsRangeRover,

    /// <summary>Renault</summary>
    TransportCarsRenault,

    /// <summary>Rox Stone</summary>
    TransportCarsRoxStone,

    /// <summary>Peugeot</summary>
    TransportCarsPeugeot,

    /// <summary>Soueast</summary>
    TransportCarsSoueast,

    /// <summary>Suzuki</summary>
    TransportCarsSuzuki,

    /// <summary>SWM</summary>
    TransportCarsSwm,

    /// <summary>Porsche</summary>
    TransportCarsPorsche,

    /// <summary>Skoda</summary>
    TransportCarsSkoda,

    /// <summary>Tesla</summary>
    TransportCarsTesla,

    /// <summary>Volvo</summary>
    TransportCarsVolvo,

    /// <summary>Voyah</summary>
    TransportCarsVoyah,

    /// <summary>Weltmeister</summary>
    TransportCarsWeltmeister,

    /// <summary>Wuling</summary>
    TransportCarsWuling,

    /// <summary>Xiaomi</summary>
    TransportCarsXiaomi,

    /// <summary>Toyota</summary>
    TransportCarsToyota,

    /// <summary>Volkswagen</summary>
    TransportCarsVolkswagen,

    /// <summary>Zeekr</summary>
    TransportCarsZeekr,

    /// <summary>Xpeng</summary>
    TransportCarsXpeng,

    /// <summary>ВАЗ</summary>
    TransportCarsVaz,

    /// <summary>ГАЗ</summary>
    TransportCarsGaz,

    /// <summary>ЗАЗ</summary>
    TransportCarsZaz,

    /// <summary>ИЖ</summary>
    TransportCarsIzh,

    /// <summary>Москвич</summary>
    TransportCarsMoskvich,

    /// <summary>УАЗ</summary>
    TransportCarsUaz,

    /// <summary>Другие</summary>
    TransportCarsOther,

    /// <summary>Автозапчасти и аксессуары</summary>
    TransportCarPartsAndAccessories,

    /// <summary>Автозапчасти</summary>
    TransportCarPartsAndAccessoriesCarParts,

    /// <summary>Аксессуары для авто</summary>
    TransportCarPartsAndAccessoriesCarAccessories,

    /// <summary>Автозвук</summary>
    TransportCarPartsAndAccessoriesCarAudio,

    /// <summary>Транспорт на запчасти</summary>
    TransportCarPartsAndAccessoriesVehiclesForParts,

    /// <summary>GPS-навигаторы / авторегистраторы</summary>
    TransportCarPartsAndAccessoriesGpsNavigatorsDashcams,

    /// <summary>Шины, диски и колёса</summary>
    TransportTiresRimsWheels,

    /// <summary>Автошины</summary>
    TransportTiresRimsWheelsCarTires,

    /// <summary>Мотошины</summary>
    TransportTiresRimsWheelsMotoTires,

    /// <summary>Диски</summary>
    TransportTiresRimsWheelsDiscs,

    /// <summary>Колеса в сборе</summary>
    TransportTiresRimsWheelsWheelsAssembled,

    /// <summary>Колпаки</summary>
    TransportTiresRimsWheelsHubcaps,

    /// <summary>Мото</summary>
    TransportMoto,

    /// <summary>Мопеды / скутеры</summary>
    TransportMotoMopedsScooters,

    /// <summary>Квадроциклы</summary>
    TransportMotoAtvs,

    /// <summary>Мотоциклы</summary>
    TransportMotoMotorcycles,

    /// <summary>Мото - прочее</summary>
    TransportMotoMotoOther,

    /// <summary>Мотозапчасти и аксессуары</summary>
    TransportMotoPartsAndAccessories,

    /// <summary>Мотозапчасти</summary>
    TransportMotoPartsAndAccessoriesMotoParts,

    /// <summary>Мотоэкипировка</summary>
    TransportMotoPartsAndAccessoriesMotoGear,

    /// <summary>Мото аксессуары</summary>
    TransportMotoPartsAndAccessoriesMotoAccessories,

    /// <summary>Другой транспорт</summary>
    TransportOtherTransport,

    /// <summary>Автобусы</summary>
    TransportBuses,

    /// <summary>Грузовые автомобили</summary>
    TransportCargoVehicles,

    /// <summary>Прицепы</summary>
    TransportTrailers,

    /// <summary>Спецтехника</summary>
    TransportSpecialMachinery,

    /// <summary>Грузовики</summary>
    TransportSpecialMachineryTrucks,

    /// <summary>Автокран</summary>
    TransportSpecialMachineryTruckCranes,

    /// <summary>Погрузчик</summary>
    TransportSpecialMachineryLoaders,

    /// <summary>Экскаваторы</summary>
    TransportSpecialMachineryExcavators,

    /// <summary>Бетономешалки</summary>
    TransportSpecialMachineryConcreteMixers,

    /// <summary>Грейдеры</summary>
    TransportSpecialMachineryGraders,

    /// <summary>Тягачи</summary>
    TransportSpecialMachineryTractorUnits,

    /// <summary>Другие</summary>
    TransportSpecialMachineryOther,

    /// <summary>Сельхозтехника</summary>
    TransportFarmMachinery,

    /// <summary>Запчасти для спец / с.х. техники</summary>
    TransportSpecialFarmMachineryParts,

    /// <summary>Водный транспорт</summary>
    TransportWaterTransport,

    /// <summary>Прочие запчасти</summary>
    TransportOtherParts,

    /// <summary>Дом и сад</summary>
    HomeAndGarden,

    /// <summary>Мебель</summary>
    HomeAndGardenFurniture,

    /// <summary>Мебель для гостиной</summary>
    HomeAndGardenFurnitureLivingRoomFurniture,

    /// <summary>Мебель для спальни</summary>
    HomeAndGardenFurnitureBedroomFurniture,

    /// <summary>Мебель для прихожей</summary>
    HomeAndGardenFurnitureHallwayFurniture,

    /// <summary>Кухонная мебель</summary>
    HomeAndGardenFurnitureKitchenFurniture,

    /// <summary>Мебель для ванной комнаты</summary>
    HomeAndGardenFurnitureBathroomFurniture,

    /// <summary>Офисная мебель</summary>
    HomeAndGardenFurnitureOfficeFurniture,

    /// <summary>Мебель на заказ</summary>
    HomeAndGardenFurnitureCustomFurniture,

    /// <summary>Садовая мебель</summary>
    HomeAndGardenFurnitureGardenFurniture,

    /// <summary>Специализированная мебель</summary>
    HomeAndGardenFurnitureSpecializedFurniture,

    /// <summary>Сад / огород</summary>
    HomeAndGardenGarden,

    /// <summary>Газон</summary>
    HomeAndGardenGardenLawn,

    /// <summary>Семена и саженцы</summary>
    HomeAndGardenGardenSeedsSeedlings,

    /// <summary>Микроклимат</summary>
    HomeAndGardenGardenMicroclimate,

    /// <summary>Горшки и кашпо</summary>
    HomeAndGardenGardenPotsPlanters,

    /// <summary>Удобрения</summary>
    HomeAndGardenGardenFertilizers,

    /// <summary>Грунты и субстраты</summary>
    HomeAndGardenGardenSoilsSubstrates,

    /// <summary>Другое</summary>
    HomeAndGardenGardenOther,

    /// <summary>Предметы интерьера</summary>
    HomeAndGardenInteriorItems,

    /// <summary>Светильники</summary>
    HomeAndGardenInteriorItemsLightFixtures,

    /// <summary>Потолочные и настенные</summary>
    HomeAndGardenInteriorItemsLightFixturesCeilingAndWallLamps,

    /// <summary>Светодиодные</summary>
    HomeAndGardenInteriorItemsLightFixturesLed,

    /// <summary>Настольные и напольные</summary>
    HomeAndGardenInteriorItemsLightFixturesTableAndFloorLamps,

    /// <summary>Гирлянды</summary>
    HomeAndGardenInteriorItemsLightFixturesGarlands,

    /// <summary>Уличные</summary>
    HomeAndGardenInteriorItemsLightFixturesOutdoorLights,

    /// <summary>Комплектующие</summary>
    HomeAndGardenInteriorItemsLightFixturesComponents,

    /// <summary>Другое</summary>
    HomeAndGardenInteriorItemsLightFixturesOther,

    /// <summary>Текстиль</summary>
    HomeAndGardenInteriorItemsTextiles,

    /// <summary>Декор окон</summary>
    HomeAndGardenInteriorItemsWindowDecor,

    /// <summary>Шторы</summary>
    HomeAndGardenInteriorItemsWindowDecorCurtains,

    /// <summary>Жалюзи</summary>
    HomeAndGardenInteriorItemsWindowDecorBlinds,

    /// <summary>Карнизы</summary>
    HomeAndGardenInteriorItemsWindowDecorCurtainRods,

    /// <summary>Ковры</summary>
    HomeAndGardenInteriorItemsCarpets,

    /// <summary>Картины, постеры и рамки</summary>
    HomeAndGardenInteriorItemsPaintingsPostersFrames,

    /// <summary>Вазы и искусственные цветы</summary>
    HomeAndGardenInteriorItemsVasesArtificialFlowers,

    /// <summary>Ароматы для дома и свечи</summary>
    HomeAndGardenInteriorItemsHomeFragrancesCandles,

    /// <summary>Предметы для хранения</summary>
    HomeAndGardenInteriorItemsStorageItems,

    /// <summary>Праздничный декор</summary>
    HomeAndGardenInteriorItemsHolidayDecor,

    /// <summary>Иные предметы интерьера</summary>
    HomeAndGardenInteriorItemsOtherInteriorItems,

    /// <summary>Товары для строительства/ремонта</summary>
    HomeAndGardenBuildingRepairSupplies,

    /// <summary>Сантехника</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbing,

    /// <summary>Канализация и водопровод</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingSewageWaterSupply,

    /// <summary>Насосное оборудование</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingPumpingEquipment,

    /// <summary>Раковины и мойки</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingSinks,

    /// <summary>Водонагреватели</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingWaterHeaters,

    /// <summary>Смесители</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingFaucets,

    /// <summary>Унитазы, биде, писсуары</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingToiletsBidetsUrinals,

    /// <summary>Ванны</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingBathtubs,

    /// <summary>Душевое оборудование</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingShowerEquipment,

    /// <summary>Магистральные фильтры для воды</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingWaterMainFilters,

    /// <summary>Полотенцесушители</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingTowelWarmers,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesPlumbingOther,

    /// <summary>Вентиляция</summary>
    HomeAndGardenBuildingRepairSuppliesVentilation,

    /// <summary>Вытяжные вентиляторы</summary>
    HomeAndGardenBuildingRepairSuppliesVentilationExhaustFans,

    /// <summary>Воздуховоды</summary>
    HomeAndGardenBuildingRepairSuppliesVentilationAirDucts,

    /// <summary>Комплектующие для вентиляции</summary>
    HomeAndGardenBuildingRepairSuppliesVentilationVentilationComponents,

    /// <summary>Вентиляционные решетки</summary>
    HomeAndGardenBuildingRepairSuppliesVentilationVentilationGrilles,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesVentilationOther,

    /// <summary>Отопление</summary>
    HomeAndGardenBuildingRepairSuppliesHeating,

    /// <summary>Печи и камины</summary>
    HomeAndGardenBuildingRepairSuppliesHeatingStovesFireplaces,

    /// <summary>Радиаторы отопления</summary>
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingRadiators,

    /// <summary>Котлы отопления</summary>
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingBoilers,

    /// <summary>Автоматика для систем отопления</summary>
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingAutomation,

    /// <summary>Теплый пол</summary>
    HomeAndGardenBuildingRepairSuppliesHeatingUnderfloorHeating,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesHeatingOther,

    /// <summary>Электрика</summary>
    HomeAndGardenBuildingRepairSuppliesElectrical,

    /// <summary>Кабели и комплектующие</summary>
    HomeAndGardenBuildingRepairSuppliesElectricalCablesAndComponents,

    /// <summary>Защита электросети</summary>
    HomeAndGardenBuildingRepairSuppliesElectricalSurgeProtection,

    /// <summary>Коммутация и управление</summary>
    HomeAndGardenBuildingRepairSuppliesElectricalSwitchingAndControl,

    /// <summary>Розетки и выключатели</summary>
    HomeAndGardenBuildingRepairSuppliesElectricalSocketsSwitches,

    /// <summary>Щиты распределительные</summary>
    HomeAndGardenBuildingRepairSuppliesElectricalDistributionBoards,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesElectricalOther,

    /// <summary>Пиломатериалы</summary>
    HomeAndGardenBuildingRepairSuppliesLumber,

    /// <summary>Древесные плиты</summary>
    HomeAndGardenBuildingRepairSuppliesLumberWoodPanels,

    /// <summary>Доски</summary>
    HomeAndGardenBuildingRepairSuppliesLumberBoards,

    /// <summary>Вагонка</summary>
    HomeAndGardenBuildingRepairSuppliesLumberWoodPaneling,

    /// <summary>Брус, рейки</summary>
    HomeAndGardenBuildingRepairSuppliesLumberBeamsBattens,

    /// <summary>Бревна</summary>
    HomeAndGardenBuildingRepairSuppliesLumberLogs,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesLumberOther,

    /// <summary>Отделочные и облицовочные материалы</summary>
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterials,

    /// <summary>Напольные покрытия</summary>
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsFlooring,

    /// <summary>Фасадные материалы</summary>
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsFacadeMaterials,

    /// <summary>Декоративные элементы</summary>
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsDecorativeElements,

    /// <summary>Гипсокартон</summary>
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsDrywall,

    /// <summary>Плитка</summary>
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsTiles,

    /// <summary>Обои</summary>
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsWallpaper,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsOther,

    /// <summary>Окна / двери / стеклo / зеркала</summary>
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrors,

    /// <summary>Окна и комплектующие</summary>
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsWindowsAndFittings,

    /// <summary>Двери и комплектующие</summary>
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsDoorsAndFittings,

    /// <summary>Стекла</summary>
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsGlass,

    /// <summary>Зеркала</summary>
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsMirrors,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsOther,

    /// <summary>Лакокрасочные материалы</summary>
    HomeAndGardenBuildingRepairSuppliesPaintsCoatings,

    /// <summary>Растворители, очистители</summary>
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsSolventsCleaners,

    /// <summary>Краски</summary>
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsPaints,

    /// <summary>Масла, лаки, пропитки</summary>
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsOilsVarnishesImpregnations,

    /// <summary>Эмали</summary>
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsEnamels,

    /// <summary>Грунтовки</summary>
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsPrimers,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsOther,

    /// <summary>Металлопрокат / арматура</summary>
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebar,

    /// <summary>Арматура</summary>
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarRebar,

    /// <summary>Металлопрокат</summary>
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarRolledMetal,

    /// <summary>Трубы металлические</summary>
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarMetalPipes,

    /// <summary>Проволока и сетка</summary>
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarWireAndMesh,

    /// <summary>Фермы, каркасы, заготовки</summary>
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarTrussesFramesBlanks,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarOther,

    /// <summary>Элементы крепежа</summary>
    HomeAndGardenBuildingRepairSuppliesFasteners,

    /// <summary>Болты</summary>
    HomeAndGardenBuildingRepairSuppliesFastenersBolts,

    /// <summary>Замки</summary>
    HomeAndGardenBuildingRepairSuppliesFastenersLocks,

    /// <summary>Фиксаторы для арматуры</summary>
    HomeAndGardenBuildingRepairSuppliesFastenersRebarFixings,

    /// <summary>Зажимы</summary>
    HomeAndGardenBuildingRepairSuppliesFastenersClamps,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesFastenersOther,

    /// <summary>Кирпич / бетон / пеноблоки</summary>
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocks,

    /// <summary>Кирпич</summary>
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksBricks,

    /// <summary>Цемент и сухие смеси</summary>
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksCementDryMixes,

    /// <summary>Бетон и бетонные изделия</summary>
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksConcreteProducts,

    /// <summary>Пеноблоки и газоблоки</summary>
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksFoamGasBlocks,

    /// <summary>Шлакоблоки</summary>
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksCinderBlocks,

    /// <summary>Другое</summary>
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksOther,

    /// <summary>Сетки и армирующие материалы</summary>
    HomeAndGardenBuildingRepairSuppliesMeshesReinforcement,

    /// <summary>Пластики / поликарбонат / листовые материалы</summary>
    HomeAndGardenBuildingRepairSuppliesPlasticsPolycarbonateSheets,

    /// <summary>Прочие стройматериалы</summary>
    HomeAndGardenBuildingRepairSuppliesOtherBuildingMaterials,

    /// <summary>Инструменты</summary>
    HomeAndGardenTools,

    /// <summary>Ручной инструмент</summary>
    HomeAndGardenToolsHandTools,

    /// <summary>Домкраты</summary>
    HomeAndGardenToolsHandToolsJacks,

    /// <summary>Малярные инструменты</summary>
    HomeAndGardenToolsHandToolsPaintingTools,

    /// <summary>Наборы инструментов</summary>
    HomeAndGardenToolsHandToolsToolSets,

    /// <summary>Столярно-слесарные инструменты</summary>
    HomeAndGardenToolsHandToolsCarpentryMetalworkTools,

    /// <summary>Ударно-рычажные инструменты</summary>
    HomeAndGardenToolsHandToolsStrikingLeverTools,

    /// <summary>Режущие инструменты</summary>
    HomeAndGardenToolsHandToolsCuttingTools,

    /// <summary>Шарнирно-губцевый инструмент</summary>
    HomeAndGardenToolsHandToolsPliersTools,

    /// <summary>Электромонтажные инструменты</summary>
    HomeAndGardenToolsHandToolsElectricalTools,

    /// <summary>Другое</summary>
    HomeAndGardenToolsHandToolsOther,

    /// <summary>Бензоинструмент</summary>
    HomeAndGardenToolsPetrolTools,

    /// <summary>Электроинструмент</summary>
    HomeAndGardenToolsPowerTools,

    /// <summary>Гайковёрты</summary>
    HomeAndGardenToolsPowerToolsImpactWrenches,

    /// <summary>Дрели и шуруповёрты</summary>
    HomeAndGardenToolsPowerToolsDrillsScrewdrivers,

    /// <summary>Болгарки (УШМ)</summary>
    HomeAndGardenToolsPowerToolsAngleGrinders,

    /// <summary>Перфораторы</summary>
    HomeAndGardenToolsPowerToolsRotaryHammers,

    /// <summary>Пилы</summary>
    HomeAndGardenToolsPowerToolsSaws,

    /// <summary>Отбойные молотки</summary>
    HomeAndGardenToolsPowerToolsJackhammers,

    /// <summary>Плиткорезы</summary>
    HomeAndGardenToolsPowerToolsTileCutters,

    /// <summary>Строительные пылесосы</summary>
    HomeAndGardenToolsPowerToolsConstructionVacuums,

    /// <summary>Строительные миксеры</summary>
    HomeAndGardenToolsPowerToolsConstructionMixers,

    /// <summary>Строительные фены</summary>
    HomeAndGardenToolsPowerToolsHeatGuns,

    /// <summary>Фрезеры</summary>
    HomeAndGardenToolsPowerToolsRoutersMilling,

    /// <summary>Запчасти и комплектующие</summary>
    HomeAndGardenToolsPowerToolsPartsAndComponents,

    /// <summary>Другое</summary>
    HomeAndGardenToolsPowerToolsOther,

    /// <summary>Пневмоинструмент</summary>
    HomeAndGardenToolsPneumaticTools,

    /// <summary>Измерительные инструменты</summary>
    HomeAndGardenToolsMeasuringTools,

    /// <summary>Сварочное оборудование</summary>
    HomeAndGardenToolsWeldingEquipment,

    /// <summary>Прочий инструмент</summary>
    HomeAndGardenToolsOtherTools,

    /// <summary>Комнатные растения</summary>
    HomeAndGardenHouseplants,

    /// <summary>Пальмы и фикусы</summary>
    HomeAndGardenHouseplantsPalmsFicuses,

    /// <summary>Кактусы и суккуленты</summary>
    HomeAndGardenHouseplantsCactiSucculents,

    /// <summary>Монстеры</summary>
    HomeAndGardenHouseplantsMonsteras,

    /// <summary>Орхидеи</summary>
    HomeAndGardenHouseplantsOrchids,

    /// <summary>Денежное дерево</summary>
    HomeAndGardenHouseplantsMoneyTree,

    /// <summary>Другое</summary>
    HomeAndGardenHouseplantsOther,

    /// <summary>Посуда / кухонная утварь</summary>
    HomeAndGardenTablewareKitchenware,

    /// <summary>Кухонная посуда</summary>
    HomeAndGardenTablewareKitchenwareCookware,

    /// <summary>Столовая посуда</summary>
    HomeAndGardenTablewareKitchenwareTableware,

    /// <summary>Кухонные аксессуары</summary>
    HomeAndGardenTablewareKitchenwareKitchenAccessories,

    /// <summary>Одноразовая посуда</summary>
    HomeAndGardenTablewareKitchenwareDisposableTableware,

    /// <summary>Другое</summary>
    HomeAndGardenTablewareKitchenwareOther,

    /// <summary>Садовый инвентарь</summary>
    HomeAndGardenGardenTools,

    /// <summary>Садовые зонты и тенты от солнца</summary>
    HomeAndGardenGardenToolsGardenUmbrellasAwnings,

    /// <summary>Стремянки и лестницы</summary>
    HomeAndGardenGardenToolsStepladdersLadders,

    /// <summary>Газонокосилки</summary>
    HomeAndGardenGardenToolsLawnMowers,

    /// <summary>Шланги для полива</summary>
    HomeAndGardenGardenToolsGardenHoses,

    /// <summary>Насосы</summary>
    HomeAndGardenGardenToolsPumps,

    /// <summary>Опрыскиватели</summary>
    HomeAndGardenGardenToolsSprayers,

    /// <summary>Мангалы и грили</summary>
    HomeAndGardenGardenToolsGrillsBarbecues,

    /// <summary>Другое</summary>
    HomeAndGardenGardenToolsOther,

    /// <summary>Хозяйственный инвентарь / бытовая химия</summary>
    HomeAndGardenHouseholdGoodsChemicals,

    /// <summary>Для уборки</summary>
    HomeAndGardenHouseholdGoodsChemicalsCleaningSupplies,

    /// <summary>Для стирки и сушки</summary>
    HomeAndGardenHouseholdGoodsChemicalsLaundryDrying,

    /// <summary>Для бассейнов</summary>
    HomeAndGardenHouseholdGoodsChemicalsForPools,

    /// <summary>Контейнеры и ёмкости</summary>
    HomeAndGardenHouseholdGoodsChemicalsContainersTanks,

    /// <summary>Освежители и дезинфекция</summary>
    HomeAndGardenHouseholdGoodsChemicalsAirFreshenersDisinfection,

    /// <summary>Другое</summary>
    HomeAndGardenHouseholdGoodsChemicalsOther,

    /// <summary>Канцтовары / расходные материалы</summary>
    HomeAndGardenStationeryConsumables,

    /// <summary>Письменные принадлежности</summary>
    HomeAndGardenStationeryConsumablesWritingSupplies,

    /// <summary>Бумажная продукция</summary>
    HomeAndGardenStationeryConsumablesPaperProducts,

    /// <summary>Офисные принадлежности</summary>
    HomeAndGardenStationeryConsumablesOfficeSupplies,

    /// <summary>Расходные материалы</summary>
    HomeAndGardenStationeryConsumablesConsumables,

    /// <summary>Творчество и хобби</summary>
    HomeAndGardenStationeryConsumablesArtsAndHobbies,

    /// <summary>Другое</summary>
    HomeAndGardenStationeryConsumablesOther,

    /// <summary>Продукты питания / Напитки</summary>
    HomeAndGardenFoodDrinks,

    /// <summary>Чай, кофе, какао</summary>
    HomeAndGardenFoodDrinksTeaCoffeeCocoa,

    /// <summary>Напитки</summary>
    HomeAndGardenFoodDrinksDrinks,

    /// <summary>Кондитерские изделия</summary>
    HomeAndGardenFoodDrinksConfectionery,

    /// <summary>Мёд</summary>
    HomeAndGardenFoodDrinksHoney,

    /// <summary>Бакалея</summary>
    HomeAndGardenFoodDrinksGroceries,

    /// <summary>Овощи и зелень</summary>
    HomeAndGardenFoodDrinksVegetablesGreens,

    /// <summary>Молочные продукты, сыры, яйца</summary>
    HomeAndGardenFoodDrinksDairyCheeseEggs,

    /// <summary>Фрукты и ягоды</summary>
    HomeAndGardenFoodDrinksFruitsBerries,

    /// <summary>Другое</summary>
    HomeAndGardenFoodDrinksOther,

    /// <summary>Бассейны</summary>
    HomeAndGardenPools,

    /// <summary>Прочие товары для дома</summary>
    HomeAndGardenOtherHomeGoods,

    /// <summary>Бизнес и услуги</summary>
    BusinessAndServices,

    /// <summary>Авто / мото услуги</summary>
    BusinessAndServicesAutoMotoServices,

    /// <summary>Ремонт авто</summary>
    BusinessAndServicesAutoMotoServicesCarRepair,

    /// <summary>Услуги автоэлектрика</summary>
    BusinessAndServicesAutoMotoServicesAutoElectricianServices,

    /// <summary>Кузовной ремонт / малярные работы</summary>
    BusinessAndServicesAutoMotoServicesBodyworkPainting,

    /// <summary>Автомойки / химчистки / детейлинг</summary>
    BusinessAndServicesAutoMotoServicesCarWashDetailing,

    /// <summary>Ремонт мото / вело / электротранспорта</summary>
    BusinessAndServicesAutoMotoServicesMotoBikeEvRepair,

    /// <summary>Другие авто / мото услуги</summary>
    BusinessAndServicesAutoMotoServicesOtherAutoMotoServices,

    /// <summary>Красота / здоровье</summary>
    BusinessAndServicesBeautyHealth,

    /// <summary>Ногтевой сервис</summary>
    BusinessAndServicesBeautyHealthNailServices,

    /// <summary>Уход за бровями и ресницами</summary>
    BusinessAndServicesBeautyHealthBrowLashCare,

    /// <summary>Эпиляция / депиляция</summary>
    BusinessAndServicesBeautyHealthHairRemoval,

    /// <summary>Парикмахерские услуги</summary>
    BusinessAndServicesBeautyHealthHairdressingServices,

    /// <summary>Сауны / бани / SPA</summary>
    BusinessAndServicesBeautyHealthSaunasBathsSpa,

    /// <summary>Услуги психолога</summary>
    BusinessAndServicesBeautyHealthPsychologistServices,

    /// <summary>Медицинские услуги / косметология</summary>
    BusinessAndServicesBeautyHealthMedicalCosmetologyServices,

    /// <summary>Тату / пирсинг</summary>
    BusinessAndServicesBeautyHealthTattooPiercing,

    /// <summary>Услуги стилиста / визажиста</summary>
    BusinessAndServicesBeautyHealthStylistMakeupServices,

    /// <summary>Другие бьюти-услуги</summary>
    BusinessAndServicesBeautyHealthOtherBeautyServices,

    /// <summary>Уборка / вывоз мусора / дезинфекция</summary>
    BusinessAndServicesCleaningWasteDisinfection,

    /// <summary>Уборка / клининг</summary>
    BusinessAndServicesCleaningWasteDisinfectionCleaning,

    /// <summary>Химчистка / стирка</summary>
    BusinessAndServicesCleaningWasteDisinfectionDryCleaningLaundry,

    /// <summary>Вывоз мусора / услуги ассенизатора</summary>
    BusinessAndServicesCleaningWasteDisinfectionWasteRemovalSewageServices,

    /// <summary>Дезинфекция / дезинсекция</summary>
    BusinessAndServicesCleaningWasteDisinfectionDisinfectionPestControl,

    /// <summary>Другое</summary>
    BusinessAndServicesCleaningWasteDisinfectionOther,

    /// <summary>Бытовые услуги</summary>
    BusinessAndServicesHouseholdServices,

    /// <summary>Реставрация / разборка / сборка мебели</summary>
    BusinessAndServicesHouseholdServicesFurnitureRestorationAssembly,

    /// <summary>Изготовление ключей / вскрытие замков</summary>
    BusinessAndServicesHouseholdServicesKeyCuttingLockOpening,

    /// <summary>Пошив / ремонт одежды / обуви</summary>
    BusinessAndServicesHouseholdServicesTailoringClothingShoeRepair,

    /// <summary>Ремонт часов</summary>
    BusinessAndServicesHouseholdServicesWatchRepair,

    /// <summary>Мастер на час</summary>
    BusinessAndServicesHouseholdServicesHandyman,

    /// <summary>Другие бытовые услуги</summary>
    BusinessAndServicesHouseholdServicesOtherHouseholdServices,

    /// <summary>Услуги нянь / сиделок</summary>
    BusinessAndServicesNannyCaregiverServices,

    /// <summary>Продажа оборудования</summary>
    BusinessAndServicesEquipmentForSale,

    /// <summary>Медицинское оборудование</summary>
    BusinessAndServicesEquipmentForSaleMedicalEquipment,

    /// <summary>Ультразвуковое оборудование</summary>
    BusinessAndServicesEquipmentForSaleMedicalEquipmentUltrasoundEquipment,

    /// <summary>Электрофорез</summary>
    BusinessAndServicesEquipmentForSaleMedicalEquipmentElectrophoresis,

    /// <summary>Медицинские кровати</summary>
    BusinessAndServicesEquipmentForSaleMedicalEquipmentMedicalBeds,

    /// <summary>Другое медицинское оборудование</summary>
    BusinessAndServicesEquipmentForSaleMedicalEquipmentOtherMedicalEquipment,

    /// <summary>Станки</summary>
    BusinessAndServicesEquipmentForSaleMachineTools,

    /// <summary>Генераторы и трансформаторы</summary>
    BusinessAndServicesEquipmentForSaleGeneratorsTransformers,

    /// <summary>Компрессоры</summary>
    BusinessAndServicesEquipmentForSaleCompressors,

    /// <summary>Стеллажи и витрины</summary>
    BusinessAndServicesEquipmentForSaleShelvingDisplays,

    /// <summary>Пищевое оборудование</summary>
    BusinessAndServicesEquipmentForSaleFoodEquipment,

    /// <summary>Дробилки, измельчители</summary>
    BusinessAndServicesEquipmentForSaleShreddersChippers,

    /// <summary>Другое оборудование</summary>
    BusinessAndServicesEquipmentForSaleOtherEquipment,

    /// <summary>Продажа бизнеса</summary>
    BusinessAndServicesBusinessForSale,

    /// <summary>Сырьё / материалы</summary>
    BusinessAndServicesRawMaterials,

    /// <summary>Обслуживание / ремонт техники</summary>
    BusinessAndServicesApplianceRepair,

    /// <summary>Ремонт и установка спутникового ТВ</summary>
    BusinessAndServicesApplianceRepairSatelliteTvRepairInstall,

    /// <summary>Бытовая техника</summary>
    BusinessAndServicesApplianceRepairHomeAppliances,

    /// <summary>Мобильные телефоны / планшеты</summary>
    BusinessAndServicesApplianceRepairMobilePhonesTablets,

    /// <summary>Ноутбуки / компьютерная техника</summary>
    BusinessAndServicesApplianceRepairLaptopsComputers,

    /// <summary>Фото / видео / аудио техника</summary>
    BusinessAndServicesApplianceRepairPhotoVideoAudioEquipment,

    /// <summary>Климатическая техника</summary>
    BusinessAndServicesApplianceRepairClimateEquipment,

    /// <summary>Ремонт другой техники</summary>
    BusinessAndServicesApplianceRepairOtherEquipmentRepair,

    /// <summary>Игровые приставки</summary>
    BusinessAndServicesApplianceRepairGameConsoles,

    /// <summary>Перевозки / аренда транспорта</summary>
    BusinessAndServicesTransportVehicleRental,

    /// <summary>Прокат авто</summary>
    BusinessAndServicesTransportVehicleRentalCarRental,

    /// <summary>Прокат спецтехники</summary>
    BusinessAndServicesTransportVehicleRentalSpecialMachineryRental,

    /// <summary>Грузоперевозки</summary>
    BusinessAndServicesTransportVehicleRentalFreightTransport,

    /// <summary>Пассажирские перевозки</summary>
    BusinessAndServicesTransportVehicleRentalPassengerTransport,

    /// <summary>Услуги эвакуатора</summary>
    BusinessAndServicesTransportVehicleRentalTowTruckServices,

    /// <summary>Услуги грузчиков</summary>
    BusinessAndServicesTransportVehicleRentalMoversServices,

    /// <summary>Такси / трансфер</summary>
    BusinessAndServicesTransportVehicleRentalTaxiTransfer,

    /// <summary>Трезвый водитель / перегон</summary>
    BusinessAndServicesTransportVehicleRentalSoberDriverCarDelivery,

    /// <summary>Другие транспортные услуги</summary>
    BusinessAndServicesTransportVehicleRentalOtherTransportServices,

    /// <summary>Прокат товаров</summary>
    BusinessAndServicesGoodsRental,

    /// <summary>Прокат инструментов и оборудования</summary>
    BusinessAndServicesGoodsRentalToolEquipmentRental,

    /// <summary>Прокат одежды</summary>
    BusinessAndServicesGoodsRentalClothingRental,

    /// <summary>Прокат электроники</summary>
    BusinessAndServicesGoodsRentalElectronicsRental,

    /// <summary>Прокат товаров для мероприятий</summary>
    BusinessAndServicesGoodsRentalEventGoodsRental,

    /// <summary>Прокат прочих товаров</summary>
    BusinessAndServicesGoodsRentalOtherGoodsRental,

    /// <summary>Строительство / ремонт / отделка</summary>
    BusinessAndServicesConstructionRepairFinishing,

    /// <summary>Cтроительные услуги</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServices,

    /// <summary>Строительство под ключ</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServicesTurnkeyConstruction,

    /// <summary>Стяжка пола</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServicesFloorScreed,

    /// <summary>Сварочные работы</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServicesWeldingWorks,

    /// <summary>Земляные работы</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServicesEarthworks,

    /// <summary>Кровельные работы</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServicesRoofing,

    /// <summary>Алмазное бурение / резка</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServicesDiamondDrillingCutting,

    /// <summary>Фундаментные работы</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServicesFoundationWorks,

    /// <summary>Асфальтирование</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServicesAsphalting,

    /// <summary>Кладочные работы</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServicesMasonry,

    /// <summary>Другие строительные услуги</summary>
    BusinessAndServicesConstructionRepairFinishingConstructionServicesOtherConstructionServices,

    /// <summary>Архитектура / дизайн</summary>
    BusinessAndServicesConstructionRepairFinishingArchitectureDesign,

    /// <summary>Отделка / ремонт</summary>
    BusinessAndServicesConstructionRepairFinishingFinishingRenovation,

    /// <summary>Изготовление / монтаж окон, дверей, балконов</summary>
    BusinessAndServicesConstructionRepairFinishingWindowsDoorsBalconiesInstall,

    /// <summary>Сантехника / коммуникации / отопление</summary>
    BusinessAndServicesConstructionRepairFinishingPlumbingUtilitiesHeating,

    /// <summary>Вентиляция / кондиционирование</summary>
    BusinessAndServicesConstructionRepairFinishingVentilationAirConditioning,

    /// <summary>Электрика / электромонтаж</summary>
    BusinessAndServicesConstructionRepairFinishingElectricalInstallation,

    /// <summary>Готовые конструкции</summary>
    BusinessAndServicesConstructionRepairFinishingReadyStructures,

    /// <summary>Другие услуги строительства и ремонта</summary>
    BusinessAndServicesConstructionRepairFinishingOtherConstructionRepairServices,

    /// <summary>Деловые услуги / маркетинг</summary>
    BusinessAndServicesBusinessServicesMarketing,

    /// <summary>Создание сайтов / автоматизация</summary>
    BusinessAndServicesBusinessServicesMarketingWebsitesAutomation,

    /// <summary>Полиграфия / дизайн / печать</summary>
    BusinessAndServicesBusinessServicesMarketingPrintingDesign,

    /// <summary>Наружная реклама / вывески</summary>
    BusinessAndServicesBusinessServicesMarketingOutdoorAdvertisingSigns,

    /// <summary>Маркетинговые услуги</summary>
    BusinessAndServicesBusinessServicesMarketingMarketingServices,

    /// <summary>Другие деловые услуги</summary>
    BusinessAndServicesBusinessServicesMarketingOtherBusinessServices,

    /// <summary>Образование / курсы / репетиторство / спорт</summary>
    BusinessAndServicesEducationCoursesTutoringSport,

    /// <summary>Языковые курсы</summary>
    BusinessAndServicesEducationCoursesTutoringSportLanguageCourses,

    /// <summary>Репетиторы</summary>
    BusinessAndServicesEducationCoursesTutoringSportTutors,

    /// <summary>IT курсы</summary>
    BusinessAndServicesEducationCoursesTutoringSportItCourses,

    /// <summary>Уроки музыки</summary>
    BusinessAndServicesEducationCoursesTutoringSportMusicLessons,

    /// <summary>Спортивные секции / танцы</summary>
    BusinessAndServicesEducationCoursesTutoringSportSportsClassesDance,

    /// <summary>Автошколы / автоинструкторы</summary>
    BusinessAndServicesEducationCoursesTutoringSportDrivingSchoolsInstructors,

    /// <summary>Другие услуги образования</summary>
    BusinessAndServicesEducationCoursesTutoringSportOtherEducationServices,

    /// <summary>Бухгалтерские / финансовые услуги</summary>
    BusinessAndServicesAccountingFinancialServices,

    /// <summary>Услуги для животных</summary>
    BusinessAndServicesPetServices,

    /// <summary>Услуги перевода / набор текста</summary>
    BusinessAndServicesTranslationTypingServices,

    /// <summary>Организация мероприятий / фото / видео</summary>
    BusinessAndServicesEventsPhotoVideo,

    /// <summary>Организация мероприятий</summary>
    BusinessAndServicesEventsPhotoVideoEventOrganization,

    /// <summary>Фото / видео услуги</summary>
    BusinessAndServicesEventsPhotoVideoPhotoVideoServices,

    /// <summary>Кулинарные услуги</summary>
    BusinessAndServicesEventsPhotoVideoCookingServices,

    /// <summary>Другие услуги для мероприятий</summary>
    BusinessAndServicesEventsPhotoVideoOtherEventServices,

    /// <summary>Туризм</summary>
    BusinessAndServicesTourism,

    /// <summary>Горящий туры / Тур пакет</summary>
    BusinessAndServicesTourismLastMinuteToursPackages,

    /// <summary>Внутренний туризм</summary>
    BusinessAndServicesTourismDomesticTourism,

    /// <summary>Оформление виз / иммиграция</summary>
    BusinessAndServicesTourismVisaImmigrationServices,

    /// <summary>Гиды / экскурсоводы</summary>
    BusinessAndServicesTourismTourGuides,

    /// <summary>Паломничество</summary>
    BusinessAndServicesTourismPilgrimage,

    /// <summary>Другое</summary>
    BusinessAndServicesTourismOther,

    /// <summary>Юридические услуги</summary>
    BusinessAndServicesLegalServices,

    /// <summary>Доставка еды</summary>
    BusinessAndServicesFoodDelivery,

    /// <summary>Спортивные комплексы</summary>
    BusinessAndServicesSportsComplexes,

    /// <summary>Прочие услуги</summary>
    BusinessAndServicesOtherServices,

    /// <summary>Детский мир</summary>
    KidsWorld,

    /// <summary>Детская одежда</summary>
    KidsWorldKidsClothing,

    /// <summary>Одежда для мальчиков</summary>
    KidsWorldKidsClothingBoysClothing,

    /// <summary>Верхняя одежда</summary>
    KidsWorldKidsClothingBoysClothingOuterwear,

    /// <summary>Брюки и шорты</summary>
    KidsWorldKidsClothingBoysClothingTrousersAndShorts,

    /// <summary>Комбинезоны</summary>
    KidsWorldKidsClothingBoysClothingJumpsuits,

    /// <summary>Свитеры и толстовки</summary>
    KidsWorldKidsClothingBoysClothingSweatersHoodies,

    /// <summary>Футболки и майки</summary>
    KidsWorldKidsClothingBoysClothingTShirtsTankTops,

    /// <summary>Рубашки</summary>
    KidsWorldKidsClothingBoysClothingShirts,

    /// <summary>Пиджаки и костюмы</summary>
    KidsWorldKidsClothingBoysClothingBlazersSuits,

    /// <summary>Белье и домашняя одежда</summary>
    KidsWorldKidsClothingBoysClothingUnderwearLoungewear,

    /// <summary>Пляжная одежда</summary>
    KidsWorldKidsClothingBoysClothingBeachwear,

    /// <summary>Аксессуары</summary>
    KidsWorldKidsClothingBoysClothingAccessories,

    /// <summary>Другое</summary>
    KidsWorldKidsClothingBoysClothingOther,

    /// <summary>Одежда для девочек</summary>
    KidsWorldKidsClothingGirlsClothing,

    /// <summary>Верхняя одежда</summary>
    KidsWorldKidsClothingGirlsClothingOuterwear,

    /// <summary>Платья и юбки</summary>
    KidsWorldKidsClothingGirlsClothingDressesSkirts,

    /// <summary>Брюки и шорты</summary>
    KidsWorldKidsClothingGirlsClothingTrousersAndShorts,

    /// <summary>Комбинезоны</summary>
    KidsWorldKidsClothingGirlsClothingJumpsuits,

    /// <summary>Свитеры и толстовки</summary>
    KidsWorldKidsClothingGirlsClothingSweatersHoodies,

    /// <summary>Футболки и топы</summary>
    KidsWorldKidsClothingGirlsClothingTShirtsTops,

    /// <summary>Блузки и рубашки</summary>
    KidsWorldKidsClothingGirlsClothingBlousesShirts,

    /// <summary>Пиджаки и костюмы</summary>
    KidsWorldKidsClothingGirlsClothingBlazersSuits,

    /// <summary>Бельё и домашняя одежда</summary>
    KidsWorldKidsClothingGirlsClothingUnderwearAndLoungewear,

    /// <summary>Пляжная одежда</summary>
    KidsWorldKidsClothingGirlsClothingBeachwear,

    /// <summary>Аксессуары</summary>
    KidsWorldKidsClothingGirlsClothingAccessories,

    /// <summary>Другое</summary>
    KidsWorldKidsClothingGirlsClothingOther,

    /// <summary>Одежда для новорожденных</summary>
    KidsWorldKidsClothingNewbornClothing,

    /// <summary>Комбинезоны</summary>
    KidsWorldKidsClothingNewbornClothingJumpsuits,

    /// <summary>Комплекты</summary>
    KidsWorldKidsClothingNewbornClothingSets,

    /// <summary>Слипы и боди</summary>
    KidsWorldKidsClothingNewbornClothingSleepsuitsBodysuits,

    /// <summary>Верхняя одежда</summary>
    KidsWorldKidsClothingNewbornClothingOuterwear,

    /// <summary>Конверт на выписку</summary>
    KidsWorldKidsClothingNewbornClothingNewbornSwaddleEnvelopes,

    /// <summary>Аксессуары</summary>
    KidsWorldKidsClothingNewbornClothingAccessories,

    /// <summary>Сапоги</summary>
    KidsWorldKidsClothingNewbornClothingHighBoots,

    /// <summary>Другое</summary>
    KidsWorldKidsClothingNewbornClothingOther,

    /// <summary>Детская обувь</summary>
    KidsWorldKidsShoes,

    /// <summary>Обувь для девочек</summary>
    KidsWorldKidsShoesGirlsShoes,

    /// <summary>Кроссовки и кеды</summary>
    KidsWorldKidsShoesGirlsShoesSneakers,

    /// <summary>Сапоги и ботинки</summary>
    KidsWorldKidsShoesGirlsShoesBootsAndAnkleBoots,

    /// <summary>Туфли и босоножки</summary>
    KidsWorldKidsShoesGirlsShoesShoesAndSandals,

    /// <summary>Сандалии и сланцы</summary>
    KidsWorldKidsShoesGirlsShoesSandalsFlipFlops,

    /// <summary>Спортивная обувь</summary>
    KidsWorldKidsShoesGirlsShoesSportsShoes,

    /// <summary>Домашняя обувь</summary>
    KidsWorldKidsShoesGirlsShoesHomeFootwear,

    /// <summary>Другое</summary>
    KidsWorldKidsShoesGirlsShoesOther,

    /// <summary>Обувь для мальчиков</summary>
    KidsWorldKidsShoesBoysShoes,

    /// <summary>Сапоги</summary>
    KidsWorldKidsShoesBoysShoesHighBoots,

    /// <summary>Ботинки и туфли</summary>
    KidsWorldKidsShoesBoysShoesShoesAndBoots,

    /// <summary>Кроссовки и кеды</summary>
    KidsWorldKidsShoesBoysShoesSneakers,

    /// <summary>Сандалии и сланцы</summary>
    KidsWorldKidsShoesBoysShoesSandalsFlipFlops,

    /// <summary>Спортивная обувь</summary>
    KidsWorldKidsShoesBoysShoesSportsShoes,

    /// <summary>Домашняя обувь</summary>
    KidsWorldKidsShoesBoysShoesHomeFootwear,

    /// <summary>Другое</summary>
    KidsWorldKidsShoesBoysShoesOther,

    /// <summary>Обувь для малышей</summary>
    KidsWorldKidsShoesBabyShoes,

    /// <summary>Сапоги</summary>
    KidsWorldKidsShoesBabyShoesHighBoots,

    /// <summary>Ботинки</summary>
    KidsWorldKidsShoesBabyShoesBoots,

    /// <summary>Сандалии и сланцы</summary>
    KidsWorldKidsShoesBabyShoesSandalsFlipFlops,

    /// <summary>Кроссовки и кеды для малышей</summary>
    KidsWorldKidsShoesBabyShoesBabySneakers,

    /// <summary>Пинетки</summary>
    KidsWorldKidsShoesBabyShoesBabyBooties,

    /// <summary>Другое</summary>
    KidsWorldKidsShoesBabyShoesOther,

    /// <summary>Детские коляски</summary>
    KidsWorldStrollers,

    /// <summary>Обычные коляски</summary>
    KidsWorldStrollersRegularStrollers,

    /// <summary>Коляски-трансформеры</summary>
    KidsWorldStrollersConvertibleStrollers,

    /// <summary>Коляски-люльки</summary>
    KidsWorldStrollersPramStrollers,

    /// <summary>Коляски для двойни</summary>
    KidsWorldStrollersTwinStrollers,

    /// <summary>Аксессуары и комплектующие</summary>
    KidsWorldStrollersAccessoriesAndComponents,

    /// <summary>Детские автокресла</summary>
    KidsWorldCarSeats,

    /// <summary>Детская мебель</summary>
    KidsWorldKidsFurniture,

    /// <summary>Манежи для детей</summary>
    KidsWorldKidsFurniturePlaypens,

    /// <summary>Детские кровати и колыбели</summary>
    KidsWorldKidsFurnitureCribsCradles,

    /// <summary>Детские столы и стулья</summary>
    KidsWorldKidsFurnitureKidsTablesChairs,

    /// <summary>Детские гарнитуры</summary>
    KidsWorldKidsFurnitureKidsHeadsets,

    /// <summary>Комплекты детской мебели</summary>
    KidsWorldKidsFurnitureKidsFurnitureSets,

    /// <summary>Детские матрасы</summary>
    KidsWorldKidsFurnitureKidsMattresses,

    /// <summary>Детские шезлонги</summary>
    KidsWorldKidsFurnitureBabyBouncers,

    /// <summary>Детские шкафы</summary>
    KidsWorldKidsFurnitureKidsWardrobes,

    /// <summary>Детские кресла</summary>
    KidsWorldKidsFurnitureKidsChairs,

    /// <summary>Детские комоды</summary>
    KidsWorldKidsFurnitureKidsDressers,

    /// <summary>Бортики на кровать</summary>
    KidsWorldKidsFurnitureCribBumpers,

    /// <summary>Другое</summary>
    KidsWorldKidsFurnitureOther,

    /// <summary>Игрушки</summary>
    KidsWorldToys,

    /// <summary>Конструкторы</summary>
    KidsWorldToysConstructionToys,

    /// <summary>Куклы и аксессуары</summary>
    KidsWorldToysDollsAccessories,

    /// <summary>Погремушки и прорезыватели</summary>
    KidsWorldToysRattlesTeethers,

    /// <summary>Мягкие игрушки</summary>
    KidsWorldToysPlushToys,

    /// <summary>Машинки и техника</summary>
    KidsWorldToysToyCarsVehicles,

    /// <summary>Товары для творчества</summary>
    KidsWorldToysCraftSupplies,

    /// <summary>Игрушечное оружие</summary>
    KidsWorldToysToyWeapons,

    /// <summary>Игрушки для малышей (развивающие)</summary>
    KidsWorldToysBabyToysEducational,

    /// <summary>Пазлы и головоломки</summary>
    KidsWorldToysPuzzles,

    /// <summary>Настольные игры</summary>
    KidsWorldToysBoardGames,

    /// <summary>Игровые фигурки</summary>
    KidsWorldToysActionFigures,

    /// <summary>Роботы и трансформеры</summary>
    KidsWorldToysRobotsTransformers,

    /// <summary>Другое</summary>
    KidsWorldToysOther,

    /// <summary>Детский транспорт</summary>
    KidsWorldKidsTransport,

    /// <summary>Детские самокаты</summary>
    KidsWorldKidsTransportKidsScooters,

    /// <summary>Детские велосипеды и беговелы</summary>
    KidsWorldKidsTransportKidsBikesBalanceBikes,

    /// <summary>Детские электромобили</summary>
    KidsWorldKidsTransportKidsElectricCars,

    /// <summary>Детские ролики</summary>
    KidsWorldKidsTransportKidsRollerSkates,

    /// <summary>Детские ходунки</summary>
    KidsWorldKidsTransportBabyWalkers,

    /// <summary>Запчасти и аксессуары</summary>
    KidsWorldKidsTransportPartsAndAccessories,

    /// <summary>Другое</summary>
    KidsWorldKidsTransportOther,

    /// <summary>Кормление</summary>
    KidsWorldFeeding,

    /// <summary>Детское питание</summary>
    KidsWorldFeedingBabyFood,

    /// <summary>Детские витамины</summary>
    KidsWorldFeedingKidsVitamins,

    /// <summary>Молокоотсосы</summary>
    KidsWorldFeedingBreastPumps,

    /// <summary>Детские бутылочки и соски</summary>
    KidsWorldFeedingBabyBottlesPacifiers,

    /// <summary>Подогреватель для бутылочек и стерилизатор</summary>
    KidsWorldFeedingBottleWarmersSterilizers,

    /// <summary>Детская посуда</summary>
    KidsWorldFeedingKidsTableware,

    /// <summary>Другое</summary>
    KidsWorldFeedingOther,

    /// <summary>Товары для школьников</summary>
    KidsWorldSchoolSupplies,

    /// <summary>Школьные рюкзаки</summary>
    KidsWorldSchoolSuppliesSchoolBackpacks,

    /// <summary>Школьная канцелярия</summary>
    KidsWorldSchoolSuppliesSchoolStationery,

    /// <summary>Товары для рисования</summary>
    KidsWorldSchoolSuppliesDrawingSupplies,

    /// <summary>Школьные учебники и учебные пособия</summary>
    KidsWorldSchoolSuppliesSchoolTextbooks,

    /// <summary>Другое</summary>
    KidsWorldSchoolSuppliesOther,

    /// <summary>Прочие детские товары</summary>
    KidsWorldOtherKidsGoods,

    /// <summary>Животные</summary>
    Animals,

    /// <summary>Собаки</summary>
    AnimalsDogs,

    /// <summary>Кошки</summary>
    AnimalsCats,

    /// <summary>Аквариумистика</summary>
    AnimalsAquaristics,

    /// <summary>Птицы</summary>
    AnimalsBirds,

    /// <summary>Грызуны</summary>
    AnimalsRodents,

    /// <summary>Сельхоз животные</summary>
    AnimalsFarmAnimals,

    /// <summary>Зоотовары</summary>
    AnimalsPetSupplies,

    /// <summary>Корм для животных</summary>
    AnimalsPetSuppliesPetFood,

    /// <summary>Переноски для животных</summary>
    AnimalsPetSuppliesPetCarriers,

    /// <summary>Домик для животных</summary>
    AnimalsPetSuppliesPetHouses,

    /// <summary>Одежда для животных</summary>
    AnimalsPetSuppliesPetClothing,

    /// <summary>Другое</summary>
    AnimalsPetSuppliesOther,

    /// <summary>Вязка</summary>
    AnimalsBreeding,

    /// <summary>Бюро находок</summary>
    AnimalsLostAndFound,

    /// <summary>Другие животные</summary>
    AnimalsOtherAnimals,

    /// <summary>Животные даром</summary>
    AnimalsFreeAnimals,

    /// <summary>Работа</summary>
    Jobs,

    /// <summary>Розничная торговля / Продажи</summary>
    JobsRetailSales,

    /// <summary>Оператор / менеджер по продажам</summary>
    JobsRetailSalesSalesOperatorManager,

    /// <summary>Продавец-консультант</summary>
    JobsRetailSalesSalesConsultant,

    /// <summary>Кассир</summary>
    JobsRetailSalesCashier,

    /// <summary>Торговый представитель</summary>
    JobsRetailSalesSalesRepresentative,

    /// <summary>Менеджер магазина / супервайзер</summary>
    JobsRetailSalesStoreManagerSupervisor,

    /// <summary>Другое</summary>
    JobsRetailSalesOther,

    /// <summary>Транспорт / логистика / склад</summary>
    JobsTransportLogisticsWarehouse,

    /// <summary>Водитель</summary>
    JobsTransportLogisticsWarehouseDriver,

    /// <summary>Курьер</summary>
    JobsTransportLogisticsWarehouseCourier,

    /// <summary>Таксист</summary>
    JobsTransportLogisticsWarehouseTaxiDriver,

    /// <summary>Экспедитор</summary>
    JobsTransportLogisticsWarehouseFreightForwarder,

    /// <summary>Диспетчер / логист</summary>
    JobsTransportLogisticsWarehouseDispatcherLogistician,

    /// <summary>Другое</summary>
    JobsTransportLogisticsWarehouseOther,

    /// <summary>Строительство</summary>
    JobsConstruction,

    /// <summary>Сантехник</summary>
    JobsConstructionPlumber,

    /// <summary>Маляр-штукатур</summary>
    JobsConstructionPainterPlasterer,

    /// <summary>Электрик</summary>
    JobsConstructionElectrician,

    /// <summary>Сварщик</summary>
    JobsConstructionWelder,

    /// <summary>Разнорабочий / подсобник</summary>
    JobsConstructionLaborerHelper,

    /// <summary>Инженер</summary>
    JobsConstructionEngineer,

    /// <summary>Другое</summary>
    JobsConstructionOther,

    /// <summary>Бары / рестораны</summary>
    JobsBarsRestaurants,

    /// <summary>Шеф-повар / повар</summary>
    JobsBarsRestaurantsChefCook,

    /// <summary>Официант</summary>
    JobsBarsRestaurantsWaiter,

    /// <summary>Бармен / бариста</summary>
    JobsBarsRestaurantsBartenderBarista,

    /// <summary>Шашлычник / мангальщик / фаст фуд</summary>
    JobsBarsRestaurantsGrillCookFastFood,

    /// <summary>Уборщица / посудомойщица</summary>
    JobsBarsRestaurantsCleanerDishwasher,

    /// <summary>Пекарь / кондитер</summary>
    JobsBarsRestaurantsBakerPastryChef,

    /// <summary>Администратор / менеджер</summary>
    JobsBarsRestaurantsAdministratorManager,

    /// <summary>Кассир</summary>
    JobsBarsRestaurantsCashier,

    /// <summary>Другое</summary>
    JobsBarsRestaurantsOther,

    /// <summary>Юриспруденция / бухгалтерия / финансы</summary>
    JobsLawAccountingFinance,

    /// <summary>Охрана / безопасность</summary>
    JobsSecurity,

    /// <summary>Домашний персонал</summary>
    JobsDomesticStaff,

    /// <summary>Няня / сиделка</summary>
    JobsDomesticStaffNannyCaregiver,

    /// <summary>Домработница</summary>
    JobsDomesticStaffHousekeeper,

    /// <summary>Другое</summary>
    JobsDomesticStaffOther,

    /// <summary>Красота / фитнес / спорт</summary>
    JobsBeautyFitnessSport,

    /// <summary>Мастер маникюра и педикюра</summary>
    JobsBeautyFitnessSportManicurePedicureMaster,

    /// <summary>Парикмахер</summary>
    JobsBeautyFitnessSportHairdresser,

    /// <summary>Лешмейкер / бровист</summary>
    JobsBeautyFitnessSportLashBrowArtist,

    /// <summary>Стилист</summary>
    JobsBeautyFitnessSportStylist,

    /// <summary>Администратор</summary>
    JobsBeautyFitnessSportAdministrator,

    /// <summary>Косметолог</summary>
    JobsBeautyFitnessSportCosmetologist,

    /// <summary>Тренер / массажист</summary>
    JobsBeautyFitnessSportTrainerMasseur,

    /// <summary>Другое</summary>
    JobsBeautyFitnessSportOther,

    /// <summary>Туризм / гостиницы / развлечения</summary>
    JobsTourismHotelsEntertainment,

    /// <summary>Горничная</summary>
    JobsTourismHotelsEntertainmentHousemaid,

    /// <summary>Туроператор / менеджер по туризму</summary>
    JobsTourismHotelsEntertainmentTourOperatorManager,

    /// <summary>Администратор</summary>
    JobsTourismHotelsEntertainmentAdministrator,

    /// <summary>Другое</summary>
    JobsTourismHotelsEntertainmentOther,

    /// <summary>Образование</summary>
    JobsEducation,

    /// <summary>Преподаватель / учитель / педагог</summary>
    JobsEducationTeacher,

    /// <summary>Воспитатель детского сада</summary>
    JobsEducationKindergartenTeacher,

    /// <summary>Репетитор</summary>
    JobsEducationTutor,

    /// <summary>Администратор</summary>
    JobsEducationAdministrator,

    /// <summary>Другое</summary>
    JobsEducationOther,

    /// <summary>Культура / искусство</summary>
    JobsCultureArt,

    /// <summary>Медицина / фармация</summary>
    JobsMedicinePharmacy,

    /// <summary>Медсестра / медбрат</summary>
    JobsMedicinePharmacyNurse,

    /// <summary>Фармацевт</summary>
    JobsMedicinePharmacyPharmacist,

    /// <summary>Врач</summary>
    JobsMedicinePharmacyDoctor,

    /// <summary>Стоматолог</summary>
    JobsMedicinePharmacyDentist,

    /// <summary>Санитарка</summary>
    JobsMedicinePharmacyOrderly,

    /// <summary>Другое</summary>
    JobsMedicinePharmacyOther,

    /// <summary>ИТ / телеком / компьютеры</summary>
    JobsItTelecomComputers,

    /// <summary>Оператор колл центра</summary>
    JobsItTelecomComputersCallCenterOperator,

    /// <summary>Программист / разработчик</summary>
    JobsItTelecomComputersProgrammerDeveloper,

    /// <summary>Дизайнер</summary>
    JobsItTelecomComputersDesigner,

    /// <summary>Другое</summary>
    JobsItTelecomComputersOther,

    /// <summary>Недвижимость</summary>
    JobsRealEstate,

    /// <summary>Маркетинг / реклама / дизайн</summary>
    JobsMarketingAdvertisingDesign,

    /// <summary>SMM / контент-менеджер / таргетолог</summary>
    JobsMarketingAdvertisingDesignSmmContentManagerTargeting,

    /// <summary>Дизайнер / видеомонтажер</summary>
    JobsMarketingAdvertisingDesignDesignerVideoEditor,

    /// <summary>Мобилограф</summary>
    JobsMarketingAdvertisingDesignMobileVideographer,

    /// <summary>Маркетолог</summary>
    JobsMarketingAdvertisingDesignMarketer,

    /// <summary>Другое</summary>
    JobsMarketingAdvertisingDesignOther,

    /// <summary>Производство / энергетика</summary>
    JobsManufacturingEnergy,

    /// <summary>Энергетик</summary>
    JobsManufacturingEnergyPowerEngineer,

    /// <summary>Токарь</summary>
    JobsManufacturingEnergyTurner,

    /// <summary>Мастер по мебели / дереву</summary>
    JobsManufacturingEnergyFurnitureWoodworkMaster,

    /// <summary>Швея / портной / закройщик</summary>
    JobsManufacturingEnergySeamstressTailorCutter,

    /// <summary>Разнорабочий</summary>
    JobsManufacturingEnergyLaborer,

    /// <summary>Конструктор / технолог</summary>
    JobsManufacturingEnergyDesignerTechnologist,

    /// <summary>Маляр</summary>
    JobsManufacturingEnergyPainter,

    /// <summary>Слесарь</summary>
    JobsManufacturingEnergyLocksmith,

    /// <summary>Сборщик</summary>
    JobsManufacturingEnergyAssembler,

    /// <summary>Механик</summary>
    JobsManufacturingEnergyMechanic,

    /// <summary>Сварщик</summary>
    JobsManufacturingEnergyWelder,

    /// <summary>Другое</summary>
    JobsManufacturingEnergyOther,

    /// <summary>Менеджмент / Управление персоналом / HR / офис</summary>
    JobsManagementHrOffice,

    /// <summary>Автосервис</summary>
    JobsCarService,

    /// <summary>Сервис / быт / клининг</summary>
    JobsServiceHouseholdCleaning,

    /// <summary>Другие сферы занятий</summary>
    JobsOtherFields,

    /// <summary>Частичная занятость</summary>
    JobsPartTimeWork,

    /// <summary>Мода и стиль</summary>
    FashionAndStyle,

    /// <summary>Одежда/обувь</summary>
    FashionAndStyleClothingFootwear,

    /// <summary>Женская одежда</summary>
    FashionAndStyleClothingFootwearWomensClothing,

    /// <summary>Платья</summary>
    FashionAndStyleClothingFootwearWomensClothingDresses,

    /// <summary>Боди</summary>
    FashionAndStyleClothingFootwearWomensClothingBodysuits,

    /// <summary>Майки и футболки</summary>
    FashionAndStyleClothingFootwearWomensClothingTankTopsTShirts,

    /// <summary>Блузы и рубашки</summary>
    FashionAndStyleClothingFootwearWomensClothingBlousesAndShirts,

    /// <summary>Свитеры, кардиганы, худи</summary>
    FashionAndStyleClothingFootwearWomensClothingSweatersCardigansHoodies,

    /// <summary>Юбки</summary>
    FashionAndStyleClothingFootwearWomensClothingSkirts,

    /// <summary>Верхняя одежда</summary>
    FashionAndStyleClothingFootwearWomensClothingOuterwear,

    /// <summary>Шорты</summary>
    FashionAndStyleClothingFootwearWomensClothingShorts,

    /// <summary>Джинсы</summary>
    FashionAndStyleClothingFootwearWomensClothingJeans,

    /// <summary>Брюки</summary>
    FashionAndStyleClothingFootwearWomensClothingTrousers,

    /// <summary>Комбинезоны</summary>
    FashionAndStyleClothingFootwearWomensClothingJumpsuits,

    /// <summary>Костюмы</summary>
    FashionAndStyleClothingFootwearWomensClothingSuits,

    /// <summary>Пиджаки и жакеты</summary>
    FashionAndStyleClothingFootwearWomensClothingBlazersJackets,

    /// <summary>Одежда для дома</summary>
    FashionAndStyleClothingFootwearWomensClothingHomeClothing,

    /// <summary>Спортивная одежда</summary>
    FashionAndStyleClothingFootwearWomensClothingSportswear,

    /// <summary>Женская национальная одежда</summary>
    FashionAndStyleClothingFootwearWomensClothingWomensNationalClothing,

    /// <summary>Мусульманская одежда для женщин</summary>
    FashionAndStyleClothingFootwearWomensClothingWomensMuslimClothing,

    /// <summary>Другое</summary>
    FashionAndStyleClothingFootwearWomensClothingOther,

    /// <summary>Женское белье, купальники</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwear,

    /// <summary>Пляжные платья и туники</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBeachDressesTunics,

    /// <summary>Пляжные парео и накидки</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBeachSarongsCoverups,

    /// <summary>Купальники</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearSwimsuits,

    /// <summary>Трусы</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearUnderpants,

    /// <summary>Бюстгальтеры</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBras,

    /// <summary>Комплекты нижнего белья</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearLingerieSets,

    /// <summary>Корректирующее белье</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearShapewear,

    /// <summary>Корректирующие корсеты</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearCorrectiveCorsets,

    /// <summary>Корсеты</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearCorsets,

    /// <summary>Носки / колготки / чулки</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearSocksTightsStockings,

    /// <summary>Другое</summary>
    FashionAndStyleClothingFootwearWomensLingerieSwimwearOther,

    /// <summary>Женская обувь</summary>
    FashionAndStyleClothingFootwearWomensShoes,

    /// <summary>Одежда для беременных</summary>
    FashionAndStyleClothingFootwearMaternityClothing,

    /// <summary>Мужская одежда</summary>
    FashionAndStyleClothingFootwearMensClothing,

    /// <summary>Мужское белье</summary>
    FashionAndStyleClothingFootwearMensUnderwear,

    /// <summary>Мужская обувь</summary>
    FashionAndStyleClothingFootwearMensShoes,

    /// <summary>Головные уборы</summary>
    FashionAndStyleClothingFootwearHeadwear,

    /// <summary>Для свадьбы</summary>
    FashionAndStyleForWeddings,

    /// <summary>Свадебные аксессуары</summary>
    FashionAndStyleForWeddingsWeddingAccessories,

    /// <summary>Свадебные платья</summary>
    FashionAndStyleForWeddingsWeddingDresses,

    /// <summary>Мода разное</summary>
    FashionAndStyleFashionMisc,

    /// <summary>Наручные часы</summary>
    FashionAndStyleWristwatches,

    /// <summary>Аксессуары</summary>
    FashionAndStyleAccessories,

    /// <summary>Ювелирные изделия</summary>
    FashionAndStyleAccessoriesJewelry,

    /// <summary>Сумки</summary>
    FashionAndStyleAccessoriesBags,

    /// <summary>Бижутерия</summary>
    FashionAndStyleAccessoriesCostumeJewelry,

    /// <summary>Другие аксессуары</summary>
    FashionAndStyleAccessoriesOtherAccessories,

    /// <summary>Подарки</summary>
    FashionAndStyleGifts,

    /// <summary>Красота / здоровье</summary>
    FashionAndStyleBeautyHealth,

    /// <summary>Косметика</summary>
    FashionAndStyleBeautyHealthCosmetics,

    /// <summary>Парфюмерия</summary>
    FashionAndStyleBeautyHealthPerfume,

    /// <summary>БАДы</summary>
    FashionAndStyleBeautyHealthDietarySupplements,

    /// <summary>Средства по уходу</summary>
    FashionAndStyleBeautyHealthCareProducts,

    /// <summary>Товары для инвалидов</summary>
    FashionAndStyleBeautyHealthDisabilityAids,

    /// <summary>Прочие товары для красоты и здоровья</summary>
    FashionAndStyleBeautyHealthOtherBeautyHealthGoods,

    /// <summary>Хобби, отдых и спорт</summary>
    HobbiesLeisureSport,

    /// <summary>Антиквариат / коллекции</summary>
    HobbiesLeisureSportAntiquesCollections,

    /// <summary>Антикварная мебель</summary>
    HobbiesLeisureSportAntiquesCollectionsAntiqueFurniture,

    /// <summary>Букинистика</summary>
    HobbiesLeisureSportAntiquesCollectionsSecondHandBooks,

    /// <summary>Живопись</summary>
    HobbiesLeisureSportAntiquesCollectionsPaintings,

    /// <summary>Предметы искусства</summary>
    HobbiesLeisureSportAntiquesCollectionsArtObjects,

    /// <summary>Коллекционирование</summary>
    HobbiesLeisureSportAntiquesCollectionsCollecting,

    /// <summary>Поделки / рукоделие</summary>
    HobbiesLeisureSportAntiquesCollectionsCraftsHandiwork,

    /// <summary>Музыкальные инструменты</summary>
    HobbiesLeisureSportMusicalInstruments,

    /// <summary>Прочее</summary>
    HobbiesLeisureSportMusicalInstrumentsMisc,

    /// <summary>Гитары</summary>
    HobbiesLeisureSportMusicalInstrumentsGuitars,

    /// <summary>Пианино / фортепиано / рояли</summary>
    HobbiesLeisureSportMusicalInstrumentsPianos,

    /// <summary>Скрипки</summary>
    HobbiesLeisureSportMusicalInstrumentsViolins,

    /// <summary>Духовые инструменты</summary>
    HobbiesLeisureSportMusicalInstrumentsWindInstruments,

    /// <summary>Комбоусилители</summary>
    HobbiesLeisureSportMusicalInstrumentsComboAmplifiers,

    /// <summary>Синтезаторы</summary>
    HobbiesLeisureSportMusicalInstrumentsSynthesizers,

    /// <summary>Ударные инструменты</summary>
    HobbiesLeisureSportMusicalInstrumentsPercussionInstruments,

    /// <summary>Студийное оборудование</summary>
    HobbiesLeisureSportMusicalInstrumentsStudioEquipment,

    /// <summary>Аксессуары для музыкальных инструментов</summary>
    HobbiesLeisureSportMusicalInstrumentsMusicalInstrumentAccessories,

    /// <summary>Спорт / отдых</summary>
    HobbiesLeisureSportSportLeisure,

    /// <summary>Вело</summary>
    HobbiesLeisureSportSportLeisureBicycles,

    /// <summary>Лыжи / сноуборды</summary>
    HobbiesLeisureSportSportLeisureSkisSnowboards,

    /// <summary>Коньки</summary>
    HobbiesLeisureSportSportLeisureIceSkates,

    /// <summary>Роликовые коньки</summary>
    HobbiesLeisureSportSportLeisureRollerSkates,

    /// <summary>Атлетика / фитнес</summary>
    HobbiesLeisureSportSportLeisureAthleticsFitness,

    /// <summary>Радиоуправляемые модели</summary>
    HobbiesLeisureSportSportLeisureRcModels,

    /// <summary>Спортивное питание</summary>
    HobbiesLeisureSportSportLeisureSportsNutrition,

    /// <summary>Товары для туризма</summary>
    HobbiesLeisureSportSportLeisureCampingGear,

    /// <summary>Охота / рыбалка</summary>
    HobbiesLeisureSportSportLeisureHuntingFishing,

    /// <summary>Игры с ракеткой</summary>
    HobbiesLeisureSportSportLeisureRacketSports,

    /// <summary>Водные виды спорта</summary>
    HobbiesLeisureSportSportLeisureWaterSports,

    /// <summary>Футбол</summary>
    HobbiesLeisureSportSportLeisureFootball,

    /// <summary>Единоборства / бокс</summary>
    HobbiesLeisureSportSportLeisureMartialArtsBoxing,

    /// <summary>Настольные игры</summary>
    HobbiesLeisureSportSportLeisureBoardGames,

    /// <summary>Прочие виды спорта</summary>
    HobbiesLeisureSportSportLeisureOtherSports,

    /// <summary>Книги / журналы</summary>
    HobbiesLeisureSportBooksMagazines,

    /// <summary>CD / DVD / пластинки / кассеты</summary>
    HobbiesLeisureSportCdDvdVinylCassettes,

    /// <summary>Билеты</summary>
    HobbiesLeisureSportTickets,

    /// <summary>Другое</summary>
    HobbiesLeisureSportOther,

    /// <summary>Отдам даром</summary>
    FreeGiveaway,

    /// <summary>Обмен</summary>
    Exchange,
}
