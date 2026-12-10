using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Names one category of OLX.uz's own tree; each member's summary is OLX's Russian label.</summary>
/// <remarks>A member's name is its English path in our words, such as <c>RealEstateApartmentsSale</c>; its route is its
/// <c>[CategoryRoute]</c>. A member is never renamed once published; a sync is a hand edit of the enum, matched by route.
/// Stored and sent by name.</remarks>
[JsonConverter(typeof(JsonStringEnumConverter<OlxExternalCategoryType>))]
public enum OlxExternalCategoryType
{
    /// <summary>Электроника</summary>
    [CategoryRoute("/elektronika/")]
    Electronics,

    /// <summary>Телефоны</summary>
    [CategoryRoute("/elektronika/telefony/")]
    ElectronicsPhones,

    /// <summary>Аксессуары</summary>
    [CategoryRoute("/elektronika/telefony/aksessuary/")]
    ElectronicsPhonesAccessories,

    /// <summary>Мобильные телефоны</summary>
    [CategoryRoute("/elektronika/telefony/mobilnye-telefony/")]
    ElectronicsPhonesMobilePhones,

    /// <summary>Сим-карты / тарифы / номера</summary>
    [CategoryRoute("/elektronika/telefony/sim-karty-tarify-nomera/")]
    ElectronicsPhonesSimCardsTariffsNumbers,

    /// <summary>Стационарные телефоны</summary>
    [CategoryRoute("/elektronika/telefony/statsionarnye-telefony/")]
    ElectronicsPhonesLandlinePhones,

    /// <summary>Рации</summary>
    [CategoryRoute("/elektronika/telefony/walkie_talkies/")]
    ElectronicsPhonesWalkieTalkies,

    /// <summary>Прочие телефоны</summary>
    [CategoryRoute("/elektronika/telefony/prochie-telefony/")]
    ElectronicsPhonesOtherPhones,

    /// <summary>Компьютеры</summary>
    [CategoryRoute("/elektronika/kompyutery/")]
    ElectronicsComputers,

    /// <summary>Настольные</summary>
    [CategoryRoute("/elektronika/kompyutery/nastolnye/")]
    ElectronicsComputersDesktops,

    /// <summary>Системный блок</summary>
    [CategoryRoute("/elektronika/kompyutery/nastolnye/desktop_pc/")]
    ElectronicsComputersDesktopsPcTowers,

    /// <summary>Моноблок</summary>
    [CategoryRoute("/elektronika/kompyutery/nastolnye/all_in_one_pc/")]
    ElectronicsComputersDesktopsAllInOnePc,

    /// <summary>Другое</summary>
    [CategoryRoute("/elektronika/kompyutery/nastolnye/others_pc/")]
    ElectronicsComputersDesktopsOther,

    /// <summary>Ноутбуки</summary>
    [CategoryRoute("/elektronika/kompyutery/noutbuki/")]
    ElectronicsComputersLaptops,

    /// <summary>Планшетные компьютеры</summary>
    [CategoryRoute("/elektronika/kompyutery/planshetnye-kompyutery/")]
    ElectronicsComputersTablets,

    /// <summary>Серверы</summary>
    [CategoryRoute("/elektronika/kompyutery/servery/")]
    ElectronicsComputersServers,

    /// <summary>Аксессуары</summary>
    [CategoryRoute("/elektronika/kompyutery/aksessuary/")]
    ElectronicsComputersAccessories,

    /// <summary>Комплектующие</summary>
    [CategoryRoute("/elektronika/kompyutery/komplektuyuschie/")]
    ElectronicsComputersComponents,

    /// <summary>Периферийные устройства</summary>
    [CategoryRoute("/elektronika/kompyutery/periferiynye-ustroystva/")]
    ElectronicsComputersPeripherals,

    /// <summary>Мониторы</summary>
    [CategoryRoute("/elektronika/kompyutery/monitory/")]
    ElectronicsComputersMonitors,

    /// <summary>Внешние накопители</summary>
    [CategoryRoute("/elektronika/kompyutery/vneshnie-nakopiteli/")]
    ElectronicsComputersExternalStorage,

    /// <summary>Расходные материалы</summary>
    [CategoryRoute("/elektronika/kompyutery/rashodnye-materialy/")]
    ElectronicsComputersConsumables,

    /// <summary>Другое</summary>
    [CategoryRoute("/elektronika/kompyutery/drugoe/")]
    ElectronicsComputersOther,

    /// <summary>Фото / видео</summary>
    [CategoryRoute("/elektronika/foto-video/")]
    ElectronicsPhotoVideo,

    /// <summary>Пленочные фотоаппараты</summary>
    [CategoryRoute("/elektronika/foto-video/plenochnye-fotoapparaty/")]
    ElectronicsPhotoVideoFilmCameras,

    /// <summary>Цифровые фотоаппараты</summary>
    [CategoryRoute("/elektronika/foto-video/tsifrovye-fotoapparaty/")]
    ElectronicsPhotoVideoDigitalCameras,

    /// <summary>Видеокамеры</summary>
    [CategoryRoute("/elektronika/foto-video/videokamery/")]
    ElectronicsPhotoVideoCamcorders,

    /// <summary>Объективы</summary>
    [CategoryRoute("/elektronika/foto-video/obektivy/")]
    ElectronicsPhotoVideoLenses,

    /// <summary>Штативы / моноподы</summary>
    [CategoryRoute("/elektronika/foto-video/shtativy-monopody/")]
    ElectronicsPhotoVideoTripodsMonopods,

    /// <summary>Фотовспышки</summary>
    [CategoryRoute("/elektronika/foto-video/fotovspyshki/")]
    ElectronicsPhotoVideoCameraFlashes,

    /// <summary>Аксессуары для фото / видеокамер</summary>
    [CategoryRoute("/elektronika/foto-video/aksessuary-dlya-foto-videokamer/")]
    ElectronicsPhotoVideoPhotoVideoCameraAccessories,

    /// <summary>Телескопы / бинокли</summary>
    [CategoryRoute("/elektronika/foto-video/teleskopy-binokli/")]
    ElectronicsPhotoVideoTelescopesBinoculars,

    /// <summary>Тв / видеотехника</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/")]
    ElectronicsTvVideo,

    /// <summary>Медиа проигрыватели</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/dvd-pleery/")]
    ElectronicsTvVideoMediaPlayers,

    /// <summary>Телевизоры</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/televizory/")]
    ElectronicsTvVideoTvs,

    /// <summary>Аксессуары для ТВ/Видеотехники</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/")]
    ElectronicsTvVideoTvVideoAccessories,

    /// <summary>Кронштейны</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/mounts/")]
    ElectronicsTvVideoTvVideoAccessoriesBrackets,

    /// <summary>Кабели</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/cables/")]
    ElectronicsTvVideoTvVideoAccessoriesCables,

    /// <summary>Smart TV боксы</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/smart_tv_boxes/")]
    ElectronicsTvVideoTvVideoAccessoriesSmartTvBoxes,

    /// <summary>Пульты</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/remote_controls/")]
    ElectronicsTvVideoTvVideoAccessoriesRemoteControls,

    /// <summary>Другое</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/others_tv_accessories/")]
    ElectronicsTvVideoTvVideoAccessoriesOther,

    /// <summary>Спутниковое тв</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/sputnikovoe-tv/")]
    ElectronicsTvVideoSatelliteTv,

    /// <summary>Проекторы</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/projectors/")]
    ElectronicsTvVideoProjectors,

    /// <summary>Прочая тв / видеотехника</summary>
    [CategoryRoute("/elektronika/tv-videotehnika/prochaya-tv-videotehnika/")]
    ElectronicsTvVideoOtherTvVideo,

    /// <summary>Аудиотехника</summary>
    [CategoryRoute("/elektronika/audiotehnika/")]
    ElectronicsAudio,

    /// <summary>Mp3 плееры</summary>
    [CategoryRoute("/elektronika/audiotehnika/mp3-pleery/")]
    ElectronicsAudioMp3Players,

    /// <summary>Магнитолы</summary>
    [CategoryRoute("/elektronika/audiotehnika/magnitoly/")]
    ElectronicsAudioCarStereos,

    /// <summary>Музыкальные центры</summary>
    [CategoryRoute("/elektronika/audiotehnika/muzykalnye-tsentry/")]
    ElectronicsAudioMusicCenters,

    /// <summary>Акустические системы</summary>
    [CategoryRoute("/elektronika/audiotehnika/akusticheskie-sistemy/")]
    ElectronicsAudioSpeakerSystems,

    /// <summary>Наушники</summary>
    [CategoryRoute("/elektronika/audiotehnika/naushniki/")]
    ElectronicsAudioHeadphones,

    /// <summary>Радиоприемники</summary>
    [CategoryRoute("/elektronika/audiotehnika/radiopriemniki/")]
    ElectronicsAudioRadios,

    /// <summary>Портативная акустика</summary>
    [CategoryRoute("/elektronika/audiotehnika/portativnaya-akustika/")]
    ElectronicsAudioPortableSpeakers,

    /// <summary>Усилители / ресиверы</summary>
    [CategoryRoute("/elektronika/audiotehnika/usiliteli-resivery/")]
    ElectronicsAudioAmplifiersReceivers,

    /// <summary>Cd / md / виниловые проигрыватели</summary>
    [CategoryRoute("/elektronika/audiotehnika/cd-md-vinilovye-proigryvateli/")]
    ElectronicsAudioCdMdVinylPlayers,

    /// <summary>Прочая аудиотехника</summary>
    [CategoryRoute("/elektronika/audiotehnika/prochaya-audiotehnika/")]
    ElectronicsAudioOtherAudio,

    /// <summary>Умные устройства</summary>
    [CategoryRoute("/elektronika/smart_devices/")]
    ElectronicsSmartDevices,

    /// <summary>Смарт часы</summary>
    [CategoryRoute("/elektronika/smart_devices/smart_watches/")]
    ElectronicsSmartDevicesSmartwatches,

    /// <summary>Фитнес-браслеты</summary>
    [CategoryRoute("/elektronika/smart_devices/fitness_trackers/")]
    ElectronicsSmartDevicesFitnessBands,

    /// <summary>Умный дом</summary>
    [CategoryRoute("/elektronika/smart_devices/smart_home/")]
    ElectronicsSmartDevicesSmartHome,

    /// <summary>Другое</summary>
    [CategoryRoute("/elektronika/smart_devices/other_smartcategory/")]
    ElectronicsSmartDevicesOther,

    /// <summary>Игры и игровые приставки</summary>
    [CategoryRoute("/elektronika/igry-i-igrovye-pristavki/")]
    ElectronicsGamesAndConsoles,

    /// <summary>Игры для приставок</summary>
    [CategoryRoute("/elektronika/igry-i-igrovye-pristavki/igry-dlya-pristavok/")]
    ElectronicsGamesAndConsolesConsoleGames,

    /// <summary>Приставки</summary>
    [CategoryRoute("/elektronika/igry-i-igrovye-pristavki/pristavki/")]
    ElectronicsGamesAndConsolesConsoles,

    /// <summary>Игры для PC</summary>
    [CategoryRoute("/elektronika/igry-i-igrovye-pristavki/igry-dlya-pc/")]
    ElectronicsGamesAndConsolesPcGames,

    /// <summary>Аксессуары</summary>
    [CategoryRoute("/elektronika/igry-i-igrovye-pristavki/aksessuary/")]
    ElectronicsGamesAndConsolesAccessories,

    /// <summary>Техника для дома</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/")]
    ElectronicsHomeAppliancesSmall,

    /// <summary>Пылесосы</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/pylesosy/")]
    ElectronicsHomeAppliancesSmallVacuumCleaners,

    /// <summary>Утюги</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/utyugi/")]
    ElectronicsHomeAppliancesSmallIrons,

    /// <summary>Стиральные машины</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/stiralnye-mashiny/")]
    ElectronicsHomeAppliancesSmallWashingMachines,

    /// <summary>Швейные машины и оверлоки</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/shveynye-mashiny-i-overloki/")]
    ElectronicsHomeAppliancesSmallSewingMachinesOverlockers,

    /// <summary>Вязальные машины</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/vyazalnye-mashiny/")]
    ElectronicsHomeAppliancesSmallKnittingMachines,

    /// <summary>Фильтры для воды</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/")]
    ElectronicsHomeAppliancesSmallWaterFilters,

    /// <summary>Кулеры для воды</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/water_coolers/")]
    ElectronicsHomeAppliancesSmallWaterFiltersWaterCoolers,

    /// <summary>Фильтры для воды</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/water_filters_filters/")]
    ElectronicsHomeAppliancesSmallWaterFiltersWaterFilters,

    /// <summary>Другое</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/others_water_filters/")]
    ElectronicsHomeAppliancesSmallWaterFiltersOther,

    /// <summary>Стабилизаторы напряжения</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/voltage_stabilizers/")]
    ElectronicsHomeAppliancesSmallVoltageStabilizers,

    /// <summary>Прочая техника для дома</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-doma/prochaya-tehnika-dlya-doma/")]
    ElectronicsHomeAppliancesSmallOtherHomeAppliances,

    /// <summary>Техника для кухни</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/")]
    ElectronicsKitchenAppliances,

    /// <summary>Микроволновые печи</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/mikrovolnovye-pechi/")]
    ElectronicsKitchenAppliancesMicrowaves,

    /// <summary>Холодильники</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/holodilniki/")]
    ElectronicsKitchenAppliancesFridges,

    /// <summary>Плиты / печи</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/plity-pechi/")]
    ElectronicsKitchenAppliancesCookersOvens,

    /// <summary>Электрочайники</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/elektrochayniki/")]
    ElectronicsKitchenAppliancesElectricKettles,

    /// <summary>Кофеварки / кофемолки</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/kofevarki-kofemolki/")]
    ElectronicsKitchenAppliancesCoffeeMakersGrinders,

    /// <summary>Кухонные комбайны и измельчители</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/kuhonnye-kombayny-i-izmelchiteli/")]
    ElectronicsKitchenAppliancesFoodProcessorsChoppers,

    /// <summary>Пароварки, мультиварки</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/parovarki/")]
    ElectronicsKitchenAppliancesSteamersMulticookers,

    /// <summary>Хлебопечки</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/hlebopechki/")]
    ElectronicsKitchenAppliancesBreadMakers,

    /// <summary>Посудомоечные машины</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/posudomoechnye-mashiny/")]
    ElectronicsKitchenAppliancesDishwashers,

    /// <summary>Вытяжки</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/vytyazhki/")]
    ElectronicsKitchenAppliancesRangeHoods,

    /// <summary>Тостеры, вафельницы, бутербродницы</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/toasters_waffle_makers_sandwich_makers/")]
    ElectronicsKitchenAppliancesToastersWaffleSandwichMakers,

    /// <summary>Аэрогрили, электрогрили</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/air_fryers_electric_grills/")]
    ElectronicsKitchenAppliancesAirFryersElectricGrills,

    /// <summary>Фритюрницы</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/deep_fryers/")]
    ElectronicsKitchenAppliancesDeepFryers,

    /// <summary>Прочая техника для кухни</summary>
    [CategoryRoute("/elektronika/tehnika-dlya-kuhni/prochaya-tehnika-dlya-kuhni/")]
    ElectronicsKitchenAppliancesOtherKitchenAppliances,

    /// <summary>Климатическое оборудование</summary>
    [CategoryRoute("/elektronika/klimaticheskoe-oborudovanie/")]
    ElectronicsClimateAppliances,

    /// <summary>Вентиляторы</summary>
    [CategoryRoute("/elektronika/klimaticheskoe-oborudovanie/fans/")]
    ElectronicsClimateAppliancesFans,

    /// <summary>Кондиционеры</summary>
    [CategoryRoute("/elektronika/klimaticheskoe-oborudovanie/air_conditioners/")]
    ElectronicsClimateAppliancesAirConditioners,

    /// <summary>Обогреватели</summary>
    [CategoryRoute("/elektronika/klimaticheskoe-oborudovanie/heaters/")]
    ElectronicsClimateAppliancesHeaters,

    /// <summary>Очистители воздуха и озонаторы</summary>
    [CategoryRoute("/elektronika/klimaticheskoe-oborudovanie/air_purifiers_and_ozonators/")]
    ElectronicsClimateAppliancesAirPurifiersOzonizers,

    /// <summary>Увлажнители воздуха</summary>
    [CategoryRoute("/elektronika/klimaticheskoe-oborudovanie/air_humidifiers/")]
    ElectronicsClimateAppliancesHumidifiers,

    /// <summary>Термометры и гигрометры</summary>
    [CategoryRoute("/elektronika/klimaticheskoe-oborudovanie/thermometers_and_hygrometers/")]
    ElectronicsClimateAppliancesThermometersHygrometers,

