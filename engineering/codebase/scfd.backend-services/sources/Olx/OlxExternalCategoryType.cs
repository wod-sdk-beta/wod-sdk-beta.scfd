using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Attributes;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Names one category of OLX.uz's own tree; each member's summary is OLX's Russian label.</summary>
/// <remarks>A member is named by its English path, never renamed once published, and stored and sent by name.</remarks>
[JsonConverter(typeof(JsonStringEnumConverter<OlxExternalCategoryType>))]
public enum OlxExternalCategoryType
{
    /// <summary>Электроника</summary>
    [ContentSourceCategoryRoute("/elektronika/")]
    Electronics,

    /// <summary>Телефоны</summary>
    [ContentSourceCategoryRoute("/elektronika/telefony/")]
    ElectronicsPhones,

    /// <summary>Аксессуары</summary>
    [ContentSourceCategoryRoute("/elektronika/telefony/aksessuary/")]
    ElectronicsPhonesAccessories,

    /// <summary>Мобильные телефоны</summary>
    [ContentSourceCategoryRoute("/elektronika/telefony/mobilnye-telefony/")]
    ElectronicsPhonesMobilePhones,

    /// <summary>Сим-карты / тарифы / номера</summary>
    [ContentSourceCategoryRoute("/elektronika/telefony/sim-karty-tarify-nomera/")]
    ElectronicsPhonesSimCardsTariffsNumbers,

    /// <summary>Стационарные телефоны</summary>
    [ContentSourceCategoryRoute("/elektronika/telefony/statsionarnye-telefony/")]
    ElectronicsPhonesLandlinePhones,

    /// <summary>Рации</summary>
    [ContentSourceCategoryRoute("/elektronika/telefony/walkie_talkies/")]
    ElectronicsPhonesWalkieTalkies,

    /// <summary>Прочие телефоны</summary>
    [ContentSourceCategoryRoute("/elektronika/telefony/prochie-telefony/")]
    ElectronicsPhonesOtherPhones,

    /// <summary>Компьютеры</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/")]
    ElectronicsComputers,

    /// <summary>Настольные</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/nastolnye/")]
    ElectronicsComputersDesktops,

    /// <summary>Системный блок</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/nastolnye/desktop_pc/")]
    ElectronicsComputersDesktopsPcTowers,

    /// <summary>Моноблок</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/nastolnye/all_in_one_pc/")]
    ElectronicsComputersDesktopsAllInOnePc,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/nastolnye/others_pc/")]
    ElectronicsComputersDesktopsOther,

    /// <summary>Ноутбуки</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/noutbuki/")]
    ElectronicsComputersLaptops,

    /// <summary>Планшетные компьютеры</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/planshetnye-kompyutery/")]
    ElectronicsComputersTablets,

    /// <summary>Серверы</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/servery/")]
    ElectronicsComputersServers,

    /// <summary>Аксессуары</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/aksessuary/")]
    ElectronicsComputersAccessories,

    /// <summary>Комплектующие</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/komplektuyuschie/")]
    ElectronicsComputersComponents,

    /// <summary>Периферийные устройства</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/periferiynye-ustroystva/")]
    ElectronicsComputersPeripherals,

    /// <summary>Мониторы</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/monitory/")]
    ElectronicsComputersMonitors,

    /// <summary>Внешние накопители</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/vneshnie-nakopiteli/")]
    ElectronicsComputersExternalStorage,

    /// <summary>Расходные материалы</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/rashodnye-materialy/")]
    ElectronicsComputersConsumables,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/elektronika/kompyutery/drugoe/")]
    ElectronicsComputersOther,

    /// <summary>Фото / видео</summary>
    [ContentSourceCategoryRoute("/elektronika/foto-video/")]
    ElectronicsPhotoVideo,

    /// <summary>Пленочные фотоаппараты</summary>
    [ContentSourceCategoryRoute("/elektronika/foto-video/plenochnye-fotoapparaty/")]
    ElectronicsPhotoVideoFilmCameras,

    /// <summary>Цифровые фотоаппараты</summary>
    [ContentSourceCategoryRoute("/elektronika/foto-video/tsifrovye-fotoapparaty/")]
    ElectronicsPhotoVideoDigitalCameras,

    /// <summary>Видеокамеры</summary>
    [ContentSourceCategoryRoute("/elektronika/foto-video/videokamery/")]
    ElectronicsPhotoVideoCamcorders,

    /// <summary>Объективы</summary>
    [ContentSourceCategoryRoute("/elektronika/foto-video/obektivy/")]
    ElectronicsPhotoVideoLenses,

    /// <summary>Штативы / моноподы</summary>
    [ContentSourceCategoryRoute("/elektronika/foto-video/shtativy-monopody/")]
    ElectronicsPhotoVideoTripodsMonopods,

    /// <summary>Фотовспышки</summary>
    [ContentSourceCategoryRoute("/elektronika/foto-video/fotovspyshki/")]
    ElectronicsPhotoVideoCameraFlashes,

    /// <summary>Аксессуары для фото / видеокамер</summary>
    [ContentSourceCategoryRoute("/elektronika/foto-video/aksessuary-dlya-foto-videokamer/")]
    ElectronicsPhotoVideoPhotoVideoCameraAccessories,

    /// <summary>Телескопы / бинокли</summary>
    [ContentSourceCategoryRoute("/elektronika/foto-video/teleskopy-binokli/")]
    ElectronicsPhotoVideoTelescopesBinoculars,

    /// <summary>Тв / видеотехника</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/")]
    ElectronicsTvVideo,

    /// <summary>Медиа проигрыватели</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/dvd-pleery/")]
    ElectronicsTvVideoMediaPlayers,

    /// <summary>Телевизоры</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/televizory/")]
    ElectronicsTvVideoTvs,

    /// <summary>Аксессуары для ТВ/Видеотехники</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/")]
    ElectronicsTvVideoTvVideoAccessories,

    /// <summary>Кронштейны</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/mounts/")]
    ElectronicsTvVideoTvVideoAccessoriesBrackets,

    /// <summary>Кабели</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/cables/")]
    ElectronicsTvVideoTvVideoAccessoriesCables,

    /// <summary>Smart TV боксы</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/smart_tv_boxes/")]
    ElectronicsTvVideoTvVideoAccessoriesSmartTvBoxes,

    /// <summary>Пульты</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/remote_controls/")]
    ElectronicsTvVideoTvVideoAccessoriesRemoteControls,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/others_tv_accessories/")]
    ElectronicsTvVideoTvVideoAccessoriesOther,

    /// <summary>Спутниковое тв</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/sputnikovoe-tv/")]
    ElectronicsTvVideoSatelliteTv,

    /// <summary>Проекторы</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/projectors/")]
    ElectronicsTvVideoProjectors,

    /// <summary>Прочая тв / видеотехника</summary>
    [ContentSourceCategoryRoute("/elektronika/tv-videotehnika/prochaya-tv-videotehnika/")]
    ElectronicsTvVideoOtherTvVideo,

    /// <summary>Аудиотехника</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/")]
    ElectronicsAudio,

    /// <summary>Mp3 плееры</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/mp3-pleery/")]
    ElectronicsAudioMp3Players,

    /// <summary>Магнитолы</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/magnitoly/")]
    ElectronicsAudioCarStereos,

    /// <summary>Музыкальные центры</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/muzykalnye-tsentry/")]
    ElectronicsAudioMusicCenters,

    /// <summary>Акустические системы</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/akusticheskie-sistemy/")]
    ElectronicsAudioSpeakerSystems,

    /// <summary>Наушники</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/naushniki/")]
    ElectronicsAudioHeadphones,

    /// <summary>Радиоприемники</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/radiopriemniki/")]
    ElectronicsAudioRadios,

    /// <summary>Портативная акустика</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/portativnaya-akustika/")]
    ElectronicsAudioPortableSpeakers,

    /// <summary>Усилители / ресиверы</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/usiliteli-resivery/")]
    ElectronicsAudioAmplifiersReceivers,

    /// <summary>Cd / md / виниловые проигрыватели</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/cd-md-vinilovye-proigryvateli/")]
    ElectronicsAudioCdMdVinylPlayers,

    /// <summary>Прочая аудиотехника</summary>
    [ContentSourceCategoryRoute("/elektronika/audiotehnika/prochaya-audiotehnika/")]
    ElectronicsAudioOtherAudio,

    /// <summary>Умные устройства</summary>
    [ContentSourceCategoryRoute("/elektronika/smart_devices/")]
    ElectronicsSmartDevices,

    /// <summary>Смарт часы</summary>
    [ContentSourceCategoryRoute("/elektronika/smart_devices/smart_watches/")]
    ElectronicsSmartDevicesSmartwatches,

    /// <summary>Фитнес-браслеты</summary>
    [ContentSourceCategoryRoute("/elektronika/smart_devices/fitness_trackers/")]
    ElectronicsSmartDevicesFitnessBands,

    /// <summary>Умный дом</summary>
    [ContentSourceCategoryRoute("/elektronika/smart_devices/smart_home/")]
    ElectronicsSmartDevicesSmartHome,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/elektronika/smart_devices/other_smartcategory/")]
    ElectronicsSmartDevicesOther,

    /// <summary>Игры и игровые приставки</summary>
    [ContentSourceCategoryRoute("/elektronika/igry-i-igrovye-pristavki/")]
    ElectronicsGamesAndConsoles,

    /// <summary>Игры для приставок</summary>
    [ContentSourceCategoryRoute("/elektronika/igry-i-igrovye-pristavki/igry-dlya-pristavok/")]
    ElectronicsGamesAndConsolesConsoleGames,

    /// <summary>Приставки</summary>
    [ContentSourceCategoryRoute("/elektronika/igry-i-igrovye-pristavki/pristavki/")]
    ElectronicsGamesAndConsolesConsoles,

    /// <summary>Игры для PC</summary>
    [ContentSourceCategoryRoute("/elektronika/igry-i-igrovye-pristavki/igry-dlya-pc/")]
    ElectronicsGamesAndConsolesPcGames,

    /// <summary>Аксессуары</summary>
    [ContentSourceCategoryRoute("/elektronika/igry-i-igrovye-pristavki/aksessuary/")]
    ElectronicsGamesAndConsolesAccessories,

    /// <summary>Техника для дома</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/")]
    ElectronicsHomeAppliancesSmall,

    /// <summary>Пылесосы</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/pylesosy/")]
    ElectronicsHomeAppliancesSmallVacuumCleaners,

    /// <summary>Утюги</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/utyugi/")]
    ElectronicsHomeAppliancesSmallIrons,

    /// <summary>Стиральные машины</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/stiralnye-mashiny/")]
    ElectronicsHomeAppliancesSmallWashingMachines,

    /// <summary>Швейные машины и оверлоки</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/shveynye-mashiny-i-overloki/")]
    ElectronicsHomeAppliancesSmallSewingMachinesOverlockers,

    /// <summary>Вязальные машины</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/vyazalnye-mashiny/")]
    ElectronicsHomeAppliancesSmallKnittingMachines,

    /// <summary>Фильтры для воды</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/")]
    ElectronicsHomeAppliancesSmallWaterFilters,

    /// <summary>Кулеры для воды</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/water_coolers/")]
    ElectronicsHomeAppliancesSmallWaterFiltersWaterCoolers,

    /// <summary>Фильтры для воды</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/water_filters_filters/")]
    ElectronicsHomeAppliancesSmallWaterFiltersWaterFilters,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/others_water_filters/")]
    ElectronicsHomeAppliancesSmallWaterFiltersOther,

    /// <summary>Стабилизаторы напряжения</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/voltage_stabilizers/")]
    ElectronicsHomeAppliancesSmallVoltageStabilizers,

    /// <summary>Прочая техника для дома</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-doma/prochaya-tehnika-dlya-doma/")]
    ElectronicsHomeAppliancesSmallOtherHomeAppliances,

    /// <summary>Техника для кухни</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/")]
    ElectronicsKitchenAppliances,

    /// <summary>Микроволновые печи</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/mikrovolnovye-pechi/")]
    ElectronicsKitchenAppliancesMicrowaves,

    /// <summary>Холодильники</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/holodilniki/")]
    ElectronicsKitchenAppliancesFridges,

    /// <summary>Плиты / печи</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/plity-pechi/")]
    ElectronicsKitchenAppliancesCookersOvens,

    /// <summary>Электрочайники</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/elektrochayniki/")]
    ElectronicsKitchenAppliancesElectricKettles,

    /// <summary>Кофеварки / кофемолки</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/kofevarki-kofemolki/")]
    ElectronicsKitchenAppliancesCoffeeMakersGrinders,

    /// <summary>Кухонные комбайны и измельчители</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/kuhonnye-kombayny-i-izmelchiteli/")]
    ElectronicsKitchenAppliancesFoodProcessorsChoppers,

    /// <summary>Пароварки, мультиварки</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/parovarki/")]
    ElectronicsKitchenAppliancesSteamersMulticookers,

    /// <summary>Хлебопечки</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/hlebopechki/")]
    ElectronicsKitchenAppliancesBreadMakers,

    /// <summary>Посудомоечные машины</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/posudomoechnye-mashiny/")]
    ElectronicsKitchenAppliancesDishwashers,

    /// <summary>Вытяжки</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/vytyazhki/")]
    ElectronicsKitchenAppliancesRangeHoods,

    /// <summary>Тостеры, вафельницы, бутербродницы</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/toasters_waffle_makers_sandwich_makers/")]
    ElectronicsKitchenAppliancesToastersWaffleSandwichMakers,

    /// <summary>Аэрогрили, электрогрили</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/air_fryers_electric_grills/")]
    ElectronicsKitchenAppliancesAirFryersElectricGrills,

    /// <summary>Фритюрницы</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/deep_fryers/")]
    ElectronicsKitchenAppliancesDeepFryers,