    /// <summary>Запчасти и аксессуары</summary>
    [CategoryRoute("/elektronika/klimaticheskoe-oborudovanie/spare_parts_and_accessories/")]
    ElectronicsClimateAppliancesPartsAndAccessories,

    /// <summary>Другое</summary>
    [CategoryRoute("/elektronika/klimaticheskoe-oborudovanie/others_climate_electronics/")]
    ElectronicsClimateAppliancesOther,

    /// <summary>Индивидуальный уход</summary>
    [CategoryRoute("/elektronika/individualnyy-uhod/")]
    ElectronicsPersonalCare,

    /// <summary>Бритвы, эпиляторы, машинки для стрижки</summary>
    [CategoryRoute("/elektronika/individualnyy-uhod/britvy-epilyatory-mashinki-dlya-strizhki/")]
    ElectronicsPersonalCareShaversEpilatorsClippers,

    /// <summary>Фены, укладка волос</summary>
    [CategoryRoute("/elektronika/individualnyy-uhod/feny-ukladka-volos/")]
    ElectronicsPersonalCareHairDryersStyling,

    /// <summary>Весы</summary>
    [CategoryRoute("/elektronika/individualnyy-uhod/vesy/")]
    ElectronicsPersonalCareScales,

    /// <summary>Массажёры</summary>
    [CategoryRoute("/elektronika/individualnyy-uhod/massagers/")]
    ElectronicsPersonalCareMassagers,

    /// <summary>Тонометры</summary>
    [CategoryRoute("/elektronika/individualnyy-uhod/blood_pressure_monitors/")]
    ElectronicsPersonalCareBloodPressureMonitors,

    /// <summary>Кислородные аппараты, концентраторы</summary>
    [CategoryRoute("/elektronika/individualnyy-uhod/oxygen_concentrators/")]
    ElectronicsPersonalCareOxygenConcentrators,

    /// <summary>Ингаляторы</summary>
    [CategoryRoute("/elektronika/individualnyy-uhod/nebulizers/")]
    ElectronicsPersonalCareInhalers,

    /// <summary>Прочая техника для индивидуального ухода</summary>
    [CategoryRoute("/elektronika/individualnyy-uhod/prochaya-tehnika-dlya-individualnogo-uhoda/")]
    ElectronicsPersonalCareOtherPersonalCareAppliances,

    /// <summary>Аксессуары и комплектующие</summary>
    [CategoryRoute("/elektronika/aksessuary-i-komplektuyuschie/")]
    ElectronicsAccessoriesAndComponents,

    /// <summary>Прочая электроника</summary>
    [CategoryRoute("/elektronika/prochaja-electronika/")]
    ElectronicsOtherElectronics,

    /// <summary>Недвижимость</summary>
    [CategoryRoute("/nedvizhimost/")]
    RealEstate,

    /// <summary>Посуточная аренда</summary>
    [CategoryRoute("/nedvizhimost/posutochno_pochasovo/")]
    RealEstateDailyRent,

    /// <summary>Хостелы</summary>
    [CategoryRoute("/nedvizhimost/posutochno_pochasovo/hostel/")]
    RealEstateDailyRentHostels,

    /// <summary>Гостиницы / Отели</summary>
    [CategoryRoute("/nedvizhimost/posutochno_pochasovo/oteli/")]
    RealEstateDailyRentHotels,

    /// <summary>Квартиры</summary>
    [CategoryRoute("/nedvizhimost/posutochno_pochasovo/kvartira/")]
    RealEstateDailyRentApartments,

    /// <summary>Дома / Дачи</summary>
    [CategoryRoute("/nedvizhimost/posutochno_pochasovo/dachi/")]
    RealEstateDailyRentHousesDachas,

    /// <summary>Санатории / Дома отдыха</summary>
    [CategoryRoute("/nedvizhimost/posutochno_pochasovo/sanatorii/")]
    RealEstateDailyRentSanatoriumsResorts,

    /// <summary>Квартиры</summary>
    [CategoryRoute("/nedvizhimost/kvartiry/")]
    RealEstateApartments,