    /// <summary>Прочая техника для кухни</summary>
    [ContentSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/prochaya-tehnika-dlya-kuhni/")]
    ElectronicsKitchenAppliancesOtherKitchenAppliances,

    /// <summary>Климатическое оборудование</summary>
    [ContentSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/")]
    ElectronicsClimateAppliances,

    /// <summary>Вентиляторы</summary>
    [ContentSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/fans/")]
    ElectronicsClimateAppliancesFans,

    /// <summary>Кондиционеры</summary>
    [ContentSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/air_conditioners/")]
    ElectronicsClimateAppliancesAirConditioners,

    /// <summary>Обогреватели</summary>
    [ContentSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/heaters/")]
    ElectronicsClimateAppliancesHeaters,

    /// <summary>Очистители воздуха и озонаторы</summary>
    [ContentSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/air_purifiers_and_ozonators/")]
    ElectronicsClimateAppliancesAirPurifiersOzonizers,

    /// <summary>Увлажнители воздуха</summary>
    [ContentSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/air_humidifiers/")]
    ElectronicsClimateAppliancesHumidifiers,

    /// <summary>Термометры и гигрометры</summary>
    [ContentSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/thermometers_and_hygrometers/")]
    ElectronicsClimateAppliancesThermometersHygrometers,

    /// <summary>Запчасти и аксессуары</summary>
    [ContentSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/spare_parts_and_accessories/")]
    ElectronicsClimateAppliancesPartsAndAccessories,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/others_climate_electronics/")]
    ElectronicsClimateAppliancesOther,

    /// <summary>Индивидуальный уход</summary>
    [ContentSourceCategoryRoute("/elektronika/individualnyy-uhod/")]
    ElectronicsPersonalCare,

    /// <summary>Бритвы, эпиляторы, машинки для стрижки</summary>
    [ContentSourceCategoryRoute("/elektronika/individualnyy-uhod/britvy-epilyatory-mashinki-dlya-strizhki/")]
    ElectronicsPersonalCareShaversEpilatorsClippers,

    /// <summary>Фены, укладка волос</summary>
    [ContentSourceCategoryRoute("/elektronika/individualnyy-uhod/feny-ukladka-volos/")]
    ElectronicsPersonalCareHairDryersStyling,

    /// <summary>Весы</summary>
    [ContentSourceCategoryRoute("/elektronika/individualnyy-uhod/vesy/")]
    ElectronicsPersonalCareScales,

    /// <summary>Массажёры</summary>
    [ContentSourceCategoryRoute("/elektronika/individualnyy-uhod/massagers/")]
    ElectronicsPersonalCareMassagers,

    /// <summary>Тонометры</summary>
    [ContentSourceCategoryRoute("/elektronika/individualnyy-uhod/blood_pressure_monitors/")]
    ElectronicsPersonalCareBloodPressureMonitors,

    /// <summary>Кислородные аппараты, концентраторы</summary>
    [ContentSourceCategoryRoute("/elektronika/individualnyy-uhod/oxygen_concentrators/")]
    ElectronicsPersonalCareOxygenConcentrators,

    /// <summary>Ингаляторы</summary>
    [ContentSourceCategoryRoute("/elektronika/individualnyy-uhod/nebulizers/")]
    ElectronicsPersonalCareInhalers,

    /// <summary>Прочая техника для индивидуального ухода</summary>
    [ContentSourceCategoryRoute("/elektronika/individualnyy-uhod/prochaya-tehnika-dlya-individualnogo-uhoda/")]
    ElectronicsPersonalCareOtherPersonalCareAppliances,

    /// <summary>Аксессуары и комплектующие</summary>
    [ContentSourceCategoryRoute("/elektronika/aksessuary-i-komplektuyuschie/")]
    ElectronicsAccessoriesAndComponents,

    /// <summary>Прочая электроника</summary>
    [ContentSourceCategoryRoute("/elektronika/prochaja-electronika/")]
    ElectronicsOtherElectronics,

    /// <summary>Недвижимость</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/")]
    RealEstate,

    /// <summary>Посуточная аренда</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/")]
    RealEstateDailyRent,

    /// <summary>Хостелы</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/hostel/")]
    RealEstateDailyRentHostels,

    /// <summary>Гостиницы / Отели</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/oteli/")]
    RealEstateDailyRentHotels,

    /// <summary>Квартиры</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/kvartira/")]
    RealEstateDailyRentApartments,

    /// <summary>Дома / Дачи</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/dachi/")]
    RealEstateDailyRentHousesDachas,

    /// <summary>Санатории / Дома отдыха</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/sanatorii/")]
    RealEstateDailyRentSanatoriumsResorts,

    /// <summary>Квартиры</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/kvartiry/")]
    RealEstateApartments,

    /// <summary>Аренда долгосрочная</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/")]
    RealEstateApartmentsLongTermRent,

    /// <summary>Квартиры</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/kvartiry_arenda/")]
    RealEstateApartmentsLongTermRentApartments,

    /// <summary>Комнаты</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/")]
    RealEstateApartmentsLongTermRentRooms,

    /// <summary>Продажа</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/kvartiry/prodazha/")]
    RealEstateApartmentsSale,

    /// <summary>Обмен</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/kvartiry/obmen/")]
    RealEstateApartmentsExchange,

    /// <summary>Дома</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/doma/")]
    RealEstateHouses,

    /// <summary>Аренда долгосрочная</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/doma/arenda-dolgosrochnaya/")]
    RealEstateHousesLongTermRent,

    /// <summary>Продажа</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/doma/prodazha/")]
    RealEstateHousesSale,

    /// <summary>Обмен</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/doma/obmen/")]
    RealEstateHousesExchange,

    /// <summary>Земля</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/zemlja/")]
    RealEstateLand,

    /// <summary>Аренда</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/zemlja/arenda/")]
    RealEstateLandRent,

    /// <summary>Продажа</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/zemlja/prodazha/")]
    RealEstateLandSale,

    /// <summary>Гаражи / стоянки</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/garazhi-stoyanki/")]
    RealEstateGaragesParking,

    /// <summary>Аренда</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/garazhi-stoyanki/arenda/")]
    RealEstateGaragesParkingRent,

    /// <summary>Продажа</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/garazhi-stoyanki/prodazha/")]
    RealEstateGaragesParkingSale,

    /// <summary>Коммерческие помещения</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/kommercheskie-pomeshcheniya/")]
    RealEstateCommercialPremises,

    /// <summary>Аренда</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/kommercheskie-pomeshcheniya/arenda/")]
    RealEstateCommercialPremisesRent,

    /// <summary>Продажа</summary>
    [ContentSourceCategoryRoute("/nedvizhimost/kommercheskie-pomeshcheniya/prodazha/")]
    RealEstateCommercialPremisesSale,

    /// <summary>Транспорт</summary>
    [ContentSourceCategoryRoute("/transport/")]
    Transport,

    /// <summary>Легковые автомобили</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/")]
    TransportCars,

    /// <summary>Chevrolet</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/chevrolet/")]
    TransportCarsChevrolet,

    /// <summary>Daewoo</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/daewoo/")]
    TransportCarsDaewoo,

    /// <summary>BYD</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/byd/")]
    TransportCarsByd,

    /// <summary>Kia</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/kia/")]
    TransportCarsKia,

    /// <summary>Hyundai</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/hyundai/")]
    TransportCarsHyundai,

    /// <summary>Mercedes</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/mercedes/")]
    TransportCarsMercedes,

    /// <summary>BMW</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/bmw/")]
    TransportCarsBmw,

    /// <summary>Aito</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/aito/")]
    TransportCarsAito,

    /// <summary>Audi</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/audi/")]
    TransportCarsAudi,

    /// <summary>Avatr</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/avatr/")]
    TransportCarsAvatr,

    /// <summary>Baic</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/baic/")]
    TransportCarsBaic,

    /// <summary>Baw</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/baw/")]
    TransportCarsBaw,

    /// <summary>Beijing</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/beijing/")]
    TransportCarsBeijing,

    /// <summary>Bestune</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/bestune/")]
    TransportCarsBestune,

    /// <summary>Buick</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/buick/")]
    TransportCarsBuick,

    /// <summary>Cadillac</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/cadillac/")]
    TransportCarsCadillac,

    /// <summary>Changan</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/changan/")]
    TransportCarsChangan,

    /// <summary>Chery</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/cherry/")]
    TransportCarsChery,

    /// <summary>Citroen</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/citroen/")]
    TransportCarsCitroen,

    /// <summary>Deepal</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/deepal/")]
    TransportCarsDeepal,

    /// <summary>Denza</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/denza/")]
    TransportCarsDenza,

    /// <summary>Dongfeng</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/donfeng/")]
    TransportCarsDongfeng,

    /// <summary>Enovate</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/enovate/")]
    TransportCarsEnovate,

    /// <summary>Faw</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/faw/")]
    TransportCarsFaw,

    /// <summary>Fiat</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/fiat/")]
    TransportCarsFiat,

    /// <summary>Foton</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/foton/")]
    TransportCarsFoton,

    /// <summary>Ford</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/ford/")]
    TransportCarsFord,

    /// <summary>GAC</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/gac/")]
    TransportCarsGac,

    /// <summary>Geely</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/geely/")]
    TransportCarsGeely,

    /// <summary>Genesis</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/genesis/")]
    TransportCarsGenesis,

    /// <summary>Great Wall</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/great_wall/")]
    TransportCarsGreatWall,

    /// <summary>Haval</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/haval/")]
    TransportCarsHaval,

    /// <summary>Honda</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/honda/")]
    TransportCarsHonda,

    /// <summary>Hongqi</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/hongqi/")]
    TransportCarsHongqi,

    /// <summary>Huawei</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/huawei/")]
    TransportCarsHuawei,

    /// <summary>Infiniti</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/infiniti/")]
    TransportCarsInfiniti,

    /// <summary>Isuzu</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/isuzu/")]
    TransportCarsIsuzu,

    /// <summary>JAC</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/jac/")]
    TransportCarsJac,

    /// <summary>Jeep</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/jeep/")]
    TransportCarsJeep,

    /// <summary>Jetour</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/jetour/")]
    TransportCarsJetour,

    /// <summary>Kaiyi</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/kaiyi/")]
    TransportCarsKaiyi,

    /// <summary>KGM</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/kgm/")]
    TransportCarsKgm,

    /// <summary>Land Rover</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/land_rover/")]
    TransportCarsLandRover,

    /// <summary>Leapmotor</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/leapmotor/")]
    TransportCarsLeapmotor,

    /// <summary>Lexus</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/lexus/")]
    TransportCarsLexus,

    /// <summary>Li</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/li/")]
    TransportCarsLiAuto,

    /// <summary>Lincoln</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/lincoln/")]
    TransportCarsLincoln,

    /// <summary>Lynk</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/lynk/")]
    TransportCarsLynkCo,

    /// <summary>Mazda</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/mazda/")]
    TransportCarsMazda,

    /// <summary>MG</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/mg/")]
    TransportCarsMg,

    /// <summary>Mitsubishi</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/mitsubishi/")]
    TransportCarsMitsubishi,

    /// <summary>Neta</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/neta/")]
    TransportCarsNeta,

    /// <summary>Nio</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/nio/")]
    TransportCarsNio,

    /// <summary>Nissan</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/nissan/")]
    TransportCarsNissan,

    /// <summary>Opel</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/opel/")]
    TransportCarsOpel,

    /// <summary>ORA</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/ora/")]
    TransportCarsOra,

    /// <summary>Rang rover</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/rang_rover/")]
    TransportCarsRangeRover,

    /// <summary>Renault</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/renault/")]
    TransportCarsRenault,

    /// <summary>Rox Stone</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/rox_stone/")]
    TransportCarsRoxStone,

    /// <summary>Peugeot</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/peugeot/")]
    TransportCarsPeugeot,

    /// <summary>Soueast</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/soueast/")]
    TransportCarsSoueast,

    /// <summary>Suzuki</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/suzuki/")]
    TransportCarsSuzuki,

    /// <summary>SWM</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/swm/")]
    TransportCarsSwm,

    /// <summary>Porsche</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/porsche/")]
    TransportCarsPorsche,

    /// <summary>Skoda</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/skoda/")]
    TransportCarsSkoda,

    /// <summary>Tesla</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/tesla/")]
    TransportCarsTesla,

    /// <summary>Volvo</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/volvo/")]
    TransportCarsVolvo,

    /// <summary>Voyah</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/voyah/")]
    TransportCarsVoyah,

    /// <summary>Weltmeister</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/weltmeister/")]
    TransportCarsWeltmeister,

    /// <summary>Wuling</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/wuling/")]
    TransportCarsWuling,

    /// <summary>Xiaomi</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/xiaomi/")]
    TransportCarsXiaomi,

    /// <summary>Toyota</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/toyota/")]
    TransportCarsToyota,

    /// <summary>Volkswagen</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/volkswagen/")]
    TransportCarsVolkswagen,

    /// <summary>Zeekr</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/zeekr/")]
    TransportCarsZeekr,

    /// <summary>Xpeng</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/xpeng/")]
    TransportCarsXpeng,

    /// <summary>ВАЗ</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/vaz/")]
    TransportCarsVaz,

    /// <summary>ГАЗ</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/gaz/")]
    TransportCarsGaz,

    /// <summary>ЗАЗ</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/zaz/")]
    TransportCarsZaz,

    /// <summary>ИЖ</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/izh/")]
    TransportCarsIzh,

    /// <summary>Москвич</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/moskvich/")]
    TransportCarsMoskvich,

    /// <summary>УАЗ</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/uaz/")]
    TransportCarsUaz,

    /// <summary>Другие</summary>
    [ContentSourceCategoryRoute("/transport/legkovye-avtomobili/drugie/")]
    TransportCarsOther,

    /// <summary>Автозапчасти и аксессуары</summary>
    [ContentSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/")]
    TransportCarPartsAndAccessories,

    /// <summary>Автозапчасти</summary>
    [ContentSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/avtozapchasti/")]
    TransportCarPartsAndAccessoriesCarParts,

    /// <summary>Аксессуары для авто</summary>
    [ContentSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/aksessuary-dlya-avto/")]
    TransportCarPartsAndAccessoriesCarAccessories,

    /// <summary>Автозвук</summary>
    [ContentSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/avtozvuk/")]
    TransportCarPartsAndAccessoriesCarAudio,

    /// <summary>Транспорт на запчасти</summary>
    [ContentSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/transport-na-zapchasti/")]
    TransportCarPartsAndAccessoriesVehiclesForParts,

    /// <summary>GPS-навигаторы / авторегистраторы</summary>
    [ContentSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/gps-navigatory-avtoregistratory/")]
    TransportCarPartsAndAccessoriesGpsNavigatorsDashcams,

    /// <summary>Шины, диски и колёса</summary>
    [ContentSourceCategoryRoute("/transport/shiny-diski-i-kolesa/")]
    TransportTiresRimsWheels,

    /// <summary>Автошины</summary>
    [ContentSourceCategoryRoute("/transport/shiny-diski-i-kolesa/avtoshiny/")]
    TransportTiresRimsWheelsCarTires,

    /// <summary>Мотошины</summary>
    [ContentSourceCategoryRoute("/transport/shiny-diski-i-kolesa/motoshiny/")]
    TransportTiresRimsWheelsMotoTires,

    /// <summary>Диски</summary>
    [ContentSourceCategoryRoute("/transport/shiny-diski-i-kolesa/diski/")]
    TransportTiresRimsWheelsDiscs,

    /// <summary>Колеса в сборе</summary>
    [ContentSourceCategoryRoute("/transport/shiny-diski-i-kolesa/kolesa-v-sbore/")]
    TransportTiresRimsWheelsWheelsAssembled,

    /// <summary>Колпаки</summary>
    [ContentSourceCategoryRoute("/transport/shiny-diski-i-kolesa/kolpaki/")]
    TransportTiresRimsWheelsHubcaps,

    /// <summary>Мото</summary>
    [ContentSourceCategoryRoute("/transport/moto/")]
    TransportMoto,

    /// <summary>Мопеды / скутеры</summary>
    [ContentSourceCategoryRoute("/transport/moto/mopedy-skutery/")]
    TransportMotoMopedsScooters,

    /// <summary>Квадроциклы</summary>
    [ContentSourceCategoryRoute("/transport/moto/kvadrotsikly/")]
    TransportMotoAtvs,

    /// <summary>Мотоциклы</summary>
    [ContentSourceCategoryRoute("/transport/moto/mototsikly/")]
    TransportMotoMotorcycles,

    /// <summary>Мото - прочее</summary>
    [ContentSourceCategoryRoute("/transport/moto/moto-prochee/")]
    TransportMotoMotoOther,

    /// <summary>Мотозапчасти и аксессуары</summary>
    [ContentSourceCategoryRoute("/transport/motozapchasti-i-aksessuary/")]
    TransportMotoPartsAndAccessories,

    /// <summary>Мотозапчасти</summary>
    [ContentSourceCategoryRoute("/transport/motozapchasti-i-aksessuary/motozapchasti/")]
    TransportMotoPartsAndAccessoriesMotoParts,

    /// <summary>Мотоэкипировка</summary>
    [ContentSourceCategoryRoute("/transport/motozapchasti-i-aksessuary/motoekipirovka/")]
    TransportMotoPartsAndAccessoriesMotoGear,

    /// <summary>Мото аксессуары</summary>
    [ContentSourceCategoryRoute("/transport/motozapchasti-i-aksessuary/moto-aksessuary/")]
    TransportMotoPartsAndAccessoriesMotoAccessories,

    /// <summary>Другой транспорт</summary>
    [ContentSourceCategoryRoute("/transport/drugoy-transport/")]
    TransportOtherTransport,

    /// <summary>Автобусы</summary>
    [ContentSourceCategoryRoute("/transport/avtobusy/")]
    TransportBuses,

    /// <summary>Грузовые автомобили</summary>
    [ContentSourceCategoryRoute("/transport/gruzovye-avtomobili/")]
    TransportCargoVehicles,

    /// <summary>Прицепы</summary>
    [ContentSourceCategoryRoute("/transport/pritsepy/")]
    TransportTrailers,

    /// <summary>Спецтехника</summary>
    [ContentSourceCategoryRoute("/transport/spetstehnika/")]
    TransportSpecialMachinery,

    /// <summary>Грузовики</summary>
    [ContentSourceCategoryRoute("/transport/spetstehnika/commercial/")]
    TransportSpecialMachineryTrucks,

    /// <summary>Автокран</summary>
    [ContentSourceCategoryRoute("/transport/spetstehnika/avtocrane/")]
    TransportSpecialMachineryTruckCranes,

    /// <summary>Погрузчик</summary>
    [ContentSourceCategoryRoute("/transport/spetstehnika/loaders/")]
    TransportSpecialMachineryLoaders,

    /// <summary>Экскаваторы</summary>
    [ContentSourceCategoryRoute("/transport/spetstehnika/excavators/")]
    TransportSpecialMachineryExcavators,

    /// <summary>Бетономешалки</summary>
    [ContentSourceCategoryRoute("/transport/spetstehnika/concrete_mixer/")]
    TransportSpecialMachineryConcreteMixers,

    /// <summary>Грейдеры</summary>
    [ContentSourceCategoryRoute("/transport/spetstehnika/graders/")]
    TransportSpecialMachineryGraders,

    /// <summary>Тягачи</summary>
    [ContentSourceCategoryRoute("/transport/spetstehnika/hauler/")]
    TransportSpecialMachineryTractorUnits,

    /// <summary>Другие</summary>
    [ContentSourceCategoryRoute("/transport/spetstehnika/vehicle_others/")]
    TransportSpecialMachineryOther,

    /// <summary>Сельхозтехника</summary>
    [ContentSourceCategoryRoute("/transport/selhoztehnika/")]
    TransportFarmMachinery,

    /// <summary>Запчасти для спец / с.х. техники</summary>
    [ContentSourceCategoryRoute("/transport/zapchasti-dlya-spets-sh-tehniki/")]
    TransportSpecialFarmMachineryParts,

    /// <summary>Водный транспорт</summary>
    [ContentSourceCategoryRoute("/transport/vodnyy-transport/")]
    TransportWaterTransport,

    /// <summary>Прочие запчасти</summary>
    [ContentSourceCategoryRoute("/transport/prochie-zapchasti/")]
    TransportOtherParts,

    /// <summary>Дом и сад</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/")]
    HomeAndGarden,

    /// <summary>Мебель</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/mebel/")]
    HomeAndGardenFurniture,

    /// <summary>Мебель для гостиной</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/mebel/mebel-dlya-gostinoy/")]
    HomeAndGardenFurnitureLivingRoomFurniture,

    /// <summary>Мебель для спальни</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/mebel/mebel-dlya-spalni/")]
    HomeAndGardenFurnitureBedroomFurniture,

    /// <summary>Мебель для прихожей</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/mebel/mebel-dlya-prihozhey/")]
    HomeAndGardenFurnitureHallwayFurniture,

    /// <summary>Кухонная мебель</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/mebel/kuhonnaya-mebel/")]
    HomeAndGardenFurnitureKitchenFurniture,

    /// <summary>Мебель для ванной комнаты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/mebel/mebel-dlya-vannoy-komnaty/")]
    HomeAndGardenFurnitureBathroomFurniture,

    /// <summary>Офисная мебель</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/mebel/ofisnaya-mebel/")]
    HomeAndGardenFurnitureOfficeFurniture,

    /// <summary>Мебель на заказ</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/mebel/mebel-na-zakaz/")]
    HomeAndGardenFurnitureCustomFurniture,

    /// <summary>Садовая мебель</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/mebel/sadovaya-mebel/")]
    HomeAndGardenFurnitureGardenFurniture,

    /// <summary>Специализированная мебель</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/mebel/spetsializirovannaya-mebel/")]
    HomeAndGardenFurnitureSpecializedFurniture,

    /// <summary>Сад / огород</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sad-ogorod/")]
    HomeAndGardenGarden,

    /// <summary>Газон</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sad-ogorod/lawn/")]
    HomeAndGardenGardenLawn,

    /// <summary>Семена и саженцы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sad-ogorod/seeds_and_seedlings/")]
    HomeAndGardenGardenSeedsSeedlings,

    /// <summary>Микроклимат</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sad-ogorod/microclimate/")]
    HomeAndGardenGardenMicroclimate,

    /// <summary>Горшки и кашпо</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sad-ogorod/pots_and_planters/")]
    HomeAndGardenGardenPotsPlanters,

    /// <summary>Удобрения</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sad-ogorod/fertilizers/")]
    HomeAndGardenGardenFertilizers,

    /// <summary>Грунты и субстраты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sad-ogorod/soils_and_substrates/")]
    HomeAndGardenGardenSoilsSubstrates,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sad-ogorod/garden_others/")]
    HomeAndGardenGardenOther,

    /// <summary>Предметы интерьера</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/")]
    HomeAndGardenInteriorItems,

    /// <summary>Светильники</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/")]
    HomeAndGardenInteriorItemsLightFixtures,

    /// <summary>Потолочные и настенные</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/ceiling_and_wall_lights/")]
    HomeAndGardenInteriorItemsLightFixturesCeilingAndWallLamps,

    /// <summary>Светодиодные</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/led_lights/")]
    HomeAndGardenInteriorItemsLightFixturesLed,

    /// <summary>Настольные и напольные</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/table_and_floor_lamps/")]
    HomeAndGardenInteriorItemsLightFixturesTableAndFloorLamps,

    /// <summary>Гирлянды</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/string_lights/")]
    HomeAndGardenInteriorItemsLightFixturesGarlands,

    /// <summary>Уличные</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/outdoor_lights/")]
    HomeAndGardenInteriorItemsLightFixturesOutdoorLights,

    /// <summary>Комплектующие</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/lighting_components/")]
    HomeAndGardenInteriorItemsLightFixturesComponents,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/lighting_others/")]
    HomeAndGardenInteriorItemsLightFixturesOther,

    /// <summary>Текстиль</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/tekstil/")]
    HomeAndGardenInteriorItemsTextiles,

    /// <summary>Декор окон</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/")]
    HomeAndGardenInteriorItemsWindowDecor,

    /// <summary>Шторы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/curtains/")]
    HomeAndGardenInteriorItemsWindowDecorCurtains,

    /// <summary>Жалюзи</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/blinds/")]
    HomeAndGardenInteriorItemsWindowDecorBlinds,

    /// <summary>Карнизы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/rods/")]
    HomeAndGardenInteriorItemsWindowDecorCurtainRods,

    /// <summary>Ковры</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/rugs/")]
    HomeAndGardenInteriorItemsCarpets,

    /// <summary>Картины, постеры и рамки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/paintings_posters_and_frames/")]
    HomeAndGardenInteriorItemsPaintingsPostersFrames,

    /// <summary>Вазы и искусственные цветы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/vases_and_artificial_flowers/")]
    HomeAndGardenInteriorItemsVasesArtificialFlowers,

    /// <summary>Ароматы для дома и свечи</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/home_fragrances_and_candles/")]
    HomeAndGardenInteriorItemsHomeFragrancesCandles,

    /// <summary>Предметы для хранения</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/storage_items/")]
    HomeAndGardenInteriorItemsStorageItems,

    /// <summary>Праздничный декор</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/holiday_decor/")]
    HomeAndGardenInteriorItemsHolidayDecor,

    /// <summary>Иные предметы интерьера</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/predmety-interera/inye-predmety-interera/")]
    HomeAndGardenInteriorItemsOtherInteriorItems,

    /// <summary>Товары для строительства/ремонта</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/")]
    HomeAndGardenBuildingRepairSupplies,

    /// <summary>Сантехника</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/")]
    HomeAndGardenBuildingRepairSuppliesPlumbing,

    /// <summary>Канализация и водопровод</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/sewerage_and_plumbing/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingSewageWaterSupply,

    /// <summary>Насосное оборудование</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/pumping_equipment/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingPumpingEquipment,

    /// <summary>Раковины и мойки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/sinks_and_basin/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingSinks,

    /// <summary>Водонагреватели</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/water_heaters/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingWaterHeaters,

    /// <summary>Смесители</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/faucets/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingFaucets,

    /// <summary>Унитазы, биде, писсуары</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/toilets_bidets_urinals/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingToiletsBidetsUrinals,

    /// <summary>Ванны</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/bathtubs/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingBathtubs,

    /// <summary>Душевое оборудование</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/shower_equipment/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingShowerEquipment,

    /// <summary>Магистральные фильтры для воды</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/main_water_filters/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingWaterMainFilters,

    /// <summary>Полотенцесушители</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/towel_warmers/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingTowelWarmers,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/others_santexnika/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingOther,

    /// <summary>Вентиляция</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/")]
    HomeAndGardenBuildingRepairSuppliesVentilation,

    /// <summary>Вытяжные вентиляторы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/exhaust_fans/")]
    HomeAndGardenBuildingRepairSuppliesVentilationExhaustFans,

    /// <summary>Воздуховоды</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/air_ducts/")]
    HomeAndGardenBuildingRepairSuppliesVentilationAirDucts,

    /// <summary>Комплектующие для вентиляции</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/ventilation_accessories/")]
    HomeAndGardenBuildingRepairSuppliesVentilationVentilationComponents,

    /// <summary>Вентиляционные решетки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/ventilation_grilles/")]
    HomeAndGardenBuildingRepairSuppliesVentilationVentilationGrilles,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/others_ventilation/")]
    HomeAndGardenBuildingRepairSuppliesVentilationOther,

    /// <summary>Отопление</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/")]
    HomeAndGardenBuildingRepairSuppliesHeating,

    /// <summary>Печи и камины</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/stoves_and_fireplaces/")]
    HomeAndGardenBuildingRepairSuppliesHeatingStovesFireplaces,

    /// <summary>Радиаторы отопления</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_radiators/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingRadiators,

    /// <summary>Котлы отопления</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_boilers/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingBoilers,

    /// <summary>Автоматика для систем отопления</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_system_automation/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingAutomation,

    /// <summary>Теплый пол</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/underfloor_heating/")]
    HomeAndGardenBuildingRepairSuppliesHeatingUnderfloorHeating,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/others_heating/")]
    HomeAndGardenBuildingRepairSuppliesHeatingOther,

    /// <summary>Электрика</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/")]
    HomeAndGardenBuildingRepairSuppliesElectrical,

    /// <summary>Кабели и комплектующие</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/cables_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesElectricalCablesAndComponents,

    /// <summary>Защита электросети</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/power_network_protection/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSurgeProtection,

    /// <summary>Коммутация и управление</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/switching_and_control/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSwitchingAndControl,

    /// <summary>Розетки и выключатели</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/sockets_and_switches/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSocketsSwitches,

    /// <summary>Щиты распределительные</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/distribution_boards/")]
    HomeAndGardenBuildingRepairSuppliesElectricalDistributionBoards,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/others_electrics/")]
    HomeAndGardenBuildingRepairSuppliesElectricalOther,

    /// <summary>Пиломатериалы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/")]
    HomeAndGardenBuildingRepairSuppliesLumber,

    /// <summary>Древесные плиты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/wood_boards/")]
    HomeAndGardenBuildingRepairSuppliesLumberWoodPanels,

    /// <summary>Доски</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/planks/")]
    HomeAndGardenBuildingRepairSuppliesLumberBoards,

    /// <summary>Вагонка</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/wall_panels/")]
    HomeAndGardenBuildingRepairSuppliesLumberWoodPaneling,

    /// <summary>Брус, рейки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/timber_and_slats/")]
    HomeAndGardenBuildingRepairSuppliesLumberBeamsBattens,

    /// <summary>Бревна</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/logs/")]
    HomeAndGardenBuildingRepairSuppliesLumberLogs,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/others_lumber/")]
    HomeAndGardenBuildingRepairSuppliesLumberOther,

    /// <summary>Отделочные и облицовочные материалы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterials,

    /// <summary>Напольные покрытия</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/floor_coverings/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsFlooring,

    /// <summary>Фасадные материалы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/facade_materials/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsFacadeMaterials,

    /// <summary>Декоративные элементы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/decorative_elements/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsDecorativeElements,

    /// <summary>Гипсокартон</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/drywall/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsDrywall,

    /// <summary>Плитка</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/tiles/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsTiles,

    /// <summary>Обои</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/wallpaper/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsWallpaper,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/others_finishing/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsOther,

    /// <summary>Окна / двери / стеклo / зеркала</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrors,

    /// <summary>Окна и комплектующие</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/windows_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsWindowsAndFittings,

    /// <summary>Двери и комплектующие</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/doors_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsDoorsAndFittings,

    /// <summary>Стекла</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/glass/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsGlass,

    /// <summary>Зеркала</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/mirrors/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsMirrors,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/others_windows_doors_etc/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsOther,

    /// <summary>Лакокрасочные материалы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatings,

    /// <summary>Растворители, очистители</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/solvents_and_cleaners/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsSolventsCleaners,

    /// <summary>Краски</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/paints/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsPaints,

    /// <summary>Масла, лаки, пропитки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/oils_varnishes_and_treatments/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsOilsVarnishesImpregnations,

    /// <summary>Эмали</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/enamels/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsEnamels,

    /// <summary>Грунтовки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/primers/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsPrimers,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/others_lakokrasochniye/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsOther,

    /// <summary>Металлопрокат / арматура</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebar,

    /// <summary>Арматура</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/fittings/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarRebar,

    /// <summary>Металлопрокат</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/rolled_metal/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarRolledMetal,

    /// <summary>Трубы металлические</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/metal_pipes/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarMetalPipes,

    /// <summary>Проволока и сетка</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/wire_and_mesh/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarWireAndMesh,

    /// <summary>Фермы, каркасы, заготовки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/trusses_frames_and_blanks/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarTrussesFramesBlanks,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/others_metalloprokat/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarOther,

    /// <summary>Элементы крепежа</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/")]
    HomeAndGardenBuildingRepairSuppliesFasteners,

    /// <summary>Болты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/bolts/")]
    HomeAndGardenBuildingRepairSuppliesFastenersBolts,

    /// <summary>Замки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/locks/")]
    HomeAndGardenBuildingRepairSuppliesFastenersLocks,

    /// <summary>Фиксаторы для арматуры</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/rebar_clips/")]
    HomeAndGardenBuildingRepairSuppliesFastenersRebarFixings,

    /// <summary>Зажимы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/clamps/")]
    HomeAndGardenBuildingRepairSuppliesFastenersClamps,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/others_krepezh/")]
    HomeAndGardenBuildingRepairSuppliesFastenersOther,

    /// <summary>Кирпич / бетон / пеноблоки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocks,

    /// <summary>Кирпич</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/bricks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksBricks,

    /// <summary>Цемент и сухие смеси</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/cement_and_dry_mix/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksCementDryMixes,

    /// <summary>Бетон и бетонные изделия</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/concrete_and_concrete_products/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksConcreteProducts,

    /// <summary>Пеноблоки и газоблоки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/foam_and_aerated_blocks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksFoamGasBlocks,

    /// <summary>Шлакоблоки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/cinder_blocks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksCinderBlocks,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/others_cement_bricks_etc/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksOther,

    /// <summary>Сетки и армирующие материалы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/meshes_and_reinforcing_materials/")]
    HomeAndGardenBuildingRepairSuppliesMeshesReinforcement,

    /// <summary>Пластики / поликарбонат / листовые материалы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/plastics_polycarbonate_and_sheet_materials/")]
    HomeAndGardenBuildingRepairSuppliesPlasticsPolycarbonateSheets,

    /// <summary>Прочие стройматериалы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/prochie-stroymaterialy/")]
    HomeAndGardenBuildingRepairSuppliesOtherBuildingMaterials,

    /// <summary>Инструменты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/")]
    HomeAndGardenTools,

    /// <summary>Ручной инструмент</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/")]
    HomeAndGardenToolsHandTools,

    /// <summary>Домкраты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/jacks/")]
    HomeAndGardenToolsHandToolsJacks,

    /// <summary>Малярные инструменты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/painting_tools/")]
    HomeAndGardenToolsHandToolsPaintingTools,

    /// <summary>Наборы инструментов</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/tool_sets/")]
    HomeAndGardenToolsHandToolsToolSets,

    /// <summary>Столярно-слесарные инструменты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/carpentry_and_locksmith_tools/")]
    HomeAndGardenToolsHandToolsCarpentryMetalworkTools,

    /// <summary>Ударно-рычажные инструменты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/impact_and_lever_tools/")]
    HomeAndGardenToolsHandToolsStrikingLeverTools,

    /// <summary>Режущие инструменты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/cutting_tools/")]
    HomeAndGardenToolsHandToolsCuttingTools,

    /// <summary>Шарнирно-губцевый инструмент</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/pliers_and_joint_tools/")]
    HomeAndGardenToolsHandToolsPliersTools,

    /// <summary>Электромонтажные инструменты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/electrical_installation_tools/")]
    HomeAndGardenToolsHandToolsElectricalTools,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/others_ruchnoy_tool/")]
    HomeAndGardenToolsHandToolsOther,

    /// <summary>Бензоинструмент</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/benzoinstrument/")]
    HomeAndGardenToolsPetrolTools,

    /// <summary>Электроинструмент</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/")]
    HomeAndGardenToolsPowerTools,

    /// <summary>Гайковёрты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/impact_wrenches/")]
    HomeAndGardenToolsPowerToolsImpactWrenches,

    /// <summary>Дрели и шуруповёрты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/drills_and_screwdrivers/")]
    HomeAndGardenToolsPowerToolsDrillsScrewdrivers,

    /// <summary>Болгарки (УШМ)</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/angle_grinders/")]
    HomeAndGardenToolsPowerToolsAngleGrinders,

    /// <summary>Перфораторы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/rotary_hammers/")]
    HomeAndGardenToolsPowerToolsRotaryHammers,

    /// <summary>Пилы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/saws/")]
    HomeAndGardenToolsPowerToolsSaws,

    /// <summary>Отбойные молотки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/jackhammers/")]
    HomeAndGardenToolsPowerToolsJackhammers,

    /// <summary>Плиткорезы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/tile_cutters/")]
    HomeAndGardenToolsPowerToolsTileCutters,

    /// <summary>Строительные пылесосы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/construction_vacuum_cleaners/")]
    HomeAndGardenToolsPowerToolsConstructionVacuums,

    /// <summary>Строительные миксеры</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/construction_mixers/")]
    HomeAndGardenToolsPowerToolsConstructionMixers,

    /// <summary>Строительные фены</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/heat_guns/")]
    HomeAndGardenToolsPowerToolsHeatGuns,

    /// <summary>Фрезеры</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/routers/")]
    HomeAndGardenToolsPowerToolsRoutersMilling,

    /// <summary>Запчасти и комплектующие</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/spare_parts_and_accessories_electro/")]
    HomeAndGardenToolsPowerToolsPartsAndComponents,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/others_electrotools/")]
    HomeAndGardenToolsPowerToolsOther,

    /// <summary>Пневмоинструмент</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/pnevmoinstrument/")]
    HomeAndGardenToolsPneumaticTools,

    /// <summary>Измерительные инструменты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/measuring_tools/")]
    HomeAndGardenToolsMeasuringTools,

    /// <summary>Сварочное оборудование</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/welding_equipment/")]
    HomeAndGardenToolsWeldingEquipment,

    /// <summary>Прочий инструмент</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/instrumenty/prochiy-instrument/")]
    HomeAndGardenToolsOtherTools,

    /// <summary>Комнатные растения</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/")]
    HomeAndGardenHouseplants,

    /// <summary>Пальмы и фикусы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/palms_and_ficus/")]
    HomeAndGardenHouseplantsPalmsFicuses,

    /// <summary>Кактусы и суккуленты</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/cacti_and_succulents/")]
    HomeAndGardenHouseplantsCactiSucculents,

    /// <summary>Монстеры</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/monsteras/")]
    HomeAndGardenHouseplantsMonsteras,

    /// <summary>Орхидеи</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/orchids/")]
    HomeAndGardenHouseplantsOrchids,

    /// <summary>Денежное дерево</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/money_tree/")]
    HomeAndGardenHouseplantsMoneyTree,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/others_komnatnye_rasteniya/")]
    HomeAndGardenHouseplantsOther,

    /// <summary>Посуда / кухонная утварь</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/")]
    HomeAndGardenTablewareKitchenware,

    /// <summary>Кухонная посуда</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/kitchen_cookware/")]
    HomeAndGardenTablewareKitchenwareCookware,

    /// <summary>Столовая посуда</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/dining_tableware/")]
    HomeAndGardenTablewareKitchenwareTableware,

    /// <summary>Кухонные аксессуары</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/kitchen_accessories/")]
    HomeAndGardenTablewareKitchenwareKitchenAccessories,

    /// <summary>Одноразовая посуда</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/disposable_tableware/")]
    HomeAndGardenTablewareKitchenwareDisposableTableware,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/others_posuda_utvar/")]
    HomeAndGardenTablewareKitchenwareOther,

    /// <summary>Садовый инвентарь</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/")]
    HomeAndGardenGardenTools,

    /// <summary>Садовые зонты и тенты от солнца</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/garden_umbrellas_and_sun_canopies/")]
    HomeAndGardenGardenToolsGardenUmbrellasAwnings,

    /// <summary>Стремянки и лестницы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/step_ladders_and_ladders/")]
    HomeAndGardenGardenToolsStepladdersLadders,

    /// <summary>Газонокосилки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/lawn_mowers/")]
    HomeAndGardenGardenToolsLawnMowers,

    /// <summary>Шланги для полива</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/watering_hoses/")]
    HomeAndGardenGardenToolsGardenHoses,

    /// <summary>Насосы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/pumps/")]
    HomeAndGardenGardenToolsPumps,

    /// <summary>Опрыскиватели</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/sprayers/")]
    HomeAndGardenGardenToolsSprayers,

    /// <summary>Мангалы и грили</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/barbecues_and_grills/")]
    HomeAndGardenGardenToolsGrillsBarbecues,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/others_garden_inventory/")]
    HomeAndGardenGardenToolsOther,

    /// <summary>Хозяйственный инвентарь / бытовая химия</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/")]
    HomeAndGardenHouseholdGoodsChemicals,

    /// <summary>Для уборки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/cleaning_supplies/")]
    HomeAndGardenHouseholdGoodsChemicalsCleaningSupplies,

    /// <summary>Для стирки и сушки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/laundry_and_drying/")]
    HomeAndGardenHouseholdGoodsChemicalsLaundryDrying,

    /// <summary>Для бассейнов</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/for_pools/")]
    HomeAndGardenHouseholdGoodsChemicalsForPools,

    /// <summary>Контейнеры и ёмкости</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/containers_and_storage/")]
    HomeAndGardenHouseholdGoodsChemicalsContainersTanks,

    /// <summary>Освежители и дезинфекция</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/air_fresheners_and_disinfectants/")]
    HomeAndGardenHouseholdGoodsChemicalsAirFreshenersDisinfection,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/others_xoz_inventory/")]
    HomeAndGardenHouseholdGoodsChemicalsOther,

    /// <summary>Канцтовары / расходные материалы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/")]
    HomeAndGardenStationeryConsumables,

    /// <summary>Письменные принадлежности</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/writing_supplies/")]
    HomeAndGardenStationeryConsumablesWritingSupplies,

    /// <summary>Бумажная продукция</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/paper_products/")]
    HomeAndGardenStationeryConsumablesPaperProducts,

    /// <summary>Офисные принадлежности</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/office_supplies/")]
    HomeAndGardenStationeryConsumablesOfficeSupplies,

    /// <summary>Расходные материалы</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/consumables/")]
    HomeAndGardenStationeryConsumablesConsumables,

    /// <summary>Творчество и хобби</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/arts_and_crafts/")]
    HomeAndGardenStationeryConsumablesArtsAndHobbies,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/others_stationery/")]
    HomeAndGardenStationeryConsumablesOther,

    /// <summary>Продукты питания / Напитки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/")]
    HomeAndGardenFoodDrinks,

    /// <summary>Чай, кофе, какао</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/tea_coffee_cocoa/")]
    HomeAndGardenFoodDrinksTeaCoffeeCocoa,

    /// <summary>Напитки</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/beverages/")]
    HomeAndGardenFoodDrinksDrinks,

    /// <summary>Кондитерские изделия</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/confectionery/")]
    HomeAndGardenFoodDrinksConfectionery,

    /// <summary>Мёд</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/honey/")]
    HomeAndGardenFoodDrinksHoney,

    /// <summary>Бакалея</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/groceries/")]
    HomeAndGardenFoodDrinksGroceries,

    /// <summary>Овощи и зелень</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/vegetables_and_greens/")]
    HomeAndGardenFoodDrinksVegetablesGreens,

    /// <summary>Молочные продукты, сыры, яйца</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/dairy_cheese_and_eggs/")]
    HomeAndGardenFoodDrinksDairyCheeseEggs,

    /// <summary>Фрукты и ягоды</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/fruits_and_berries/")]
    HomeAndGardenFoodDrinksFruitsBerries,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/others_food_drinks/")]
    HomeAndGardenFoodDrinksOther,

    /// <summary>Бассейны</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/pools/")]
    HomeAndGardenPools,

    /// <summary>Прочие товары для дома</summary>
    [ContentSourceCategoryRoute("/dom-i-sad/prochie-tovary-dlya-doma/")]
    HomeAndGardenOtherHomeGoods,

    /// <summary>Бизнес и услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/")]
    BusinessAndServices,

    /// <summary>Авто / мото услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/avto-moto-uslugi/")]
    BusinessAndServicesAutoMotoServices,

    /// <summary>Ремонт авто</summary>
    [ContentSourceCategoryRoute("/uslugi/avto-moto-uslugi/remont-avto/")]
    BusinessAndServicesAutoMotoServicesCarRepair,

    /// <summary>Услуги автоэлектрика</summary>
    [ContentSourceCategoryRoute("/uslugi/avto-moto-uslugi/avtoelektrik/")]
    BusinessAndServicesAutoMotoServicesAutoElectricianServices,

    /// <summary>Кузовной ремонт / малярные работы</summary>
    [ContentSourceCategoryRoute("/uslugi/avto-moto-uslugi/kuzovnoy-remont-malyarka/")]
    BusinessAndServicesAutoMotoServicesBodyworkPainting,

    /// <summary>Автомойки / химчистки / детейлинг</summary>
    [ContentSourceCategoryRoute("/uslugi/avto-moto-uslugi/avtomoyki-himchistki/")]
    BusinessAndServicesAutoMotoServicesCarWashDetailing,

    /// <summary>Ремонт мото / вело / электротранспорта</summary>
    [ContentSourceCategoryRoute("/uslugi/avto-moto-uslugi/remont-moto-velo-elektrotransporta/")]
    BusinessAndServicesAutoMotoServicesMotoBikeEvRepair,

    /// <summary>Другие авто / мото услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/avto-moto-uslugi/drugoe/")]
    BusinessAndServicesAutoMotoServicesOtherAutoMotoServices,

    /// <summary>Красота / здоровье</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/")]
    BusinessAndServicesBeautyHealth,

    /// <summary>Ногтевой сервис</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/nogtevoy-servis/")]
    BusinessAndServicesBeautyHealthNailServices,

    /// <summary>Уход за бровями и ресницами</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/uhod-brovi-resnitsy/")]
    BusinessAndServicesBeautyHealthBrowLashCare,

    /// <summary>Эпиляция / депиляция</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/epilyatsiya-depilyatsiya/")]
    BusinessAndServicesBeautyHealthHairRemoval,

    /// <summary>Парикмахерские услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/parikmaher/")]
    BusinessAndServicesBeautyHealthHairdressingServices,

    /// <summary>Сауны / бани / SPA</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/sauny-bani-spa/")]
    BusinessAndServicesBeautyHealthSaunasBathsSpa,

    /// <summary>Услуги психолога</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/psiholog/")]
    BusinessAndServicesBeautyHealthPsychologistServices,

    /// <summary>Медицинские услуги / косметология</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/meditsina-kosmetologiya/")]
    BusinessAndServicesBeautyHealthMedicalCosmetologyServices,

    /// <summary>Тату / пирсинг</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/tatu-pirsing/")]
    BusinessAndServicesBeautyHealthTattooPiercing,

    /// <summary>Услуги стилиста / визажиста</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/stilist-vizazhist/")]
    BusinessAndServicesBeautyHealthStylistMakeupServices,

    /// <summary>Другие бьюти-услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/krasota-zdorove/drugoe/")]
    BusinessAndServicesBeautyHealthOtherBeautyServices,

    /// <summary>Уборка / вывоз мусора / дезинфекция</summary>
    [ContentSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/")]
    BusinessAndServicesCleaningWasteDisinfection,

    /// <summary>Уборка / клининг</summary>
    [ContentSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/uborka-klining/")]
    BusinessAndServicesCleaningWasteDisinfectionCleaning,

    /// <summary>Химчистка / стирка</summary>
    [ContentSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/himchistka-stirka/")]
    BusinessAndServicesCleaningWasteDisinfectionDryCleaningLaundry,

    /// <summary>Вывоз мусора / услуги ассенизатора</summary>
    [ContentSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/vyvoz-musora-assenizator/")]
    BusinessAndServicesCleaningWasteDisinfectionWasteRemovalSewageServices,

    /// <summary>Дезинфекция / дезинсекция</summary>
    [ContentSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/dezinfektsiya-dezinsektsiya/")]
    BusinessAndServicesCleaningWasteDisinfectionDisinfectionPestControl,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/drugoe/")]
    BusinessAndServicesCleaningWasteDisinfectionOther,

    /// <summary>Бытовые услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/bytovye-uslugi/")]
    BusinessAndServicesHouseholdServices,

    /// <summary>Реставрация / разборка / сборка мебели</summary>
    [ContentSourceCategoryRoute("/uslugi/bytovye-uslugi/restavratsiya-razborka-sborka-mebeli/")]
    BusinessAndServicesHouseholdServicesFurnitureRestorationAssembly,

    /// <summary>Изготовление ключей / вскрытие замков</summary>
    [ContentSourceCategoryRoute("/uslugi/bytovye-uslugi/izgotovlenie-klyuchey-vskrytie-zamkov/")]
    BusinessAndServicesHouseholdServicesKeyCuttingLockOpening,

    /// <summary>Пошив / ремонт одежды / обуви</summary>
    [ContentSourceCategoryRoute("/uslugi/bytovye-uslugi/poshiv-remont-odezhdy-obuvi/")]
    BusinessAndServicesHouseholdServicesTailoringClothingShoeRepair,

    /// <summary>Ремонт часов</summary>
    [ContentSourceCategoryRoute("/uslugi/bytovye-uslugi/remont-chasov/")]
    BusinessAndServicesHouseholdServicesWatchRepair,

    /// <summary>Мастер на час</summary>
    [ContentSourceCategoryRoute("/uslugi/bytovye-uslugi/master-na-chas/")]
    BusinessAndServicesHouseholdServicesHandyman,

    /// <summary>Другие бытовые услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/bytovye-uslugi/drugoe/")]
    BusinessAndServicesHouseholdServicesOtherHouseholdServices,

    /// <summary>Услуги нянь / сиделок</summary>
    [ContentSourceCategoryRoute("/uslugi/nyani-sidelki/")]
    BusinessAndServicesNannyCaregiverServices,

    /// <summary>Продажа оборудования</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/")]
    BusinessAndServicesEquipmentForSale,

    /// <summary>Медицинское оборудование</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/medical_equipment/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipment,

    /// <summary>Ультразвуковое оборудование</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/medical_equipment/ultrasound_equipment/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentUltrasoundEquipment,

    /// <summary>Электрофорез</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/medical_equipment/electrophoresis/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentElectrophoresis,

    /// <summary>Медицинские кровати</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/medical_equipment/medical_beds/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentMedicalBeds,

    /// <summary>Другое медицинское оборудование</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/medical_equipment/drugoe/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentOtherMedicalEquipment,

    /// <summary>Станки</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/stanki/")]
    BusinessAndServicesEquipmentForSaleMachineTools,

    /// <summary>Генераторы и трансформаторы</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/generatory-transformatory/")]
    BusinessAndServicesEquipmentForSaleGeneratorsTransformers,

    /// <summary>Компрессоры</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/kompressory/")]
    BusinessAndServicesEquipmentForSaleCompressors,

    /// <summary>Стеллажи и витрины</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/stellazhi-vitriny/")]
    BusinessAndServicesEquipmentForSaleShelvingDisplays,

    /// <summary>Пищевое оборудование</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/pishchevoe-oborudovanie/")]
    BusinessAndServicesEquipmentForSaleFoodEquipment,

    /// <summary>Дробилки, измельчители</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/drobilki-izmelchiteli/")]
    BusinessAndServicesEquipmentForSaleShreddersChippers,

    /// <summary>Другое оборудование</summary>
    [ContentSourceCategoryRoute("/uslugi/oborudovanie/drugoe/")]
    BusinessAndServicesEquipmentForSaleOtherEquipment,

    /// <summary>Продажа бизнеса</summary>
    [ContentSourceCategoryRoute("/uslugi/prodazha-biznesa/")]
    BusinessAndServicesBusinessForSale,

    /// <summary>Сырьё / материалы</summary>
    [ContentSourceCategoryRoute("/uslugi/syre-materialy/")]
    BusinessAndServicesRawMaterials,

    /// <summary>Обслуживание / ремонт техники</summary>
    [ContentSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/")]
    BusinessAndServicesApplianceRepair,

    /// <summary>Ремонт и установка спутникового ТВ</summary>
    [ContentSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/remont-i-ustanovka-sputnikovogo-tv/")]
    BusinessAndServicesApplianceRepairSatelliteTvRepairInstall,

    /// <summary>Бытовая техника</summary>
    [ContentSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/bytovaya-tehnika/")]
    BusinessAndServicesApplianceRepairHomeAppliances,

    /// <summary>Мобильные телефоны / планшеты</summary>
    [ContentSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/mobilnye-ustroystva-telefoniya/")]
    BusinessAndServicesApplianceRepairMobilePhonesTablets,

    /// <summary>Ноутбуки / компьютерная техника</summary>
    [ContentSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/kompyuternaya-tehnika-igrovye-pristavki/")]
    BusinessAndServicesApplianceRepairLaptopsComputers,

    /// <summary>Фото / видео / аудио техника</summary>
    [ContentSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/foto-video-audio-tehnika/")]
    BusinessAndServicesApplianceRepairPhotoVideoAudioEquipment,

    /// <summary>Климатическая техника</summary>
    [ContentSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/klimaticheskaya-tehnika/")]
    BusinessAndServicesApplianceRepairClimateEquipment,

    /// <summary>Ремонт другой техники</summary>
    [ContentSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/postavka-remont-obsluzhivanie-oborudovaniya/")]
    BusinessAndServicesApplianceRepairOtherEquipmentRepair,

    /// <summary>Игровые приставки</summary>
    [ContentSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/igrovye-pristavki/")]
    BusinessAndServicesApplianceRepairGameConsoles,

    /// <summary>Перевозки / аренда транспорта</summary>
    [ContentSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/")]
    BusinessAndServicesTransportVehicleRental,

    /// <summary>Прокат авто</summary>
    [ContentSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/prokat-avto/")]
    BusinessAndServicesTransportVehicleRentalCarRental,

    /// <summary>Прокат спецтехники</summary>
    [ContentSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/prokat-spetstehniki/")]
    BusinessAndServicesTransportVehicleRentalSpecialMachineryRental,

    /// <summary>Грузоперевозки</summary>
    [ContentSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/gruzoperevozki/")]
    BusinessAndServicesTransportVehicleRentalFreightTransport,

    /// <summary>Пассажирские перевозки</summary>
    [ContentSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/passazhirskie-perevozki/")]
    BusinessAndServicesTransportVehicleRentalPassengerTransport,

    /// <summary>Услуги эвакуатора</summary>
    [ContentSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/evakuator/")]
    BusinessAndServicesTransportVehicleRentalTowTruckServices,

    /// <summary>Услуги грузчиков</summary>
    [ContentSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/gruzchiki/")]
    BusinessAndServicesTransportVehicleRentalMoversServices,

    /// <summary>Такси / трансфер</summary>
    [ContentSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/taksi-transfer/")]
    BusinessAndServicesTransportVehicleRentalTaxiTransfer,

    /// <summary>Трезвый водитель / перегон</summary>
    [ContentSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/trezviy-voditel-peregon/")]
    BusinessAndServicesTransportVehicleRentalSoberDriverCarDelivery,

    /// <summary>Другие транспортные услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/drugoe/")]
    BusinessAndServicesTransportVehicleRentalOtherTransportServices,

    /// <summary>Прокат товаров</summary>
    [ContentSourceCategoryRoute("/uslugi/prokat-tovarov/")]
    BusinessAndServicesGoodsRental,

    /// <summary>Прокат инструментов и оборудования</summary>
    [ContentSourceCategoryRoute("/uslugi/prokat-tovarov/instrument-oborudovaniye/")]
    BusinessAndServicesGoodsRentalToolEquipmentRental,

    /// <summary>Прокат одежды</summary>
    [ContentSourceCategoryRoute("/uslugi/prokat-tovarov/odezhda/")]
    BusinessAndServicesGoodsRentalClothingRental,

    /// <summary>Прокат электроники</summary>
    [ContentSourceCategoryRoute("/uslugi/prokat-tovarov/elektronika/")]
    BusinessAndServicesGoodsRentalElectronicsRental,

    /// <summary>Прокат товаров для мероприятий</summary>
    [ContentSourceCategoryRoute("/uslugi/prokat-tovarov/tovary-dlya-meropriyatiy/")]
    BusinessAndServicesGoodsRentalEventGoodsRental,

    /// <summary>Прокат прочих товаров</summary>
    [ContentSourceCategoryRoute("/uslugi/prokat-tovarov/drugoe/")]
    BusinessAndServicesGoodsRentalOtherGoodsRental,

    /// <summary>Строительство / ремонт / отделка</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/")]
    BusinessAndServicesConstructionRepairFinishing,

    /// <summary>Cтроительные услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServices,

    /// <summary>Строительство под ключ</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/pod-klyuch/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesTurnkeyConstruction,

    /// <summary>Стяжка пола</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/styazhka-pola/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesFloorScreed,

    /// <summary>Сварочные работы</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/svarochnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesWeldingWorks,

    /// <summary>Земляные работы</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/zemlyanye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesEarthworks,

    /// <summary>Кровельные работы</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/krovelnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesRoofing,

    /// <summary>Алмазное бурение / резка</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/almaznoe-burenie-rezka/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesDiamondDrillingCutting,

    /// <summary>Фундаментные работы</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/fundamentnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesFoundationWorks,

    /// <summary>Асфальтирование</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/asfaltirovanie/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesAsphalting,

    /// <summary>Кладочные работы</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/kladochnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesMasonry,

    /// <summary>Другие строительные услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/drugoe_1/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesOtherConstructionServices,

    /// <summary>Архитектура / дизайн</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/dizayn-arhitektura/")]
    BusinessAndServicesConstructionRepairFinishingArchitectureDesign,

    /// <summary>Отделка / ремонт</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/otdelka-remont/")]
    BusinessAndServicesConstructionRepairFinishingFinishingRenovation,

    /// <summary>Изготовление / монтаж окон, дверей, балконов</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/okna-dveri-balkony/")]
    BusinessAndServicesConstructionRepairFinishingWindowsDoorsBalconiesInstall,

    /// <summary>Сантехника / коммуникации / отопление</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/santehnika-kommunikatsii/")]
    BusinessAndServicesConstructionRepairFinishingPlumbingUtilitiesHeating,

    /// <summary>Вентиляция / кондиционирование</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/ventilyatsiya-konditsionirovanie/")]
    BusinessAndServicesConstructionRepairFinishingVentilationAirConditioning,

    /// <summary>Электрика / электромонтаж</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/elektrika/")]
    BusinessAndServicesConstructionRepairFinishingElectricalInstallation,

    /// <summary>Готовые конструкции</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/gotovye-konstruktsii/")]
    BusinessAndServicesConstructionRepairFinishingReadyStructures,

    /// <summary>Другие услуги строительства и ремонта</summary>
    [ContentSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/drugoe/")]
    BusinessAndServicesConstructionRepairFinishingOtherConstructionRepairServices,

    /// <summary>Деловые услуги / маркетинг</summary>
    [ContentSourceCategoryRoute("/uslugi/delovye-uslugi/")]
    BusinessAndServicesBusinessServicesMarketing,

    /// <summary>Создание сайтов / автоматизация</summary>
    [ContentSourceCategoryRoute("/uslugi/delovye-uslugi/sozdanie-saytov-avtomatizatsiya/")]
    BusinessAndServicesBusinessServicesMarketingWebsitesAutomation,

    /// <summary>Полиграфия / дизайн / печать</summary>
    [ContentSourceCategoryRoute("/uslugi/delovye-uslugi/poligrafiya-dizayn-pechat/")]
    BusinessAndServicesBusinessServicesMarketingPrintingDesign,

    /// <summary>Наружная реклама / вывески</summary>
    [ContentSourceCategoryRoute("/uslugi/delovye-uslugi/naruzhnaya-reklama-vyveski/")]
    BusinessAndServicesBusinessServicesMarketingOutdoorAdvertisingSigns,

    /// <summary>Маркетинговые услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/delovye-uslugi/marketing/")]
    BusinessAndServicesBusinessServicesMarketingMarketingServices,

    /// <summary>Другие деловые услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/delovye-uslugi/drugoe/")]
    BusinessAndServicesBusinessServicesMarketingOtherBusinessServices,

    /// <summary>Образование / курсы / репетиторство / спорт</summary>
    [ContentSourceCategoryRoute("/uslugi/obrazovanie/")]
    BusinessAndServicesEducationCoursesTutoringSport,

    /// <summary>Языковые курсы</summary>
    [ContentSourceCategoryRoute("/uslugi/obrazovanie/yazykovye-kursy/")]
    BusinessAndServicesEducationCoursesTutoringSportLanguageCourses,

    /// <summary>Репетиторы</summary>
    [ContentSourceCategoryRoute("/uslugi/obrazovanie/repetitory/")]
    BusinessAndServicesEducationCoursesTutoringSportTutors,

    /// <summary>IT курсы</summary>
    [ContentSourceCategoryRoute("/uslugi/obrazovanie/it-kursy/")]
    BusinessAndServicesEducationCoursesTutoringSportItCourses,

    /// <summary>Уроки музыки</summary>
    [ContentSourceCategoryRoute("/uslugi/obrazovanie/uroki-muzyki/")]
    BusinessAndServicesEducationCoursesTutoringSportMusicLessons,

    /// <summary>Спортивные секции / танцы</summary>
    [ContentSourceCategoryRoute("/uslugi/obrazovanie/sportivnye-sektsii-tantsy/")]
    BusinessAndServicesEducationCoursesTutoringSportSportsClassesDance,

    /// <summary>Автошколы / автоинструкторы</summary>
    [ContentSourceCategoryRoute("/uslugi/obrazovanie/avtoshkoly-avtoinstruktory/")]
    BusinessAndServicesEducationCoursesTutoringSportDrivingSchoolsInstructors,

    /// <summary>Другие услуги образования</summary>
    [ContentSourceCategoryRoute("/uslugi/obrazovanie/drugoe/")]
    BusinessAndServicesEducationCoursesTutoringSportOtherEducationServices,

    /// <summary>Бухгалтерские / финансовые услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/finansovye-uslugi/")]
    BusinessAndServicesAccountingFinancialServices,

    /// <summary>Услуги для животных</summary>
    [ContentSourceCategoryRoute("/uslugi/uslugi-dlya-zhivotnyh/")]
    BusinessAndServicesPetServices,

    /// <summary>Услуги перевода / набор текста</summary>
    [ContentSourceCategoryRoute("/uslugi/uslugi-perevodchikov-nabor-teksta/")]
    BusinessAndServicesTranslationTypingServices,

    /// <summary>Организация мероприятий / фото / видео</summary>
    [ContentSourceCategoryRoute("/uslugi/razvlechenie-foto-video/")]
    BusinessAndServicesEventsPhotoVideo,

    /// <summary>Организация мероприятий</summary>
    [ContentSourceCategoryRoute("/uslugi/razvlechenie-foto-video/organizatsiya-meropriyatiy/")]
    BusinessAndServicesEventsPhotoVideoEventOrganization,

    /// <summary>Фото / видео услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/razvlechenie-foto-video/foto-video/")]
    BusinessAndServicesEventsPhotoVideoPhotoVideoServices,

    /// <summary>Кулинарные услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/razvlechenie-foto-video/kulinarnye-uslugi/")]
    BusinessAndServicesEventsPhotoVideoCookingServices,

    /// <summary>Другие услуги для мероприятий</summary>
    [ContentSourceCategoryRoute("/uslugi/razvlechenie-foto-video/drugoe/")]
    BusinessAndServicesEventsPhotoVideoOtherEventServices,

    /// <summary>Туризм</summary>
    [ContentSourceCategoryRoute("/uslugi/turizm/")]
    BusinessAndServicesTourism,

    /// <summary>Горящий туры / Тур пакет</summary>
    [ContentSourceCategoryRoute("/uslugi/turizm/goryashchiy-tury-pakety/")]
    BusinessAndServicesTourismLastMinuteToursPackages,

    /// <summary>Внутренний туризм</summary>
    [ContentSourceCategoryRoute("/uslugi/turizm/vnutrenniy-turizm/")]
    BusinessAndServicesTourismDomesticTourism,

    /// <summary>Оформление виз / иммиграция</summary>
    [ContentSourceCategoryRoute("/uslugi/turizm/vizy-immigratsiya/")]
    BusinessAndServicesTourismVisaImmigrationServices,

    /// <summary>Гиды / экскурсоводы</summary>
    [ContentSourceCategoryRoute("/uslugi/turizm/gidy-ekskursovody/")]
    BusinessAndServicesTourismTourGuides,

    /// <summary>Паломничество</summary>
    [ContentSourceCategoryRoute("/uslugi/turizm/palomnichestvo/")]
    BusinessAndServicesTourismPilgrimage,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/uslugi/turizm/drugoe/")]
    BusinessAndServicesTourismOther,

    /// <summary>Юридические услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/yuridicheskie-uslugi/")]
    BusinessAndServicesLegalServices,

    /// <summary>Доставка еды</summary>
    [ContentSourceCategoryRoute("/uslugi/dostavka-edy/")]
    BusinessAndServicesFoodDelivery,

    /// <summary>Спортивные комплексы</summary>
    [ContentSourceCategoryRoute("/uslugi/sportivnye-kompleksy/")]
    BusinessAndServicesSportsComplexes,

    /// <summary>Прочие услуги</summary>
    [ContentSourceCategoryRoute("/uslugi/prochie-usligi/")]
    BusinessAndServicesOtherServices,

    /// <summary>Детский мир</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/")]
    KidsWorld,

    /// <summary>Детская одежда</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/")]
    KidsWorldKidsClothing,

    /// <summary>Одежда для мальчиков</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/")]
    KidsWorldKidsClothingBoysClothing,

    /// <summary>Верхняя одежда</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/outerwear/")]
    KidsWorldKidsClothingBoysClothingOuterwear,

    /// <summary>Брюки и шорты</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/trousers_and_shorts/")]
    KidsWorldKidsClothingBoysClothingTrousersAndShorts,

    /// <summary>Комбинезоны</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/jumpsuit/")]
    KidsWorldKidsClothingBoysClothingJumpsuits,

    /// <summary>Свитеры и толстовки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/sweaters_and_hoodies/")]
    KidsWorldKidsClothingBoysClothingSweatersHoodies,

    /// <summary>Футболки и майки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/t-shirts/")]
    KidsWorldKidsClothingBoysClothingTShirtsTankTops,

    /// <summary>Рубашки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/shirts/")]
    KidsWorldKidsClothingBoysClothingShirts,

    /// <summary>Пиджаки и костюмы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/jackets_and_suits/")]
    KidsWorldKidsClothingBoysClothingBlazersSuits,

    /// <summary>Белье и домашняя одежда</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/linen_and_home_clothes/")]
    KidsWorldKidsClothingBoysClothingUnderwearLoungewear,

    /// <summary>Пляжная одежда</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/beachwear/")]
    KidsWorldKidsClothingBoysClothingBeachwear,

    /// <summary>Аксессуары</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/accessories/")]
    KidsWorldKidsClothingBoysClothingAccessories,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/other/")]
    KidsWorldKidsClothingBoysClothingOther,

    /// <summary>Одежда для девочек</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/")]
    KidsWorldKidsClothingGirlsClothing,

    /// <summary>Верхняя одежда</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/outerwear_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingOuterwear,

    /// <summary>Платья и юбки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/dresses_and_trousers_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingDressesSkirts,

    /// <summary>Брюки и шорты</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/trousers_and_shortskids_girls/")]
    KidsWorldKidsClothingGirlsClothingTrousersAndShorts,

    /// <summary>Комбинезоны</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/jumpsuit_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingJumpsuits,

    /// <summary>Свитеры и толстовки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/sweaters_and_hoodies_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingSweatersHoodies,

    /// <summary>Футболки и топы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/t-shirts_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingTShirtsTops,

    /// <summary>Блузки и рубашки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/blouses_and_shirts_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBlousesShirts,

    /// <summary>Пиджаки и костюмы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/jackets_and_suits_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBlazersSuits,

    /// <summary>Бельё и домашняя одежда</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/underwear_and_home_clothes_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingUnderwearAndLoungewear,

    /// <summary>Пляжная одежда</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/beachwear_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBeachwear,

    /// <summary>Аксессуары</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/accessories_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingAccessories,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/other_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingOther,

    /// <summary>Одежда для новорожденных</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/")]
    KidsWorldKidsClothingNewbornClothing,

    /// <summary>Комбинезоны</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/jumpsuit_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingJumpsuits,

    /// <summary>Комплекты</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/sets_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingSets,

    /// <summary>Слипы и боди</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/slips_and_bodysuits/")]
    KidsWorldKidsClothingNewbornClothingSleepsuitsBodysuits,

    /// <summary>Верхняя одежда</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/outerwear_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingOuterwear,

    /// <summary>Конверт на выписку</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/envelope_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingNewbornSwaddleEnvelopes,

    /// <summary>Аксессуары</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/accessories_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingAccessories,

    /// <summary>Сапоги</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/boots_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingHighBoots,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/other_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingOther,

    /// <summary>Детская обувь</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/")]
    KidsWorldKidsShoes,

    /// <summary>Обувь для девочек</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/")]
    KidsWorldKidsShoesGirlsShoes,

    /// <summary>Кроссовки и кеды</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sneakers_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSneakers,

    /// <summary>Сапоги и ботинки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/boots_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesBootsAndAnkleBoots,

    /// <summary>Туфли и босоножки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesShoesAndSandals,

    /// <summary>Сандалии и сланцы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sandals_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSandalsFlipFlops,

    /// <summary>Спортивная обувь</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sport_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSportsShoes,

    /// <summary>Домашняя обувь</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/home_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesHomeFootwear,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/other_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesOther,

    /// <summary>Обувь для мальчиков</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/")]
    KidsWorldKidsShoesBoysShoes,

    /// <summary>Сапоги</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/boots_kids_boys/")]
    KidsWorldKidsShoesBoysShoesHighBoots,

    /// <summary>Ботинки и туфли</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesShoesAndBoots,

    /// <summary>Кроссовки и кеды</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sneakers_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSneakers,

    /// <summary>Сандалии и сланцы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sandals_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSandalsFlipFlops,

    /// <summary>Спортивная обувь</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sport_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSportsShoes,

    /// <summary>Домашняя обувь</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/home_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesHomeFootwear,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/other_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesOther,

    /// <summary>Обувь для малышей</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/")]
    KidsWorldKidsShoesBabyShoes,

    /// <summary>Сапоги</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/boots_kids_baby/")]
    KidsWorldKidsShoesBabyShoesHighBoots,

    /// <summary>Ботинки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/shoes_kids_baby/")]
    KidsWorldKidsShoesBabyShoesBoots,

    /// <summary>Сандалии и сланцы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/sandals_kids_baby/")]
    KidsWorldKidsShoesBabyShoesSandalsFlipFlops,

    /// <summary>Кроссовки и кеды для малышей</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/sneakers_kids_baby_shoes/")]
    KidsWorldKidsShoesBabyShoesBabySneakers,

    /// <summary>Пинетки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/pinets_kids_baby/")]
    KidsWorldKidsShoesBabyShoesBabyBooties,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/others_kids_baby_shoes/")]
    KidsWorldKidsShoesBabyShoesOther,

    /// <summary>Детские коляски</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/")]
    KidsWorldStrollers,

    /// <summary>Обычные коляски</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/simple_strollers/")]
    KidsWorldStrollersRegularStrollers,

    /// <summary>Коляски-трансформеры</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/transformer_strollers/")]
    KidsWorldStrollersConvertibleStrollers,

    /// <summary>Коляски-люльки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/basinnet_strollers/")]
    KidsWorldStrollersPramStrollers,

    /// <summary>Коляски для двойни</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/twin_strollers/")]
    KidsWorldStrollersTwinStrollers,

    /// <summary>Аксессуары и комплектующие</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/accessories_strollers/")]
    KidsWorldStrollersAccessoriesAndComponents,

    /// <summary>Детские автокресла</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskie-avtokresla/")]
    KidsWorldCarSeats,

    /// <summary>Детская мебель</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/")]
    KidsWorldKidsFurniture,

    /// <summary>Манежи для детей</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/manej_kids_furniture/")]
    KidsWorldKidsFurniturePlaypens,

    /// <summary>Детские кровати и колыбели</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/cradles_kids_furniture/")]
    KidsWorldKidsFurnitureCribsCradles,

    /// <summary>Детские столы и стулья</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/seats_chairs_kids_furniture/")]
    KidsWorldKidsFurnitureKidsTablesChairs,

    /// <summary>Детские гарнитуры</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/headsets_kids_furniture/")]
    KidsWorldKidsFurnitureKidsHeadsets,

    /// <summary>Комплекты детской мебели</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/complect_kids_furniture/")]
    KidsWorldKidsFurnitureKidsFurnitureSets,

    /// <summary>Детские матрасы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/mattress_kids_furniture/")]
    KidsWorldKidsFurnitureKidsMattresses,

    /// <summary>Детские шезлонги</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/lounge_kids_furniture/")]
    KidsWorldKidsFurnitureBabyBouncers,

    /// <summary>Детские шкафы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/closets_kids_furniture/")]
    KidsWorldKidsFurnitureKidsWardrobes,

    /// <summary>Детские кресла</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/seats_kids_furniture/")]
    KidsWorldKidsFurnitureKidsChairs,

    /// <summary>Детские комоды</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/dressers_kids_furniture/")]
    KidsWorldKidsFurnitureKidsDressers,

    /// <summary>Бортики на кровать</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/bumpers_kids_furniture/")]
    KidsWorldKidsFurnitureCribBumpers,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskaya-mebel/others_kids_furniture/")]
    KidsWorldKidsFurnitureOther,

    /// <summary>Игрушки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/")]
    KidsWorldToys,

    /// <summary>Конструкторы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/constructors_toys/")]
    KidsWorldToysConstructionToys,

    /// <summary>Куклы и аксессуары</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/barbie_accessories_toys/")]
    KidsWorldToysDollsAccessories,

    /// <summary>Погремушки и прорезыватели</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/rattles_toys/")]
    KidsWorldToysRattlesTeethers,

    /// <summary>Мягкие игрушки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/soft_toys/")]
    KidsWorldToysPlushToys,

    /// <summary>Машинки и техника</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/cars_toys/")]
    KidsWorldToysToyCarsVehicles,

    /// <summary>Товары для творчества</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/creator_toys/")]
    KidsWorldToysCraftSupplies,

    /// <summary>Игрушечное оружие</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/weapons_toys/")]
    KidsWorldToysToyWeapons,

    /// <summary>Игрушки для малышей (развивающие)</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/developing_toys/")]
    KidsWorldToysBabyToysEducational,

    /// <summary>Пазлы и головоломки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/puzzles_toys/")]
    KidsWorldToysPuzzles,

    /// <summary>Настольные игры</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/table_toys/")]
    KidsWorldToysBoardGames,

    /// <summary>Игровые фигурки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/figures_toys/")]
    KidsWorldToysActionFigures,

    /// <summary>Роботы и трансформеры</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/robots_toys/")]
    KidsWorldToysRobotsTransformers,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/igrushki/others_toys/")]
    KidsWorldToysOther,

    /// <summary>Детский транспорт</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskiy-transport/")]
    KidsWorldKidsTransport,

    /// <summary>Детские самокаты</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskiy-transport/scooters_children/")]
    KidsWorldKidsTransportKidsScooters,

    /// <summary>Детские велосипеды и беговелы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskiy-transport/bicycles_children/")]
    KidsWorldKidsTransportKidsBikesBalanceBikes,

    /// <summary>Детские электромобили</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskiy-transport/electro_children/")]
    KidsWorldKidsTransportKidsElectricCars,

    /// <summary>Детские ролики</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskiy-transport/rollers_children/")]
    KidsWorldKidsTransportKidsRollerSkates,

    /// <summary>Детские ходунки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskiy-transport/walkers_children/")]
    KidsWorldKidsTransportBabyWalkers,

    /// <summary>Запчасти и аксессуары</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskiy-transport/parts_children/")]
    KidsWorldKidsTransportPartsAndAccessories,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/detskiy-transport/others_children_transport/")]
    KidsWorldKidsTransportOther,

    /// <summary>Кормление</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/kormlenie/")]
    KidsWorldFeeding,

    /// <summary>Детское питание</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/kormlenie/baby_food/")]
    KidsWorldFeedingBabyFood,

    /// <summary>Детские витамины</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/kormlenie/kids_vitamins/")]
    KidsWorldFeedingKidsVitamins,

    /// <summary>Молокоотсосы</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/kormlenie/breast_pumps/")]
    KidsWorldFeedingBreastPumps,

    /// <summary>Детские бутылочки и соски</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/kormlenie/baby_bottles_and_nipples/")]
    KidsWorldFeedingBabyBottlesPacifiers,

    /// <summary>Подогреватель для бутылочек и стерилизатор</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/kormlenie/bottle_warmer_sterilizer/")]
    KidsWorldFeedingBottleWarmersSterilizers,

    /// <summary>Детская посуда</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/kormlenie/kids_tableware/")]
    KidsWorldFeedingKidsTableware,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/kormlenie/others_children_feeding/")]
    KidsWorldFeedingOther,

    /// <summary>Товары для школьников</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/")]
    KidsWorldSchoolSupplies,

    /// <summary>Школьные рюкзаки</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_backpacks/")]
    KidsWorldSchoolSuppliesSchoolBackpacks,

    /// <summary>Школьная канцелярия</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_stationery/")]
    KidsWorldSchoolSuppliesSchoolStationery,

    /// <summary>Товары для рисования</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/drawing_supplies/")]
    KidsWorldSchoolSuppliesDrawingSupplies,

    /// <summary>Школьные учебники и учебные пособия</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_textbooks_and_study_guides/")]
    KidsWorldSchoolSuppliesSchoolTextbooks,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/others_goods_for_school/")]
    KidsWorldSchoolSuppliesOther,

    /// <summary>Прочие детские товары</summary>
    [ContentSourceCategoryRoute("/detskiy-mir/prochie-detskie-tovary/")]
    KidsWorldOtherKidsGoods,

    /// <summary>Животные</summary>
    [ContentSourceCategoryRoute("/zhivotnye/")]
    Animals,

    /// <summary>Собаки</summary>
    [ContentSourceCategoryRoute("/zhivotnye/sobaki/")]
    AnimalsDogs,

    /// <summary>Кошки</summary>
    [ContentSourceCategoryRoute("/zhivotnye/koshki/")]
    AnimalsCats,

    /// <summary>Аквариумистика</summary>
    [ContentSourceCategoryRoute("/zhivotnye/akvariumnye-rybki/")]
    AnimalsAquaristics,

    /// <summary>Птицы</summary>
    [ContentSourceCategoryRoute("/zhivotnye/ptitsy/")]
    AnimalsBirds,

    /// <summary>Грызуны</summary>
    [ContentSourceCategoryRoute("/zhivotnye/gryzuny/")]
    AnimalsRodents,

    /// <summary>Сельхоз животные</summary>
    [ContentSourceCategoryRoute("/zhivotnye/selskohozyaystvennye-zhivotnye/")]
    AnimalsFarmAnimals,

    /// <summary>Зоотовары</summary>
    [ContentSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/")]
    AnimalsPetSupplies,

    /// <summary>Корм для животных</summary>
    [ContentSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_food/")]
    AnimalsPetSuppliesPetFood,

    /// <summary>Переноски для животных</summary>
    [ContentSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_carriers/")]
    AnimalsPetSuppliesPetCarriers,

    /// <summary>Домик для животных</summary>
    [ContentSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_house/")]
    AnimalsPetSuppliesPetHouses,

    /// <summary>Одежда для животных</summary>
    [ContentSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_clothing/")]
    AnimalsPetSuppliesPetClothing,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_others/")]
    AnimalsPetSuppliesOther,

    /// <summary>Вязка</summary>
    [ContentSourceCategoryRoute("/zhivotnye/vyazka/")]
    AnimalsBreeding,

    /// <summary>Бюро находок</summary>
    [ContentSourceCategoryRoute("/zhivotnye/byuro-nahodok/")]
    AnimalsLostAndFound,

    /// <summary>Другие животные</summary>
    [ContentSourceCategoryRoute("/zhivotnye/drugie-zhivotnye/")]
    AnimalsOtherAnimals,

    /// <summary>Животные даром</summary>
    [ContentSourceCategoryRoute("/zhivotnye/zhivotnye-darom/")]
    AnimalsFreeAnimals,

    /// <summary>Работа</summary>
    [ContentSourceCategoryRoute("/rabota/")]
    Jobs,

    /// <summary>Розничная торговля / Продажи</summary>
    [ContentSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/")]
    JobsRetailSales,

    /// <summary>Оператор / менеджер по продажам</summary>
    [ContentSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/operator-menedzher-prodazh/")]
    JobsRetailSalesSalesOperatorManager,

    /// <summary>Продавец-консультант</summary>
    [ContentSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/prodavec-konsultant/")]
    JobsRetailSalesSalesConsultant,

    /// <summary>Кассир</summary>
    [ContentSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/kassir/")]
    JobsRetailSalesCashier,

    /// <summary>Торговый представитель</summary>
    [ContentSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/torgoviy-predstavitel/")]
    JobsRetailSalesSalesRepresentative,

    /// <summary>Менеджер магазина / супервайзер</summary>
    [ContentSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/menedzher-supervayzer/")]
    JobsRetailSalesStoreManagerSupervisor,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/drugoe/")]
    JobsRetailSalesOther,

    /// <summary>Транспорт / логистика / склад</summary>
    [ContentSourceCategoryRoute("/rabota/transport-logistika/")]
    JobsTransportLogisticsWarehouse,

    /// <summary>Водитель</summary>
    [ContentSourceCategoryRoute("/rabota/transport-logistika/voditel/")]
    JobsTransportLogisticsWarehouseDriver,

    /// <summary>Курьер</summary>
    [ContentSourceCategoryRoute("/rabota/transport-logistika/kurer/")]
    JobsTransportLogisticsWarehouseCourier,

    /// <summary>Таксист</summary>
    [ContentSourceCategoryRoute("/rabota/transport-logistika/taksist/")]
    JobsTransportLogisticsWarehouseTaxiDriver,

    /// <summary>Экспедитор</summary>
    [ContentSourceCategoryRoute("/rabota/transport-logistika/ekspeditor/")]
    JobsTransportLogisticsWarehouseFreightForwarder,

    /// <summary>Диспетчер / логист</summary>
    [ContentSourceCategoryRoute("/rabota/transport-logistika/dispetcher/")]
    JobsTransportLogisticsWarehouseDispatcherLogistician,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/transport-logistika/drugoe/")]
    JobsTransportLogisticsWarehouseOther,

    /// <summary>Строительство</summary>
    [ContentSourceCategoryRoute("/rabota/stroitelstvo/")]
    JobsConstruction,

    /// <summary>Сантехник</summary>
    [ContentSourceCategoryRoute("/rabota/stroitelstvo/santekhnik/")]
    JobsConstructionPlumber,

    /// <summary>Маляр-штукатур</summary>
    [ContentSourceCategoryRoute("/rabota/stroitelstvo/malyar-shtukatur/")]
    JobsConstructionPainterPlasterer,

    /// <summary>Электрик</summary>
    [ContentSourceCategoryRoute("/rabota/stroitelstvo/elektrik/")]
    JobsConstructionElectrician,

    /// <summary>Сварщик</summary>
    [ContentSourceCategoryRoute("/rabota/stroitelstvo/svarshchik/")]
    JobsConstructionWelder,

    /// <summary>Разнорабочий / подсобник</summary>
    [ContentSourceCategoryRoute("/rabota/stroitelstvo/raznorabochiy-podsobnik/")]
    JobsConstructionLaborerHelper,

    /// <summary>Инженер</summary>
    [ContentSourceCategoryRoute("/rabota/stroitelstvo/inzhener/")]
    JobsConstructionEngineer,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/stroitelstvo/drugoe/")]
    JobsConstructionOther,

    /// <summary>Бары / рестораны</summary>
    [ContentSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/")]
    JobsBarsRestaurants,

    /// <summary>Шеф-повар / повар</summary>
    [ContentSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/povar/")]
    JobsBarsRestaurantsChefCook,

    /// <summary>Официант</summary>
    [ContentSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/oficiant/")]
    JobsBarsRestaurantsWaiter,

    /// <summary>Бармен / бариста</summary>
    [ContentSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/barmen-barista/")]
    JobsBarsRestaurantsBartenderBarista,

    /// <summary>Шашлычник / мангальщик / фаст фуд</summary>
    [ContentSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/shashlychnik-mangalshchik-fast-fud/")]
    JobsBarsRestaurantsGrillCookFastFood,

    /// <summary>Уборщица / посудомойщица</summary>
    [ContentSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/uborshchica/")]
    JobsBarsRestaurantsCleanerDishwasher,

    /// <summary>Пекарь / кондитер</summary>
    [ContentSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/pekar-konditer/")]
    JobsBarsRestaurantsBakerPastryChef,

    /// <summary>Администратор / менеджер</summary>
    [ContentSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/administrator-restorana/")]
    JobsBarsRestaurantsAdministratorManager,

    /// <summary>Кассир</summary>
    [ContentSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/kassir/")]
    JobsBarsRestaurantsCashier,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/drugoe/")]
    JobsBarsRestaurantsOther,

    /// <summary>Юриспруденция / бухгалтерия / финансы</summary>
    [ContentSourceCategoryRoute("/rabota/yurisprudentsiya-i-buhgalteriya/")]
    JobsLawAccountingFinance,

    /// <summary>Охрана / безопасность</summary>
    [ContentSourceCategoryRoute("/rabota/ohrana-bezopasnost/")]
    JobsSecurity,

    /// <summary>Домашний персонал</summary>
    [ContentSourceCategoryRoute("/rabota/domashniy-personal/")]
    JobsDomesticStaff,

    /// <summary>Няня / сиделка</summary>
    [ContentSourceCategoryRoute("/rabota/domashniy-personal/nyanya/")]
    JobsDomesticStaffNannyCaregiver,

    /// <summary>Домработница</summary>
    [ContentSourceCategoryRoute("/rabota/domashniy-personal/domrabotnica/")]
    JobsDomesticStaffHousekeeper,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/domashniy-personal/drugoe/")]
    JobsDomesticStaffOther,

    /// <summary>Красота / фитнес / спорт</summary>
    [ContentSourceCategoryRoute("/rabota/krasota-fitnes-sport/")]
    JobsBeautyFitnessSport,

    /// <summary>Мастер маникюра и педикюра</summary>
    [ContentSourceCategoryRoute("/rabota/krasota-fitnes-sport/master-manikyura-pedikyura/")]
    JobsBeautyFitnessSportManicurePedicureMaster,

    /// <summary>Парикмахер</summary>
    [ContentSourceCategoryRoute("/rabota/krasota-fitnes-sport/parikmakher/")]
    JobsBeautyFitnessSportHairdresser,

    /// <summary>Лешмейкер / бровист</summary>
    [ContentSourceCategoryRoute("/rabota/krasota-fitnes-sport/leshmeyker-brovist/")]
    JobsBeautyFitnessSportLashBrowArtist,

    /// <summary>Стилист</summary>
    [ContentSourceCategoryRoute("/rabota/krasota-fitnes-sport/stilist/")]
    JobsBeautyFitnessSportStylist,

    /// <summary>Администратор</summary>
    [ContentSourceCategoryRoute("/rabota/krasota-fitnes-sport/administrator/")]
    JobsBeautyFitnessSportAdministrator,

    /// <summary>Косметолог</summary>
    [ContentSourceCategoryRoute("/rabota/krasota-fitnes-sport/kosmetolog/")]
    JobsBeautyFitnessSportCosmetologist,

    /// <summary>Тренер / массажист</summary>
    [ContentSourceCategoryRoute("/rabota/krasota-fitnes-sport/trener-massazhist/")]
    JobsBeautyFitnessSportTrainerMasseur,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/krasota-fitnes-sport/drugoe/")]
    JobsBeautyFitnessSportOther,

    /// <summary>Туризм / гостиницы / развлечения</summary>
    [ContentSourceCategoryRoute("/rabota/turizm-otdyh-razvlecheniya/")]
    JobsTourismHotelsEntertainment,

    /// <summary>Горничная</summary>
    [ContentSourceCategoryRoute("/rabota/turizm-otdyh-razvlecheniya/gornichnaya/")]
    JobsTourismHotelsEntertainmentHousemaid,

    /// <summary>Туроператор / менеджер по туризму</summary>
    [ContentSourceCategoryRoute("/rabota/turizm-otdyh-razvlecheniya/turoperator/")]
    JobsTourismHotelsEntertainmentTourOperatorManager,

    /// <summary>Администратор</summary>
    [ContentSourceCategoryRoute("/rabota/turizm-otdyh-razvlecheniya/administrator/")]
    JobsTourismHotelsEntertainmentAdministrator,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/turizm-otdyh-razvlecheniya/drugoe/")]
    JobsTourismHotelsEntertainmentOther,

    /// <summary>Образование</summary>
    [ContentSourceCategoryRoute("/rabota/obrazovanie/")]
    JobsEducation,

    /// <summary>Преподаватель / учитель / педагог</summary>
    [ContentSourceCategoryRoute("/rabota/obrazovanie/prepodavatel-uchitel-pedagog/")]
    JobsEducationTeacher,

    /// <summary>Воспитатель детского сада</summary>
    [ContentSourceCategoryRoute("/rabota/obrazovanie/vospitatel-detskogo-sada/")]
    JobsEducationKindergartenTeacher,

    /// <summary>Репетитор</summary>
    [ContentSourceCategoryRoute("/rabota/obrazovanie/repetitor/")]
    JobsEducationTutor,

    /// <summary>Администратор</summary>
    [ContentSourceCategoryRoute("/rabota/obrazovanie/administrator/")]
    JobsEducationAdministrator,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/obrazovanie/drugoe/")]
    JobsEducationOther,

    /// <summary>Культура / искусство</summary>
    [ContentSourceCategoryRoute("/rabota/kultura-iskusstvo/")]
    JobsCultureArt,

    /// <summary>Медицина / фармация</summary>
    [ContentSourceCategoryRoute("/rabota/meditsina-farmatsiya/")]
    JobsMedicinePharmacy,

    /// <summary>Медсестра / медбрат</summary>
    [ContentSourceCategoryRoute("/rabota/meditsina-farmatsiya/medsestra-medbrat/")]
    JobsMedicinePharmacyNurse,

    /// <summary>Фармацевт</summary>
    [ContentSourceCategoryRoute("/rabota/meditsina-farmatsiya/farmacevt/")]
    JobsMedicinePharmacyPharmacist,

    /// <summary>Врач</summary>
    [ContentSourceCategoryRoute("/rabota/meditsina-farmatsiya/vrach/")]
    JobsMedicinePharmacyDoctor,

    /// <summary>Стоматолог</summary>
    [ContentSourceCategoryRoute("/rabota/meditsina-farmatsiya/stomatolog/")]
    JobsMedicinePharmacyDentist,

    /// <summary>Санитарка</summary>
    [ContentSourceCategoryRoute("/rabota/meditsina-farmatsiya/sanitarka/")]
    JobsMedicinePharmacyOrderly,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/meditsina-farmatsiya/drugoe/")]
    JobsMedicinePharmacyOther,

    /// <summary>ИТ / телеком / компьютеры</summary>
    [ContentSourceCategoryRoute("/rabota/it-telekom-kompyutery/")]
    JobsItTelecomComputers,

    /// <summary>Оператор колл центра</summary>
    [ContentSourceCategoryRoute("/rabota/it-telekom-kompyutery/operator/")]
    JobsItTelecomComputersCallCenterOperator,

    /// <summary>Программист / разработчик</summary>
    [ContentSourceCategoryRoute("/rabota/it-telekom-kompyutery/programmist-razrabotchik/")]
    JobsItTelecomComputersProgrammerDeveloper,

    /// <summary>Дизайнер</summary>
    [ContentSourceCategoryRoute("/rabota/it-telekom-kompyutery/dizayner/")]
    JobsItTelecomComputersDesigner,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/it-telekom-kompyutery/drugoe/")]
    JobsItTelecomComputersOther,

    /// <summary>Недвижимость</summary>
    [ContentSourceCategoryRoute("/rabota/nedvizhimost/")]
    JobsRealEstate,

    /// <summary>Маркетинг / реклама / дизайн</summary>
    [ContentSourceCategoryRoute("/rabota/marketing-reklama-dizayn/")]
    JobsMarketingAdvertisingDesign,

    /// <summary>SMM / контент-менеджер / таргетолог</summary>
    [ContentSourceCategoryRoute("/rabota/marketing-reklama-dizayn/smm-targetolog-kontent/")]
    JobsMarketingAdvertisingDesignSmmContentManagerTargeting,

    /// <summary>Дизайнер / видеомонтажер</summary>
    [ContentSourceCategoryRoute("/rabota/marketing-reklama-dizayn/dizayner-videomontazher/")]
    JobsMarketingAdvertisingDesignDesignerVideoEditor,

    /// <summary>Мобилограф</summary>
    [ContentSourceCategoryRoute("/rabota/marketing-reklama-dizayn/mobilograf/")]
    JobsMarketingAdvertisingDesignMobileVideographer,

    /// <summary>Маркетолог</summary>
    [ContentSourceCategoryRoute("/rabota/marketing-reklama-dizayn/marketolog/")]
    JobsMarketingAdvertisingDesignMarketer,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/marketing-reklama-dizayn/drugoe/")]
    JobsMarketingAdvertisingDesignOther,

    /// <summary>Производство / энергетика</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/")]
    JobsManufacturingEnergy,

    /// <summary>Энергетик</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/energetik/")]
    JobsManufacturingEnergyPowerEngineer,

    /// <summary>Токарь</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/tokar/")]
    JobsManufacturingEnergyTurner,

    /// <summary>Мастер по мебели / дереву</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/master-mebeli/")]
    JobsManufacturingEnergyFurnitureWoodworkMaster,

    /// <summary>Швея / портной / закройщик</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/shveya-portnoy/")]
    JobsManufacturingEnergySeamstressTailorCutter,

    /// <summary>Разнорабочий</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/raznorabochiy/")]
    JobsManufacturingEnergyLaborer,

    /// <summary>Конструктор / технолог</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/konstruktor-tekhnolog/")]
    JobsManufacturingEnergyDesignerTechnologist,

    /// <summary>Маляр</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/malyar/")]
    JobsManufacturingEnergyPainter,

    /// <summary>Слесарь</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/slesar/")]
    JobsManufacturingEnergyLocksmith,

    /// <summary>Сборщик</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/sborshchik/")]
    JobsManufacturingEnergyAssembler,

    /// <summary>Механик</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/mekhanik/")]
    JobsManufacturingEnergyMechanic,

    /// <summary>Сварщик</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/svarshchik/")]
    JobsManufacturingEnergyWelder,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/rabota/proizvodstvo-energetika/drugoe/")]
    JobsManufacturingEnergyOther,

    /// <summary>Менеджмент / Управление персоналом / HR / офис</summary>
    [ContentSourceCategoryRoute("/rabota/cekretariat-aho/")]
    JobsManagementHrOffice,

    /// <summary>Автосервис</summary>
    [ContentSourceCategoryRoute("/rabota/avtoservis/")]
    JobsCarService,

    /// <summary>Сервис / быт / клининг</summary>
    [ContentSourceCategoryRoute("/rabota/servis-i-byt/")]
    JobsServiceHouseholdCleaning,

    /// <summary>Другие сферы занятий</summary>
    [ContentSourceCategoryRoute("/rabota/drugie-sfery-zanyatiy/")]
    JobsOtherFields,

    /// <summary>Частичная занятость</summary>
    [ContentSourceCategoryRoute("/rabota/chastichnaya-zanyatost/")]
    JobsPartTimeWork,

    /// <summary>Мода и стиль</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/")]
    FashionAndStyle,

    /// <summary>Одежда/обувь</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/")]
    FashionAndStyleClothingFootwear,

    /// <summary>Женская одежда</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/")]
    FashionAndStyleClothingFootwearWomensClothing,

    /// <summary>Платья</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_dresses/")]
    FashionAndStyleClothingFootwearWomensClothingDresses,

    /// <summary>Боди</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_bodysuits/")]
    FashionAndStyleClothingFootwearWomensClothingBodysuits,

    /// <summary>Майки и футболки</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_tops_and_tshirts/")]
    FashionAndStyleClothingFootwearWomensClothingTankTopsTShirts,

    /// <summary>Блузы и рубашки</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_blouses_and_shirts/")]
    FashionAndStyleClothingFootwearWomensClothingBlousesAndShirts,

    /// <summary>Свитеры, кардиганы, худи</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_sweaters_cardigans_and_hoodies/")]
    FashionAndStyleClothingFootwearWomensClothingSweatersCardigansHoodies,

    /// <summary>Юбки</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_skirts/")]
    FashionAndStyleClothingFootwearWomensClothingSkirts,

    /// <summary>Верхняя одежда</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_outerwear/")]
    FashionAndStyleClothingFootwearWomensClothingOuterwear,

    /// <summary>Шорты</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_shorts/")]
    FashionAndStyleClothingFootwearWomensClothingShorts,

    /// <summary>Джинсы</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_jeans/")]
    FashionAndStyleClothingFootwearWomensClothingJeans,

    /// <summary>Брюки</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_pants/")]
    FashionAndStyleClothingFootwearWomensClothingTrousers,

    /// <summary>Комбинезоны</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_jumpsuits/")]
    FashionAndStyleClothingFootwearWomensClothingJumpsuits,

    /// <summary>Костюмы</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_suits/")]
    FashionAndStyleClothingFootwearWomensClothingSuits,

    /// <summary>Пиджаки и жакеты</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_blazers_and_jackets/")]
    FashionAndStyleClothingFootwearWomensClothingBlazersJackets,

    /// <summary>Одежда для дома</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_loungewear/")]
    FashionAndStyleClothingFootwearWomensClothingHomeClothing,

    /// <summary>Спортивная одежда</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_sportswear/")]
    FashionAndStyleClothingFootwearWomensClothingSportswear,

    /// <summary>Женская национальная одежда</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_traditional_clothing/")]
    FashionAndStyleClothingFootwearWomensClothingWomensNationalClothing,

    /// <summary>Мусульманская одежда для женщин</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_muslim_clothing/")]
    FashionAndStyleClothingFootwearWomensClothingWomensMuslimClothing,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_other/")]
    FashionAndStyleClothingFootwearWomensClothingOther,

    /// <summary>Женское белье, купальники</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwear,

    /// <summary>Пляжные платья и туники</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_beach_dresses_and_tunics/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBeachDressesTunics,

    /// <summary>Пляжные парео и накидки</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_pareos_and_cover_ups/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBeachSarongsCoverups,

    /// <summary>Купальники</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_swimwear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearSwimsuits,

    /// <summary>Трусы</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_panties/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearUnderpants,

    /// <summary>Бюстгальтеры</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_bras/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBras,

    /// <summary>Комплекты нижнего белья</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_lingerie_sets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearLingerieSets,

    /// <summary>Корректирующее белье</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_shapewear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearShapewear,

    /// <summary>Корректирующие корсеты</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_shaping_corsets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearCorrectiveCorsets,

    /// <summary>Корсеты</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_corsets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearCorsets,

    /// <summary>Носки / колготки / чулки</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_socks_tights_and_stockings/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearSocksTightsStockings,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_other_underwear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearOther,

    /// <summary>Женская обувь</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-obuv/")]
    FashionAndStyleClothingFootwearWomensShoes,

    /// <summary>Одежда для беременных</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/odezhda-dlya-beremennyh/")]
    FashionAndStyleClothingFootwearMaternityClothing,

    /// <summary>Мужская одежда</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/muzhskaya-odezhda/")]
    FashionAndStyleClothingFootwearMensClothing,

    /// <summary>Мужское белье</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/muzhskoe-bele/")]
    FashionAndStyleClothingFootwearMensUnderwear,

    /// <summary>Мужская обувь</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/muzhskaya-obuv/")]
    FashionAndStyleClothingFootwearMensShoes,

    /// <summary>Головные уборы</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/odezhda/golovnye-ubory/")]
    FashionAndStyleClothingFootwearHeadwear,

    /// <summary>Для свадьбы</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/dlya-svadby/")]
    FashionAndStyleForWeddings,

    /// <summary>Свадебные аксессуары</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/dlya-svadby/svadebnye-aksessuary/")]
    FashionAndStyleForWeddingsWeddingAccessories,

    /// <summary>Свадебные платья</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/dlya-svadby/svadebnye-platya/")]
    FashionAndStyleForWeddingsWeddingDresses,

    /// <summary>Мода разное</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/moda-raznoe/")]
    FashionAndStyleFashionMisc,

    /// <summary>Наручные часы</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/naruchnye-chasy/")]
    FashionAndStyleWristwatches,

    /// <summary>Аксессуары</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/aksessuary/")]
    FashionAndStyleAccessories,

    /// <summary>Ювелирные изделия</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/aksessuary/yuvelirnye-izdeliya/")]
    FashionAndStyleAccessoriesJewelry,

    /// <summary>Сумки</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/aksessuary/sumki/")]
    FashionAndStyleAccessoriesBags,

    /// <summary>Бижутерия</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/aksessuary/bizhuteriya/")]
    FashionAndStyleAccessoriesCostumeJewelry,

    /// <summary>Другие аксессуары</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/aksessuary/drugie-aksessuary/")]
    FashionAndStyleAccessoriesOtherAccessories,

    /// <summary>Подарки</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/podarki/")]
    FashionAndStyleGifts,

    /// <summary>Красота / здоровье</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/krasota-zdorove/")]
    FashionAndStyleBeautyHealth,

    /// <summary>Косметика</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/krasota-zdorove/kosmetika/")]
    FashionAndStyleBeautyHealthCosmetics,

    /// <summary>Парфюмерия</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/krasota-zdorove/parfyumeriya/")]
    FashionAndStyleBeautyHealthPerfume,

    /// <summary>БАДы</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/krasota-zdorove/dietary_supplements/")]
    FashionAndStyleBeautyHealthDietarySupplements,

    /// <summary>Средства по уходу</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/krasota-zdorove/sredstva-po-uhodu/")]
    FashionAndStyleBeautyHealthCareProducts,

    /// <summary>Товары для инвалидов</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/krasota-zdorove/tovary-dlya-invalidov/")]
    FashionAndStyleBeautyHealthDisabilityAids,

    /// <summary>Прочие товары для красоты и здоровья</summary>
    [ContentSourceCategoryRoute("/moda-i-stil/krasota-zdorove/prochie-tovary-dlya-krasoty-i-zdorovya/")]
    FashionAndStyleBeautyHealthOtherBeautyHealthGoods,

    /// <summary>Хобби, отдых и спорт</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/")]
    HobbiesLeisureSport,

    /// <summary>Антиквариат / коллекции</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/")]
    HobbiesLeisureSportAntiquesCollections,

    /// <summary>Антикварная мебель</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/antikvarnaya-mebel/")]
    HobbiesLeisureSportAntiquesCollectionsAntiqueFurniture,

    /// <summary>Букинистика</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/bukinistika/")]
    HobbiesLeisureSportAntiquesCollectionsSecondHandBooks,

    /// <summary>Живопись</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/zhivopis/")]
    HobbiesLeisureSportAntiquesCollectionsPaintings,

    /// <summary>Предметы искусства</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/predmety-iskusstva/")]
    HobbiesLeisureSportAntiquesCollectionsArtObjects,

    /// <summary>Коллекционирование</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/kollektsionirovanie/")]
    HobbiesLeisureSportAntiquesCollectionsCollecting,

    /// <summary>Поделки / рукоделие</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/podelki-rukodelie/")]
    HobbiesLeisureSportAntiquesCollectionsCraftsHandiwork,

    /// <summary>Музыкальные инструменты</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/")]
    HobbiesLeisureSportMusicalInstruments,

    /// <summary>Прочее</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/prochee/")]
    HobbiesLeisureSportMusicalInstrumentsMisc,

    /// <summary>Гитары</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/gitary/")]
    HobbiesLeisureSportMusicalInstrumentsGuitars,

    /// <summary>Пианино / фортепиано / рояли</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/pianino-fortepiano-royali/")]
    HobbiesLeisureSportMusicalInstrumentsPianos,

    /// <summary>Скрипки</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/skripki/")]
    HobbiesLeisureSportMusicalInstrumentsViolins,

    /// <summary>Духовые инструменты</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/duhovye-instrumenty/")]
    HobbiesLeisureSportMusicalInstrumentsWindInstruments,

    /// <summary>Комбоусилители</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/kombousiliteli/")]
    HobbiesLeisureSportMusicalInstrumentsComboAmplifiers,

    /// <summary>Синтезаторы</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/sintezatory/")]
    HobbiesLeisureSportMusicalInstrumentsSynthesizers,

    /// <summary>Ударные инструменты</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/udarnye-instrumenty/")]
    HobbiesLeisureSportMusicalInstrumentsPercussionInstruments,

    /// <summary>Студийное оборудование</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/studiynoe-oborudovanie/")]
    HobbiesLeisureSportMusicalInstrumentsStudioEquipment,

    /// <summary>Аксессуары для музыкальных инструментов</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/aksessuary-dlya-muzykalnyh-instrumentov/")]
    HobbiesLeisureSportMusicalInstrumentsMusicalInstrumentAccessories,

    /// <summary>Спорт / отдых</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/")]
    HobbiesLeisureSportSportLeisure,

    /// <summary>Вело</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/velo/")]
    HobbiesLeisureSportSportLeisureBicycles,

    /// <summary>Лыжи / сноуборды</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/lyzhi-snoubordy/")]
    HobbiesLeisureSportSportLeisureSkisSnowboards,

    /// <summary>Коньки</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/konki/")]
    HobbiesLeisureSportSportLeisureIceSkates,

    /// <summary>Роликовые коньки</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/rolikovye-konki/")]
    HobbiesLeisureSportSportLeisureRollerSkates,

    /// <summary>Атлетика / фитнес</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/atletika-fitnes/")]
    HobbiesLeisureSportSportLeisureAthleticsFitness,

    /// <summary>Радиоуправляемые модели</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/radioupravlyaemye-modeli/")]
    HobbiesLeisureSportSportLeisureRcModels,

    /// <summary>Спортивное питание</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/sportivnoe-pitanie/")]
    HobbiesLeisureSportSportLeisureSportsNutrition,

    /// <summary>Товары для туризма</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/tovari-dlya-turizma/")]
    HobbiesLeisureSportSportLeisureCampingGear,

    /// <summary>Охота / рыбалка</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/ohota-rybalka/")]
    HobbiesLeisureSportSportLeisureHuntingFishing,

    /// <summary>Игры с ракеткой</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/igry-s-raketkoy/")]
    HobbiesLeisureSportSportLeisureRacketSports,

    /// <summary>Водные виды спорта</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/vodnye-vidy-sporta/")]
    HobbiesLeisureSportSportLeisureWaterSports,

    /// <summary>Футбол</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/futbol/")]
    HobbiesLeisureSportSportLeisureFootball,

    /// <summary>Единоборства / бокс</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/edinoborstva-boks/")]
    HobbiesLeisureSportSportLeisureMartialArtsBoxing,

    /// <summary>Настольные игры</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/nastolnye-igry/")]
    HobbiesLeisureSportSportLeisureBoardGames,

    /// <summary>Прочие виды спорта</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/prochie-vidy-sporta/")]
    HobbiesLeisureSportSportLeisureOtherSports,

    /// <summary>Книги / журналы</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/knigi-zhurnaly/")]
    HobbiesLeisureSportBooksMagazines,

    /// <summary>CD / DVD / пластинки / кассеты</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/cd-dvd-plastinki/")]
    HobbiesLeisureSportCdDvdVinylCassettes,

    /// <summary>Билеты</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/bilety/")]
    HobbiesLeisureSportTickets,

    /// <summary>Другое</summary>
    [ContentSourceCategoryRoute("/hobbi-otdyh-i-sport/drugoe/")]
    HobbiesLeisureSportOther,

    /// <summary>Отдам даром</summary>
    [ContentSourceCategoryRoute("/otdam-darom/")]
    FreeGiveaway,

    /// <summary>Обмен</summary>
    [ContentSourceCategoryRoute("/obmen-barter/")]
    Exchange,
}