    /// <summary>Аренда долгосрочная</summary>
    [CategoryRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/")]
    RealEstateApartmentsLongTermRent,

    /// <summary>Квартиры</summary>
    [CategoryRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/kvartiry_arenda/")]
    RealEstateApartmentsLongTermRentApartments,

    /// <summary>Комнаты</summary>
    [CategoryRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/")]
    RealEstateApartmentsLongTermRentRooms,

    /// <summary>Продажа</summary>
    [CategoryRoute("/nedvizhimost/kvartiry/prodazha/")]
    RealEstateApartmentsSale,

    /// <summary>Обмен</summary>
    [CategoryRoute("/nedvizhimost/kvartiry/obmen/")]
    RealEstateApartmentsExchange,

    /// <summary>Дома</summary>
    [CategoryRoute("/nedvizhimost/doma/")]
    RealEstateHouses,

    /// <summary>Аренда долгосрочная</summary>
    [CategoryRoute("/nedvizhimost/doma/arenda-dolgosrochnaya/")]
    RealEstateHousesLongTermRent,

    /// <summary>Продажа</summary>
    [CategoryRoute("/nedvizhimost/doma/prodazha/")]
    RealEstateHousesSale,

    /// <summary>Обмен</summary>
    [CategoryRoute("/nedvizhimost/doma/obmen/")]
    RealEstateHousesExchange,

    /// <summary>Земля</summary>
    [CategoryRoute("/nedvizhimost/zemlja/")]
    RealEstateLand,

    /// <summary>Аренда</summary>
    [CategoryRoute("/nedvizhimost/zemlja/arenda/")]
    RealEstateLandRent,

    /// <summary>Продажа</summary>
    [CategoryRoute("/nedvizhimost/zemlja/prodazha/")]
    RealEstateLandSale,

    /// <summary>Гаражи / стоянки</summary>
    [CategoryRoute("/nedvizhimost/garazhi-stoyanki/")]
    RealEstateGaragesParking,

    /// <summary>Аренда</summary>
    [CategoryRoute("/nedvizhimost/garazhi-stoyanki/arenda/")]
    RealEstateGaragesParkingRent,

    /// <summary>Продажа</summary>
    [CategoryRoute("/nedvizhimost/garazhi-stoyanki/prodazha/")]
    RealEstateGaragesParkingSale,

    /// <summary>Коммерческие помещения</summary>
    [CategoryRoute("/nedvizhimost/kommercheskie-pomeshcheniya/")]
    RealEstateCommercialPremises,

    /// <summary>Аренда</summary>
    [CategoryRoute("/nedvizhimost/kommercheskie-pomeshcheniya/arenda/")]
    RealEstateCommercialPremisesRent,

    /// <summary>Продажа</summary>
    [CategoryRoute("/nedvizhimost/kommercheskie-pomeshcheniya/prodazha/")]
    RealEstateCommercialPremisesSale,

    /// <summary>Транспорт</summary>
    [CategoryRoute("/transport/")]
    Transport,

    /// <summary>Легковые автомобили</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/")]
    TransportCars,

    /// <summary>Chevrolet</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/chevrolet/")]
    TransportCarsChevrolet,

    /// <summary>Daewoo</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/daewoo/")]
    TransportCarsDaewoo,

    /// <summary>BYD</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/byd/")]
    TransportCarsByd,

    /// <summary>Kia</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/kia/")]
    TransportCarsKia,

    /// <summary>Hyundai</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/hyundai/")]
    TransportCarsHyundai,

    /// <summary>Mercedes</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/mercedes/")]
    TransportCarsMercedes,

    /// <summary>BMW</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/bmw/")]
    TransportCarsBmw,

    /// <summary>Aito</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/aito/")]
    TransportCarsAito,

    /// <summary>Audi</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/audi/")]
    TransportCarsAudi,

    /// <summary>Avatr</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/avatr/")]
    TransportCarsAvatr,

    /// <summary>Baic</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/baic/")]
    TransportCarsBaic,

    /// <summary>Baw</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/baw/")]
    TransportCarsBaw,

    /// <summary>Beijing</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/beijing/")]
    TransportCarsBeijing,

    /// <summary>Bestune</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/bestune/")]
    TransportCarsBestune,

    /// <summary>Buick</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/buick/")]
    TransportCarsBuick,

    /// <summary>Cadillac</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/cadillac/")]
    TransportCarsCadillac,

    /// <summary>Changan</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/changan/")]
    TransportCarsChangan,

    /// <summary>Chery</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/cherry/")]
    TransportCarsChery,

    /// <summary>Citroen</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/citroen/")]
    TransportCarsCitroen,

    /// <summary>Deepal</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/deepal/")]
    TransportCarsDeepal,

    /// <summary>Denza</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/denza/")]
    TransportCarsDenza,

    /// <summary>Dongfeng</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/donfeng/")]
    TransportCarsDongfeng,

    /// <summary>Enovate</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/enovate/")]
    TransportCarsEnovate,

    /// <summary>Faw</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/faw/")]
    TransportCarsFaw,

    /// <summary>Fiat</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/fiat/")]
    TransportCarsFiat,

    /// <summary>Foton</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/foton/")]
    TransportCarsFoton,

    /// <summary>Ford</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/ford/")]
    TransportCarsFord,

    /// <summary>GAC</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/gac/")]
    TransportCarsGac,

    /// <summary>Geely</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/geely/")]
    TransportCarsGeely,

    /// <summary>Genesis</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/genesis/")]
    TransportCarsGenesis,

    /// <summary>Great Wall</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/great_wall/")]
    TransportCarsGreatWall,

    /// <summary>Haval</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/haval/")]
    TransportCarsHaval,

    /// <summary>Honda</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/honda/")]
    TransportCarsHonda,

    /// <summary>Hongqi</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/hongqi/")]
    TransportCarsHongqi,

    /// <summary>Huawei</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/huawei/")]
    TransportCarsHuawei,

    /// <summary>Infiniti</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/infiniti/")]
    TransportCarsInfiniti,

    /// <summary>Isuzu</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/isuzu/")]
    TransportCarsIsuzu,

    /// <summary>JAC</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/jac/")]
    TransportCarsJac,

    /// <summary>Jeep</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/jeep/")]
    TransportCarsJeep,

    /// <summary>Jetour</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/jetour/")]
    TransportCarsJetour,

    /// <summary>Kaiyi</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/kaiyi/")]
    TransportCarsKaiyi,

    /// <summary>KGM</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/kgm/")]
    TransportCarsKgm,

    /// <summary>Land Rover</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/land_rover/")]
    TransportCarsLandRover,

    /// <summary>Leapmotor</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/leapmotor/")]
    TransportCarsLeapmotor,

    /// <summary>Lexus</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/lexus/")]
    TransportCarsLexus,

    /// <summary>Li</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/li/")]
    TransportCarsLiAuto,

    /// <summary>Lincoln</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/lincoln/")]
    TransportCarsLincoln,

    /// <summary>Lynk</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/lynk/")]
    TransportCarsLynkCo,

    /// <summary>Mazda</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/mazda/")]
    TransportCarsMazda,

    /// <summary>MG</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/mg/")]
    TransportCarsMg,

    /// <summary>Mitsubishi</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/mitsubishi/")]
    TransportCarsMitsubishi,

    /// <summary>Neta</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/neta/")]
    TransportCarsNeta,

    /// <summary>Nio</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/nio/")]
    TransportCarsNio,

    /// <summary>Nissan</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/nissan/")]
    TransportCarsNissan,

    /// <summary>Opel</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/opel/")]
    TransportCarsOpel,

    /// <summary>ORA</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/ora/")]
    TransportCarsOra,

    /// <summary>Rang rover</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/rang_rover/")]
    TransportCarsRangeRover,

    /// <summary>Renault</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/renault/")]
    TransportCarsRenault,

    /// <summary>Rox Stone</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/rox_stone/")]
    TransportCarsRoxStone,

    /// <summary>Peugeot</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/peugeot/")]
    TransportCarsPeugeot,

    /// <summary>Soueast</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/soueast/")]
    TransportCarsSoueast,

    /// <summary>Suzuki</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/suzuki/")]
    TransportCarsSuzuki,

    /// <summary>SWM</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/swm/")]
    TransportCarsSwm,

    /// <summary>Porsche</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/porsche/")]
    TransportCarsPorsche,

    /// <summary>Skoda</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/skoda/")]
    TransportCarsSkoda,

    /// <summary>Tesla</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/tesla/")]
    TransportCarsTesla,

    /// <summary>Volvo</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/volvo/")]
    TransportCarsVolvo,

    /// <summary>Voyah</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/voyah/")]
    TransportCarsVoyah,

    /// <summary>Weltmeister</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/weltmeister/")]
    TransportCarsWeltmeister,

    /// <summary>Wuling</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/wuling/")]
    TransportCarsWuling,

    /// <summary>Xiaomi</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/xiaomi/")]
    TransportCarsXiaomi,

    /// <summary>Toyota</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/toyota/")]
    TransportCarsToyota,

    /// <summary>Volkswagen</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/volkswagen/")]
    TransportCarsVolkswagen,

    /// <summary>Zeekr</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/zeekr/")]
    TransportCarsZeekr,

    /// <summary>Xpeng</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/xpeng/")]
    TransportCarsXpeng,

    /// <summary>ВАЗ</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/vaz/")]
    TransportCarsVaz,

    /// <summary>ГАЗ</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/gaz/")]
    TransportCarsGaz,

    /// <summary>ЗАЗ</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/zaz/")]
    TransportCarsZaz,

    /// <summary>ИЖ</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/izh/")]
    TransportCarsIzh,

    /// <summary>Москвич</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/moskvich/")]
    TransportCarsMoskvich,

    /// <summary>УАЗ</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/uaz/")]
    TransportCarsUaz,

    /// <summary>Другие</summary>
    [CategoryRoute("/transport/legkovye-avtomobili/drugie/")]
    TransportCarsOther,

    /// <summary>Автозапчасти и аксессуары</summary>
    [CategoryRoute("/transport/avtozapchasti-i-aksessuary/")]
    TransportCarPartsAndAccessories,

    /// <summary>Автозапчасти</summary>
    [CategoryRoute("/transport/avtozapchasti-i-aksessuary/avtozapchasti/")]
    TransportCarPartsAndAccessoriesCarParts,

    /// <summary>Аксессуары для авто</summary>
    [CategoryRoute("/transport/avtozapchasti-i-aksessuary/aksessuary-dlya-avto/")]
    TransportCarPartsAndAccessoriesCarAccessories,

    /// <summary>Автозвук</summary>
    [CategoryRoute("/transport/avtozapchasti-i-aksessuary/avtozvuk/")]
    TransportCarPartsAndAccessoriesCarAudio,

    /// <summary>Транспорт на запчасти</summary>
    [CategoryRoute("/transport/avtozapchasti-i-aksessuary/transport-na-zapchasti/")]
    TransportCarPartsAndAccessoriesVehiclesForParts,

    /// <summary>GPS-навигаторы / авторегистраторы</summary>
    [CategoryRoute("/transport/avtozapchasti-i-aksessuary/gps-navigatory-avtoregistratory/")]
    TransportCarPartsAndAccessoriesGpsNavigatorsDashcams,

    /// <summary>Шины, диски и колёса</summary>
    [CategoryRoute("/transport/shiny-diski-i-kolesa/")]
    TransportTiresRimsWheels,

    /// <summary>Автошины</summary>
    [CategoryRoute("/transport/shiny-diski-i-kolesa/avtoshiny/")]
    TransportTiresRimsWheelsCarTires,

    /// <summary>Мотошины</summary>
    [CategoryRoute("/transport/shiny-diski-i-kolesa/motoshiny/")]
    TransportTiresRimsWheelsMotoTires,

    /// <summary>Диски</summary>
    [CategoryRoute("/transport/shiny-diski-i-kolesa/diski/")]
    TransportTiresRimsWheelsDiscs,

    /// <summary>Колеса в сборе</summary>
    [CategoryRoute("/transport/shiny-diski-i-kolesa/kolesa-v-sbore/")]
    TransportTiresRimsWheelsWheelsAssembled,

    /// <summary>Колпаки</summary>
    [CategoryRoute("/transport/shiny-diski-i-kolesa/kolpaki/")]
    TransportTiresRimsWheelsHubcaps,

    /// <summary>Мото</summary>
    [CategoryRoute("/transport/moto/")]
    TransportMoto,

    /// <summary>Мопеды / скутеры</summary>
    [CategoryRoute("/transport/moto/mopedy-skutery/")]
    TransportMotoMopedsScooters,

    /// <summary>Квадроциклы</summary>
    [CategoryRoute("/transport/moto/kvadrotsikly/")]
    TransportMotoAtvs,

    /// <summary>Мотоциклы</summary>
    [CategoryRoute("/transport/moto/mototsikly/")]
    TransportMotoMotorcycles,

    /// <summary>Мото - прочее</summary>
    [CategoryRoute("/transport/moto/moto-prochee/")]
    TransportMotoMotoOther,

    /// <summary>Мотозапчасти и аксессуары</summary>
    [CategoryRoute("/transport/motozapchasti-i-aksessuary/")]
    TransportMotoPartsAndAccessories,

    /// <summary>Мотозапчасти</summary>
    [CategoryRoute("/transport/motozapchasti-i-aksessuary/motozapchasti/")]
    TransportMotoPartsAndAccessoriesMotoParts,

    /// <summary>Мотоэкипировка</summary>
    [CategoryRoute("/transport/motozapchasti-i-aksessuary/motoekipirovka/")]
    TransportMotoPartsAndAccessoriesMotoGear,

    /// <summary>Мото аксессуары</summary>
    [CategoryRoute("/transport/motozapchasti-i-aksessuary/moto-aksessuary/")]
    TransportMotoPartsAndAccessoriesMotoAccessories,

    /// <summary>Другой транспорт</summary>
    [CategoryRoute("/transport/drugoy-transport/")]
    TransportOtherTransport,

    /// <summary>Автобусы</summary>
    [CategoryRoute("/transport/avtobusy/")]
    TransportBuses,

    /// <summary>Грузовые автомобили</summary>
    [CategoryRoute("/transport/gruzovye-avtomobili/")]
    TransportCargoVehicles,

    /// <summary>Прицепы</summary>
    [CategoryRoute("/transport/pritsepy/")]
    TransportTrailers,

    /// <summary>Спецтехника</summary>
    [CategoryRoute("/transport/spetstehnika/")]
    TransportSpecialMachinery,

    /// <summary>Грузовики</summary>
    [CategoryRoute("/transport/spetstehnika/commercial/")]
    TransportSpecialMachineryTrucks,

    /// <summary>Автокран</summary>
    [CategoryRoute("/transport/spetstehnika/avtocrane/")]
    TransportSpecialMachineryTruckCranes,

    /// <summary>Погрузчик</summary>
    [CategoryRoute("/transport/spetstehnika/loaders/")]
    TransportSpecialMachineryLoaders,

    /// <summary>Экскаваторы</summary>
    [CategoryRoute("/transport/spetstehnika/excavators/")]
    TransportSpecialMachineryExcavators,

    /// <summary>Бетономешалки</summary>
    [CategoryRoute("/transport/spetstehnika/concrete_mixer/")]
    TransportSpecialMachineryConcreteMixers,

    /// <summary>Грейдеры</summary>
    [CategoryRoute("/transport/spetstehnika/graders/")]
    TransportSpecialMachineryGraders,

    /// <summary>Тягачи</summary>
    [CategoryRoute("/transport/spetstehnika/hauler/")]
    TransportSpecialMachineryTractorUnits,

    /// <summary>Другие</summary>
    [CategoryRoute("/transport/spetstehnika/vehicle_others/")]
    TransportSpecialMachineryOther,

    /// <summary>Сельхозтехника</summary>
    [CategoryRoute("/transport/selhoztehnika/")]
    TransportFarmMachinery,

    /// <summary>Запчасти для спец / с.х. техники</summary>
    [CategoryRoute("/transport/zapchasti-dlya-spets-sh-tehniki/")]
    TransportSpecialFarmMachineryParts,

    /// <summary>Водный транспорт</summary>
    [CategoryRoute("/transport/vodnyy-transport/")]
    TransportWaterTransport,

    /// <summary>Прочие запчасти</summary>
    [CategoryRoute("/transport/prochie-zapchasti/")]
    TransportOtherParts,

    /// <summary>Дом и сад</summary>
    [CategoryRoute("/dom-i-sad/")]
    HomeAndGarden,

    /// <summary>Мебель</summary>
    [CategoryRoute("/dom-i-sad/mebel/")]
    HomeAndGardenFurniture,

    /// <summary>Мебель для гостиной</summary>
    [CategoryRoute("/dom-i-sad/mebel/mebel-dlya-gostinoy/")]
    HomeAndGardenFurnitureLivingRoomFurniture,

    /// <summary>Мебель для спальни</summary>
    [CategoryRoute("/dom-i-sad/mebel/mebel-dlya-spalni/")]
    HomeAndGardenFurnitureBedroomFurniture,

    /// <summary>Мебель для прихожей</summary>
    [CategoryRoute("/dom-i-sad/mebel/mebel-dlya-prihozhey/")]
    HomeAndGardenFurnitureHallwayFurniture,

    /// <summary>Кухонная мебель</summary>
    [CategoryRoute("/dom-i-sad/mebel/kuhonnaya-mebel/")]
    HomeAndGardenFurnitureKitchenFurniture,

    /// <summary>Мебель для ванной комнаты</summary>
    [CategoryRoute("/dom-i-sad/mebel/mebel-dlya-vannoy-komnaty/")]
    HomeAndGardenFurnitureBathroomFurniture,

    /// <summary>Офисная мебель</summary>
    [CategoryRoute("/dom-i-sad/mebel/ofisnaya-mebel/")]
    HomeAndGardenFurnitureOfficeFurniture,

    /// <summary>Мебель на заказ</summary>
    [CategoryRoute("/dom-i-sad/mebel/mebel-na-zakaz/")]
    HomeAndGardenFurnitureCustomFurniture,

    /// <summary>Садовая мебель</summary>
    [CategoryRoute("/dom-i-sad/mebel/sadovaya-mebel/")]
    HomeAndGardenFurnitureGardenFurniture,

    /// <summary>Специализированная мебель</summary>
    [CategoryRoute("/dom-i-sad/mebel/spetsializirovannaya-mebel/")]
    HomeAndGardenFurnitureSpecializedFurniture,

    /// <summary>Сад / огород</summary>
    [CategoryRoute("/dom-i-sad/sad-ogorod/")]
    HomeAndGardenGarden,

    /// <summary>Газон</summary>
    [CategoryRoute("/dom-i-sad/sad-ogorod/lawn/")]
    HomeAndGardenGardenLawn,

    /// <summary>Семена и саженцы</summary>
    [CategoryRoute("/dom-i-sad/sad-ogorod/seeds_and_seedlings/")]
    HomeAndGardenGardenSeedsSeedlings,

    /// <summary>Микроклимат</summary>
    [CategoryRoute("/dom-i-sad/sad-ogorod/microclimate/")]
    HomeAndGardenGardenMicroclimate,

    /// <summary>Горшки и кашпо</summary>
    [CategoryRoute("/dom-i-sad/sad-ogorod/pots_and_planters/")]
    HomeAndGardenGardenPotsPlanters,

    /// <summary>Удобрения</summary>
    [CategoryRoute("/dom-i-sad/sad-ogorod/fertilizers/")]
    HomeAndGardenGardenFertilizers,

    /// <summary>Грунты и субстраты</summary>
    [CategoryRoute("/dom-i-sad/sad-ogorod/soils_and_substrates/")]
    HomeAndGardenGardenSoilsSubstrates,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/sad-ogorod/garden_others/")]
    HomeAndGardenGardenOther,

    /// <summary>Предметы интерьера</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/")]
    HomeAndGardenInteriorItems,

    /// <summary>Светильники</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/svetilniki/")]
    HomeAndGardenInteriorItemsLightFixtures,

    /// <summary>Потолочные и настенные</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/svetilniki/ceiling_and_wall_lights/")]
    HomeAndGardenInteriorItemsLightFixturesCeilingAndWallLamps,

    /// <summary>Светодиодные</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/svetilniki/led_lights/")]
    HomeAndGardenInteriorItemsLightFixturesLed,

    /// <summary>Настольные и напольные</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/svetilniki/table_and_floor_lamps/")]
    HomeAndGardenInteriorItemsLightFixturesTableAndFloorLamps,

    /// <summary>Гирлянды</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/svetilniki/string_lights/")]
    HomeAndGardenInteriorItemsLightFixturesGarlands,

    /// <summary>Уличные</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/svetilniki/outdoor_lights/")]
    HomeAndGardenInteriorItemsLightFixturesOutdoorLights,

    /// <summary>Комплектующие</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/svetilniki/lighting_components/")]
    HomeAndGardenInteriorItemsLightFixturesComponents,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/svetilniki/lighting_others/")]
    HomeAndGardenInteriorItemsLightFixturesOther,

    /// <summary>Текстиль</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/tekstil/")]
    HomeAndGardenInteriorItemsTextiles,

    /// <summary>Декор окон</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/")]
    HomeAndGardenInteriorItemsWindowDecor,

    /// <summary>Шторы</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/curtains/")]
    HomeAndGardenInteriorItemsWindowDecorCurtains,

    /// <summary>Жалюзи</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/blinds/")]
    HomeAndGardenInteriorItemsWindowDecorBlinds,

    /// <summary>Карнизы</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/rods/")]
    HomeAndGardenInteriorItemsWindowDecorCurtainRods,

    /// <summary>Ковры</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/rugs/")]
    HomeAndGardenInteriorItemsCarpets,

    /// <summary>Картины, постеры и рамки</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/paintings_posters_and_frames/")]
    HomeAndGardenInteriorItemsPaintingsPostersFrames,

    /// <summary>Вазы и искусственные цветы</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/vases_and_artificial_flowers/")]
    HomeAndGardenInteriorItemsVasesArtificialFlowers,

    /// <summary>Ароматы для дома и свечи</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/home_fragrances_and_candles/")]
    HomeAndGardenInteriorItemsHomeFragrancesCandles,

    /// <summary>Предметы для хранения</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/storage_items/")]
    HomeAndGardenInteriorItemsStorageItems,

    /// <summary>Праздничный декор</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/holiday_decor/")]
    HomeAndGardenInteriorItemsHolidayDecor,

    /// <summary>Иные предметы интерьера</summary>
    [CategoryRoute("/dom-i-sad/predmety-interera/inye-predmety-interera/")]
    HomeAndGardenInteriorItemsOtherInteriorItems,

    /// <summary>Товары для строительства/ремонта</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/")]
    HomeAndGardenBuildingRepairSupplies,

    /// <summary>Сантехника</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/")]
    HomeAndGardenBuildingRepairSuppliesPlumbing,

    /// <summary>Канализация и водопровод</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/sewerage_and_plumbing/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingSewageWaterSupply,

    /// <summary>Насосное оборудование</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/pumping_equipment/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingPumpingEquipment,

    /// <summary>Раковины и мойки</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/sinks_and_basin/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingSinks,

    /// <summary>Водонагреватели</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/water_heaters/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingWaterHeaters,

    /// <summary>Смесители</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/faucets/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingFaucets,

    /// <summary>Унитазы, биде, писсуары</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/toilets_bidets_urinals/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingToiletsBidetsUrinals,

    /// <summary>Ванны</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/bathtubs/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingBathtubs,

    /// <summary>Душевое оборудование</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/shower_equipment/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingShowerEquipment,

    /// <summary>Магистральные фильтры для воды</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/main_water_filters/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingWaterMainFilters,

    /// <summary>Полотенцесушители</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/towel_warmers/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingTowelWarmers,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/others_santexnika/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingOther,

    /// <summary>Вентиляция</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/")]
    HomeAndGardenBuildingRepairSuppliesVentilation,

    /// <summary>Вытяжные вентиляторы</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/exhaust_fans/")]
    HomeAndGardenBuildingRepairSuppliesVentilationExhaustFans,

    /// <summary>Воздуховоды</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/air_ducts/")]
    HomeAndGardenBuildingRepairSuppliesVentilationAirDucts,

    /// <summary>Комплектующие для вентиляции</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/ventilation_accessories/")]
    HomeAndGardenBuildingRepairSuppliesVentilationVentilationComponents,

    /// <summary>Вентиляционные решетки</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/ventilation_grilles/")]
    HomeAndGardenBuildingRepairSuppliesVentilationVentilationGrilles,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/others_ventilation/")]
    HomeAndGardenBuildingRepairSuppliesVentilationOther,

    /// <summary>Отопление</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/")]
    HomeAndGardenBuildingRepairSuppliesHeating,

    /// <summary>Печи и камины</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/stoves_and_fireplaces/")]
    HomeAndGardenBuildingRepairSuppliesHeatingStovesFireplaces,

    /// <summary>Радиаторы отопления</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_radiators/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingRadiators,

    /// <summary>Котлы отопления</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_boilers/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingBoilers,

    /// <summary>Автоматика для систем отопления</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_system_automation/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingAutomation,

    /// <summary>Теплый пол</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/underfloor_heating/")]
    HomeAndGardenBuildingRepairSuppliesHeatingUnderfloorHeating,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/others_heating/")]
    HomeAndGardenBuildingRepairSuppliesHeatingOther,

    /// <summary>Электрика</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/")]
    HomeAndGardenBuildingRepairSuppliesElectrical,

    /// <summary>Кабели и комплектующие</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/cables_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesElectricalCablesAndComponents,

    /// <summary>Защита электросети</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/power_network_protection/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSurgeProtection,

    /// <summary>Коммутация и управление</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/switching_and_control/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSwitchingAndControl,

    /// <summary>Розетки и выключатели</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/sockets_and_switches/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSocketsSwitches,

    /// <summary>Щиты распределительные</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/distribution_boards/")]
    HomeAndGardenBuildingRepairSuppliesElectricalDistributionBoards,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/others_electrics/")]
    HomeAndGardenBuildingRepairSuppliesElectricalOther,

    /// <summary>Пиломатериалы</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/")]
    HomeAndGardenBuildingRepairSuppliesLumber,

    /// <summary>Древесные плиты</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/wood_boards/")]
    HomeAndGardenBuildingRepairSuppliesLumberWoodPanels,

    /// <summary>Доски</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/planks/")]
    HomeAndGardenBuildingRepairSuppliesLumberBoards,

    /// <summary>Вагонка</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/wall_panels/")]
    HomeAndGardenBuildingRepairSuppliesLumberWoodPaneling,

    /// <summary>Брус, рейки</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/timber_and_slats/")]
    HomeAndGardenBuildingRepairSuppliesLumberBeamsBattens,

    /// <summary>Бревна</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/logs/")]
    HomeAndGardenBuildingRepairSuppliesLumberLogs,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/others_lumber/")]
    HomeAndGardenBuildingRepairSuppliesLumberOther,

    /// <summary>Отделочные и облицовочные материалы</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterials,

    /// <summary>Напольные покрытия</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/floor_coverings/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsFlooring,

    /// <summary>Фасадные материалы</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/facade_materials/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsFacadeMaterials,

    /// <summary>Декоративные элементы</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/decorative_elements/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsDecorativeElements,

    /// <summary>Гипсокартон</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/drywall/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsDrywall,

    /// <summary>Плитка</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/tiles/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsTiles,

    /// <summary>Обои</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/wallpaper/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsWallpaper,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/others_finishing/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsOther,

    /// <summary>Окна / двери / стеклo / зеркала</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrors,

    /// <summary>Окна и комплектующие</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/windows_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsWindowsAndFittings,

    /// <summary>Двери и комплектующие</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/doors_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsDoorsAndFittings,

    /// <summary>Стекла</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/glass/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsGlass,

    /// <summary>Зеркала</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/mirrors/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsMirrors,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/others_windows_doors_etc/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsOther,

    /// <summary>Лакокрасочные материалы</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatings,

    /// <summary>Растворители, очистители</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/solvents_and_cleaners/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsSolventsCleaners,

    /// <summary>Краски</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/paints/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsPaints,

    /// <summary>Масла, лаки, пропитки</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/oils_varnishes_and_treatments/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsOilsVarnishesImpregnations,

    /// <summary>Эмали</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/enamels/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsEnamels,

    /// <summary>Грунтовки</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/primers/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsPrimers,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/others_lakokrasochniye/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsOther,

    /// <summary>Металлопрокат / арматура</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebar,

    /// <summary>Арматура</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/fittings/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarRebar,

    /// <summary>Металлопрокат</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/rolled_metal/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarRolledMetal,

    /// <summary>Трубы металлические</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/metal_pipes/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarMetalPipes,

    /// <summary>Проволока и сетка</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/wire_and_mesh/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarWireAndMesh,

    /// <summary>Фермы, каркасы, заготовки</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/trusses_frames_and_blanks/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarTrussesFramesBlanks,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/others_metalloprokat/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarOther,

    /// <summary>Элементы крепежа</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/")]
    HomeAndGardenBuildingRepairSuppliesFasteners,

    /// <summary>Болты</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/bolts/")]
    HomeAndGardenBuildingRepairSuppliesFastenersBolts,

    /// <summary>Замки</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/locks/")]
    HomeAndGardenBuildingRepairSuppliesFastenersLocks,

    /// <summary>Фиксаторы для арматуры</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/rebar_clips/")]
    HomeAndGardenBuildingRepairSuppliesFastenersRebarFixings,

    /// <summary>Зажимы</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/clamps/")]
    HomeAndGardenBuildingRepairSuppliesFastenersClamps,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/others_krepezh/")]
    HomeAndGardenBuildingRepairSuppliesFastenersOther,

    /// <summary>Кирпич / бетон / пеноблоки</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocks,

    /// <summary>Кирпич</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/bricks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksBricks,

    /// <summary>Цемент и сухие смеси</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/cement_and_dry_mix/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksCementDryMixes,

    /// <summary>Бетон и бетонные изделия</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/concrete_and_concrete_products/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksConcreteProducts,

    /// <summary>Пеноблоки и газоблоки</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/foam_and_aerated_blocks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksFoamGasBlocks,

    /// <summary>Шлакоблоки</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/cinder_blocks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksCinderBlocks,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/others_cement_bricks_etc/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksOther,

    /// <summary>Сетки и армирующие материалы</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/meshes_and_reinforcing_materials/")]
    HomeAndGardenBuildingRepairSuppliesMeshesReinforcement,

    /// <summary>Пластики / поликарбонат / листовые материалы</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/plastics_polycarbonate_and_sheet_materials/")]
    HomeAndGardenBuildingRepairSuppliesPlasticsPolycarbonateSheets,

    /// <summary>Прочие стройматериалы</summary>
    [CategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/prochie-stroymaterialy/")]
    HomeAndGardenBuildingRepairSuppliesOtherBuildingMaterials,

    /// <summary>Инструменты</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/")]
    HomeAndGardenTools,

    /// <summary>Ручной инструмент</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/")]
    HomeAndGardenToolsHandTools,

    /// <summary>Домкраты</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/jacks/")]
    HomeAndGardenToolsHandToolsJacks,

    /// <summary>Малярные инструменты</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/painting_tools/")]
    HomeAndGardenToolsHandToolsPaintingTools,

    /// <summary>Наборы инструментов</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/tool_sets/")]
    HomeAndGardenToolsHandToolsToolSets,

    /// <summary>Столярно-слесарные инструменты</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/carpentry_and_locksmith_tools/")]
    HomeAndGardenToolsHandToolsCarpentryMetalworkTools,

    /// <summary>Ударно-рычажные инструменты</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/impact_and_lever_tools/")]
    HomeAndGardenToolsHandToolsStrikingLeverTools,

    /// <summary>Режущие инструменты</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/cutting_tools/")]
    HomeAndGardenToolsHandToolsCuttingTools,

    /// <summary>Шарнирно-губцевый инструмент</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/pliers_and_joint_tools/")]
    HomeAndGardenToolsHandToolsPliersTools,

    /// <summary>Электромонтажные инструменты</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/electrical_installation_tools/")]
    HomeAndGardenToolsHandToolsElectricalTools,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/others_ruchnoy_tool/")]
    HomeAndGardenToolsHandToolsOther,

    /// <summary>Бензоинструмент</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/benzoinstrument/")]
    HomeAndGardenToolsPetrolTools,

    /// <summary>Электроинструмент</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/")]
    HomeAndGardenToolsPowerTools,

    /// <summary>Гайковёрты</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/impact_wrenches/")]
    HomeAndGardenToolsPowerToolsImpactWrenches,

    /// <summary>Дрели и шуруповёрты</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/drills_and_screwdrivers/")]
    HomeAndGardenToolsPowerToolsDrillsScrewdrivers,

    /// <summary>Болгарки (УШМ)</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/angle_grinders/")]
    HomeAndGardenToolsPowerToolsAngleGrinders,

    /// <summary>Перфораторы</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/rotary_hammers/")]
    HomeAndGardenToolsPowerToolsRotaryHammers,

    /// <summary>Пилы</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/saws/")]
    HomeAndGardenToolsPowerToolsSaws,

    /// <summary>Отбойные молотки</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/jackhammers/")]
    HomeAndGardenToolsPowerToolsJackhammers,

    /// <summary>Плиткорезы</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/tile_cutters/")]
    HomeAndGardenToolsPowerToolsTileCutters,

    /// <summary>Строительные пылесосы</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/construction_vacuum_cleaners/")]
    HomeAndGardenToolsPowerToolsConstructionVacuums,

    /// <summary>Строительные миксеры</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/construction_mixers/")]
    HomeAndGardenToolsPowerToolsConstructionMixers,

    /// <summary>Строительные фены</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/heat_guns/")]
    HomeAndGardenToolsPowerToolsHeatGuns,

    /// <summary>Фрезеры</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/routers/")]
    HomeAndGardenToolsPowerToolsRoutersMilling,

    /// <summary>Запчасти и комплектующие</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/spare_parts_and_accessories_electro/")]
    HomeAndGardenToolsPowerToolsPartsAndComponents,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/others_electrotools/")]
    HomeAndGardenToolsPowerToolsOther,

    /// <summary>Пневмоинструмент</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/pnevmoinstrument/")]
    HomeAndGardenToolsPneumaticTools,

    /// <summary>Измерительные инструменты</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/measuring_tools/")]
    HomeAndGardenToolsMeasuringTools,

    /// <summary>Сварочное оборудование</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/welding_equipment/")]
    HomeAndGardenToolsWeldingEquipment,

    /// <summary>Прочий инструмент</summary>
    [CategoryRoute("/dom-i-sad/instrumenty/prochiy-instrument/")]
    HomeAndGardenToolsOtherTools,

    /// <summary>Комнатные растения</summary>
    [CategoryRoute("/dom-i-sad/komnatnye-rasteniya/")]
    HomeAndGardenHouseplants,

    /// <summary>Пальмы и фикусы</summary>
    [CategoryRoute("/dom-i-sad/komnatnye-rasteniya/palms_and_ficus/")]
    HomeAndGardenHouseplantsPalmsFicuses,

    /// <summary>Кактусы и суккуленты</summary>
    [CategoryRoute("/dom-i-sad/komnatnye-rasteniya/cacti_and_succulents/")]
    HomeAndGardenHouseplantsCactiSucculents,

    /// <summary>Монстеры</summary>
    [CategoryRoute("/dom-i-sad/komnatnye-rasteniya/monsteras/")]
    HomeAndGardenHouseplantsMonsteras,

    /// <summary>Орхидеи</summary>
    [CategoryRoute("/dom-i-sad/komnatnye-rasteniya/orchids/")]
    HomeAndGardenHouseplantsOrchids,

    /// <summary>Денежное дерево</summary>
    [CategoryRoute("/dom-i-sad/komnatnye-rasteniya/money_tree/")]
    HomeAndGardenHouseplantsMoneyTree,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/komnatnye-rasteniya/others_komnatnye_rasteniya/")]
    HomeAndGardenHouseplantsOther,

    /// <summary>Посуда / кухонная утварь</summary>
    [CategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/")]
    HomeAndGardenTablewareKitchenware,

    /// <summary>Кухонная посуда</summary>
    [CategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/kitchen_cookware/")]
    HomeAndGardenTablewareKitchenwareCookware,

    /// <summary>Столовая посуда</summary>
    [CategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/dining_tableware/")]
    HomeAndGardenTablewareKitchenwareTableware,

    /// <summary>Кухонные аксессуары</summary>
    [CategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/kitchen_accessories/")]
    HomeAndGardenTablewareKitchenwareKitchenAccessories,

    /// <summary>Одноразовая посуда</summary>
    [CategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/disposable_tableware/")]
    HomeAndGardenTablewareKitchenwareDisposableTableware,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/others_posuda_utvar/")]
    HomeAndGardenTablewareKitchenwareOther,

    /// <summary>Садовый инвентарь</summary>
    [CategoryRoute("/dom-i-sad/sadovyy-inventar/")]
    HomeAndGardenGardenTools,

    /// <summary>Садовые зонты и тенты от солнца</summary>
    [CategoryRoute("/dom-i-sad/sadovyy-inventar/garden_umbrellas_and_sun_canopies/")]
    HomeAndGardenGardenToolsGardenUmbrellasAwnings,

    /// <summary>Стремянки и лестницы</summary>
    [CategoryRoute("/dom-i-sad/sadovyy-inventar/step_ladders_and_ladders/")]
    HomeAndGardenGardenToolsStepladdersLadders,

    /// <summary>Газонокосилки</summary>
    [CategoryRoute("/dom-i-sad/sadovyy-inventar/lawn_mowers/")]
    HomeAndGardenGardenToolsLawnMowers,

    /// <summary>Шланги для полива</summary>
    [CategoryRoute("/dom-i-sad/sadovyy-inventar/watering_hoses/")]
    HomeAndGardenGardenToolsGardenHoses,

    /// <summary>Насосы</summary>
    [CategoryRoute("/dom-i-sad/sadovyy-inventar/pumps/")]
    HomeAndGardenGardenToolsPumps,

    /// <summary>Опрыскиватели</summary>
    [CategoryRoute("/dom-i-sad/sadovyy-inventar/sprayers/")]
    HomeAndGardenGardenToolsSprayers,

    /// <summary>Мангалы и грили</summary>
    [CategoryRoute("/dom-i-sad/sadovyy-inventar/barbecues_and_grills/")]
    HomeAndGardenGardenToolsGrillsBarbecues,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/sadovyy-inventar/others_garden_inventory/")]
    HomeAndGardenGardenToolsOther,

    /// <summary>Хозяйственный инвентарь / бытовая химия</summary>
    [CategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/")]
    HomeAndGardenHouseholdGoodsChemicals,

    /// <summary>Для уборки</summary>
    [CategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/cleaning_supplies/")]
    HomeAndGardenHouseholdGoodsChemicalsCleaningSupplies,

    /// <summary>Для стирки и сушки</summary>
    [CategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/laundry_and_drying/")]
    HomeAndGardenHouseholdGoodsChemicalsLaundryDrying,

    /// <summary>Для бассейнов</summary>
    [CategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/for_pools/")]
    HomeAndGardenHouseholdGoodsChemicalsForPools,

    /// <summary>Контейнеры и ёмкости</summary>
    [CategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/containers_and_storage/")]
    HomeAndGardenHouseholdGoodsChemicalsContainersTanks,

    /// <summary>Освежители и дезинфекция</summary>
    [CategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/air_fresheners_and_disinfectants/")]
    HomeAndGardenHouseholdGoodsChemicalsAirFreshenersDisinfection,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/others_xoz_inventory/")]
    HomeAndGardenHouseholdGoodsChemicalsOther,

    /// <summary>Канцтовары / расходные материалы</summary>
    [CategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/")]
    HomeAndGardenStationeryConsumables,

    /// <summary>Письменные принадлежности</summary>
    [CategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/writing_supplies/")]
    HomeAndGardenStationeryConsumablesWritingSupplies,

    /// <summary>Бумажная продукция</summary>
    [CategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/paper_products/")]
    HomeAndGardenStationeryConsumablesPaperProducts,

    /// <summary>Офисные принадлежности</summary>
    [CategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/office_supplies/")]
    HomeAndGardenStationeryConsumablesOfficeSupplies,

    /// <summary>Расходные материалы</summary>
    [CategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/consumables/")]
    HomeAndGardenStationeryConsumablesConsumables,

    /// <summary>Творчество и хобби</summary>
    [CategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/arts_and_crafts/")]
    HomeAndGardenStationeryConsumablesArtsAndHobbies,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/others_stationery/")]
    HomeAndGardenStationeryConsumablesOther,

    /// <summary>Продукты питания / Напитки</summary>
    [CategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/")]
    HomeAndGardenFoodDrinks,

    /// <summary>Чай, кофе, какао</summary>
    [CategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/tea_coffee_cocoa/")]
    HomeAndGardenFoodDrinksTeaCoffeeCocoa,

    /// <summary>Напитки</summary>
    [CategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/beverages/")]
    HomeAndGardenFoodDrinksDrinks,

    /// <summary>Кондитерские изделия</summary>
    [CategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/confectionery/")]
    HomeAndGardenFoodDrinksConfectionery,

    /// <summary>Мёд</summary>
    [CategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/honey/")]
    HomeAndGardenFoodDrinksHoney,

    /// <summary>Бакалея</summary>
    [CategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/groceries/")]
    HomeAndGardenFoodDrinksGroceries,

    /// <summary>Овощи и зелень</summary>
    [CategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/vegetables_and_greens/")]
    HomeAndGardenFoodDrinksVegetablesGreens,

    /// <summary>Молочные продукты, сыры, яйца</summary>
    [CategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/dairy_cheese_and_eggs/")]
    HomeAndGardenFoodDrinksDairyCheeseEggs,

    /// <summary>Фрукты и ягоды</summary>
    [CategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/fruits_and_berries/")]
    HomeAndGardenFoodDrinksFruitsBerries,

    /// <summary>Другое</summary>
    [CategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/others_food_drinks/")]
    HomeAndGardenFoodDrinksOther,

    /// <summary>Бассейны</summary>
    [CategoryRoute("/dom-i-sad/pools/")]
    HomeAndGardenPools,

    /// <summary>Прочие товары для дома</summary>
    [CategoryRoute("/dom-i-sad/prochie-tovary-dlya-doma/")]
    HomeAndGardenOtherHomeGoods,

    /// <summary>Бизнес и услуги</summary>
    [CategoryRoute("/uslugi/")]
    BusinessAndServices,

    /// <summary>Авто / мото услуги</summary>
    [CategoryRoute("/uslugi/avto-moto-uslugi/")]
    BusinessAndServicesAutoMotoServices,

    /// <summary>Ремонт авто</summary>
    [CategoryRoute("/uslugi/avto-moto-uslugi/remont-avto/")]
    BusinessAndServicesAutoMotoServicesCarRepair,

    /// <summary>Услуги автоэлектрика</summary>
    [CategoryRoute("/uslugi/avto-moto-uslugi/avtoelektrik/")]
    BusinessAndServicesAutoMotoServicesAutoElectricianServices,

    /// <summary>Кузовной ремонт / малярные работы</summary>
    [CategoryRoute("/uslugi/avto-moto-uslugi/kuzovnoy-remont-malyarka/")]
    BusinessAndServicesAutoMotoServicesBodyworkPainting,

    /// <summary>Автомойки / химчистки / детейлинг</summary>
    [CategoryRoute("/uslugi/avto-moto-uslugi/avtomoyki-himchistki/")]
    BusinessAndServicesAutoMotoServicesCarWashDetailing,

    /// <summary>Ремонт мото / вело / электротранспорта</summary>
    [CategoryRoute("/uslugi/avto-moto-uslugi/remont-moto-velo-elektrotransporta/")]
    BusinessAndServicesAutoMotoServicesMotoBikeEvRepair,

    /// <summary>Другие авто / мото услуги</summary>
    [CategoryRoute("/uslugi/avto-moto-uslugi/drugoe/")]
    BusinessAndServicesAutoMotoServicesOtherAutoMotoServices,

    /// <summary>Красота / здоровье</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/")]
    BusinessAndServicesBeautyHealth,

    /// <summary>Ногтевой сервис</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/nogtevoy-servis/")]
    BusinessAndServicesBeautyHealthNailServices,

    /// <summary>Уход за бровями и ресницами</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/uhod-brovi-resnitsy/")]
    BusinessAndServicesBeautyHealthBrowLashCare,

    /// <summary>Эпиляция / депиляция</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/epilyatsiya-depilyatsiya/")]
    BusinessAndServicesBeautyHealthHairRemoval,

    /// <summary>Парикмахерские услуги</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/parikmaher/")]
    BusinessAndServicesBeautyHealthHairdressingServices,

    /// <summary>Сауны / бани / SPA</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/sauny-bani-spa/")]
    BusinessAndServicesBeautyHealthSaunasBathsSpa,

    /// <summary>Услуги психолога</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/psiholog/")]
    BusinessAndServicesBeautyHealthPsychologistServices,

    /// <summary>Медицинские услуги / косметология</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/meditsina-kosmetologiya/")]
    BusinessAndServicesBeautyHealthMedicalCosmetologyServices,

    /// <summary>Тату / пирсинг</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/tatu-pirsing/")]
    BusinessAndServicesBeautyHealthTattooPiercing,

    /// <summary>Услуги стилиста / визажиста</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/stilist-vizazhist/")]
    BusinessAndServicesBeautyHealthStylistMakeupServices,

    /// <summary>Другие бьюти-услуги</summary>
    [CategoryRoute("/uslugi/krasota-zdorove/drugoe/")]
    BusinessAndServicesBeautyHealthOtherBeautyServices,

    /// <summary>Уборка / вывоз мусора / дезинфекция</summary>
    [CategoryRoute("/uslugi/uborka-vyvoz-musora/")]
    BusinessAndServicesCleaningWasteDisinfection,

    /// <summary>Уборка / клининг</summary>
    [CategoryRoute("/uslugi/uborka-vyvoz-musora/uborka-klining/")]
    BusinessAndServicesCleaningWasteDisinfectionCleaning,

    /// <summary>Химчистка / стирка</summary>
    [CategoryRoute("/uslugi/uborka-vyvoz-musora/himchistka-stirka/")]
    BusinessAndServicesCleaningWasteDisinfectionDryCleaningLaundry,

    /// <summary>Вывоз мусора / услуги ассенизатора</summary>
    [CategoryRoute("/uslugi/uborka-vyvoz-musora/vyvoz-musora-assenizator/")]
    BusinessAndServicesCleaningWasteDisinfectionWasteRemovalSewageServices,

    /// <summary>Дезинфекция / дезинсекция</summary>
    [CategoryRoute("/uslugi/uborka-vyvoz-musora/dezinfektsiya-dezinsektsiya/")]
    BusinessAndServicesCleaningWasteDisinfectionDisinfectionPestControl,

    /// <summary>Другое</summary>
    [CategoryRoute("/uslugi/uborka-vyvoz-musora/drugoe/")]
    BusinessAndServicesCleaningWasteDisinfectionOther,

    /// <summary>Бытовые услуги</summary>
    [CategoryRoute("/uslugi/bytovye-uslugi/")]
    BusinessAndServicesHouseholdServices,

    /// <summary>Реставрация / разборка / сборка мебели</summary>
    [CategoryRoute("/uslugi/bytovye-uslugi/restavratsiya-razborka-sborka-mebeli/")]
    BusinessAndServicesHouseholdServicesFurnitureRestorationAssembly,

    /// <summary>Изготовление ключей / вскрытие замков</summary>
    [CategoryRoute("/uslugi/bytovye-uslugi/izgotovlenie-klyuchey-vskrytie-zamkov/")]
    BusinessAndServicesHouseholdServicesKeyCuttingLockOpening,

    /// <summary>Пошив / ремонт одежды / обуви</summary>
    [CategoryRoute("/uslugi/bytovye-uslugi/poshiv-remont-odezhdy-obuvi/")]
    BusinessAndServicesHouseholdServicesTailoringClothingShoeRepair,

    /// <summary>Ремонт часов</summary>
    [CategoryRoute("/uslugi/bytovye-uslugi/remont-chasov/")]
    BusinessAndServicesHouseholdServicesWatchRepair,

    /// <summary>Мастер на час</summary>
    [CategoryRoute("/uslugi/bytovye-uslugi/master-na-chas/")]
    BusinessAndServicesHouseholdServicesHandyman,

    /// <summary>Другие бытовые услуги</summary>
    [CategoryRoute("/uslugi/bytovye-uslugi/drugoe/")]
    BusinessAndServicesHouseholdServicesOtherHouseholdServices,

    /// <summary>Услуги нянь / сиделок</summary>
    [CategoryRoute("/uslugi/nyani-sidelki/")]
    BusinessAndServicesNannyCaregiverServices,

    /// <summary>Продажа оборудования</summary>
    [CategoryRoute("/uslugi/oborudovanie/")]
    BusinessAndServicesEquipmentForSale,

    /// <summary>Медицинское оборудование</summary>
    [CategoryRoute("/uslugi/oborudovanie/medical_equipment/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipment,

    /// <summary>Ультразвуковое оборудование</summary>
    [CategoryRoute("/uslugi/oborudovanie/medical_equipment/ultrasound_equipment/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentUltrasoundEquipment,

    /// <summary>Электрофорез</summary>
    [CategoryRoute("/uslugi/oborudovanie/medical_equipment/electrophoresis/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentElectrophoresis,

    /// <summary>Медицинские кровати</summary>
    [CategoryRoute("/uslugi/oborudovanie/medical_equipment/medical_beds/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentMedicalBeds,

    /// <summary>Другое медицинское оборудование</summary>
    [CategoryRoute("/uslugi/oborudovanie/medical_equipment/drugoe/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentOtherMedicalEquipment,

    /// <summary>Станки</summary>
    [CategoryRoute("/uslugi/oborudovanie/stanki/")]
    BusinessAndServicesEquipmentForSaleMachineTools,

    /// <summary>Генераторы и трансформаторы</summary>
    [CategoryRoute("/uslugi/oborudovanie/generatory-transformatory/")]
    BusinessAndServicesEquipmentForSaleGeneratorsTransformers,

    /// <summary>Компрессоры</summary>
    [CategoryRoute("/uslugi/oborudovanie/kompressory/")]
    BusinessAndServicesEquipmentForSaleCompressors,

    /// <summary>Стеллажи и витрины</summary>
    [CategoryRoute("/uslugi/oborudovanie/stellazhi-vitriny/")]
    BusinessAndServicesEquipmentForSaleShelvingDisplays,

    /// <summary>Пищевое оборудование</summary>
    [CategoryRoute("/uslugi/oborudovanie/pishchevoe-oborudovanie/")]
    BusinessAndServicesEquipmentForSaleFoodEquipment,

    /// <summary>Дробилки, измельчители</summary>
    [CategoryRoute("/uslugi/oborudovanie/drobilki-izmelchiteli/")]
    BusinessAndServicesEquipmentForSaleShreddersChippers,

    /// <summary>Другое оборудование</summary>
    [CategoryRoute("/uslugi/oborudovanie/drugoe/")]
    BusinessAndServicesEquipmentForSaleOtherEquipment,

    /// <summary>Продажа бизнеса</summary>
    [CategoryRoute("/uslugi/prodazha-biznesa/")]
    BusinessAndServicesBusinessForSale,

    /// <summary>Сырьё / материалы</summary>
    [CategoryRoute("/uslugi/syre-materialy/")]
    BusinessAndServicesRawMaterials,

    /// <summary>Обслуживание / ремонт техники</summary>
    [CategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/")]
    BusinessAndServicesApplianceRepair,

    /// <summary>Ремонт и установка спутникового ТВ</summary>
    [CategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/remont-i-ustanovka-sputnikovogo-tv/")]
    BusinessAndServicesApplianceRepairSatelliteTvRepairInstall,

    /// <summary>Бытовая техника</summary>
    [CategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/bytovaya-tehnika/")]
    BusinessAndServicesApplianceRepairHomeAppliances,

    /// <summary>Мобильные телефоны / планшеты</summary>
    [CategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/mobilnye-ustroystva-telefoniya/")]
    BusinessAndServicesApplianceRepairMobilePhonesTablets,

    /// <summary>Ноутбуки / компьютерная техника</summary>
    [CategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/kompyuternaya-tehnika-igrovye-pristavki/")]
    BusinessAndServicesApplianceRepairLaptopsComputers,

    /// <summary>Фото / видео / аудио техника</summary>
    [CategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/foto-video-audio-tehnika/")]
    BusinessAndServicesApplianceRepairPhotoVideoAudioEquipment,

    /// <summary>Климатическая техника</summary>
    [CategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/klimaticheskaya-tehnika/")]
    BusinessAndServicesApplianceRepairClimateEquipment,

    /// <summary>Ремонт другой техники</summary>
    [CategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/postavka-remont-obsluzhivanie-oborudovaniya/")]
    BusinessAndServicesApplianceRepairOtherEquipmentRepair,

    /// <summary>Игровые приставки</summary>
    [CategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/igrovye-pristavki/")]
    BusinessAndServicesApplianceRepairGameConsoles,

    /// <summary>Перевозки / аренда транспорта</summary>
    [CategoryRoute("/uslugi/perevozki-arenda-transporta/")]
    BusinessAndServicesTransportVehicleRental,

    /// <summary>Прокат авто</summary>
    [CategoryRoute("/uslugi/perevozki-arenda-transporta/prokat-avto/")]
    BusinessAndServicesTransportVehicleRentalCarRental,

    /// <summary>Прокат спецтехники</summary>
    [CategoryRoute("/uslugi/perevozki-arenda-transporta/prokat-spetstehniki/")]
    BusinessAndServicesTransportVehicleRentalSpecialMachineryRental,

    /// <summary>Грузоперевозки</summary>
    [CategoryRoute("/uslugi/perevozki-arenda-transporta/gruzoperevozki/")]
    BusinessAndServicesTransportVehicleRentalFreightTransport,

    /// <summary>Пассажирские перевозки</summary>
    [CategoryRoute("/uslugi/perevozki-arenda-transporta/passazhirskie-perevozki/")]
    BusinessAndServicesTransportVehicleRentalPassengerTransport,

    /// <summary>Услуги эвакуатора</summary>
    [CategoryRoute("/uslugi/perevozki-arenda-transporta/evakuator/")]
    BusinessAndServicesTransportVehicleRentalTowTruckServices,

    /// <summary>Услуги грузчиков</summary>
    [CategoryRoute("/uslugi/perevozki-arenda-transporta/gruzchiki/")]
    BusinessAndServicesTransportVehicleRentalMoversServices,

    /// <summary>Такси / трансфер</summary>
    [CategoryRoute("/uslugi/perevozki-arenda-transporta/taksi-transfer/")]
    BusinessAndServicesTransportVehicleRentalTaxiTransfer,

    /// <summary>Трезвый водитель / перегон</summary>
    [CategoryRoute("/uslugi/perevozki-arenda-transporta/trezviy-voditel-peregon/")]
    BusinessAndServicesTransportVehicleRentalSoberDriverCarDelivery,

    /// <summary>Другие транспортные услуги</summary>
    [CategoryRoute("/uslugi/perevozki-arenda-transporta/drugoe/")]
    BusinessAndServicesTransportVehicleRentalOtherTransportServices,

    /// <summary>Прокат товаров</summary>
    [CategoryRoute("/uslugi/prokat-tovarov/")]
    BusinessAndServicesGoodsRental,

    /// <summary>Прокат инструментов и оборудования</summary>
    [CategoryRoute("/uslugi/prokat-tovarov/instrument-oborudovaniye/")]
    BusinessAndServicesGoodsRentalToolEquipmentRental,

    /// <summary>Прокат одежды</summary>
    [CategoryRoute("/uslugi/prokat-tovarov/odezhda/")]
    BusinessAndServicesGoodsRentalClothingRental,

    /// <summary>Прокат электроники</summary>
    [CategoryRoute("/uslugi/prokat-tovarov/elektronika/")]
    BusinessAndServicesGoodsRentalElectronicsRental,

    /// <summary>Прокат товаров для мероприятий</summary>
    [CategoryRoute("/uslugi/prokat-tovarov/tovary-dlya-meropriyatiy/")]
    BusinessAndServicesGoodsRentalEventGoodsRental,

    /// <summary>Прокат прочих товаров</summary>
    [CategoryRoute("/uslugi/prokat-tovarov/drugoe/")]
    BusinessAndServicesGoodsRentalOtherGoodsRental,

    /// <summary>Строительство / ремонт / отделка</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/")]
    BusinessAndServicesConstructionRepairFinishing,

    /// <summary>Cтроительные услуги</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServices,

    /// <summary>Строительство под ключ</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/pod-klyuch/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesTurnkeyConstruction,

    /// <summary>Стяжка пола</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/styazhka-pola/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesFloorScreed,

    /// <summary>Сварочные работы</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/svarochnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesWeldingWorks,

    /// <summary>Земляные работы</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/zemlyanye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesEarthworks,

    /// <summary>Кровельные работы</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/krovelnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesRoofing,

    /// <summary>Алмазное бурение / резка</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/almaznoe-burenie-rezka/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesDiamondDrillingCutting,

    /// <summary>Фундаментные работы</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/fundamentnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesFoundationWorks,

    /// <summary>Асфальтирование</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/asfaltirovanie/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesAsphalting,

    /// <summary>Кладочные работы</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/kladochnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesMasonry,

    /// <summary>Другие строительные услуги</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/drugoe_1/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesOtherConstructionServices,

    /// <summary>Архитектура / дизайн</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/dizayn-arhitektura/")]
    BusinessAndServicesConstructionRepairFinishingArchitectureDesign,

    /// <summary>Отделка / ремонт</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/otdelka-remont/")]
    BusinessAndServicesConstructionRepairFinishingFinishingRenovation,

    /// <summary>Изготовление / монтаж окон, дверей, балконов</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/okna-dveri-balkony/")]
    BusinessAndServicesConstructionRepairFinishingWindowsDoorsBalconiesInstall,

    /// <summary>Сантехника / коммуникации / отопление</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/santehnika-kommunikatsii/")]
    BusinessAndServicesConstructionRepairFinishingPlumbingUtilitiesHeating,

    /// <summary>Вентиляция / кондиционирование</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/ventilyatsiya-konditsionirovanie/")]
    BusinessAndServicesConstructionRepairFinishingVentilationAirConditioning,

    /// <summary>Электрика / электромонтаж</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/elektrika/")]
    BusinessAndServicesConstructionRepairFinishingElectricalInstallation,

    /// <summary>Готовые конструкции</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/gotovye-konstruktsii/")]
    BusinessAndServicesConstructionRepairFinishingReadyStructures,

    /// <summary>Другие услуги строительства и ремонта</summary>
    [CategoryRoute("/uslugi/stroitelstvo-otdelka-remont/drugoe/")]
    BusinessAndServicesConstructionRepairFinishingOtherConstructionRepairServices,

    /// <summary>Деловые услуги / маркетинг</summary>
    [CategoryRoute("/uslugi/delovye-uslugi/")]
    BusinessAndServicesBusinessServicesMarketing,

    /// <summary>Создание сайтов / автоматизация</summary>
    [CategoryRoute("/uslugi/delovye-uslugi/sozdanie-saytov-avtomatizatsiya/")]
    BusinessAndServicesBusinessServicesMarketingWebsitesAutomation,

    /// <summary>Полиграфия / дизайн / печать</summary>
    [CategoryRoute("/uslugi/delovye-uslugi/poligrafiya-dizayn-pechat/")]
    BusinessAndServicesBusinessServicesMarketingPrintingDesign,

    /// <summary>Наружная реклама / вывески</summary>
    [CategoryRoute("/uslugi/delovye-uslugi/naruzhnaya-reklama-vyveski/")]
    BusinessAndServicesBusinessServicesMarketingOutdoorAdvertisingSigns,

    /// <summary>Маркетинговые услуги</summary>
    [CategoryRoute("/uslugi/delovye-uslugi/marketing/")]
    BusinessAndServicesBusinessServicesMarketingMarketingServices,

    /// <summary>Другие деловые услуги</summary>
    [CategoryRoute("/uslugi/delovye-uslugi/drugoe/")]
    BusinessAndServicesBusinessServicesMarketingOtherBusinessServices,

    /// <summary>Образование / курсы / репетиторство / спорт</summary>
    [CategoryRoute("/uslugi/obrazovanie/")]
    BusinessAndServicesEducationCoursesTutoringSport,

    /// <summary>Языковые курсы</summary>
    [CategoryRoute("/uslugi/obrazovanie/yazykovye-kursy/")]
    BusinessAndServicesEducationCoursesTutoringSportLanguageCourses,

    /// <summary>Репетиторы</summary>
    [CategoryRoute("/uslugi/obrazovanie/repetitory/")]
    BusinessAndServicesEducationCoursesTutoringSportTutors,

    /// <summary>IT курсы</summary>
    [CategoryRoute("/uslugi/obrazovanie/it-kursy/")]
    BusinessAndServicesEducationCoursesTutoringSportItCourses,

    /// <summary>Уроки музыки</summary>
    [CategoryRoute("/uslugi/obrazovanie/uroki-muzyki/")]
    BusinessAndServicesEducationCoursesTutoringSportMusicLessons,

    /// <summary>Спортивные секции / танцы</summary>
    [CategoryRoute("/uslugi/obrazovanie/sportivnye-sektsii-tantsy/")]
    BusinessAndServicesEducationCoursesTutoringSportSportsClassesDance,

    /// <summary>Автошколы / автоинструкторы</summary>
    [CategoryRoute("/uslugi/obrazovanie/avtoshkoly-avtoinstruktory/")]
    BusinessAndServicesEducationCoursesTutoringSportDrivingSchoolsInstructors,

    /// <summary>Другие услуги образования</summary>
    [CategoryRoute("/uslugi/obrazovanie/drugoe/")]
    BusinessAndServicesEducationCoursesTutoringSportOtherEducationServices,

    /// <summary>Бухгалтерские / финансовые услуги</summary>
    [CategoryRoute("/uslugi/finansovye-uslugi/")]
    BusinessAndServicesAccountingFinancialServices,

    /// <summary>Услуги для животных</summary>
    [CategoryRoute("/uslugi/uslugi-dlya-zhivotnyh/")]
    BusinessAndServicesPetServices,

    /// <summary>Услуги перевода / набор текста</summary>
    [CategoryRoute("/uslugi/uslugi-perevodchikov-nabor-teksta/")]
    BusinessAndServicesTranslationTypingServices,

    /// <summary>Организация мероприятий / фото / видео</summary>
    [CategoryRoute("/uslugi/razvlechenie-foto-video/")]
    BusinessAndServicesEventsPhotoVideo,

    /// <summary>Организация мероприятий</summary>
    [CategoryRoute("/uslugi/razvlechenie-foto-video/organizatsiya-meropriyatiy/")]
    BusinessAndServicesEventsPhotoVideoEventOrganization,

    /// <summary>Фото / видео услуги</summary>
    [CategoryRoute("/uslugi/razvlechenie-foto-video/foto-video/")]
    BusinessAndServicesEventsPhotoVideoPhotoVideoServices,

    /// <summary>Кулинарные услуги</summary>
    [CategoryRoute("/uslugi/razvlechenie-foto-video/kulinarnye-uslugi/")]
    BusinessAndServicesEventsPhotoVideoCookingServices,

    /// <summary>Другие услуги для мероприятий</summary>
    [CategoryRoute("/uslugi/razvlechenie-foto-video/drugoe/")]
    BusinessAndServicesEventsPhotoVideoOtherEventServices,

    /// <summary>Туризм</summary>
    [CategoryRoute("/uslugi/turizm/")]
    BusinessAndServicesTourism,

    /// <summary>Горящий туры / Тур пакет</summary>
    [CategoryRoute("/uslugi/turizm/goryashchiy-tury-pakety/")]
    BusinessAndServicesTourismLastMinuteToursPackages,

    /// <summary>Внутренний туризм</summary>
    [CategoryRoute("/uslugi/turizm/vnutrenniy-turizm/")]
    BusinessAndServicesTourismDomesticTourism,

    /// <summary>Оформление виз / иммиграция</summary>
    [CategoryRoute("/uslugi/turizm/vizy-immigratsiya/")]
    BusinessAndServicesTourismVisaImmigrationServices,

    /// <summary>Гиды / экскурсоводы</summary>
    [CategoryRoute("/uslugi/turizm/gidy-ekskursovody/")]
    BusinessAndServicesTourismTourGuides,

    /// <summary>Паломничество</summary>
    [CategoryRoute("/uslugi/turizm/palomnichestvo/")]
    BusinessAndServicesTourismPilgrimage,

    /// <summary>Другое</summary>
    [CategoryRoute("/uslugi/turizm/drugoe/")]
    BusinessAndServicesTourismOther,

    /// <summary>Юридические услуги</summary>
    [CategoryRoute("/uslugi/yuridicheskie-uslugi/")]
    BusinessAndServicesLegalServices,

    /// <summary>Доставка еды</summary>
    [CategoryRoute("/uslugi/dostavka-edy/")]
    BusinessAndServicesFoodDelivery,

    /// <summary>Спортивные комплексы</summary>
    [CategoryRoute("/uslugi/sportivnye-kompleksy/")]
    BusinessAndServicesSportsComplexes,

    /// <summary>Прочие услуги</summary>
    [CategoryRoute("/uslugi/prochie-usligi/")]
    BusinessAndServicesOtherServices,

    /// <summary>Детский мир</summary>
    [CategoryRoute("/detskiy-mir/")]
    KidsWorld,

    /// <summary>Детская одежда</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/")]
    KidsWorldKidsClothing,

    /// <summary>Одежда для мальчиков</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/")]
    KidsWorldKidsClothingBoysClothing,

    /// <summary>Верхняя одежда</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/outerwear/")]
    KidsWorldKidsClothingBoysClothingOuterwear,

    /// <summary>Брюки и шорты</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/trousers_and_shorts/")]
    KidsWorldKidsClothingBoysClothingTrousersAndShorts,

    /// <summary>Комбинезоны</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/jumpsuit/")]
    KidsWorldKidsClothingBoysClothingJumpsuits,

    /// <summary>Свитеры и толстовки</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/sweaters_and_hoodies/")]
    KidsWorldKidsClothingBoysClothingSweatersHoodies,

    /// <summary>Футболки и майки</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/t-shirts/")]
    KidsWorldKidsClothingBoysClothingTShirtsTankTops,

    /// <summary>Рубашки</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/shirts/")]
    KidsWorldKidsClothingBoysClothingShirts,

    /// <summary>Пиджаки и костюмы</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/jackets_and_suits/")]
    KidsWorldKidsClothingBoysClothingBlazersSuits,

    /// <summary>Белье и домашняя одежда</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/linen_and_home_clothes/")]
    KidsWorldKidsClothingBoysClothingUnderwearLoungewear,

    /// <summary>Пляжная одежда</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/beachwear/")]
    KidsWorldKidsClothingBoysClothingBeachwear,

    /// <summary>Аксессуары</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/accessories/")]
    KidsWorldKidsClothingBoysClothingAccessories,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/other/")]
    KidsWorldKidsClothingBoysClothingOther,

    /// <summary>Одежда для девочек</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/")]
    KidsWorldKidsClothingGirlsClothing,

    /// <summary>Верхняя одежда</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/outerwear_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingOuterwear,

    /// <summary>Платья и юбки</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/dresses_and_trousers_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingDressesSkirts,

    /// <summary>Брюки и шорты</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/trousers_and_shortskids_girls/")]
    KidsWorldKidsClothingGirlsClothingTrousersAndShorts,

    /// <summary>Комбинезоны</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/jumpsuit_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingJumpsuits,

    /// <summary>Свитеры и толстовки</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/sweaters_and_hoodies_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingSweatersHoodies,

    /// <summary>Футболки и топы</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/t-shirts_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingTShirtsTops,

    /// <summary>Блузки и рубашки</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/blouses_and_shirts_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBlousesShirts,

    /// <summary>Пиджаки и костюмы</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/jackets_and_suits_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBlazersSuits,

    /// <summary>Бельё и домашняя одежда</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/underwear_and_home_clothes_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingUnderwearAndLoungewear,

    /// <summary>Пляжная одежда</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/beachwear_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBeachwear,

    /// <summary>Аксессуары</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/accessories_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingAccessories,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/other_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingOther,

    /// <summary>Одежда для новорожденных</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/")]
    KidsWorldKidsClothingNewbornClothing,

    /// <summary>Комбинезоны</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/jumpsuit_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingJumpsuits,

    /// <summary>Комплекты</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/sets_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingSets,

    /// <summary>Слипы и боди</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/slips_and_bodysuits/")]
    KidsWorldKidsClothingNewbornClothingSleepsuitsBodysuits,

    /// <summary>Верхняя одежда</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/outerwear_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingOuterwear,

    /// <summary>Конверт на выписку</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/envelope_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingNewbornSwaddleEnvelopes,

    /// <summary>Аксессуары</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/accessories_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingAccessories,

    /// <summary>Сапоги</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/boots_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingHighBoots,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/other_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingOther,

    /// <summary>Детская обувь</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/")]
    KidsWorldKidsShoes,

    /// <summary>Обувь для девочек</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/")]
    KidsWorldKidsShoesGirlsShoes,

    /// <summary>Кроссовки и кеды</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sneakers_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSneakers,

    /// <summary>Сапоги и ботинки</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/boots_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesBootsAndAnkleBoots,

    /// <summary>Туфли и босоножки</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesShoesAndSandals,

    /// <summary>Сандалии и сланцы</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sandals_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSandalsFlipFlops,

    /// <summary>Спортивная обувь</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sport_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSportsShoes,

    /// <summary>Домашняя обувь</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/home_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesHomeFootwear,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/other_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesOther,

    /// <summary>Обувь для мальчиков</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/")]
    KidsWorldKidsShoesBoysShoes,

    /// <summary>Сапоги</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/boots_kids_boys/")]
    KidsWorldKidsShoesBoysShoesHighBoots,

    /// <summary>Ботинки и туфли</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesShoesAndBoots,

    /// <summary>Кроссовки и кеды</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sneakers_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSneakers,

    /// <summary>Сандалии и сланцы</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sandals_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSandalsFlipFlops,

    /// <summary>Спортивная обувь</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sport_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSportsShoes,

    /// <summary>Домашняя обувь</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/home_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesHomeFootwear,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/other_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesOther,

    /// <summary>Обувь для малышей</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/")]
    KidsWorldKidsShoesBabyShoes,

    /// <summary>Сапоги</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/boots_kids_baby/")]
    KidsWorldKidsShoesBabyShoesHighBoots,

    /// <summary>Ботинки</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/shoes_kids_baby/")]
    KidsWorldKidsShoesBabyShoesBoots,

    /// <summary>Сандалии и сланцы</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/sandals_kids_baby/")]
    KidsWorldKidsShoesBabyShoesSandalsFlipFlops,

    /// <summary>Кроссовки и кеды для малышей</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/sneakers_kids_baby_shoes/")]
    KidsWorldKidsShoesBabyShoesBabySneakers,

    /// <summary>Пинетки</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/pinets_kids_baby/")]
    KidsWorldKidsShoesBabyShoesBabyBooties,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/others_kids_baby_shoes/")]
    KidsWorldKidsShoesBabyShoesOther,

    /// <summary>Детские коляски</summary>
    [CategoryRoute("/detskiy-mir/detskie-kolyaski/")]
    KidsWorldStrollers,

    /// <summary>Обычные коляски</summary>
    [CategoryRoute("/detskiy-mir/detskie-kolyaski/simple_strollers/")]
    KidsWorldStrollersRegularStrollers,

    /// <summary>Коляски-трансформеры</summary>
    [CategoryRoute("/detskiy-mir/detskie-kolyaski/transformer_strollers/")]
    KidsWorldStrollersConvertibleStrollers,

    /// <summary>Коляски-люльки</summary>
    [CategoryRoute("/detskiy-mir/detskie-kolyaski/basinnet_strollers/")]
    KidsWorldStrollersPramStrollers,

    /// <summary>Коляски для двойни</summary>
    [CategoryRoute("/detskiy-mir/detskie-kolyaski/twin_strollers/")]
    KidsWorldStrollersTwinStrollers,

    /// <summary>Аксессуары и комплектующие</summary>
    [CategoryRoute("/detskiy-mir/detskie-kolyaski/accessories_strollers/")]
    KidsWorldStrollersAccessoriesAndComponents,

    /// <summary>Детские автокресла</summary>
    [CategoryRoute("/detskiy-mir/detskie-avtokresla/")]
    KidsWorldCarSeats,

    /// <summary>Детская мебель</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/")]
    KidsWorldKidsFurniture,

    /// <summary>Манежи для детей</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/manej_kids_furniture/")]
    KidsWorldKidsFurniturePlaypens,

    /// <summary>Детские кровати и колыбели</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/cradles_kids_furniture/")]
    KidsWorldKidsFurnitureCribsCradles,

    /// <summary>Детские столы и стулья</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/seats_chairs_kids_furniture/")]
    KidsWorldKidsFurnitureKidsTablesChairs,

    /// <summary>Детские гарнитуры</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/headsets_kids_furniture/")]
    KidsWorldKidsFurnitureKidsHeadsets,

    /// <summary>Комплекты детской мебели</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/complect_kids_furniture/")]
    KidsWorldKidsFurnitureKidsFurnitureSets,

    /// <summary>Детские матрасы</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/mattress_kids_furniture/")]
    KidsWorldKidsFurnitureKidsMattresses,

    /// <summary>Детские шезлонги</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/lounge_kids_furniture/")]
    KidsWorldKidsFurnitureBabyBouncers,

    /// <summary>Детские шкафы</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/closets_kids_furniture/")]
    KidsWorldKidsFurnitureKidsWardrobes,

    /// <summary>Детские кресла</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/seats_kids_furniture/")]
    KidsWorldKidsFurnitureKidsChairs,

    /// <summary>Детские комоды</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/dressers_kids_furniture/")]
    KidsWorldKidsFurnitureKidsDressers,

    /// <summary>Бортики на кровать</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/bumpers_kids_furniture/")]
    KidsWorldKidsFurnitureCribBumpers,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/detskaya-mebel/others_kids_furniture/")]
    KidsWorldKidsFurnitureOther,

    /// <summary>Игрушки</summary>
    [CategoryRoute("/detskiy-mir/igrushki/")]
    KidsWorldToys,

    /// <summary>Конструкторы</summary>
    [CategoryRoute("/detskiy-mir/igrushki/constructors_toys/")]
    KidsWorldToysConstructionToys,

    /// <summary>Куклы и аксессуары</summary>
    [CategoryRoute("/detskiy-mir/igrushki/barbie_accessories_toys/")]
    KidsWorldToysDollsAccessories,

    /// <summary>Погремушки и прорезыватели</summary>
    [CategoryRoute("/detskiy-mir/igrushki/rattles_toys/")]
    KidsWorldToysRattlesTeethers,

    /// <summary>Мягкие игрушки</summary>
    [CategoryRoute("/detskiy-mir/igrushki/soft_toys/")]
    KidsWorldToysPlushToys,

    /// <summary>Машинки и техника</summary>
    [CategoryRoute("/detskiy-mir/igrushki/cars_toys/")]
    KidsWorldToysToyCarsVehicles,

    /// <summary>Товары для творчества</summary>
    [CategoryRoute("/detskiy-mir/igrushki/creator_toys/")]
    KidsWorldToysCraftSupplies,

    /// <summary>Игрушечное оружие</summary>
    [CategoryRoute("/detskiy-mir/igrushki/weapons_toys/")]
    KidsWorldToysToyWeapons,

    /// <summary>Игрушки для малышей (развивающие)</summary>
    [CategoryRoute("/detskiy-mir/igrushki/developing_toys/")]
    KidsWorldToysBabyToysEducational,

    /// <summary>Пазлы и головоломки</summary>
    [CategoryRoute("/detskiy-mir/igrushki/puzzles_toys/")]
    KidsWorldToysPuzzles,

    /// <summary>Настольные игры</summary>
    [CategoryRoute("/detskiy-mir/igrushki/table_toys/")]
    KidsWorldToysBoardGames,

    /// <summary>Игровые фигурки</summary>
    [CategoryRoute("/detskiy-mir/igrushki/figures_toys/")]
    KidsWorldToysActionFigures,

    /// <summary>Роботы и трансформеры</summary>
    [CategoryRoute("/detskiy-mir/igrushki/robots_toys/")]
    KidsWorldToysRobotsTransformers,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/igrushki/others_toys/")]
    KidsWorldToysOther,

    /// <summary>Детский транспорт</summary>
    [CategoryRoute("/detskiy-mir/detskiy-transport/")]
    KidsWorldKidsTransport,

    /// <summary>Детские самокаты</summary>
    [CategoryRoute("/detskiy-mir/detskiy-transport/scooters_children/")]
    KidsWorldKidsTransportKidsScooters,

    /// <summary>Детские велосипеды и беговелы</summary>
    [CategoryRoute("/detskiy-mir/detskiy-transport/bicycles_children/")]
    KidsWorldKidsTransportKidsBikesBalanceBikes,

    /// <summary>Детские электромобили</summary>
    [CategoryRoute("/detskiy-mir/detskiy-transport/electro_children/")]
    KidsWorldKidsTransportKidsElectricCars,

    /// <summary>Детские ролики</summary>
    [CategoryRoute("/detskiy-mir/detskiy-transport/rollers_children/")]
    KidsWorldKidsTransportKidsRollerSkates,

    /// <summary>Детские ходунки</summary>
    [CategoryRoute("/detskiy-mir/detskiy-transport/walkers_children/")]
    KidsWorldKidsTransportBabyWalkers,

    /// <summary>Запчасти и аксессуары</summary>
    [CategoryRoute("/detskiy-mir/detskiy-transport/parts_children/")]
    KidsWorldKidsTransportPartsAndAccessories,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/detskiy-transport/others_children_transport/")]
    KidsWorldKidsTransportOther,

    /// <summary>Кормление</summary>
    [CategoryRoute("/detskiy-mir/kormlenie/")]
    KidsWorldFeeding,

    /// <summary>Детское питание</summary>
    [CategoryRoute("/detskiy-mir/kormlenie/baby_food/")]
    KidsWorldFeedingBabyFood,

    /// <summary>Детские витамины</summary>
    [CategoryRoute("/detskiy-mir/kormlenie/kids_vitamins/")]
    KidsWorldFeedingKidsVitamins,

    /// <summary>Молокоотсосы</summary>
    [CategoryRoute("/detskiy-mir/kormlenie/breast_pumps/")]
    KidsWorldFeedingBreastPumps,

    /// <summary>Детские бутылочки и соски</summary>
    [CategoryRoute("/detskiy-mir/kormlenie/baby_bottles_and_nipples/")]
    KidsWorldFeedingBabyBottlesPacifiers,

    /// <summary>Подогреватель для бутылочек и стерилизатор</summary>
    [CategoryRoute("/detskiy-mir/kormlenie/bottle_warmer_sterilizer/")]
    KidsWorldFeedingBottleWarmersSterilizers,

    /// <summary>Детская посуда</summary>
    [CategoryRoute("/detskiy-mir/kormlenie/kids_tableware/")]
    KidsWorldFeedingKidsTableware,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/kormlenie/others_children_feeding/")]
    KidsWorldFeedingOther,

    /// <summary>Товары для школьников</summary>
    [CategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/")]
    KidsWorldSchoolSupplies,

    /// <summary>Школьные рюкзаки</summary>
    [CategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_backpacks/")]
    KidsWorldSchoolSuppliesSchoolBackpacks,

    /// <summary>Школьная канцелярия</summary>
    [CategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_stationery/")]
    KidsWorldSchoolSuppliesSchoolStationery,

    /// <summary>Товары для рисования</summary>
    [CategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/drawing_supplies/")]
    KidsWorldSchoolSuppliesDrawingSupplies,

    /// <summary>Школьные учебники и учебные пособия</summary>
    [CategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_textbooks_and_study_guides/")]
    KidsWorldSchoolSuppliesSchoolTextbooks,

    /// <summary>Другое</summary>
    [CategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/others_goods_for_school/")]
    KidsWorldSchoolSuppliesOther,

    /// <summary>Прочие детские товары</summary>
    [CategoryRoute("/detskiy-mir/prochie-detskie-tovary/")]
    KidsWorldOtherKidsGoods,

    /// <summary>Животные</summary>
    [CategoryRoute("/zhivotnye/")]
    Animals,

    /// <summary>Собаки</summary>
    [CategoryRoute("/zhivotnye/sobaki/")]
    AnimalsDogs,

    /// <summary>Кошки</summary>
    [CategoryRoute("/zhivotnye/koshki/")]
    AnimalsCats,

    /// <summary>Аквариумистика</summary>
    [CategoryRoute("/zhivotnye/akvariumnye-rybki/")]
    AnimalsAquaristics,

    /// <summary>Птицы</summary>
    [CategoryRoute("/zhivotnye/ptitsy/")]
    AnimalsBirds,

    /// <summary>Грызуны</summary>
    [CategoryRoute("/zhivotnye/gryzuny/")]
    AnimalsRodents,

    /// <summary>Сельхоз животные</summary>
    [CategoryRoute("/zhivotnye/selskohozyaystvennye-zhivotnye/")]
    AnimalsFarmAnimals,

    /// <summary>Зоотовары</summary>
    [CategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/")]
    AnimalsPetSupplies,

    /// <summary>Корм для животных</summary>
    [CategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_food/")]
    AnimalsPetSuppliesPetFood,

    /// <summary>Переноски для животных</summary>
    [CategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_carriers/")]
    AnimalsPetSuppliesPetCarriers,

    /// <summary>Домик для животных</summary>
    [CategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_house/")]
    AnimalsPetSuppliesPetHouses,

    /// <summary>Одежда для животных</summary>
    [CategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_clothing/")]
    AnimalsPetSuppliesPetClothing,

    /// <summary>Другое</summary>
    [CategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_others/")]
    AnimalsPetSuppliesOther,

    /// <summary>Вязка</summary>
    [CategoryRoute("/zhivotnye/vyazka/")]
    AnimalsBreeding,

    /// <summary>Бюро находок</summary>
    [CategoryRoute("/zhivotnye/byuro-nahodok/")]
    AnimalsLostAndFound,

    /// <summary>Другие животные</summary>
    [CategoryRoute("/zhivotnye/drugie-zhivotnye/")]
    AnimalsOtherAnimals,

    /// <summary>Животные даром</summary>
    [CategoryRoute("/zhivotnye/zhivotnye-darom/")]
    AnimalsFreeAnimals,

    /// <summary>Работа</summary>
    [CategoryRoute("/rabota/")]
    Jobs,

    /// <summary>Розничная торговля / Продажи</summary>
    [CategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/")]
    JobsRetailSales,

    /// <summary>Оператор / менеджер по продажам</summary>
    [CategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/operator-menedzher-prodazh/")]
    JobsRetailSalesSalesOperatorManager,

    /// <summary>Продавец-консультант</summary>
    [CategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/prodavec-konsultant/")]
    JobsRetailSalesSalesConsultant,

    /// <summary>Кассир</summary>
    [CategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/kassir/")]
    JobsRetailSalesCashier,

    /// <summary>Торговый представитель</summary>
    [CategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/torgoviy-predstavitel/")]
    JobsRetailSalesSalesRepresentative,

    /// <summary>Менеджер магазина / супервайзер</summary>
    [CategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/menedzher-supervayzer/")]
    JobsRetailSalesStoreManagerSupervisor,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/drugoe/")]
    JobsRetailSalesOther,

    /// <summary>Транспорт / логистика / склад</summary>
    [CategoryRoute("/rabota/transport-logistika/")]
    JobsTransportLogisticsWarehouse,

    /// <summary>Водитель</summary>
    [CategoryRoute("/rabota/transport-logistika/voditel/")]
    JobsTransportLogisticsWarehouseDriver,

    /// <summary>Курьер</summary>
    [CategoryRoute("/rabota/transport-logistika/kurer/")]
    JobsTransportLogisticsWarehouseCourier,

    /// <summary>Таксист</summary>
    [CategoryRoute("/rabota/transport-logistika/taksist/")]
    JobsTransportLogisticsWarehouseTaxiDriver,

    /// <summary>Экспедитор</summary>
    [CategoryRoute("/rabota/transport-logistika/ekspeditor/")]
    JobsTransportLogisticsWarehouseFreightForwarder,

    /// <summary>Диспетчер / логист</summary>
    [CategoryRoute("/rabota/transport-logistika/dispetcher/")]
    JobsTransportLogisticsWarehouseDispatcherLogistician,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/transport-logistika/drugoe/")]
    JobsTransportLogisticsWarehouseOther,

    /// <summary>Строительство</summary>
    [CategoryRoute("/rabota/stroitelstvo/")]
    JobsConstruction,

    /// <summary>Сантехник</summary>
    [CategoryRoute("/rabota/stroitelstvo/santekhnik/")]
    JobsConstructionPlumber,

    /// <summary>Маляр-штукатур</summary>
    [CategoryRoute("/rabota/stroitelstvo/malyar-shtukatur/")]
    JobsConstructionPainterPlasterer,

    /// <summary>Электрик</summary>
    [CategoryRoute("/rabota/stroitelstvo/elektrik/")]
    JobsConstructionElectrician,

    /// <summary>Сварщик</summary>
    [CategoryRoute("/rabota/stroitelstvo/svarshchik/")]
    JobsConstructionWelder,

    /// <summary>Разнорабочий / подсобник</summary>
    [CategoryRoute("/rabota/stroitelstvo/raznorabochiy-podsobnik/")]
    JobsConstructionLaborerHelper,

    /// <summary>Инженер</summary>
    [CategoryRoute("/rabota/stroitelstvo/inzhener/")]
    JobsConstructionEngineer,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/stroitelstvo/drugoe/")]
    JobsConstructionOther,

    /// <summary>Бары / рестораны</summary>
    [CategoryRoute("/rabota/bary-restorany-razvlecheniya/")]
    JobsBarsRestaurants,

    /// <summary>Шеф-повар / повар</summary>
    [CategoryRoute("/rabota/bary-restorany-razvlecheniya/povar/")]
    JobsBarsRestaurantsChefCook,

    /// <summary>Официант</summary>
    [CategoryRoute("/rabota/bary-restorany-razvlecheniya/oficiant/")]
    JobsBarsRestaurantsWaiter,

    /// <summary>Бармен / бариста</summary>
    [CategoryRoute("/rabota/bary-restorany-razvlecheniya/barmen-barista/")]
    JobsBarsRestaurantsBartenderBarista,

    /// <summary>Шашлычник / мангальщик / фаст фуд</summary>
    [CategoryRoute("/rabota/bary-restorany-razvlecheniya/shashlychnik-mangalshchik-fast-fud/")]
    JobsBarsRestaurantsGrillCookFastFood,

    /// <summary>Уборщица / посудомойщица</summary>
    [CategoryRoute("/rabota/bary-restorany-razvlecheniya/uborshchica/")]
    JobsBarsRestaurantsCleanerDishwasher,

    /// <summary>Пекарь / кондитер</summary>
    [CategoryRoute("/rabota/bary-restorany-razvlecheniya/pekar-konditer/")]
    JobsBarsRestaurantsBakerPastryChef,

    /// <summary>Администратор / менеджер</summary>
    [CategoryRoute("/rabota/bary-restorany-razvlecheniya/administrator-restorana/")]
    JobsBarsRestaurantsAdministratorManager,

    /// <summary>Кассир</summary>
    [CategoryRoute("/rabota/bary-restorany-razvlecheniya/kassir/")]
    JobsBarsRestaurantsCashier,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/bary-restorany-razvlecheniya/drugoe/")]
    JobsBarsRestaurantsOther,

    /// <summary>Юриспруденция / бухгалтерия / финансы</summary>
    [CategoryRoute("/rabota/yurisprudentsiya-i-buhgalteriya/")]
    JobsLawAccountingFinance,

    /// <summary>Охрана / безопасность</summary>
    [CategoryRoute("/rabota/ohrana-bezopasnost/")]
    JobsSecurity,

    /// <summary>Домашний персонал</summary>
    [CategoryRoute("/rabota/domashniy-personal/")]
    JobsDomesticStaff,

    /// <summary>Няня / сиделка</summary>
    [CategoryRoute("/rabota/domashniy-personal/nyanya/")]
    JobsDomesticStaffNannyCaregiver,

    /// <summary>Домработница</summary>
    [CategoryRoute("/rabota/domashniy-personal/domrabotnica/")]
    JobsDomesticStaffHousekeeper,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/domashniy-personal/drugoe/")]
    JobsDomesticStaffOther,

    /// <summary>Красота / фитнес / спорт</summary>
    [CategoryRoute("/rabota/krasota-fitnes-sport/")]
    JobsBeautyFitnessSport,

    /// <summary>Мастер маникюра и педикюра</summary>
    [CategoryRoute("/rabota/krasota-fitnes-sport/master-manikyura-pedikyura/")]
    JobsBeautyFitnessSportManicurePedicureMaster,

    /// <summary>Парикмахер</summary>
    [CategoryRoute("/rabota/krasota-fitnes-sport/parikmakher/")]
    JobsBeautyFitnessSportHairdresser,

    /// <summary>Лешмейкер / бровист</summary>
    [CategoryRoute("/rabota/krasota-fitnes-sport/leshmeyker-brovist/")]
    JobsBeautyFitnessSportLashBrowArtist,

    /// <summary>Стилист</summary>
    [CategoryRoute("/rabota/krasota-fitnes-sport/stilist/")]
    JobsBeautyFitnessSportStylist,

    /// <summary>Администратор</summary>
    [CategoryRoute("/rabota/krasota-fitnes-sport/administrator/")]
    JobsBeautyFitnessSportAdministrator,

    /// <summary>Косметолог</summary>
    [CategoryRoute("/rabota/krasota-fitnes-sport/kosmetolog/")]
    JobsBeautyFitnessSportCosmetologist,

    /// <summary>Тренер / массажист</summary>
    [CategoryRoute("/rabota/krasota-fitnes-sport/trener-massazhist/")]
    JobsBeautyFitnessSportTrainerMasseur,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/krasota-fitnes-sport/drugoe/")]
    JobsBeautyFitnessSportOther,

    /// <summary>Туризм / гостиницы / развлечения</summary>
    [CategoryRoute("/rabota/turizm-otdyh-razvlecheniya/")]
    JobsTourismHotelsEntertainment,

    /// <summary>Горничная</summary>
    [CategoryRoute("/rabota/turizm-otdyh-razvlecheniya/gornichnaya/")]
    JobsTourismHotelsEntertainmentHousemaid,

    /// <summary>Туроператор / менеджер по туризму</summary>
    [CategoryRoute("/rabota/turizm-otdyh-razvlecheniya/turoperator/")]
    JobsTourismHotelsEntertainmentTourOperatorManager,

    /// <summary>Администратор</summary>
    [CategoryRoute("/rabota/turizm-otdyh-razvlecheniya/administrator/")]
    JobsTourismHotelsEntertainmentAdministrator,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/turizm-otdyh-razvlecheniya/drugoe/")]
    JobsTourismHotelsEntertainmentOther,

    /// <summary>Образование</summary>
    [CategoryRoute("/rabota/obrazovanie/")]
    JobsEducation,

    /// <summary>Преподаватель / учитель / педагог</summary>
    [CategoryRoute("/rabota/obrazovanie/prepodavatel-uchitel-pedagog/")]
    JobsEducationTeacher,

    /// <summary>Воспитатель детского сада</summary>
    [CategoryRoute("/rabota/obrazovanie/vospitatel-detskogo-sada/")]
    JobsEducationKindergartenTeacher,

    /// <summary>Репетитор</summary>
    [CategoryRoute("/rabota/obrazovanie/repetitor/")]
    JobsEducationTutor,

    /// <summary>Администратор</summary>
    [CategoryRoute("/rabota/obrazovanie/administrator/")]
    JobsEducationAdministrator,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/obrazovanie/drugoe/")]
    JobsEducationOther,

    /// <summary>Культура / искусство</summary>
    [CategoryRoute("/rabota/kultura-iskusstvo/")]
    JobsCultureArt,

    /// <summary>Медицина / фармация</summary>
    [CategoryRoute("/rabota/meditsina-farmatsiya/")]
    JobsMedicinePharmacy,

    /// <summary>Медсестра / медбрат</summary>
    [CategoryRoute("/rabota/meditsina-farmatsiya/medsestra-medbrat/")]
    JobsMedicinePharmacyNurse,

    /// <summary>Фармацевт</summary>
    [CategoryRoute("/rabota/meditsina-farmatsiya/farmacevt/")]
    JobsMedicinePharmacyPharmacist,

    /// <summary>Врач</summary>
    [CategoryRoute("/rabota/meditsina-farmatsiya/vrach/")]
    JobsMedicinePharmacyDoctor,

    /// <summary>Стоматолог</summary>
    [CategoryRoute("/rabota/meditsina-farmatsiya/stomatolog/")]
    JobsMedicinePharmacyDentist,

    /// <summary>Санитарка</summary>
    [CategoryRoute("/rabota/meditsina-farmatsiya/sanitarka/")]
    JobsMedicinePharmacyOrderly,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/meditsina-farmatsiya/drugoe/")]
    JobsMedicinePharmacyOther,

    /// <summary>ИТ / телеком / компьютеры</summary>
    [CategoryRoute("/rabota/it-telekom-kompyutery/")]
    JobsItTelecomComputers,

    /// <summary>Оператор колл центра</summary>
    [CategoryRoute("/rabota/it-telekom-kompyutery/operator/")]
    JobsItTelecomComputersCallCenterOperator,

    /// <summary>Программист / разработчик</summary>
    [CategoryRoute("/rabota/it-telekom-kompyutery/programmist-razrabotchik/")]
    JobsItTelecomComputersProgrammerDeveloper,

    /// <summary>Дизайнер</summary>
    [CategoryRoute("/rabota/it-telekom-kompyutery/dizayner/")]
    JobsItTelecomComputersDesigner,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/it-telekom-kompyutery/drugoe/")]
    JobsItTelecomComputersOther,

    /// <summary>Недвижимость</summary>
    [CategoryRoute("/rabota/nedvizhimost/")]
    JobsRealEstate,

    /// <summary>Маркетинг / реклама / дизайн</summary>
    [CategoryRoute("/rabota/marketing-reklama-dizayn/")]
    JobsMarketingAdvertisingDesign,

    /// <summary>SMM / контент-менеджер / таргетолог</summary>
    [CategoryRoute("/rabota/marketing-reklama-dizayn/smm-targetolog-kontent/")]
    JobsMarketingAdvertisingDesignSmmContentManagerTargeting,

    /// <summary>Дизайнер / видеомонтажер</summary>
    [CategoryRoute("/rabota/marketing-reklama-dizayn/dizayner-videomontazher/")]
    JobsMarketingAdvertisingDesignDesignerVideoEditor,

    /// <summary>Мобилограф</summary>
    [CategoryRoute("/rabota/marketing-reklama-dizayn/mobilograf/")]
    JobsMarketingAdvertisingDesignMobileVideographer,

    /// <summary>Маркетолог</summary>
    [CategoryRoute("/rabota/marketing-reklama-dizayn/marketolog/")]
    JobsMarketingAdvertisingDesignMarketer,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/marketing-reklama-dizayn/drugoe/")]
    JobsMarketingAdvertisingDesignOther,

    /// <summary>Производство / энергетика</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/")]
    JobsManufacturingEnergy,

    /// <summary>Энергетик</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/energetik/")]
    JobsManufacturingEnergyPowerEngineer,

    /// <summary>Токарь</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/tokar/")]
    JobsManufacturingEnergyTurner,

    /// <summary>Мастер по мебели / дереву</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/master-mebeli/")]
    JobsManufacturingEnergyFurnitureWoodworkMaster,

    /// <summary>Швея / портной / закройщик</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/shveya-portnoy/")]
    JobsManufacturingEnergySeamstressTailorCutter,

    /// <summary>Разнорабочий</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/raznorabochiy/")]
    JobsManufacturingEnergyLaborer,

    /// <summary>Конструктор / технолог</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/konstruktor-tekhnolog/")]
    JobsManufacturingEnergyDesignerTechnologist,

    /// <summary>Маляр</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/malyar/")]
    JobsManufacturingEnergyPainter,

    /// <summary>Слесарь</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/slesar/")]
    JobsManufacturingEnergyLocksmith,

    /// <summary>Сборщик</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/sborshchik/")]
    JobsManufacturingEnergyAssembler,

    /// <summary>Механик</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/mekhanik/")]
    JobsManufacturingEnergyMechanic,

    /// <summary>Сварщик</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/svarshchik/")]
    JobsManufacturingEnergyWelder,

    /// <summary>Другое</summary>
    [CategoryRoute("/rabota/proizvodstvo-energetika/drugoe/")]
    JobsManufacturingEnergyOther,

    /// <summary>Менеджмент / Управление персоналом / HR / офис</summary>
    [CategoryRoute("/rabota/cekretariat-aho/")]
    JobsManagementHrOffice,

    /// <summary>Автосервис</summary>
    [CategoryRoute("/rabota/avtoservis/")]
    JobsCarService,

    /// <summary>Сервис / быт / клининг</summary>
    [CategoryRoute("/rabota/servis-i-byt/")]
    JobsServiceHouseholdCleaning,

    /// <summary>Другие сферы занятий</summary>
    [CategoryRoute("/rabota/drugie-sfery-zanyatiy/")]
    JobsOtherFields,

    /// <summary>Частичная занятость</summary>
    [CategoryRoute("/rabota/chastichnaya-zanyatost/")]
    JobsPartTimeWork,

    /// <summary>Мода и стиль</summary>
    [CategoryRoute("/moda-i-stil/")]
    FashionAndStyle,

    /// <summary>Одежда/обувь</summary>
    [CategoryRoute("/moda-i-stil/odezhda/")]
    FashionAndStyleClothingFootwear,

    /// <summary>Женская одежда</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/")]
    FashionAndStyleClothingFootwearWomensClothing,

    /// <summary>Платья</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_dresses/")]
    FashionAndStyleClothingFootwearWomensClothingDresses,

    /// <summary>Боди</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_bodysuits/")]
    FashionAndStyleClothingFootwearWomensClothingBodysuits,

    /// <summary>Майки и футболки</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_tops_and_tshirts/")]
    FashionAndStyleClothingFootwearWomensClothingTankTopsTShirts,

    /// <summary>Блузы и рубашки</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_blouses_and_shirts/")]
    FashionAndStyleClothingFootwearWomensClothingBlousesAndShirts,

    /// <summary>Свитеры, кардиганы, худи</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_sweaters_cardigans_and_hoodies/")]
    FashionAndStyleClothingFootwearWomensClothingSweatersCardigansHoodies,

    /// <summary>Юбки</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_skirts/")]
    FashionAndStyleClothingFootwearWomensClothingSkirts,

    /// <summary>Верхняя одежда</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_outerwear/")]
    FashionAndStyleClothingFootwearWomensClothingOuterwear,

    /// <summary>Шорты</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_shorts/")]
    FashionAndStyleClothingFootwearWomensClothingShorts,

    /// <summary>Джинсы</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_jeans/")]
    FashionAndStyleClothingFootwearWomensClothingJeans,

    /// <summary>Брюки</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_pants/")]
    FashionAndStyleClothingFootwearWomensClothingTrousers,

    /// <summary>Комбинезоны</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_jumpsuits/")]
    FashionAndStyleClothingFootwearWomensClothingJumpsuits,

    /// <summary>Костюмы</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_suits/")]
    FashionAndStyleClothingFootwearWomensClothingSuits,

    /// <summary>Пиджаки и жакеты</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_blazers_and_jackets/")]
    FashionAndStyleClothingFootwearWomensClothingBlazersJackets,

    /// <summary>Одежда для дома</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_loungewear/")]
    FashionAndStyleClothingFootwearWomensClothingHomeClothing,

    /// <summary>Спортивная одежда</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_sportswear/")]
    FashionAndStyleClothingFootwearWomensClothingSportswear,

    /// <summary>Женская национальная одежда</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_traditional_clothing/")]
    FashionAndStyleClothingFootwearWomensClothingWomensNationalClothing,

    /// <summary>Мусульманская одежда для женщин</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_muslim_clothing/")]
    FashionAndStyleClothingFootwearWomensClothingWomensMuslimClothing,

    /// <summary>Другое</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_other/")]
    FashionAndStyleClothingFootwearWomensClothingOther,

    /// <summary>Женское белье, купальники</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwear,

    /// <summary>Пляжные платья и туники</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_beach_dresses_and_tunics/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBeachDressesTunics,

    /// <summary>Пляжные парео и накидки</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_pareos_and_cover_ups/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBeachSarongsCoverups,

    /// <summary>Купальники</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_swimwear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearSwimsuits,

    /// <summary>Трусы</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_panties/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearUnderpants,

    /// <summary>Бюстгальтеры</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_bras/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBras,

    /// <summary>Комплекты нижнего белья</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_lingerie_sets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearLingerieSets,

    /// <summary>Корректирующее белье</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_shapewear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearShapewear,

    /// <summary>Корректирующие корсеты</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_shaping_corsets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearCorrectiveCorsets,

    /// <summary>Корсеты</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_corsets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearCorsets,

    /// <summary>Носки / колготки / чулки</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_socks_tights_and_stockings/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearSocksTightsStockings,

    /// <summary>Другое</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_other_underwear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearOther,

    /// <summary>Женская обувь</summary>
    [CategoryRoute("/moda-i-stil/odezhda/zhenskaya-obuv/")]
    FashionAndStyleClothingFootwearWomensShoes,

    /// <summary>Одежда для беременных</summary>
    [CategoryRoute("/moda-i-stil/odezhda/odezhda-dlya-beremennyh/")]
    FashionAndStyleClothingFootwearMaternityClothing,

    /// <summary>Мужская одежда</summary>
    [CategoryRoute("/moda-i-stil/odezhda/muzhskaya-odezhda/")]
    FashionAndStyleClothingFootwearMensClothing,

    /// <summary>Мужское белье</summary>
    [CategoryRoute("/moda-i-stil/odezhda/muzhskoe-bele/")]
    FashionAndStyleClothingFootwearMensUnderwear,

    /// <summary>Мужская обувь</summary>
    [CategoryRoute("/moda-i-stil/odezhda/muzhskaya-obuv/")]
    FashionAndStyleClothingFootwearMensShoes,

    /// <summary>Головные уборы</summary>
    [CategoryRoute("/moda-i-stil/odezhda/golovnye-ubory/")]
    FashionAndStyleClothingFootwearHeadwear,

    /// <summary>Для свадьбы</summary>
    [CategoryRoute("/moda-i-stil/dlya-svadby/")]
    FashionAndStyleForWeddings,

    /// <summary>Свадебные аксессуары</summary>
    [CategoryRoute("/moda-i-stil/dlya-svadby/svadebnye-aksessuary/")]
    FashionAndStyleForWeddingsWeddingAccessories,

    /// <summary>Свадебные платья</summary>
    [CategoryRoute("/moda-i-stil/dlya-svadby/svadebnye-platya/")]
    FashionAndStyleForWeddingsWeddingDresses,

    /// <summary>Мода разное</summary>
    [CategoryRoute("/moda-i-stil/moda-raznoe/")]
    FashionAndStyleFashionMisc,

    /// <summary>Наручные часы</summary>
    [CategoryRoute("/moda-i-stil/naruchnye-chasy/")]
    FashionAndStyleWristwatches,

    /// <summary>Аксессуары</summary>
    [CategoryRoute("/moda-i-stil/aksessuary/")]
    FashionAndStyleAccessories,

    /// <summary>Ювелирные изделия</summary>
    [CategoryRoute("/moda-i-stil/aksessuary/yuvelirnye-izdeliya/")]
    FashionAndStyleAccessoriesJewelry,

    /// <summary>Сумки</summary>
    [CategoryRoute("/moda-i-stil/aksessuary/sumki/")]
    FashionAndStyleAccessoriesBags,

    /// <summary>Бижутерия</summary>
    [CategoryRoute("/moda-i-stil/aksessuary/bizhuteriya/")]
    FashionAndStyleAccessoriesCostumeJewelry,

    /// <summary>Другие аксессуары</summary>
    [CategoryRoute("/moda-i-stil/aksessuary/drugie-aksessuary/")]
    FashionAndStyleAccessoriesOtherAccessories,

    /// <summary>Подарки</summary>
    [CategoryRoute("/moda-i-stil/podarki/")]
    FashionAndStyleGifts,

    /// <summary>Красота / здоровье</summary>
    [CategoryRoute("/moda-i-stil/krasota-zdorove/")]
    FashionAndStyleBeautyHealth,

    /// <summary>Косметика</summary>
    [CategoryRoute("/moda-i-stil/krasota-zdorove/kosmetika/")]
    FashionAndStyleBeautyHealthCosmetics,

    /// <summary>Парфюмерия</summary>
    [CategoryRoute("/moda-i-stil/krasota-zdorove/parfyumeriya/")]
    FashionAndStyleBeautyHealthPerfume,

    /// <summary>БАДы</summary>
    [CategoryRoute("/moda-i-stil/krasota-zdorove/dietary_supplements/")]
    FashionAndStyleBeautyHealthDietarySupplements,

    /// <summary>Средства по уходу</summary>
    [CategoryRoute("/moda-i-stil/krasota-zdorove/sredstva-po-uhodu/")]
    FashionAndStyleBeautyHealthCareProducts,

    /// <summary>Товары для инвалидов</summary>
    [CategoryRoute("/moda-i-stil/krasota-zdorove/tovary-dlya-invalidov/")]
    FashionAndStyleBeautyHealthDisabilityAids,

    /// <summary>Прочие товары для красоты и здоровья</summary>
    [CategoryRoute("/moda-i-stil/krasota-zdorove/prochie-tovary-dlya-krasoty-i-zdorovya/")]
    FashionAndStyleBeautyHealthOtherBeautyHealthGoods,

    /// <summary>Хобби, отдых и спорт</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/")]
    HobbiesLeisureSport,

    /// <summary>Антиквариат / коллекции</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/")]
    HobbiesLeisureSportAntiquesCollections,

    /// <summary>Антикварная мебель</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/antikvarnaya-mebel/")]
    HobbiesLeisureSportAntiquesCollectionsAntiqueFurniture,

    /// <summary>Букинистика</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/bukinistika/")]
    HobbiesLeisureSportAntiquesCollectionsSecondHandBooks,

    /// <summary>Живопись</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/zhivopis/")]
    HobbiesLeisureSportAntiquesCollectionsPaintings,

    /// <summary>Предметы искусства</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/predmety-iskusstva/")]
    HobbiesLeisureSportAntiquesCollectionsArtObjects,

    /// <summary>Коллекционирование</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/kollektsionirovanie/")]
    HobbiesLeisureSportAntiquesCollectionsCollecting,

    /// <summary>Поделки / рукоделие</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/podelki-rukodelie/")]
    HobbiesLeisureSportAntiquesCollectionsCraftsHandiwork,

    /// <summary>Музыкальные инструменты</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/")]
    HobbiesLeisureSportMusicalInstruments,

    /// <summary>Прочее</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/prochee/")]
    HobbiesLeisureSportMusicalInstrumentsMisc,

    /// <summary>Гитары</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/gitary/")]
    HobbiesLeisureSportMusicalInstrumentsGuitars,

    /// <summary>Пианино / фортепиано / рояли</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/pianino-fortepiano-royali/")]
    HobbiesLeisureSportMusicalInstrumentsPianos,

    /// <summary>Скрипки</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/skripki/")]
    HobbiesLeisureSportMusicalInstrumentsViolins,

    /// <summary>Духовые инструменты</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/duhovye-instrumenty/")]
    HobbiesLeisureSportMusicalInstrumentsWindInstruments,

    /// <summary>Комбоусилители</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/kombousiliteli/")]
    HobbiesLeisureSportMusicalInstrumentsComboAmplifiers,

    /// <summary>Синтезаторы</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/sintezatory/")]
    HobbiesLeisureSportMusicalInstrumentsSynthesizers,

    /// <summary>Ударные инструменты</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/udarnye-instrumenty/")]
    HobbiesLeisureSportMusicalInstrumentsPercussionInstruments,

    /// <summary>Студийное оборудование</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/studiynoe-oborudovanie/")]
    HobbiesLeisureSportMusicalInstrumentsStudioEquipment,

    /// <summary>Аксессуары для музыкальных инструментов</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/aksessuary-dlya-muzykalnyh-instrumentov/")]
    HobbiesLeisureSportMusicalInstrumentsMusicalInstrumentAccessories,

    /// <summary>Спорт / отдых</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/")]
    HobbiesLeisureSportSportLeisure,

    /// <summary>Вело</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/velo/")]
    HobbiesLeisureSportSportLeisureBicycles,

    /// <summary>Лыжи / сноуборды</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/lyzhi-snoubordy/")]
    HobbiesLeisureSportSportLeisureSkisSnowboards,

    /// <summary>Коньки</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/konki/")]
    HobbiesLeisureSportSportLeisureIceSkates,

    /// <summary>Роликовые коньки</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/rolikovye-konki/")]
    HobbiesLeisureSportSportLeisureRollerSkates,

    /// <summary>Атлетика / фитнес</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/atletika-fitnes/")]
    HobbiesLeisureSportSportLeisureAthleticsFitness,

    /// <summary>Радиоуправляемые модели</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/radioupravlyaemye-modeli/")]
    HobbiesLeisureSportSportLeisureRcModels,

    /// <summary>Спортивное питание</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/sportivnoe-pitanie/")]
    HobbiesLeisureSportSportLeisureSportsNutrition,

    /// <summary>Товары для туризма</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/tovari-dlya-turizma/")]
    HobbiesLeisureSportSportLeisureCampingGear,

    /// <summary>Охота / рыбалка</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/ohota-rybalka/")]
    HobbiesLeisureSportSportLeisureHuntingFishing,

    /// <summary>Игры с ракеткой</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/igry-s-raketkoy/")]
    HobbiesLeisureSportSportLeisureRacketSports,

    /// <summary>Водные виды спорта</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/vodnye-vidy-sporta/")]
    HobbiesLeisureSportSportLeisureWaterSports,

    /// <summary>Футбол</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/futbol/")]
    HobbiesLeisureSportSportLeisureFootball,

    /// <summary>Единоборства / бокс</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/edinoborstva-boks/")]
    HobbiesLeisureSportSportLeisureMartialArtsBoxing,

    /// <summary>Настольные игры</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/nastolnye-igry/")]
    HobbiesLeisureSportSportLeisureBoardGames,

    /// <summary>Прочие виды спорта</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/prochie-vidy-sporta/")]
    HobbiesLeisureSportSportLeisureOtherSports,

    /// <summary>Книги / журналы</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/knigi-zhurnaly/")]
    HobbiesLeisureSportBooksMagazines,

    /// <summary>CD / DVD / пластинки / кассеты</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/cd-dvd-plastinki/")]
    HobbiesLeisureSportCdDvdVinylCassettes,

    /// <summary>Билеты</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/bilety/")]
    HobbiesLeisureSportTickets,

    /// <summary>Другое</summary>
    [CategoryRoute("/hobbi-otdyh-i-sport/drugoe/")]
    HobbiesLeisureSportOther,

    /// <summary>Отдам даром</summary>
    [CategoryRoute("/otdam-darom/")]
    FreeGiveaway,

    /// <summary>Обмен</summary>
    [CategoryRoute("/obmen-barter/")]
    Exchange,
}
