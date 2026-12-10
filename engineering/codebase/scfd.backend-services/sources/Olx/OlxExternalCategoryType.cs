using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Names one category of OLX.uz's own tree; each member's summary is OLX's Russian label.</summary>
/// <remarks>A member is named by its English path, never renamed once published, and stored and sent by name.</remarks>
[JsonConverter(typeof(JsonStringEnumConverter<OlxExternalCategoryType>))]
public enum OlxExternalCategoryType
{
    /// <summary>Электроника</summary>
    [PostSourceCategoryRoute("/elektronika/")]
    Electronics,

    /// <summary>Телефоны</summary>
    [PostSourceCategoryRoute("/elektronika/telefony/")]
    ElectronicsPhones,

    /// <summary>Аксессуары</summary>
    [PostSourceCategoryRoute("/elektronika/telefony/aksessuary/")]
    ElectronicsPhonesAccessories,

    /// <summary>Мобильные телефоны</summary>
    [PostSourceCategoryRoute("/elektronika/telefony/mobilnye-telefony/")]
    ElectronicsPhonesMobilePhones,

    /// <summary>Сим-карты / тарифы / номера</summary>
    [PostSourceCategoryRoute("/elektronika/telefony/sim-karty-tarify-nomera/")]
    ElectronicsPhonesSimCardsTariffsNumbers,

    /// <summary>Стационарные телефоны</summary>
    [PostSourceCategoryRoute("/elektronika/telefony/statsionarnye-telefony/")]
    ElectronicsPhonesLandlinePhones,

    /// <summary>Рации</summary>
    [PostSourceCategoryRoute("/elektronika/telefony/walkie_talkies/")]
    ElectronicsPhonesWalkieTalkies,

    /// <summary>Прочие телефоны</summary>
    [PostSourceCategoryRoute("/elektronika/telefony/prochie-telefony/")]
    ElectronicsPhonesOtherPhones,

    /// <summary>Компьютеры</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/")]
    ElectronicsComputers,

    /// <summary>Настольные</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/nastolnye/")]
    ElectronicsComputersDesktops,

    /// <summary>Системный блок</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/nastolnye/desktop_pc/")]
    ElectronicsComputersDesktopsPcTowers,

    /// <summary>Моноблок</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/nastolnye/all_in_one_pc/")]
    ElectronicsComputersDesktopsAllInOnePc,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/nastolnye/others_pc/")]
    ElectronicsComputersDesktopsOther,

    /// <summary>Ноутбуки</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/noutbuki/")]
    ElectronicsComputersLaptops,

    /// <summary>Планшетные компьютеры</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/planshetnye-kompyutery/")]
    ElectronicsComputersTablets,

    /// <summary>Серверы</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/servery/")]
    ElectronicsComputersServers,

    /// <summary>Аксессуары</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/aksessuary/")]
    ElectronicsComputersAccessories,

    /// <summary>Комплектующие</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/komplektuyuschie/")]
    ElectronicsComputersComponents,

    /// <summary>Периферийные устройства</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/periferiynye-ustroystva/")]
    ElectronicsComputersPeripherals,

    /// <summary>Мониторы</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/monitory/")]
    ElectronicsComputersMonitors,

    /// <summary>Внешние накопители</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/vneshnie-nakopiteli/")]
    ElectronicsComputersExternalStorage,

    /// <summary>Расходные материалы</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/rashodnye-materialy/")]
    ElectronicsComputersConsumables,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/elektronika/kompyutery/drugoe/")]
    ElectronicsComputersOther,

    /// <summary>Фото / видео</summary>
    [PostSourceCategoryRoute("/elektronika/foto-video/")]
    ElectronicsPhotoVideo,

    /// <summary>Пленочные фотоаппараты</summary>
    [PostSourceCategoryRoute("/elektronika/foto-video/plenochnye-fotoapparaty/")]
    ElectronicsPhotoVideoFilmCameras,

    /// <summary>Цифровые фотоаппараты</summary>
    [PostSourceCategoryRoute("/elektronika/foto-video/tsifrovye-fotoapparaty/")]
    ElectronicsPhotoVideoDigitalCameras,

    /// <summary>Видеокамеры</summary>
    [PostSourceCategoryRoute("/elektronika/foto-video/videokamery/")]
    ElectronicsPhotoVideoCamcorders,

    /// <summary>Объективы</summary>
    [PostSourceCategoryRoute("/elektronika/foto-video/obektivy/")]
    ElectronicsPhotoVideoLenses,

    /// <summary>Штативы / моноподы</summary>
    [PostSourceCategoryRoute("/elektronika/foto-video/shtativy-monopody/")]
    ElectronicsPhotoVideoTripodsMonopods,

    /// <summary>Фотовспышки</summary>
    [PostSourceCategoryRoute("/elektronika/foto-video/fotovspyshki/")]
    ElectronicsPhotoVideoCameraFlashes,

    /// <summary>Аксессуары для фото / видеокамер</summary>
    [PostSourceCategoryRoute("/elektronika/foto-video/aksessuary-dlya-foto-videokamer/")]
    ElectronicsPhotoVideoPhotoVideoCameraAccessories,

    /// <summary>Телескопы / бинокли</summary>
    [PostSourceCategoryRoute("/elektronika/foto-video/teleskopy-binokli/")]
    ElectronicsPhotoVideoTelescopesBinoculars,

    /// <summary>Тв / видеотехника</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/")]
    ElectronicsTvVideo,

    /// <summary>Медиа проигрыватели</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/dvd-pleery/")]
    ElectronicsTvVideoMediaPlayers,

    /// <summary>Телевизоры</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/televizory/")]
    ElectronicsTvVideoTvs,

    /// <summary>Аксессуары для ТВ/Видеотехники</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/")]
    ElectronicsTvVideoTvVideoAccessories,

    /// <summary>Кронштейны</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/mounts/")]
    ElectronicsTvVideoTvVideoAccessoriesBrackets,

    /// <summary>Кабели</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/cables/")]
    ElectronicsTvVideoTvVideoAccessoriesCables,

    /// <summary>Smart TV боксы</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/smart_tv_boxes/")]
    ElectronicsTvVideoTvVideoAccessoriesSmartTvBoxes,

    /// <summary>Пульты</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/remote_controls/")]
    ElectronicsTvVideoTvVideoAccessoriesRemoteControls,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/others_tv_accessories/")]
    ElectronicsTvVideoTvVideoAccessoriesOther,

    /// <summary>Спутниковое тв</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/sputnikovoe-tv/")]
    ElectronicsTvVideoSatelliteTv,

    /// <summary>Проекторы</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/projectors/")]
    ElectronicsTvVideoProjectors,

    /// <summary>Прочая тв / видеотехника</summary>
    [PostSourceCategoryRoute("/elektronika/tv-videotehnika/prochaya-tv-videotehnika/")]
    ElectronicsTvVideoOtherTvVideo,

    /// <summary>Аудиотехника</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/")]
    ElectronicsAudio,

    /// <summary>Mp3 плееры</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/mp3-pleery/")]
    ElectronicsAudioMp3Players,

    /// <summary>Магнитолы</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/magnitoly/")]
    ElectronicsAudioCarStereos,

    /// <summary>Музыкальные центры</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/muzykalnye-tsentry/")]
    ElectronicsAudioMusicCenters,

    /// <summary>Акустические системы</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/akusticheskie-sistemy/")]
    ElectronicsAudioSpeakerSystems,

    /// <summary>Наушники</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/naushniki/")]
    ElectronicsAudioHeadphones,

    /// <summary>Радиоприемники</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/radiopriemniki/")]
    ElectronicsAudioRadios,

    /// <summary>Портативная акустика</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/portativnaya-akustika/")]
    ElectronicsAudioPortableSpeakers,

    /// <summary>Усилители / ресиверы</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/usiliteli-resivery/")]
    ElectronicsAudioAmplifiersReceivers,

    /// <summary>Cd / md / виниловые проигрыватели</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/cd-md-vinilovye-proigryvateli/")]
    ElectronicsAudioCdMdVinylPlayers,

    /// <summary>Прочая аудиотехника</summary>
    [PostSourceCategoryRoute("/elektronika/audiotehnika/prochaya-audiotehnika/")]
    ElectronicsAudioOtherAudio,

    /// <summary>Умные устройства</summary>
    [PostSourceCategoryRoute("/elektronika/smart_devices/")]
    ElectronicsSmartDevices,

    /// <summary>Смарт часы</summary>
    [PostSourceCategoryRoute("/elektronika/smart_devices/smart_watches/")]
    ElectronicsSmartDevicesSmartwatches,

    /// <summary>Фитнес-браслеты</summary>
    [PostSourceCategoryRoute("/elektronika/smart_devices/fitness_trackers/")]
    ElectronicsSmartDevicesFitnessBands,

    /// <summary>Умный дом</summary>
    [PostSourceCategoryRoute("/elektronika/smart_devices/smart_home/")]
    ElectronicsSmartDevicesSmartHome,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/elektronika/smart_devices/other_smartcategory/")]
    ElectronicsSmartDevicesOther,

    /// <summary>Игры и игровые приставки</summary>
    [PostSourceCategoryRoute("/elektronika/igry-i-igrovye-pristavki/")]
    ElectronicsGamesAndConsoles,

    /// <summary>Игры для приставок</summary>
    [PostSourceCategoryRoute("/elektronika/igry-i-igrovye-pristavki/igry-dlya-pristavok/")]
    ElectronicsGamesAndConsolesConsoleGames,

    /// <summary>Приставки</summary>
    [PostSourceCategoryRoute("/elektronika/igry-i-igrovye-pristavki/pristavki/")]
    ElectronicsGamesAndConsolesConsoles,

    /// <summary>Игры для PC</summary>
    [PostSourceCategoryRoute("/elektronika/igry-i-igrovye-pristavki/igry-dlya-pc/")]
    ElectronicsGamesAndConsolesPcGames,

    /// <summary>Аксессуары</summary>
    [PostSourceCategoryRoute("/elektronika/igry-i-igrovye-pristavki/aksessuary/")]
    ElectronicsGamesAndConsolesAccessories,

    /// <summary>Техника для дома</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/")]
    ElectronicsHomeAppliancesSmall,

    /// <summary>Пылесосы</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/pylesosy/")]
    ElectronicsHomeAppliancesSmallVacuumCleaners,

    /// <summary>Утюги</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/utyugi/")]
    ElectronicsHomeAppliancesSmallIrons,

    /// <summary>Стиральные машины</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/stiralnye-mashiny/")]
    ElectronicsHomeAppliancesSmallWashingMachines,

    /// <summary>Швейные машины и оверлоки</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/shveynye-mashiny-i-overloki/")]
    ElectronicsHomeAppliancesSmallSewingMachinesOverlockers,

    /// <summary>Вязальные машины</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/vyazalnye-mashiny/")]
    ElectronicsHomeAppliancesSmallKnittingMachines,

    /// <summary>Фильтры для воды</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/")]
    ElectronicsHomeAppliancesSmallWaterFilters,

    /// <summary>Кулеры для воды</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/water_coolers/")]
    ElectronicsHomeAppliancesSmallWaterFiltersWaterCoolers,

    /// <summary>Фильтры для воды</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/water_filters_filters/")]
    ElectronicsHomeAppliancesSmallWaterFiltersWaterFilters,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/others_water_filters/")]
    ElectronicsHomeAppliancesSmallWaterFiltersOther,

    /// <summary>Стабилизаторы напряжения</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/voltage_stabilizers/")]
    ElectronicsHomeAppliancesSmallVoltageStabilizers,

    /// <summary>Прочая техника для дома</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-doma/prochaya-tehnika-dlya-doma/")]
    ElectronicsHomeAppliancesSmallOtherHomeAppliances,

    /// <summary>Техника для кухни</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/")]
    ElectronicsKitchenAppliances,

    /// <summary>Микроволновые печи</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/mikrovolnovye-pechi/")]
    ElectronicsKitchenAppliancesMicrowaves,

    /// <summary>Холодильники</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/holodilniki/")]
    ElectronicsKitchenAppliancesFridges,

    /// <summary>Плиты / печи</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/plity-pechi/")]
    ElectronicsKitchenAppliancesCookersOvens,

    /// <summary>Электрочайники</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/elektrochayniki/")]
    ElectronicsKitchenAppliancesElectricKettles,

    /// <summary>Кофеварки / кофемолки</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/kofevarki-kofemolki/")]
    ElectronicsKitchenAppliancesCoffeeMakersGrinders,

    /// <summary>Кухонные комбайны и измельчители</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/kuhonnye-kombayny-i-izmelchiteli/")]
    ElectronicsKitchenAppliancesFoodProcessorsChoppers,

    /// <summary>Пароварки, мультиварки</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/parovarki/")]
    ElectronicsKitchenAppliancesSteamersMulticookers,

    /// <summary>Хлебопечки</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/hlebopechki/")]
    ElectronicsKitchenAppliancesBreadMakers,

    /// <summary>Посудомоечные машины</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/posudomoechnye-mashiny/")]
    ElectronicsKitchenAppliancesDishwashers,

    /// <summary>Вытяжки</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/vytyazhki/")]
    ElectronicsKitchenAppliancesRangeHoods,

    /// <summary>Тостеры, вафельницы, бутербродницы</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/toasters_waffle_makers_sandwich_makers/")]
    ElectronicsKitchenAppliancesToastersWaffleSandwichMakers,

    /// <summary>Аэрогрили, электрогрили</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/air_fryers_electric_grills/")]
    ElectronicsKitchenAppliancesAirFryersElectricGrills,

    /// <summary>Фритюрницы</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/deep_fryers/")]
    ElectronicsKitchenAppliancesDeepFryers,

    /// <summary>Прочая техника для кухни</summary>
    [PostSourceCategoryRoute("/elektronika/tehnika-dlya-kuhni/prochaya-tehnika-dlya-kuhni/")]
    ElectronicsKitchenAppliancesOtherKitchenAppliances,

    /// <summary>Климатическое оборудование</summary>
    [PostSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/")]
    ElectronicsClimateAppliances,

    /// <summary>Вентиляторы</summary>
    [PostSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/fans/")]
    ElectronicsClimateAppliancesFans,

    /// <summary>Кондиционеры</summary>
    [PostSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/air_conditioners/")]
    ElectronicsClimateAppliancesAirConditioners,

    /// <summary>Обогреватели</summary>
    [PostSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/heaters/")]
    ElectronicsClimateAppliancesHeaters,

    /// <summary>Очистители воздуха и озонаторы</summary>
    [PostSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/air_purifiers_and_ozonators/")]
    ElectronicsClimateAppliancesAirPurifiersOzonizers,

    /// <summary>Увлажнители воздуха</summary>
    [PostSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/air_humidifiers/")]
    ElectronicsClimateAppliancesHumidifiers,

    /// <summary>Термометры и гигрометры</summary>
    [PostSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/thermometers_and_hygrometers/")]
    ElectronicsClimateAppliancesThermometersHygrometers,

    /// <summary>Запчасти и аксессуары</summary>
    [PostSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/spare_parts_and_accessories/")]
    ElectronicsClimateAppliancesPartsAndAccessories,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/elektronika/klimaticheskoe-oborudovanie/others_climate_electronics/")]
    ElectronicsClimateAppliancesOther,

    /// <summary>Индивидуальный уход</summary>
    [PostSourceCategoryRoute("/elektronika/individualnyy-uhod/")]
    ElectronicsPersonalCare,

    /// <summary>Бритвы, эпиляторы, машинки для стрижки</summary>
    [PostSourceCategoryRoute("/elektronika/individualnyy-uhod/britvy-epilyatory-mashinki-dlya-strizhki/")]
    ElectronicsPersonalCareShaversEpilatorsClippers,

    /// <summary>Фены, укладка волос</summary>
    [PostSourceCategoryRoute("/elektronika/individualnyy-uhod/feny-ukladka-volos/")]
    ElectronicsPersonalCareHairDryersStyling,

    /// <summary>Весы</summary>
    [PostSourceCategoryRoute("/elektronika/individualnyy-uhod/vesy/")]
    ElectronicsPersonalCareScales,

    /// <summary>Массажёры</summary>
    [PostSourceCategoryRoute("/elektronika/individualnyy-uhod/massagers/")]
    ElectronicsPersonalCareMassagers,

    /// <summary>Тонометры</summary>
    [PostSourceCategoryRoute("/elektronika/individualnyy-uhod/blood_pressure_monitors/")]
    ElectronicsPersonalCareBloodPressureMonitors,

    /// <summary>Кислородные аппараты, концентраторы</summary>
    [PostSourceCategoryRoute("/elektronika/individualnyy-uhod/oxygen_concentrators/")]
    ElectronicsPersonalCareOxygenConcentrators,

    /// <summary>Ингаляторы</summary>
    [PostSourceCategoryRoute("/elektronika/individualnyy-uhod/nebulizers/")]
    ElectronicsPersonalCareInhalers,

    /// <summary>Прочая техника для индивидуального ухода</summary>
    [PostSourceCategoryRoute("/elektronika/individualnyy-uhod/prochaya-tehnika-dlya-individualnogo-uhoda/")]
    ElectronicsPersonalCareOtherPersonalCareAppliances,

    /// <summary>Аксессуары и комплектующие</summary>
    [PostSourceCategoryRoute("/elektronika/aksessuary-i-komplektuyuschie/")]
    ElectronicsAccessoriesAndComponents,

    /// <summary>Прочая электроника</summary>
    [PostSourceCategoryRoute("/elektronika/prochaja-electronika/")]
    ElectronicsOtherElectronics,

    /// <summary>Недвижимость</summary>
    [PostSourceCategoryRoute("/nedvizhimost/")]
    RealEstate,

    /// <summary>Посуточная аренда</summary>
    [PostSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/")]
    RealEstateDailyRent,

    /// <summary>Хостелы</summary>
    [PostSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/hostel/")]
    RealEstateDailyRentHostels,

    /// <summary>Гостиницы / Отели</summary>
    [PostSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/oteli/")]
    RealEstateDailyRentHotels,

    /// <summary>Квартиры</summary>
    [PostSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/kvartira/")]
    RealEstateDailyRentApartments,

    /// <summary>Дома / Дачи</summary>
    [PostSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/dachi/")]
    RealEstateDailyRentHousesDachas,

    /// <summary>Санатории / Дома отдыха</summary>
    [PostSourceCategoryRoute("/nedvizhimost/posutochno_pochasovo/sanatorii/")]
    RealEstateDailyRentSanatoriumsResorts,

    /// <summary>Квартиры</summary>
    [PostSourceCategoryRoute("/nedvizhimost/kvartiry/")]
    RealEstateApartments,

    /// <summary>Аренда долгосрочная</summary>
    [PostSourceCategoryRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/")]
    RealEstateApartmentsLongTermRent,

    /// <summary>Квартиры</summary>
    [PostSourceCategoryRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/kvartiry_arenda/")]
    RealEstateApartmentsLongTermRentApartments,

    /// <summary>Комнаты</summary>
    [PostSourceCategoryRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/")]
    RealEstateApartmentsLongTermRentRooms,

    /// <summary>Продажа</summary>
    [PostSourceCategoryRoute("/nedvizhimost/kvartiry/prodazha/")]
    RealEstateApartmentsSale,

    /// <summary>Обмен</summary>
    [PostSourceCategoryRoute("/nedvizhimost/kvartiry/obmen/")]
    RealEstateApartmentsExchange,

    /// <summary>Дома</summary>
    [PostSourceCategoryRoute("/nedvizhimost/doma/")]
    RealEstateHouses,

    /// <summary>Аренда долгосрочная</summary>
    [PostSourceCategoryRoute("/nedvizhimost/doma/arenda-dolgosrochnaya/")]
    RealEstateHousesLongTermRent,

    /// <summary>Продажа</summary>
    [PostSourceCategoryRoute("/nedvizhimost/doma/prodazha/")]
    RealEstateHousesSale,

    /// <summary>Обмен</summary>
    [PostSourceCategoryRoute("/nedvizhimost/doma/obmen/")]
    RealEstateHousesExchange,

    /// <summary>Земля</summary>
    [PostSourceCategoryRoute("/nedvizhimost/zemlja/")]
    RealEstateLand,

    /// <summary>Аренда</summary>
    [PostSourceCategoryRoute("/nedvizhimost/zemlja/arenda/")]
    RealEstateLandRent,

    /// <summary>Продажа</summary>
    [PostSourceCategoryRoute("/nedvizhimost/zemlja/prodazha/")]
    RealEstateLandSale,

    /// <summary>Гаражи / стоянки</summary>
    [PostSourceCategoryRoute("/nedvizhimost/garazhi-stoyanki/")]
    RealEstateGaragesParking,

    /// <summary>Аренда</summary>
    [PostSourceCategoryRoute("/nedvizhimost/garazhi-stoyanki/arenda/")]
    RealEstateGaragesParkingRent,

    /// <summary>Продажа</summary>
    [PostSourceCategoryRoute("/nedvizhimost/garazhi-stoyanki/prodazha/")]
    RealEstateGaragesParkingSale,

    /// <summary>Коммерческие помещения</summary>
    [PostSourceCategoryRoute("/nedvizhimost/kommercheskie-pomeshcheniya/")]
    RealEstateCommercialPremises,

    /// <summary>Аренда</summary>
    [PostSourceCategoryRoute("/nedvizhimost/kommercheskie-pomeshcheniya/arenda/")]
    RealEstateCommercialPremisesRent,

    /// <summary>Продажа</summary>
    [PostSourceCategoryRoute("/nedvizhimost/kommercheskie-pomeshcheniya/prodazha/")]
    RealEstateCommercialPremisesSale,

    /// <summary>Транспорт</summary>
    [PostSourceCategoryRoute("/transport/")]
    Transport,

    /// <summary>Легковые автомобили</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/")]
    TransportCars,

    /// <summary>Chevrolet</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/chevrolet/")]
    TransportCarsChevrolet,

    /// <summary>Daewoo</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/daewoo/")]
    TransportCarsDaewoo,

    /// <summary>BYD</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/byd/")]
    TransportCarsByd,

    /// <summary>Kia</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/kia/")]
    TransportCarsKia,

    /// <summary>Hyundai</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/hyundai/")]
    TransportCarsHyundai,

    /// <summary>Mercedes</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/mercedes/")]
    TransportCarsMercedes,

    /// <summary>BMW</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/bmw/")]
    TransportCarsBmw,

    /// <summary>Aito</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/aito/")]
    TransportCarsAito,

    /// <summary>Audi</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/audi/")]
    TransportCarsAudi,

    /// <summary>Avatr</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/avatr/")]
    TransportCarsAvatr,

    /// <summary>Baic</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/baic/")]
    TransportCarsBaic,

    /// <summary>Baw</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/baw/")]
    TransportCarsBaw,

    /// <summary>Beijing</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/beijing/")]
    TransportCarsBeijing,

    /// <summary>Bestune</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/bestune/")]
    TransportCarsBestune,

    /// <summary>Buick</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/buick/")]
    TransportCarsBuick,

    /// <summary>Cadillac</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/cadillac/")]
    TransportCarsCadillac,

    /// <summary>Changan</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/changan/")]
    TransportCarsChangan,

    /// <summary>Chery</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/cherry/")]
    TransportCarsChery,

    /// <summary>Citroen</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/citroen/")]
    TransportCarsCitroen,

    /// <summary>Deepal</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/deepal/")]
    TransportCarsDeepal,

    /// <summary>Denza</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/denza/")]
    TransportCarsDenza,

    /// <summary>Dongfeng</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/donfeng/")]
    TransportCarsDongfeng,

    /// <summary>Enovate</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/enovate/")]
    TransportCarsEnovate,

    /// <summary>Faw</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/faw/")]
    TransportCarsFaw,

    /// <summary>Fiat</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/fiat/")]
    TransportCarsFiat,

    /// <summary>Foton</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/foton/")]
    TransportCarsFoton,

    /// <summary>Ford</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/ford/")]
    TransportCarsFord,

    /// <summary>GAC</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/gac/")]
    TransportCarsGac,

    /// <summary>Geely</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/geely/")]
    TransportCarsGeely,

    /// <summary>Genesis</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/genesis/")]
    TransportCarsGenesis,

    /// <summary>Great Wall</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/great_wall/")]
    TransportCarsGreatWall,

    /// <summary>Haval</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/haval/")]
    TransportCarsHaval,

    /// <summary>Honda</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/honda/")]
    TransportCarsHonda,

    /// <summary>Hongqi</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/hongqi/")]
    TransportCarsHongqi,

    /// <summary>Huawei</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/huawei/")]
    TransportCarsHuawei,

    /// <summary>Infiniti</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/infiniti/")]
    TransportCarsInfiniti,

    /// <summary>Isuzu</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/isuzu/")]
    TransportCarsIsuzu,

    /// <summary>JAC</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/jac/")]
    TransportCarsJac,

    /// <summary>Jeep</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/jeep/")]
    TransportCarsJeep,

    /// <summary>Jetour</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/jetour/")]
    TransportCarsJetour,

    /// <summary>Kaiyi</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/kaiyi/")]
    TransportCarsKaiyi,

    /// <summary>KGM</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/kgm/")]
    TransportCarsKgm,

    /// <summary>Land Rover</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/land_rover/")]
    TransportCarsLandRover,

    /// <summary>Leapmotor</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/leapmotor/")]
    TransportCarsLeapmotor,

    /// <summary>Lexus</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/lexus/")]
    TransportCarsLexus,

    /// <summary>Li</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/li/")]
    TransportCarsLiAuto,

    /// <summary>Lincoln</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/lincoln/")]
    TransportCarsLincoln,

    /// <summary>Lynk</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/lynk/")]
    TransportCarsLynkCo,

    /// <summary>Mazda</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/mazda/")]
    TransportCarsMazda,

    /// <summary>MG</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/mg/")]
    TransportCarsMg,

    /// <summary>Mitsubishi</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/mitsubishi/")]
    TransportCarsMitsubishi,

    /// <summary>Neta</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/neta/")]
    TransportCarsNeta,

    /// <summary>Nio</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/nio/")]
    TransportCarsNio,

    /// <summary>Nissan</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/nissan/")]
    TransportCarsNissan,

    /// <summary>Opel</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/opel/")]
    TransportCarsOpel,

    /// <summary>ORA</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/ora/")]
    TransportCarsOra,

    /// <summary>Rang rover</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/rang_rover/")]
    TransportCarsRangeRover,

    /// <summary>Renault</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/renault/")]
    TransportCarsRenault,

    /// <summary>Rox Stone</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/rox_stone/")]
    TransportCarsRoxStone,

    /// <summary>Peugeot</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/peugeot/")]
    TransportCarsPeugeot,

    /// <summary>Soueast</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/soueast/")]
    TransportCarsSoueast,

    /// <summary>Suzuki</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/suzuki/")]
    TransportCarsSuzuki,

    /// <summary>SWM</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/swm/")]
    TransportCarsSwm,

    /// <summary>Porsche</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/porsche/")]
    TransportCarsPorsche,

    /// <summary>Skoda</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/skoda/")]
    TransportCarsSkoda,

    /// <summary>Tesla</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/tesla/")]
    TransportCarsTesla,

    /// <summary>Volvo</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/volvo/")]
    TransportCarsVolvo,

    /// <summary>Voyah</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/voyah/")]
    TransportCarsVoyah,

    /// <summary>Weltmeister</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/weltmeister/")]
    TransportCarsWeltmeister,

    /// <summary>Wuling</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/wuling/")]
    TransportCarsWuling,

    /// <summary>Xiaomi</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/xiaomi/")]
    TransportCarsXiaomi,

    /// <summary>Toyota</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/toyota/")]
    TransportCarsToyota,

    /// <summary>Volkswagen</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/volkswagen/")]
    TransportCarsVolkswagen,

    /// <summary>Zeekr</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/zeekr/")]
    TransportCarsZeekr,

    /// <summary>Xpeng</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/xpeng/")]
    TransportCarsXpeng,

    /// <summary>ВАЗ</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/vaz/")]
    TransportCarsVaz,

    /// <summary>ГАЗ</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/gaz/")]
    TransportCarsGaz,

    /// <summary>ЗАЗ</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/zaz/")]
    TransportCarsZaz,

    /// <summary>ИЖ</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/izh/")]
    TransportCarsIzh,

    /// <summary>Москвич</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/moskvich/")]
    TransportCarsMoskvich,

    /// <summary>УАЗ</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/uaz/")]
    TransportCarsUaz,

    /// <summary>Другие</summary>
    [PostSourceCategoryRoute("/transport/legkovye-avtomobili/drugie/")]
    TransportCarsOther,

    /// <summary>Автозапчасти и аксессуары</summary>
    [PostSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/")]
    TransportCarPartsAndAccessories,

    /// <summary>Автозапчасти</summary>
    [PostSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/avtozapchasti/")]
    TransportCarPartsAndAccessoriesCarParts,

    /// <summary>Аксессуары для авто</summary>
    [PostSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/aksessuary-dlya-avto/")]
    TransportCarPartsAndAccessoriesCarAccessories,

    /// <summary>Автозвук</summary>
    [PostSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/avtozvuk/")]
    TransportCarPartsAndAccessoriesCarAudio,

    /// <summary>Транспорт на запчасти</summary>
    [PostSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/transport-na-zapchasti/")]
    TransportCarPartsAndAccessoriesVehiclesForParts,

    /// <summary>GPS-навигаторы / авторегистраторы</summary>
    [PostSourceCategoryRoute("/transport/avtozapchasti-i-aksessuary/gps-navigatory-avtoregistratory/")]
    TransportCarPartsAndAccessoriesGpsNavigatorsDashcams,

    /// <summary>Шины, диски и колёса</summary>
    [PostSourceCategoryRoute("/transport/shiny-diski-i-kolesa/")]
    TransportTiresRimsWheels,

    /// <summary>Автошины</summary>
    [PostSourceCategoryRoute("/transport/shiny-diski-i-kolesa/avtoshiny/")]
    TransportTiresRimsWheelsCarTires,

    /// <summary>Мотошины</summary>
    [PostSourceCategoryRoute("/transport/shiny-diski-i-kolesa/motoshiny/")]
    TransportTiresRimsWheelsMotoTires,

    /// <summary>Диски</summary>
    [PostSourceCategoryRoute("/transport/shiny-diski-i-kolesa/diski/")]
    TransportTiresRimsWheelsDiscs,

    /// <summary>Колеса в сборе</summary>
    [PostSourceCategoryRoute("/transport/shiny-diski-i-kolesa/kolesa-v-sbore/")]
    TransportTiresRimsWheelsWheelsAssembled,

    /// <summary>Колпаки</summary>
    [PostSourceCategoryRoute("/transport/shiny-diski-i-kolesa/kolpaki/")]
    TransportTiresRimsWheelsHubcaps,

    /// <summary>Мото</summary>
    [PostSourceCategoryRoute("/transport/moto/")]
    TransportMoto,

    /// <summary>Мопеды / скутеры</summary>
    [PostSourceCategoryRoute("/transport/moto/mopedy-skutery/")]
    TransportMotoMopedsScooters,

    /// <summary>Квадроциклы</summary>
    [PostSourceCategoryRoute("/transport/moto/kvadrotsikly/")]
    TransportMotoAtvs,

    /// <summary>Мотоциклы</summary>
    [PostSourceCategoryRoute("/transport/moto/mototsikly/")]
    TransportMotoMotorcycles,

    /// <summary>Мото - прочее</summary>
    [PostSourceCategoryRoute("/transport/moto/moto-prochee/")]
    TransportMotoMotoOther,

    /// <summary>Мотозапчасти и аксессуары</summary>
    [PostSourceCategoryRoute("/transport/motozapchasti-i-aksessuary/")]
    TransportMotoPartsAndAccessories,

    /// <summary>Мотозапчасти</summary>
    [PostSourceCategoryRoute("/transport/motozapchasti-i-aksessuary/motozapchasti/")]
    TransportMotoPartsAndAccessoriesMotoParts,

    /// <summary>Мотоэкипировка</summary>
    [PostSourceCategoryRoute("/transport/motozapchasti-i-aksessuary/motoekipirovka/")]
    TransportMotoPartsAndAccessoriesMotoGear,

    /// <summary>Мото аксессуары</summary>
    [PostSourceCategoryRoute("/transport/motozapchasti-i-aksessuary/moto-aksessuary/")]
    TransportMotoPartsAndAccessoriesMotoAccessories,

    /// <summary>Другой транспорт</summary>
    [PostSourceCategoryRoute("/transport/drugoy-transport/")]
    TransportOtherTransport,

    /// <summary>Автобусы</summary>
    [PostSourceCategoryRoute("/transport/avtobusy/")]
    TransportBuses,

    /// <summary>Грузовые автомобили</summary>
    [PostSourceCategoryRoute("/transport/gruzovye-avtomobili/")]
    TransportCargoVehicles,

    /// <summary>Прицепы</summary>
    [PostSourceCategoryRoute("/transport/pritsepy/")]
    TransportTrailers,

    /// <summary>Спецтехника</summary>
    [PostSourceCategoryRoute("/transport/spetstehnika/")]
    TransportSpecialMachinery,

    /// <summary>Грузовики</summary>
    [PostSourceCategoryRoute("/transport/spetstehnika/commercial/")]
    TransportSpecialMachineryTrucks,

    /// <summary>Автокран</summary>
    [PostSourceCategoryRoute("/transport/spetstehnika/avtocrane/")]
    TransportSpecialMachineryTruckCranes,

    /// <summary>Погрузчик</summary>
    [PostSourceCategoryRoute("/transport/spetstehnika/loaders/")]
    TransportSpecialMachineryLoaders,

    /// <summary>Экскаваторы</summary>
    [PostSourceCategoryRoute("/transport/spetstehnika/excavators/")]
    TransportSpecialMachineryExcavators,

    /// <summary>Бетономешалки</summary>
    [PostSourceCategoryRoute("/transport/spetstehnika/concrete_mixer/")]
    TransportSpecialMachineryConcreteMixers,

    /// <summary>Грейдеры</summary>
    [PostSourceCategoryRoute("/transport/spetstehnika/graders/")]
    TransportSpecialMachineryGraders,

    /// <summary>Тягачи</summary>
    [PostSourceCategoryRoute("/transport/spetstehnika/hauler/")]
    TransportSpecialMachineryTractorUnits,

    /// <summary>Другие</summary>
    [PostSourceCategoryRoute("/transport/spetstehnika/vehicle_others/")]
    TransportSpecialMachineryOther,

    /// <summary>Сельхозтехника</summary>
    [PostSourceCategoryRoute("/transport/selhoztehnika/")]
    TransportFarmMachinery,

    /// <summary>Запчасти для спец / с.х. техники</summary>
    [PostSourceCategoryRoute("/transport/zapchasti-dlya-spets-sh-tehniki/")]
    TransportSpecialFarmMachineryParts,

    /// <summary>Водный транспорт</summary>
    [PostSourceCategoryRoute("/transport/vodnyy-transport/")]
    TransportWaterTransport,

    /// <summary>Прочие запчасти</summary>
    [PostSourceCategoryRoute("/transport/prochie-zapchasti/")]
    TransportOtherParts,

    /// <summary>Дом и сад</summary>
    [PostSourceCategoryRoute("/dom-i-sad/")]
    HomeAndGarden,

    /// <summary>Мебель</summary>
    [PostSourceCategoryRoute("/dom-i-sad/mebel/")]
    HomeAndGardenFurniture,

    /// <summary>Мебель для гостиной</summary>
    [PostSourceCategoryRoute("/dom-i-sad/mebel/mebel-dlya-gostinoy/")]
    HomeAndGardenFurnitureLivingRoomFurniture,

    /// <summary>Мебель для спальни</summary>
    [PostSourceCategoryRoute("/dom-i-sad/mebel/mebel-dlya-spalni/")]
    HomeAndGardenFurnitureBedroomFurniture,

    /// <summary>Мебель для прихожей</summary>
    [PostSourceCategoryRoute("/dom-i-sad/mebel/mebel-dlya-prihozhey/")]
    HomeAndGardenFurnitureHallwayFurniture,

    /// <summary>Кухонная мебель</summary>
    [PostSourceCategoryRoute("/dom-i-sad/mebel/kuhonnaya-mebel/")]
    HomeAndGardenFurnitureKitchenFurniture,

    /// <summary>Мебель для ванной комнаты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/mebel/mebel-dlya-vannoy-komnaty/")]
    HomeAndGardenFurnitureBathroomFurniture,

    /// <summary>Офисная мебель</summary>
    [PostSourceCategoryRoute("/dom-i-sad/mebel/ofisnaya-mebel/")]
    HomeAndGardenFurnitureOfficeFurniture,

    /// <summary>Мебель на заказ</summary>
    [PostSourceCategoryRoute("/dom-i-sad/mebel/mebel-na-zakaz/")]
    HomeAndGardenFurnitureCustomFurniture,

    /// <summary>Садовая мебель</summary>
    [PostSourceCategoryRoute("/dom-i-sad/mebel/sadovaya-mebel/")]
    HomeAndGardenFurnitureGardenFurniture,

    /// <summary>Специализированная мебель</summary>
    [PostSourceCategoryRoute("/dom-i-sad/mebel/spetsializirovannaya-mebel/")]
    HomeAndGardenFurnitureSpecializedFurniture,

    /// <summary>Сад / огород</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sad-ogorod/")]
    HomeAndGardenGarden,

    /// <summary>Газон</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sad-ogorod/lawn/")]
    HomeAndGardenGardenLawn,

    /// <summary>Семена и саженцы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sad-ogorod/seeds_and_seedlings/")]
    HomeAndGardenGardenSeedsSeedlings,

    /// <summary>Микроклимат</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sad-ogorod/microclimate/")]
    HomeAndGardenGardenMicroclimate,

    /// <summary>Горшки и кашпо</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sad-ogorod/pots_and_planters/")]
    HomeAndGardenGardenPotsPlanters,

    /// <summary>Удобрения</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sad-ogorod/fertilizers/")]
    HomeAndGardenGardenFertilizers,

    /// <summary>Грунты и субстраты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sad-ogorod/soils_and_substrates/")]
    HomeAndGardenGardenSoilsSubstrates,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sad-ogorod/garden_others/")]
    HomeAndGardenGardenOther,

    /// <summary>Предметы интерьера</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/")]
    HomeAndGardenInteriorItems,

    /// <summary>Светильники</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/")]
    HomeAndGardenInteriorItemsLightFixtures,

    /// <summary>Потолочные и настенные</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/ceiling_and_wall_lights/")]
    HomeAndGardenInteriorItemsLightFixturesCeilingAndWallLamps,

    /// <summary>Светодиодные</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/led_lights/")]
    HomeAndGardenInteriorItemsLightFixturesLed,

    /// <summary>Настольные и напольные</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/table_and_floor_lamps/")]
    HomeAndGardenInteriorItemsLightFixturesTableAndFloorLamps,

    /// <summary>Гирлянды</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/string_lights/")]
    HomeAndGardenInteriorItemsLightFixturesGarlands,

    /// <summary>Уличные</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/outdoor_lights/")]
    HomeAndGardenInteriorItemsLightFixturesOutdoorLights,

    /// <summary>Комплектующие</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/lighting_components/")]
    HomeAndGardenInteriorItemsLightFixturesComponents,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/svetilniki/lighting_others/")]
    HomeAndGardenInteriorItemsLightFixturesOther,

    /// <summary>Текстиль</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/tekstil/")]
    HomeAndGardenInteriorItemsTextiles,

    /// <summary>Декор окон</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/")]
    HomeAndGardenInteriorItemsWindowDecor,

    /// <summary>Шторы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/curtains/")]
    HomeAndGardenInteriorItemsWindowDecorCurtains,

    /// <summary>Жалюзи</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/blinds/")]
    HomeAndGardenInteriorItemsWindowDecorBlinds,

    /// <summary>Карнизы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/dekor-okon/rods/")]
    HomeAndGardenInteriorItemsWindowDecorCurtainRods,

    /// <summary>Ковры</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/rugs/")]
    HomeAndGardenInteriorItemsCarpets,

    /// <summary>Картины, постеры и рамки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/paintings_posters_and_frames/")]
    HomeAndGardenInteriorItemsPaintingsPostersFrames,

    /// <summary>Вазы и искусственные цветы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/vases_and_artificial_flowers/")]
    HomeAndGardenInteriorItemsVasesArtificialFlowers,

    /// <summary>Ароматы для дома и свечи</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/home_fragrances_and_candles/")]
    HomeAndGardenInteriorItemsHomeFragrancesCandles,

    /// <summary>Предметы для хранения</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/storage_items/")]
    HomeAndGardenInteriorItemsStorageItems,

    /// <summary>Праздничный декор</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/holiday_decor/")]
    HomeAndGardenInteriorItemsHolidayDecor,

    /// <summary>Иные предметы интерьера</summary>
    [PostSourceCategoryRoute("/dom-i-sad/predmety-interera/inye-predmety-interera/")]
    HomeAndGardenInteriorItemsOtherInteriorItems,

    /// <summary>Товары для строительства/ремонта</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/")]
    HomeAndGardenBuildingRepairSupplies,

    /// <summary>Сантехника</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/")]
    HomeAndGardenBuildingRepairSuppliesPlumbing,

    /// <summary>Канализация и водопровод</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/sewerage_and_plumbing/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingSewageWaterSupply,

    /// <summary>Насосное оборудование</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/pumping_equipment/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingPumpingEquipment,

    /// <summary>Раковины и мойки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/sinks_and_basin/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingSinks,

    /// <summary>Водонагреватели</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/water_heaters/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingWaterHeaters,

    /// <summary>Смесители</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/faucets/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingFaucets,

    /// <summary>Унитазы, биде, писсуары</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/toilets_bidets_urinals/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingToiletsBidetsUrinals,

    /// <summary>Ванны</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/bathtubs/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingBathtubs,

    /// <summary>Душевое оборудование</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/shower_equipment/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingShowerEquipment,

    /// <summary>Магистральные фильтры для воды</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/main_water_filters/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingWaterMainFilters,

    /// <summary>Полотенцесушители</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/towel_warmers/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingTowelWarmers,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/others_santexnika/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingOther,

    /// <summary>Вентиляция</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/")]
    HomeAndGardenBuildingRepairSuppliesVentilation,

    /// <summary>Вытяжные вентиляторы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/exhaust_fans/")]
    HomeAndGardenBuildingRepairSuppliesVentilationExhaustFans,

    /// <summary>Воздуховоды</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/air_ducts/")]
    HomeAndGardenBuildingRepairSuppliesVentilationAirDucts,

    /// <summary>Комплектующие для вентиляции</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/ventilation_accessories/")]
    HomeAndGardenBuildingRepairSuppliesVentilationVentilationComponents,

    /// <summary>Вентиляционные решетки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/ventilation_grilles/")]
    HomeAndGardenBuildingRepairSuppliesVentilationVentilationGrilles,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/others_ventilation/")]
    HomeAndGardenBuildingRepairSuppliesVentilationOther,

    /// <summary>Отопление</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/")]
    HomeAndGardenBuildingRepairSuppliesHeating,

    /// <summary>Печи и камины</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/stoves_and_fireplaces/")]
    HomeAndGardenBuildingRepairSuppliesHeatingStovesFireplaces,

    /// <summary>Радиаторы отопления</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_radiators/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingRadiators,

    /// <summary>Котлы отопления</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_boilers/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingBoilers,

    /// <summary>Автоматика для систем отопления</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_system_automation/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingAutomation,

    /// <summary>Теплый пол</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/underfloor_heating/")]
    HomeAndGardenBuildingRepairSuppliesHeatingUnderfloorHeating,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/others_heating/")]
    HomeAndGardenBuildingRepairSuppliesHeatingOther,

    /// <summary>Электрика</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/")]
    HomeAndGardenBuildingRepairSuppliesElectrical,

    /// <summary>Кабели и комплектующие</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/cables_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesElectricalCablesAndComponents,

    /// <summary>Защита электросети</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/power_network_protection/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSurgeProtection,

    /// <summary>Коммутация и управление</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/switching_and_control/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSwitchingAndControl,

    /// <summary>Розетки и выключатели</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/sockets_and_switches/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSocketsSwitches,

    /// <summary>Щиты распределительные</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/distribution_boards/")]
    HomeAndGardenBuildingRepairSuppliesElectricalDistributionBoards,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/others_electrics/")]
    HomeAndGardenBuildingRepairSuppliesElectricalOther,

    /// <summary>Пиломатериалы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/")]
    HomeAndGardenBuildingRepairSuppliesLumber,

    /// <summary>Древесные плиты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/wood_boards/")]
    HomeAndGardenBuildingRepairSuppliesLumberWoodPanels,

    /// <summary>Доски</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/planks/")]
    HomeAndGardenBuildingRepairSuppliesLumberBoards,

    /// <summary>Вагонка</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/wall_panels/")]
    HomeAndGardenBuildingRepairSuppliesLumberWoodPaneling,

    /// <summary>Брус, рейки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/timber_and_slats/")]
    HomeAndGardenBuildingRepairSuppliesLumberBeamsBattens,

    /// <summary>Бревна</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/logs/")]
    HomeAndGardenBuildingRepairSuppliesLumberLogs,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/others_lumber/")]
    HomeAndGardenBuildingRepairSuppliesLumberOther,

    /// <summary>Отделочные и облицовочные материалы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterials,

    /// <summary>Напольные покрытия</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/floor_coverings/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsFlooring,

    /// <summary>Фасадные материалы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/facade_materials/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsFacadeMaterials,

    /// <summary>Декоративные элементы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/decorative_elements/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsDecorativeElements,

    /// <summary>Гипсокартон</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/drywall/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsDrywall,

    /// <summary>Плитка</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/tiles/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsTiles,

    /// <summary>Обои</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/wallpaper/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsWallpaper,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/others_finishing/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsOther,

    /// <summary>Окна / двери / стеклo / зеркала</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrors,

    /// <summary>Окна и комплектующие</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/windows_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsWindowsAndFittings,

    /// <summary>Двери и комплектующие</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/doors_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsDoorsAndFittings,

    /// <summary>Стекла</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/glass/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsGlass,

    /// <summary>Зеркала</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/mirrors/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsMirrors,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/others_windows_doors_etc/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsOther,

    /// <summary>Лакокрасочные материалы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatings,

    /// <summary>Растворители, очистители</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/solvents_and_cleaners/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsSolventsCleaners,

    /// <summary>Краски</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/paints/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsPaints,

    /// <summary>Масла, лаки, пропитки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/oils_varnishes_and_treatments/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsOilsVarnishesImpregnations,

    /// <summary>Эмали</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/enamels/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsEnamels,

    /// <summary>Грунтовки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/primers/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsPrimers,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/others_lakokrasochniye/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsOther,

    /// <summary>Металлопрокат / арматура</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebar,

    /// <summary>Арматура</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/fittings/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarRebar,

    /// <summary>Металлопрокат</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/rolled_metal/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarRolledMetal,

    /// <summary>Трубы металлические</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/metal_pipes/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarMetalPipes,

    /// <summary>Проволока и сетка</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/wire_and_mesh/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarWireAndMesh,

    /// <summary>Фермы, каркасы, заготовки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/trusses_frames_and_blanks/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarTrussesFramesBlanks,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/others_metalloprokat/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarOther,

    /// <summary>Элементы крепежа</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/")]
    HomeAndGardenBuildingRepairSuppliesFasteners,

    /// <summary>Болты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/bolts/")]
    HomeAndGardenBuildingRepairSuppliesFastenersBolts,

    /// <summary>Замки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/locks/")]
    HomeAndGardenBuildingRepairSuppliesFastenersLocks,

    /// <summary>Фиксаторы для арматуры</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/rebar_clips/")]
    HomeAndGardenBuildingRepairSuppliesFastenersRebarFixings,

    /// <summary>Зажимы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/clamps/")]
    HomeAndGardenBuildingRepairSuppliesFastenersClamps,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/others_krepezh/")]
    HomeAndGardenBuildingRepairSuppliesFastenersOther,

    /// <summary>Кирпич / бетон / пеноблоки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocks,

    /// <summary>Кирпич</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/bricks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksBricks,

    /// <summary>Цемент и сухие смеси</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/cement_and_dry_mix/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksCementDryMixes,

    /// <summary>Бетон и бетонные изделия</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/concrete_and_concrete_products/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksConcreteProducts,

    /// <summary>Пеноблоки и газоблоки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/foam_and_aerated_blocks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksFoamGasBlocks,

    /// <summary>Шлакоблоки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/cinder_blocks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksCinderBlocks,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/others_cement_bricks_etc/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksOther,

    /// <summary>Сетки и армирующие материалы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/meshes_and_reinforcing_materials/")]
    HomeAndGardenBuildingRepairSuppliesMeshesReinforcement,

    /// <summary>Пластики / поликарбонат / листовые материалы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/plastics_polycarbonate_and_sheet_materials/")]
    HomeAndGardenBuildingRepairSuppliesPlasticsPolycarbonateSheets,

    /// <summary>Прочие стройматериалы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/prochie-stroymaterialy/")]
    HomeAndGardenBuildingRepairSuppliesOtherBuildingMaterials,

    /// <summary>Инструменты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/")]
    HomeAndGardenTools,

    /// <summary>Ручной инструмент</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/")]
    HomeAndGardenToolsHandTools,

    /// <summary>Домкраты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/jacks/")]
    HomeAndGardenToolsHandToolsJacks,

    /// <summary>Малярные инструменты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/painting_tools/")]
    HomeAndGardenToolsHandToolsPaintingTools,

    /// <summary>Наборы инструментов</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/tool_sets/")]
    HomeAndGardenToolsHandToolsToolSets,

    /// <summary>Столярно-слесарные инструменты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/carpentry_and_locksmith_tools/")]
    HomeAndGardenToolsHandToolsCarpentryMetalworkTools,

    /// <summary>Ударно-рычажные инструменты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/impact_and_lever_tools/")]
    HomeAndGardenToolsHandToolsStrikingLeverTools,

    /// <summary>Режущие инструменты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/cutting_tools/")]
    HomeAndGardenToolsHandToolsCuttingTools,

    /// <summary>Шарнирно-губцевый инструмент</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/pliers_and_joint_tools/")]
    HomeAndGardenToolsHandToolsPliersTools,

    /// <summary>Электромонтажные инструменты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/electrical_installation_tools/")]
    HomeAndGardenToolsHandToolsElectricalTools,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/others_ruchnoy_tool/")]
    HomeAndGardenToolsHandToolsOther,

    /// <summary>Бензоинструмент</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/benzoinstrument/")]
    HomeAndGardenToolsPetrolTools,

    /// <summary>Электроинструмент</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/")]
    HomeAndGardenToolsPowerTools,

    /// <summary>Гайковёрты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/impact_wrenches/")]
    HomeAndGardenToolsPowerToolsImpactWrenches,

    /// <summary>Дрели и шуруповёрты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/drills_and_screwdrivers/")]
    HomeAndGardenToolsPowerToolsDrillsScrewdrivers,

    /// <summary>Болгарки (УШМ)</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/angle_grinders/")]
    HomeAndGardenToolsPowerToolsAngleGrinders,

    /// <summary>Перфораторы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/rotary_hammers/")]
    HomeAndGardenToolsPowerToolsRotaryHammers,

    /// <summary>Пилы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/saws/")]
    HomeAndGardenToolsPowerToolsSaws,

    /// <summary>Отбойные молотки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/jackhammers/")]
    HomeAndGardenToolsPowerToolsJackhammers,

    /// <summary>Плиткорезы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/tile_cutters/")]
    HomeAndGardenToolsPowerToolsTileCutters,

    /// <summary>Строительные пылесосы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/construction_vacuum_cleaners/")]
    HomeAndGardenToolsPowerToolsConstructionVacuums,

    /// <summary>Строительные миксеры</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/construction_mixers/")]
    HomeAndGardenToolsPowerToolsConstructionMixers,

    /// <summary>Строительные фены</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/heat_guns/")]
    HomeAndGardenToolsPowerToolsHeatGuns,

    /// <summary>Фрезеры</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/routers/")]
    HomeAndGardenToolsPowerToolsRoutersMilling,

    /// <summary>Запчасти и комплектующие</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/spare_parts_and_accessories_electro/")]
    HomeAndGardenToolsPowerToolsPartsAndComponents,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/elektroinstrument/others_electrotools/")]
    HomeAndGardenToolsPowerToolsOther,

    /// <summary>Пневмоинструмент</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/pnevmoinstrument/")]
    HomeAndGardenToolsPneumaticTools,

    /// <summary>Измерительные инструменты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/measuring_tools/")]
    HomeAndGardenToolsMeasuringTools,

    /// <summary>Сварочное оборудование</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/welding_equipment/")]
    HomeAndGardenToolsWeldingEquipment,

    /// <summary>Прочий инструмент</summary>
    [PostSourceCategoryRoute("/dom-i-sad/instrumenty/prochiy-instrument/")]
    HomeAndGardenToolsOtherTools,

    /// <summary>Комнатные растения</summary>
    [PostSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/")]
    HomeAndGardenHouseplants,

    /// <summary>Пальмы и фикусы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/palms_and_ficus/")]
    HomeAndGardenHouseplantsPalmsFicuses,

    /// <summary>Кактусы и суккуленты</summary>
    [PostSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/cacti_and_succulents/")]
    HomeAndGardenHouseplantsCactiSucculents,

    /// <summary>Монстеры</summary>
    [PostSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/monsteras/")]
    HomeAndGardenHouseplantsMonsteras,

    /// <summary>Орхидеи</summary>
    [PostSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/orchids/")]
    HomeAndGardenHouseplantsOrchids,

    /// <summary>Денежное дерево</summary>
    [PostSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/money_tree/")]
    HomeAndGardenHouseplantsMoneyTree,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/komnatnye-rasteniya/others_komnatnye_rasteniya/")]
    HomeAndGardenHouseplantsOther,

    /// <summary>Посуда / кухонная утварь</summary>
    [PostSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/")]
    HomeAndGardenTablewareKitchenware,

    /// <summary>Кухонная посуда</summary>
    [PostSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/kitchen_cookware/")]
    HomeAndGardenTablewareKitchenwareCookware,

    /// <summary>Столовая посуда</summary>
    [PostSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/dining_tableware/")]
    HomeAndGardenTablewareKitchenwareTableware,

    /// <summary>Кухонные аксессуары</summary>
    [PostSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/kitchen_accessories/")]
    HomeAndGardenTablewareKitchenwareKitchenAccessories,

    /// <summary>Одноразовая посуда</summary>
    [PostSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/disposable_tableware/")]
    HomeAndGardenTablewareKitchenwareDisposableTableware,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/posuda-kuhonnaya-utvar/others_posuda_utvar/")]
    HomeAndGardenTablewareKitchenwareOther,

    /// <summary>Садовый инвентарь</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/")]
    HomeAndGardenGardenTools,

    /// <summary>Садовые зонты и тенты от солнца</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/garden_umbrellas_and_sun_canopies/")]
    HomeAndGardenGardenToolsGardenUmbrellasAwnings,

    /// <summary>Стремянки и лестницы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/step_ladders_and_ladders/")]
    HomeAndGardenGardenToolsStepladdersLadders,

    /// <summary>Газонокосилки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/lawn_mowers/")]
    HomeAndGardenGardenToolsLawnMowers,

    /// <summary>Шланги для полива</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/watering_hoses/")]
    HomeAndGardenGardenToolsGardenHoses,

    /// <summary>Насосы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/pumps/")]
    HomeAndGardenGardenToolsPumps,

    /// <summary>Опрыскиватели</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/sprayers/")]
    HomeAndGardenGardenToolsSprayers,

    /// <summary>Мангалы и грили</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/barbecues_and_grills/")]
    HomeAndGardenGardenToolsGrillsBarbecues,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/sadovyy-inventar/others_garden_inventory/")]
    HomeAndGardenGardenToolsOther,

    /// <summary>Хозяйственный инвентарь / бытовая химия</summary>
    [PostSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/")]
    HomeAndGardenHouseholdGoodsChemicals,

    /// <summary>Для уборки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/cleaning_supplies/")]
    HomeAndGardenHouseholdGoodsChemicalsCleaningSupplies,

    /// <summary>Для стирки и сушки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/laundry_and_drying/")]
    HomeAndGardenHouseholdGoodsChemicalsLaundryDrying,

    /// <summary>Для бассейнов</summary>
    [PostSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/for_pools/")]
    HomeAndGardenHouseholdGoodsChemicalsForPools,

    /// <summary>Контейнеры и ёмкости</summary>
    [PostSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/containers_and_storage/")]
    HomeAndGardenHouseholdGoodsChemicalsContainersTanks,

    /// <summary>Освежители и дезинфекция</summary>
    [PostSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/air_fresheners_and_disinfectants/")]
    HomeAndGardenHouseholdGoodsChemicalsAirFreshenersDisinfection,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/hozyaystvennyy-inventar/others_xoz_inventory/")]
    HomeAndGardenHouseholdGoodsChemicalsOther,

    /// <summary>Канцтовары / расходные материалы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/")]
    HomeAndGardenStationeryConsumables,

    /// <summary>Письменные принадлежности</summary>
    [PostSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/writing_supplies/")]
    HomeAndGardenStationeryConsumablesWritingSupplies,

    /// <summary>Бумажная продукция</summary>
    [PostSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/paper_products/")]
    HomeAndGardenStationeryConsumablesPaperProducts,

    /// <summary>Офисные принадлежности</summary>
    [PostSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/office_supplies/")]
    HomeAndGardenStationeryConsumablesOfficeSupplies,

    /// <summary>Расходные материалы</summary>
    [PostSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/consumables/")]
    HomeAndGardenStationeryConsumablesConsumables,

    /// <summary>Творчество и хобби</summary>
    [PostSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/arts_and_crafts/")]
    HomeAndGardenStationeryConsumablesArtsAndHobbies,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/kantstovary-rashodnye-materialy/others_stationery/")]
    HomeAndGardenStationeryConsumablesOther,

    /// <summary>Продукты питания / Напитки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/")]
    HomeAndGardenFoodDrinks,

    /// <summary>Чай, кофе, какао</summary>
    [PostSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/tea_coffee_cocoa/")]
    HomeAndGardenFoodDrinksTeaCoffeeCocoa,

    /// <summary>Напитки</summary>
    [PostSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/beverages/")]
    HomeAndGardenFoodDrinksDrinks,

    /// <summary>Кондитерские изделия</summary>
    [PostSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/confectionery/")]
    HomeAndGardenFoodDrinksConfectionery,

    /// <summary>Мёд</summary>
    [PostSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/honey/")]
    HomeAndGardenFoodDrinksHoney,

    /// <summary>Бакалея</summary>
    [PostSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/groceries/")]
    HomeAndGardenFoodDrinksGroceries,

    /// <summary>Овощи и зелень</summary>
    [PostSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/vegetables_and_greens/")]
    HomeAndGardenFoodDrinksVegetablesGreens,

    /// <summary>Молочные продукты, сыры, яйца</summary>
    [PostSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/dairy_cheese_and_eggs/")]
    HomeAndGardenFoodDrinksDairyCheeseEggs,

    /// <summary>Фрукты и ягоды</summary>
    [PostSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/fruits_and_berries/")]
    HomeAndGardenFoodDrinksFruitsBerries,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/dom-i-sad/produkty-pitaniya-napitki/others_food_drinks/")]
    HomeAndGardenFoodDrinksOther,

    /// <summary>Бассейны</summary>
    [PostSourceCategoryRoute("/dom-i-sad/pools/")]
    HomeAndGardenPools,

    /// <summary>Прочие товары для дома</summary>
    [PostSourceCategoryRoute("/dom-i-sad/prochie-tovary-dlya-doma/")]
    HomeAndGardenOtherHomeGoods,

    /// <summary>Бизнес и услуги</summary>
    [PostSourceCategoryRoute("/uslugi/")]
    BusinessAndServices,

    /// <summary>Авто / мото услуги</summary>
    [PostSourceCategoryRoute("/uslugi/avto-moto-uslugi/")]
    BusinessAndServicesAutoMotoServices,

    /// <summary>Ремонт авто</summary>
    [PostSourceCategoryRoute("/uslugi/avto-moto-uslugi/remont-avto/")]
    BusinessAndServicesAutoMotoServicesCarRepair,

    /// <summary>Услуги автоэлектрика</summary>
    [PostSourceCategoryRoute("/uslugi/avto-moto-uslugi/avtoelektrik/")]
    BusinessAndServicesAutoMotoServicesAutoElectricianServices,

    /// <summary>Кузовной ремонт / малярные работы</summary>
    [PostSourceCategoryRoute("/uslugi/avto-moto-uslugi/kuzovnoy-remont-malyarka/")]
    BusinessAndServicesAutoMotoServicesBodyworkPainting,

    /// <summary>Автомойки / химчистки / детейлинг</summary>
    [PostSourceCategoryRoute("/uslugi/avto-moto-uslugi/avtomoyki-himchistki/")]
    BusinessAndServicesAutoMotoServicesCarWashDetailing,

    /// <summary>Ремонт мото / вело / электротранспорта</summary>
    [PostSourceCategoryRoute("/uslugi/avto-moto-uslugi/remont-moto-velo-elektrotransporta/")]
    BusinessAndServicesAutoMotoServicesMotoBikeEvRepair,

    /// <summary>Другие авто / мото услуги</summary>
    [PostSourceCategoryRoute("/uslugi/avto-moto-uslugi/drugoe/")]
    BusinessAndServicesAutoMotoServicesOtherAutoMotoServices,

    /// <summary>Красота / здоровье</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/")]
    BusinessAndServicesBeautyHealth,

    /// <summary>Ногтевой сервис</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/nogtevoy-servis/")]
    BusinessAndServicesBeautyHealthNailServices,

    /// <summary>Уход за бровями и ресницами</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/uhod-brovi-resnitsy/")]
    BusinessAndServicesBeautyHealthBrowLashCare,

    /// <summary>Эпиляция / депиляция</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/epilyatsiya-depilyatsiya/")]
    BusinessAndServicesBeautyHealthHairRemoval,

    /// <summary>Парикмахерские услуги</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/parikmaher/")]
    BusinessAndServicesBeautyHealthHairdressingServices,

    /// <summary>Сауны / бани / SPA</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/sauny-bani-spa/")]
    BusinessAndServicesBeautyHealthSaunasBathsSpa,

    /// <summary>Услуги психолога</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/psiholog/")]
    BusinessAndServicesBeautyHealthPsychologistServices,

    /// <summary>Медицинские услуги / косметология</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/meditsina-kosmetologiya/")]
    BusinessAndServicesBeautyHealthMedicalCosmetologyServices,

    /// <summary>Тату / пирсинг</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/tatu-pirsing/")]
    BusinessAndServicesBeautyHealthTattooPiercing,

    /// <summary>Услуги стилиста / визажиста</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/stilist-vizazhist/")]
    BusinessAndServicesBeautyHealthStylistMakeupServices,

    /// <summary>Другие бьюти-услуги</summary>
    [PostSourceCategoryRoute("/uslugi/krasota-zdorove/drugoe/")]
    BusinessAndServicesBeautyHealthOtherBeautyServices,

    /// <summary>Уборка / вывоз мусора / дезинфекция</summary>
    [PostSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/")]
    BusinessAndServicesCleaningWasteDisinfection,

    /// <summary>Уборка / клининг</summary>
    [PostSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/uborka-klining/")]
    BusinessAndServicesCleaningWasteDisinfectionCleaning,

    /// <summary>Химчистка / стирка</summary>
    [PostSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/himchistka-stirka/")]
    BusinessAndServicesCleaningWasteDisinfectionDryCleaningLaundry,

    /// <summary>Вывоз мусора / услуги ассенизатора</summary>
    [PostSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/vyvoz-musora-assenizator/")]
    BusinessAndServicesCleaningWasteDisinfectionWasteRemovalSewageServices,

    /// <summary>Дезинфекция / дезинсекция</summary>
    [PostSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/dezinfektsiya-dezinsektsiya/")]
    BusinessAndServicesCleaningWasteDisinfectionDisinfectionPestControl,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/uslugi/uborka-vyvoz-musora/drugoe/")]
    BusinessAndServicesCleaningWasteDisinfectionOther,

    /// <summary>Бытовые услуги</summary>
    [PostSourceCategoryRoute("/uslugi/bytovye-uslugi/")]
    BusinessAndServicesHouseholdServices,

    /// <summary>Реставрация / разборка / сборка мебели</summary>
    [PostSourceCategoryRoute("/uslugi/bytovye-uslugi/restavratsiya-razborka-sborka-mebeli/")]
    BusinessAndServicesHouseholdServicesFurnitureRestorationAssembly,

    /// <summary>Изготовление ключей / вскрытие замков</summary>
    [PostSourceCategoryRoute("/uslugi/bytovye-uslugi/izgotovlenie-klyuchey-vskrytie-zamkov/")]
    BusinessAndServicesHouseholdServicesKeyCuttingLockOpening,

    /// <summary>Пошив / ремонт одежды / обуви</summary>
    [PostSourceCategoryRoute("/uslugi/bytovye-uslugi/poshiv-remont-odezhdy-obuvi/")]
    BusinessAndServicesHouseholdServicesTailoringClothingShoeRepair,

    /// <summary>Ремонт часов</summary>
    [PostSourceCategoryRoute("/uslugi/bytovye-uslugi/remont-chasov/")]
    BusinessAndServicesHouseholdServicesWatchRepair,

    /// <summary>Мастер на час</summary>
    [PostSourceCategoryRoute("/uslugi/bytovye-uslugi/master-na-chas/")]
    BusinessAndServicesHouseholdServicesHandyman,

    /// <summary>Другие бытовые услуги</summary>
    [PostSourceCategoryRoute("/uslugi/bytovye-uslugi/drugoe/")]
    BusinessAndServicesHouseholdServicesOtherHouseholdServices,

    /// <summary>Услуги нянь / сиделок</summary>
    [PostSourceCategoryRoute("/uslugi/nyani-sidelki/")]
    BusinessAndServicesNannyCaregiverServices,

    /// <summary>Продажа оборудования</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/")]
    BusinessAndServicesEquipmentForSale,

    /// <summary>Медицинское оборудование</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/medical_equipment/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipment,

    /// <summary>Ультразвуковое оборудование</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/medical_equipment/ultrasound_equipment/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentUltrasoundEquipment,

    /// <summary>Электрофорез</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/medical_equipment/electrophoresis/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentElectrophoresis,

    /// <summary>Медицинские кровати</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/medical_equipment/medical_beds/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentMedicalBeds,

    /// <summary>Другое медицинское оборудование</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/medical_equipment/drugoe/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentOtherMedicalEquipment,

    /// <summary>Станки</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/stanki/")]
    BusinessAndServicesEquipmentForSaleMachineTools,

    /// <summary>Генераторы и трансформаторы</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/generatory-transformatory/")]
    BusinessAndServicesEquipmentForSaleGeneratorsTransformers,

    /// <summary>Компрессоры</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/kompressory/")]
    BusinessAndServicesEquipmentForSaleCompressors,

    /// <summary>Стеллажи и витрины</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/stellazhi-vitriny/")]
    BusinessAndServicesEquipmentForSaleShelvingDisplays,

    /// <summary>Пищевое оборудование</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/pishchevoe-oborudovanie/")]
    BusinessAndServicesEquipmentForSaleFoodEquipment,

    /// <summary>Дробилки, измельчители</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/drobilki-izmelchiteli/")]
    BusinessAndServicesEquipmentForSaleShreddersChippers,

    /// <summary>Другое оборудование</summary>
    [PostSourceCategoryRoute("/uslugi/oborudovanie/drugoe/")]
    BusinessAndServicesEquipmentForSaleOtherEquipment,

    /// <summary>Продажа бизнеса</summary>
    [PostSourceCategoryRoute("/uslugi/prodazha-biznesa/")]
    BusinessAndServicesBusinessForSale,

    /// <summary>Сырьё / материалы</summary>
    [PostSourceCategoryRoute("/uslugi/syre-materialy/")]
    BusinessAndServicesRawMaterials,

    /// <summary>Обслуживание / ремонт техники</summary>
    [PostSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/")]
    BusinessAndServicesApplianceRepair,

    /// <summary>Ремонт и установка спутникового ТВ</summary>
    [PostSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/remont-i-ustanovka-sputnikovogo-tv/")]
    BusinessAndServicesApplianceRepairSatelliteTvRepairInstall,

    /// <summary>Бытовая техника</summary>
    [PostSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/bytovaya-tehnika/")]
    BusinessAndServicesApplianceRepairHomeAppliances,

    /// <summary>Мобильные телефоны / планшеты</summary>
    [PostSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/mobilnye-ustroystva-telefoniya/")]
    BusinessAndServicesApplianceRepairMobilePhonesTablets,

    /// <summary>Ноутбуки / компьютерная техника</summary>
    [PostSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/kompyuternaya-tehnika-igrovye-pristavki/")]
    BusinessAndServicesApplianceRepairLaptopsComputers,

    /// <summary>Фото / видео / аудио техника</summary>
    [PostSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/foto-video-audio-tehnika/")]
    BusinessAndServicesApplianceRepairPhotoVideoAudioEquipment,

    /// <summary>Климатическая техника</summary>
    [PostSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/klimaticheskaya-tehnika/")]
    BusinessAndServicesApplianceRepairClimateEquipment,

    /// <summary>Ремонт другой техники</summary>
    [PostSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/postavka-remont-obsluzhivanie-oborudovaniya/")]
    BusinessAndServicesApplianceRepairOtherEquipmentRepair,

    /// <summary>Игровые приставки</summary>
    [PostSourceCategoryRoute("/uslugi/obsluzhivanie-remont-tehniki/igrovye-pristavki/")]
    BusinessAndServicesApplianceRepairGameConsoles,

    /// <summary>Перевозки / аренда транспорта</summary>
    [PostSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/")]
    BusinessAndServicesTransportVehicleRental,

    /// <summary>Прокат авто</summary>
    [PostSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/prokat-avto/")]
    BusinessAndServicesTransportVehicleRentalCarRental,

    /// <summary>Прокат спецтехники</summary>
    [PostSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/prokat-spetstehniki/")]
    BusinessAndServicesTransportVehicleRentalSpecialMachineryRental,

    /// <summary>Грузоперевозки</summary>
    [PostSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/gruzoperevozki/")]
    BusinessAndServicesTransportVehicleRentalFreightTransport,

    /// <summary>Пассажирские перевозки</summary>
    [PostSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/passazhirskie-perevozki/")]
    BusinessAndServicesTransportVehicleRentalPassengerTransport,

    /// <summary>Услуги эвакуатора</summary>
    [PostSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/evakuator/")]
    BusinessAndServicesTransportVehicleRentalTowTruckServices,

    /// <summary>Услуги грузчиков</summary>
    [PostSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/gruzchiki/")]
    BusinessAndServicesTransportVehicleRentalMoversServices,

    /// <summary>Такси / трансфер</summary>
    [PostSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/taksi-transfer/")]
    BusinessAndServicesTransportVehicleRentalTaxiTransfer,

    /// <summary>Трезвый водитель / перегон</summary>
    [PostSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/trezviy-voditel-peregon/")]
    BusinessAndServicesTransportVehicleRentalSoberDriverCarDelivery,

    /// <summary>Другие транспортные услуги</summary>
    [PostSourceCategoryRoute("/uslugi/perevozki-arenda-transporta/drugoe/")]
    BusinessAndServicesTransportVehicleRentalOtherTransportServices,

    /// <summary>Прокат товаров</summary>
    [PostSourceCategoryRoute("/uslugi/prokat-tovarov/")]
    BusinessAndServicesGoodsRental,

    /// <summary>Прокат инструментов и оборудования</summary>
    [PostSourceCategoryRoute("/uslugi/prokat-tovarov/instrument-oborudovaniye/")]
    BusinessAndServicesGoodsRentalToolEquipmentRental,

    /// <summary>Прокат одежды</summary>
    [PostSourceCategoryRoute("/uslugi/prokat-tovarov/odezhda/")]
    BusinessAndServicesGoodsRentalClothingRental,

    /// <summary>Прокат электроники</summary>
    [PostSourceCategoryRoute("/uslugi/prokat-tovarov/elektronika/")]
    BusinessAndServicesGoodsRentalElectronicsRental,

    /// <summary>Прокат товаров для мероприятий</summary>
    [PostSourceCategoryRoute("/uslugi/prokat-tovarov/tovary-dlya-meropriyatiy/")]
    BusinessAndServicesGoodsRentalEventGoodsRental,

    /// <summary>Прокат прочих товаров</summary>
    [PostSourceCategoryRoute("/uslugi/prokat-tovarov/drugoe/")]
    BusinessAndServicesGoodsRentalOtherGoodsRental,

    /// <summary>Строительство / ремонт / отделка</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/")]
    BusinessAndServicesConstructionRepairFinishing,

    /// <summary>Cтроительные услуги</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServices,

    /// <summary>Строительство под ключ</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/pod-klyuch/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesTurnkeyConstruction,

    /// <summary>Стяжка пола</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/styazhka-pola/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesFloorScreed,

    /// <summary>Сварочные работы</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/svarochnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesWeldingWorks,

    /// <summary>Земляные работы</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/zemlyanye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesEarthworks,

    /// <summary>Кровельные работы</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/krovelnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesRoofing,

    /// <summary>Алмазное бурение / резка</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/almaznoe-burenie-rezka/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesDiamondDrillingCutting,

    /// <summary>Фундаментные работы</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/fundamentnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesFoundationWorks,

    /// <summary>Асфальтирование</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/asfaltirovanie/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesAsphalting,

    /// <summary>Кладочные работы</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/kladochnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesMasonry,

    /// <summary>Другие строительные услуги</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/drugoe_1/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesOtherConstructionServices,

    /// <summary>Архитектура / дизайн</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/dizayn-arhitektura/")]
    BusinessAndServicesConstructionRepairFinishingArchitectureDesign,

    /// <summary>Отделка / ремонт</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/otdelka-remont/")]
    BusinessAndServicesConstructionRepairFinishingFinishingRenovation,

    /// <summary>Изготовление / монтаж окон, дверей, балконов</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/okna-dveri-balkony/")]
    BusinessAndServicesConstructionRepairFinishingWindowsDoorsBalconiesInstall,

    /// <summary>Сантехника / коммуникации / отопление</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/santehnika-kommunikatsii/")]
    BusinessAndServicesConstructionRepairFinishingPlumbingUtilitiesHeating,

    /// <summary>Вентиляция / кондиционирование</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/ventilyatsiya-konditsionirovanie/")]
    BusinessAndServicesConstructionRepairFinishingVentilationAirConditioning,

    /// <summary>Электрика / электромонтаж</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/elektrika/")]
    BusinessAndServicesConstructionRepairFinishingElectricalInstallation,

    /// <summary>Готовые конструкции</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/gotovye-konstruktsii/")]
    BusinessAndServicesConstructionRepairFinishingReadyStructures,

    /// <summary>Другие услуги строительства и ремонта</summary>
    [PostSourceCategoryRoute("/uslugi/stroitelstvo-otdelka-remont/drugoe/")]
    BusinessAndServicesConstructionRepairFinishingOtherConstructionRepairServices,

    /// <summary>Деловые услуги / маркетинг</summary>
    [PostSourceCategoryRoute("/uslugi/delovye-uslugi/")]
    BusinessAndServicesBusinessServicesMarketing,

    /// <summary>Создание сайтов / автоматизация</summary>
    [PostSourceCategoryRoute("/uslugi/delovye-uslugi/sozdanie-saytov-avtomatizatsiya/")]
    BusinessAndServicesBusinessServicesMarketingWebsitesAutomation,

    /// <summary>Полиграфия / дизайн / печать</summary>
    [PostSourceCategoryRoute("/uslugi/delovye-uslugi/poligrafiya-dizayn-pechat/")]
    BusinessAndServicesBusinessServicesMarketingPrintingDesign,

    /// <summary>Наружная реклама / вывески</summary>
    [PostSourceCategoryRoute("/uslugi/delovye-uslugi/naruzhnaya-reklama-vyveski/")]
    BusinessAndServicesBusinessServicesMarketingOutdoorAdvertisingSigns,

    /// <summary>Маркетинговые услуги</summary>
    [PostSourceCategoryRoute("/uslugi/delovye-uslugi/marketing/")]
    BusinessAndServicesBusinessServicesMarketingMarketingServices,

    /// <summary>Другие деловые услуги</summary>
    [PostSourceCategoryRoute("/uslugi/delovye-uslugi/drugoe/")]
    BusinessAndServicesBusinessServicesMarketingOtherBusinessServices,

    /// <summary>Образование / курсы / репетиторство / спорт</summary>
    [PostSourceCategoryRoute("/uslugi/obrazovanie/")]
    BusinessAndServicesEducationCoursesTutoringSport,

    /// <summary>Языковые курсы</summary>
    [PostSourceCategoryRoute("/uslugi/obrazovanie/yazykovye-kursy/")]
    BusinessAndServicesEducationCoursesTutoringSportLanguageCourses,

    /// <summary>Репетиторы</summary>
    [PostSourceCategoryRoute("/uslugi/obrazovanie/repetitory/")]
    BusinessAndServicesEducationCoursesTutoringSportTutors,

    /// <summary>IT курсы</summary>
    [PostSourceCategoryRoute("/uslugi/obrazovanie/it-kursy/")]
    BusinessAndServicesEducationCoursesTutoringSportItCourses,

    /// <summary>Уроки музыки</summary>
    [PostSourceCategoryRoute("/uslugi/obrazovanie/uroki-muzyki/")]
    BusinessAndServicesEducationCoursesTutoringSportMusicLessons,

    /// <summary>Спортивные секции / танцы</summary>
    [PostSourceCategoryRoute("/uslugi/obrazovanie/sportivnye-sektsii-tantsy/")]
    BusinessAndServicesEducationCoursesTutoringSportSportsClassesDance,

    /// <summary>Автошколы / автоинструкторы</summary>
    [PostSourceCategoryRoute("/uslugi/obrazovanie/avtoshkoly-avtoinstruktory/")]
    BusinessAndServicesEducationCoursesTutoringSportDrivingSchoolsInstructors,

    /// <summary>Другие услуги образования</summary>
    [PostSourceCategoryRoute("/uslugi/obrazovanie/drugoe/")]
    BusinessAndServicesEducationCoursesTutoringSportOtherEducationServices,

    /// <summary>Бухгалтерские / финансовые услуги</summary>
    [PostSourceCategoryRoute("/uslugi/finansovye-uslugi/")]
    BusinessAndServicesAccountingFinancialServices,

    /// <summary>Услуги для животных</summary>
    [PostSourceCategoryRoute("/uslugi/uslugi-dlya-zhivotnyh/")]
    BusinessAndServicesPetServices,

    /// <summary>Услуги перевода / набор текста</summary>
    [PostSourceCategoryRoute("/uslugi/uslugi-perevodchikov-nabor-teksta/")]
    BusinessAndServicesTranslationTypingServices,

    /// <summary>Организация мероприятий / фото / видео</summary>
    [PostSourceCategoryRoute("/uslugi/razvlechenie-foto-video/")]
    BusinessAndServicesEventsPhotoVideo,

    /// <summary>Организация мероприятий</summary>
    [PostSourceCategoryRoute("/uslugi/razvlechenie-foto-video/organizatsiya-meropriyatiy/")]
    BusinessAndServicesEventsPhotoVideoEventOrganization,

    /// <summary>Фото / видео услуги</summary>
    [PostSourceCategoryRoute("/uslugi/razvlechenie-foto-video/foto-video/")]
    BusinessAndServicesEventsPhotoVideoPhotoVideoServices,

    /// <summary>Кулинарные услуги</summary>
    [PostSourceCategoryRoute("/uslugi/razvlechenie-foto-video/kulinarnye-uslugi/")]
    BusinessAndServicesEventsPhotoVideoCookingServices,

    /// <summary>Другие услуги для мероприятий</summary>
    [PostSourceCategoryRoute("/uslugi/razvlechenie-foto-video/drugoe/")]
    BusinessAndServicesEventsPhotoVideoOtherEventServices,

    /// <summary>Туризм</summary>
    [PostSourceCategoryRoute("/uslugi/turizm/")]
    BusinessAndServicesTourism,

    /// <summary>Горящий туры / Тур пакет</summary>
    [PostSourceCategoryRoute("/uslugi/turizm/goryashchiy-tury-pakety/")]
    BusinessAndServicesTourismLastMinuteToursPackages,

    /// <summary>Внутренний туризм</summary>
    [PostSourceCategoryRoute("/uslugi/turizm/vnutrenniy-turizm/")]
    BusinessAndServicesTourismDomesticTourism,

    /// <summary>Оформление виз / иммиграция</summary>
    [PostSourceCategoryRoute("/uslugi/turizm/vizy-immigratsiya/")]
    BusinessAndServicesTourismVisaImmigrationServices,

    /// <summary>Гиды / экскурсоводы</summary>
    [PostSourceCategoryRoute("/uslugi/turizm/gidy-ekskursovody/")]
    BusinessAndServicesTourismTourGuides,

    /// <summary>Паломничество</summary>
    [PostSourceCategoryRoute("/uslugi/turizm/palomnichestvo/")]
    BusinessAndServicesTourismPilgrimage,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/uslugi/turizm/drugoe/")]
    BusinessAndServicesTourismOther,

    /// <summary>Юридические услуги</summary>
    [PostSourceCategoryRoute("/uslugi/yuridicheskie-uslugi/")]
    BusinessAndServicesLegalServices,

    /// <summary>Доставка еды</summary>
    [PostSourceCategoryRoute("/uslugi/dostavka-edy/")]
    BusinessAndServicesFoodDelivery,

    /// <summary>Спортивные комплексы</summary>
    [PostSourceCategoryRoute("/uslugi/sportivnye-kompleksy/")]
    BusinessAndServicesSportsComplexes,

    /// <summary>Прочие услуги</summary>
    [PostSourceCategoryRoute("/uslugi/prochie-usligi/")]
    BusinessAndServicesOtherServices,

    /// <summary>Детский мир</summary>
    [PostSourceCategoryRoute("/detskiy-mir/")]
    KidsWorld,

    /// <summary>Детская одежда</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/")]
    KidsWorldKidsClothing,

    /// <summary>Одежда для мальчиков</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/")]
    KidsWorldKidsClothingBoysClothing,

    /// <summary>Верхняя одежда</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/outerwear/")]
    KidsWorldKidsClothingBoysClothingOuterwear,

    /// <summary>Брюки и шорты</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/trousers_and_shorts/")]
    KidsWorldKidsClothingBoysClothingTrousersAndShorts,

    /// <summary>Комбинезоны</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/jumpsuit/")]
    KidsWorldKidsClothingBoysClothingJumpsuits,

    /// <summary>Свитеры и толстовки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/sweaters_and_hoodies/")]
    KidsWorldKidsClothingBoysClothingSweatersHoodies,

    /// <summary>Футболки и майки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/t-shirts/")]
    KidsWorldKidsClothingBoysClothingTShirtsTankTops,

    /// <summary>Рубашки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/shirts/")]
    KidsWorldKidsClothingBoysClothingShirts,

    /// <summary>Пиджаки и костюмы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/jackets_and_suits/")]
    KidsWorldKidsClothingBoysClothingBlazersSuits,

    /// <summary>Белье и домашняя одежда</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/linen_and_home_clothes/")]
    KidsWorldKidsClothingBoysClothingUnderwearLoungewear,

    /// <summary>Пляжная одежда</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/beachwear/")]
    KidsWorldKidsClothingBoysClothingBeachwear,

    /// <summary>Аксессуары</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/accessories/")]
    KidsWorldKidsClothingBoysClothingAccessories,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/other/")]
    KidsWorldKidsClothingBoysClothingOther,

    /// <summary>Одежда для девочек</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/")]
    KidsWorldKidsClothingGirlsClothing,

    /// <summary>Верхняя одежда</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/outerwear_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingOuterwear,

    /// <summary>Платья и юбки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/dresses_and_trousers_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingDressesSkirts,

    /// <summary>Брюки и шорты</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/trousers_and_shortskids_girls/")]
    KidsWorldKidsClothingGirlsClothingTrousersAndShorts,

    /// <summary>Комбинезоны</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/jumpsuit_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingJumpsuits,

    /// <summary>Свитеры и толстовки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/sweaters_and_hoodies_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingSweatersHoodies,

    /// <summary>Футболки и топы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/t-shirts_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingTShirtsTops,

    /// <summary>Блузки и рубашки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/blouses_and_shirts_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBlousesShirts,

    /// <summary>Пиджаки и костюмы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/jackets_and_suits_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBlazersSuits,

    /// <summary>Бельё и домашняя одежда</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/underwear_and_home_clothes_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingUnderwearAndLoungewear,

    /// <summary>Пляжная одежда</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/beachwear_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBeachwear,

    /// <summary>Аксессуары</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/accessories_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingAccessories,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/other_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingOther,

    /// <summary>Одежда для новорожденных</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/")]
    KidsWorldKidsClothingNewbornClothing,

    /// <summary>Комбинезоны</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/jumpsuit_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingJumpsuits,

    /// <summary>Комплекты</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/sets_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingSets,

    /// <summary>Слипы и боди</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/slips_and_bodysuits/")]
    KidsWorldKidsClothingNewbornClothingSleepsuitsBodysuits,

    /// <summary>Верхняя одежда</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/outerwear_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingOuterwear,

    /// <summary>Конверт на выписку</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/envelope_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingNewbornSwaddleEnvelopes,

    /// <summary>Аксессуары</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/accessories_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingAccessories,

    /// <summary>Сапоги</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/boots_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingHighBoots,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/other_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingOther,

    /// <summary>Детская обувь</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/")]
    KidsWorldKidsShoes,

    /// <summary>Обувь для девочек</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/")]
    KidsWorldKidsShoesGirlsShoes,

    /// <summary>Кроссовки и кеды</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sneakers_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSneakers,

    /// <summary>Сапоги и ботинки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/boots_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesBootsAndAnkleBoots,

    /// <summary>Туфли и босоножки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesShoesAndSandals,

    /// <summary>Сандалии и сланцы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sandals_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSandalsFlipFlops,

    /// <summary>Спортивная обувь</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sport_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSportsShoes,

    /// <summary>Домашняя обувь</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/home_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesHomeFootwear,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/other_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesOther,

    /// <summary>Обувь для мальчиков</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/")]
    KidsWorldKidsShoesBoysShoes,

    /// <summary>Сапоги</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/boots_kids_boys/")]
    KidsWorldKidsShoesBoysShoesHighBoots,

    /// <summary>Ботинки и туфли</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesShoesAndBoots,

    /// <summary>Кроссовки и кеды</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sneakers_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSneakers,

    /// <summary>Сандалии и сланцы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sandals_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSandalsFlipFlops,

    /// <summary>Спортивная обувь</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sport_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSportsShoes,

    /// <summary>Домашняя обувь</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/home_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesHomeFootwear,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/other_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesOther,

    /// <summary>Обувь для малышей</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/")]
    KidsWorldKidsShoesBabyShoes,

    /// <summary>Сапоги</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/boots_kids_baby/")]
    KidsWorldKidsShoesBabyShoesHighBoots,

    /// <summary>Ботинки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/shoes_kids_baby/")]
    KidsWorldKidsShoesBabyShoesBoots,

    /// <summary>Сандалии и сланцы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/sandals_kids_baby/")]
    KidsWorldKidsShoesBabyShoesSandalsFlipFlops,

    /// <summary>Кроссовки и кеды для малышей</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/sneakers_kids_baby_shoes/")]
    KidsWorldKidsShoesBabyShoesBabySneakers,

    /// <summary>Пинетки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/pinets_kids_baby/")]
    KidsWorldKidsShoesBabyShoesBabyBooties,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/others_kids_baby_shoes/")]
    KidsWorldKidsShoesBabyShoesOther,

    /// <summary>Детские коляски</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/")]
    KidsWorldStrollers,

    /// <summary>Обычные коляски</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/simple_strollers/")]
    KidsWorldStrollersRegularStrollers,

    /// <summary>Коляски-трансформеры</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/transformer_strollers/")]
    KidsWorldStrollersConvertibleStrollers,

    /// <summary>Коляски-люльки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/basinnet_strollers/")]
    KidsWorldStrollersPramStrollers,

    /// <summary>Коляски для двойни</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/twin_strollers/")]
    KidsWorldStrollersTwinStrollers,

    /// <summary>Аксессуары и комплектующие</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskie-kolyaski/accessories_strollers/")]
    KidsWorldStrollersAccessoriesAndComponents,

    /// <summary>Детские автокресла</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskie-avtokresla/")]
    KidsWorldCarSeats,

    /// <summary>Детская мебель</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/")]
    KidsWorldKidsFurniture,

    /// <summary>Манежи для детей</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/manej_kids_furniture/")]
    KidsWorldKidsFurniturePlaypens,

    /// <summary>Детские кровати и колыбели</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/cradles_kids_furniture/")]
    KidsWorldKidsFurnitureCribsCradles,

    /// <summary>Детские столы и стулья</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/seats_chairs_kids_furniture/")]
    KidsWorldKidsFurnitureKidsTablesChairs,

    /// <summary>Детские гарнитуры</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/headsets_kids_furniture/")]
    KidsWorldKidsFurnitureKidsHeadsets,

    /// <summary>Комплекты детской мебели</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/complect_kids_furniture/")]
    KidsWorldKidsFurnitureKidsFurnitureSets,

    /// <summary>Детские матрасы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/mattress_kids_furniture/")]
    KidsWorldKidsFurnitureKidsMattresses,

    /// <summary>Детские шезлонги</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/lounge_kids_furniture/")]
    KidsWorldKidsFurnitureBabyBouncers,

    /// <summary>Детские шкафы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/closets_kids_furniture/")]
    KidsWorldKidsFurnitureKidsWardrobes,

    /// <summary>Детские кресла</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/seats_kids_furniture/")]
    KidsWorldKidsFurnitureKidsChairs,

    /// <summary>Детские комоды</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/dressers_kids_furniture/")]
    KidsWorldKidsFurnitureKidsDressers,

    /// <summary>Бортики на кровать</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/bumpers_kids_furniture/")]
    KidsWorldKidsFurnitureCribBumpers,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskaya-mebel/others_kids_furniture/")]
    KidsWorldKidsFurnitureOther,

    /// <summary>Игрушки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/")]
    KidsWorldToys,

    /// <summary>Конструкторы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/constructors_toys/")]
    KidsWorldToysConstructionToys,

    /// <summary>Куклы и аксессуары</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/barbie_accessories_toys/")]
    KidsWorldToysDollsAccessories,

    /// <summary>Погремушки и прорезыватели</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/rattles_toys/")]
    KidsWorldToysRattlesTeethers,

    /// <summary>Мягкие игрушки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/soft_toys/")]
    KidsWorldToysPlushToys,

    /// <summary>Машинки и техника</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/cars_toys/")]
    KidsWorldToysToyCarsVehicles,

    /// <summary>Товары для творчества</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/creator_toys/")]
    KidsWorldToysCraftSupplies,

    /// <summary>Игрушечное оружие</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/weapons_toys/")]
    KidsWorldToysToyWeapons,

    /// <summary>Игрушки для малышей (развивающие)</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/developing_toys/")]
    KidsWorldToysBabyToysEducational,

    /// <summary>Пазлы и головоломки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/puzzles_toys/")]
    KidsWorldToysPuzzles,

    /// <summary>Настольные игры</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/table_toys/")]
    KidsWorldToysBoardGames,

    /// <summary>Игровые фигурки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/figures_toys/")]
    KidsWorldToysActionFigures,

    /// <summary>Роботы и трансформеры</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/robots_toys/")]
    KidsWorldToysRobotsTransformers,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/igrushki/others_toys/")]
    KidsWorldToysOther,

    /// <summary>Детский транспорт</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskiy-transport/")]
    KidsWorldKidsTransport,

    /// <summary>Детские самокаты</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskiy-transport/scooters_children/")]
    KidsWorldKidsTransportKidsScooters,

    /// <summary>Детские велосипеды и беговелы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskiy-transport/bicycles_children/")]
    KidsWorldKidsTransportKidsBikesBalanceBikes,

    /// <summary>Детские электромобили</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskiy-transport/electro_children/")]
    KidsWorldKidsTransportKidsElectricCars,

    /// <summary>Детские ролики</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskiy-transport/rollers_children/")]
    KidsWorldKidsTransportKidsRollerSkates,

    /// <summary>Детские ходунки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskiy-transport/walkers_children/")]
    KidsWorldKidsTransportBabyWalkers,

    /// <summary>Запчасти и аксессуары</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskiy-transport/parts_children/")]
    KidsWorldKidsTransportPartsAndAccessories,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/detskiy-transport/others_children_transport/")]
    KidsWorldKidsTransportOther,

    /// <summary>Кормление</summary>
    [PostSourceCategoryRoute("/detskiy-mir/kormlenie/")]
    KidsWorldFeeding,

    /// <summary>Детское питание</summary>
    [PostSourceCategoryRoute("/detskiy-mir/kormlenie/baby_food/")]
    KidsWorldFeedingBabyFood,

    /// <summary>Детские витамины</summary>
    [PostSourceCategoryRoute("/detskiy-mir/kormlenie/kids_vitamins/")]
    KidsWorldFeedingKidsVitamins,

    /// <summary>Молокоотсосы</summary>
    [PostSourceCategoryRoute("/detskiy-mir/kormlenie/breast_pumps/")]
    KidsWorldFeedingBreastPumps,

    /// <summary>Детские бутылочки и соски</summary>
    [PostSourceCategoryRoute("/detskiy-mir/kormlenie/baby_bottles_and_nipples/")]
    KidsWorldFeedingBabyBottlesPacifiers,

    /// <summary>Подогреватель для бутылочек и стерилизатор</summary>
    [PostSourceCategoryRoute("/detskiy-mir/kormlenie/bottle_warmer_sterilizer/")]
    KidsWorldFeedingBottleWarmersSterilizers,

    /// <summary>Детская посуда</summary>
    [PostSourceCategoryRoute("/detskiy-mir/kormlenie/kids_tableware/")]
    KidsWorldFeedingKidsTableware,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/kormlenie/others_children_feeding/")]
    KidsWorldFeedingOther,

    /// <summary>Товары для школьников</summary>
    [PostSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/")]
    KidsWorldSchoolSupplies,

    /// <summary>Школьные рюкзаки</summary>
    [PostSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_backpacks/")]
    KidsWorldSchoolSuppliesSchoolBackpacks,

    /// <summary>Школьная канцелярия</summary>
    [PostSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_stationery/")]
    KidsWorldSchoolSuppliesSchoolStationery,

    /// <summary>Товары для рисования</summary>
    [PostSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/drawing_supplies/")]
    KidsWorldSchoolSuppliesDrawingSupplies,

    /// <summary>Школьные учебники и учебные пособия</summary>
    [PostSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_textbooks_and_study_guides/")]
    KidsWorldSchoolSuppliesSchoolTextbooks,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/detskiy-mir/tovary-dlya-shkolnikov/others_goods_for_school/")]
    KidsWorldSchoolSuppliesOther,

    /// <summary>Прочие детские товары</summary>
    [PostSourceCategoryRoute("/detskiy-mir/prochie-detskie-tovary/")]
    KidsWorldOtherKidsGoods,

    /// <summary>Животные</summary>
    [PostSourceCategoryRoute("/zhivotnye/")]
    Animals,

    /// <summary>Собаки</summary>
    [PostSourceCategoryRoute("/zhivotnye/sobaki/")]
    AnimalsDogs,

    /// <summary>Кошки</summary>
    [PostSourceCategoryRoute("/zhivotnye/koshki/")]
    AnimalsCats,

    /// <summary>Аквариумистика</summary>
    [PostSourceCategoryRoute("/zhivotnye/akvariumnye-rybki/")]
    AnimalsAquaristics,

    /// <summary>Птицы</summary>
    [PostSourceCategoryRoute("/zhivotnye/ptitsy/")]
    AnimalsBirds,

    /// <summary>Грызуны</summary>
    [PostSourceCategoryRoute("/zhivotnye/gryzuny/")]
    AnimalsRodents,

    /// <summary>Сельхоз животные</summary>
    [PostSourceCategoryRoute("/zhivotnye/selskohozyaystvennye-zhivotnye/")]
    AnimalsFarmAnimals,

    /// <summary>Зоотовары</summary>
    [PostSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/")]
    AnimalsPetSupplies,

    /// <summary>Корм для животных</summary>
    [PostSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_food/")]
    AnimalsPetSuppliesPetFood,

    /// <summary>Переноски для животных</summary>
    [PostSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_carriers/")]
    AnimalsPetSuppliesPetCarriers,

    /// <summary>Домик для животных</summary>
    [PostSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_house/")]
    AnimalsPetSuppliesPetHouses,

    /// <summary>Одежда для животных</summary>
    [PostSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_clothing/")]
    AnimalsPetSuppliesPetClothing,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_others/")]
    AnimalsPetSuppliesOther,

    /// <summary>Вязка</summary>
    [PostSourceCategoryRoute("/zhivotnye/vyazka/")]
    AnimalsBreeding,

    /// <summary>Бюро находок</summary>
    [PostSourceCategoryRoute("/zhivotnye/byuro-nahodok/")]
    AnimalsLostAndFound,

    /// <summary>Другие животные</summary>
    [PostSourceCategoryRoute("/zhivotnye/drugie-zhivotnye/")]
    AnimalsOtherAnimals,

    /// <summary>Животные даром</summary>
    [PostSourceCategoryRoute("/zhivotnye/zhivotnye-darom/")]
    AnimalsFreeAnimals,

    /// <summary>Работа</summary>
    [PostSourceCategoryRoute("/rabota/")]
    Jobs,

    /// <summary>Розничная торговля / Продажи</summary>
    [PostSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/")]
    JobsRetailSales,

    /// <summary>Оператор / менеджер по продажам</summary>
    [PostSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/operator-menedzher-prodazh/")]
    JobsRetailSalesSalesOperatorManager,

    /// <summary>Продавец-консультант</summary>
    [PostSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/prodavec-konsultant/")]
    JobsRetailSalesSalesConsultant,

    /// <summary>Кассир</summary>
    [PostSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/kassir/")]
    JobsRetailSalesCashier,

    /// <summary>Торговый представитель</summary>
    [PostSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/torgoviy-predstavitel/")]
    JobsRetailSalesSalesRepresentative,

    /// <summary>Менеджер магазина / супервайзер</summary>
    [PostSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/menedzher-supervayzer/")]
    JobsRetailSalesStoreManagerSupervisor,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/roznichnaya-torgovlya-prodazhi/drugoe/")]
    JobsRetailSalesOther,

    /// <summary>Транспорт / логистика / склад</summary>
    [PostSourceCategoryRoute("/rabota/transport-logistika/")]
    JobsTransportLogisticsWarehouse,

    /// <summary>Водитель</summary>
    [PostSourceCategoryRoute("/rabota/transport-logistika/voditel/")]
    JobsTransportLogisticsWarehouseDriver,

    /// <summary>Курьер</summary>
    [PostSourceCategoryRoute("/rabota/transport-logistika/kurer/")]
    JobsTransportLogisticsWarehouseCourier,

    /// <summary>Таксист</summary>
    [PostSourceCategoryRoute("/rabota/transport-logistika/taksist/")]
    JobsTransportLogisticsWarehouseTaxiDriver,

    /// <summary>Экспедитор</summary>
    [PostSourceCategoryRoute("/rabota/transport-logistika/ekspeditor/")]
    JobsTransportLogisticsWarehouseFreightForwarder,

    /// <summary>Диспетчер / логист</summary>
    [PostSourceCategoryRoute("/rabota/transport-logistika/dispetcher/")]
    JobsTransportLogisticsWarehouseDispatcherLogistician,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/transport-logistika/drugoe/")]
    JobsTransportLogisticsWarehouseOther,

    /// <summary>Строительство</summary>
    [PostSourceCategoryRoute("/rabota/stroitelstvo/")]
    JobsConstruction,

    /// <summary>Сантехник</summary>
    [PostSourceCategoryRoute("/rabota/stroitelstvo/santekhnik/")]
    JobsConstructionPlumber,

    /// <summary>Маляр-штукатур</summary>
    [PostSourceCategoryRoute("/rabota/stroitelstvo/malyar-shtukatur/")]
    JobsConstructionPainterPlasterer,

    /// <summary>Электрик</summary>
    [PostSourceCategoryRoute("/rabota/stroitelstvo/elektrik/")]
    JobsConstructionElectrician,

    /// <summary>Сварщик</summary>
    [PostSourceCategoryRoute("/rabota/stroitelstvo/svarshchik/")]
    JobsConstructionWelder,

    /// <summary>Разнорабочий / подсобник</summary>
    [PostSourceCategoryRoute("/rabota/stroitelstvo/raznorabochiy-podsobnik/")]
    JobsConstructionLaborerHelper,

    /// <summary>Инженер</summary>
    [PostSourceCategoryRoute("/rabota/stroitelstvo/inzhener/")]
    JobsConstructionEngineer,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/stroitelstvo/drugoe/")]
    JobsConstructionOther,

    /// <summary>Бары / рестораны</summary>
    [PostSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/")]
    JobsBarsRestaurants,

    /// <summary>Шеф-повар / повар</summary>
    [PostSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/povar/")]
    JobsBarsRestaurantsChefCook,

    /// <summary>Официант</summary>
    [PostSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/oficiant/")]
    JobsBarsRestaurantsWaiter,

    /// <summary>Бармен / бариста</summary>
    [PostSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/barmen-barista/")]
    JobsBarsRestaurantsBartenderBarista,

    /// <summary>Шашлычник / мангальщик / фаст фуд</summary>
    [PostSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/shashlychnik-mangalshchik-fast-fud/")]
    JobsBarsRestaurantsGrillCookFastFood,

    /// <summary>Уборщица / посудомойщица</summary>
    [PostSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/uborshchica/")]
    JobsBarsRestaurantsCleanerDishwasher,

    /// <summary>Пекарь / кондитер</summary>
    [PostSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/pekar-konditer/")]
    JobsBarsRestaurantsBakerPastryChef,

    /// <summary>Администратор / менеджер</summary>
    [PostSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/administrator-restorana/")]
    JobsBarsRestaurantsAdministratorManager,

    /// <summary>Кассир</summary>
    [PostSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/kassir/")]
    JobsBarsRestaurantsCashier,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/bary-restorany-razvlecheniya/drugoe/")]
    JobsBarsRestaurantsOther,

    /// <summary>Юриспруденция / бухгалтерия / финансы</summary>
    [PostSourceCategoryRoute("/rabota/yurisprudentsiya-i-buhgalteriya/")]
    JobsLawAccountingFinance,

    /// <summary>Охрана / безопасность</summary>
    [PostSourceCategoryRoute("/rabota/ohrana-bezopasnost/")]
    JobsSecurity,

    /// <summary>Домашний персонал</summary>
    [PostSourceCategoryRoute("/rabota/domashniy-personal/")]
    JobsDomesticStaff,

    /// <summary>Няня / сиделка</summary>
    [PostSourceCategoryRoute("/rabota/domashniy-personal/nyanya/")]
    JobsDomesticStaffNannyCaregiver,

    /// <summary>Домработница</summary>
    [PostSourceCategoryRoute("/rabota/domashniy-personal/domrabotnica/")]
    JobsDomesticStaffHousekeeper,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/domashniy-personal/drugoe/")]
    JobsDomesticStaffOther,

    /// <summary>Красота / фитнес / спорт</summary>
    [PostSourceCategoryRoute("/rabota/krasota-fitnes-sport/")]
    JobsBeautyFitnessSport,

    /// <summary>Мастер маникюра и педикюра</summary>
    [PostSourceCategoryRoute("/rabota/krasota-fitnes-sport/master-manikyura-pedikyura/")]
    JobsBeautyFitnessSportManicurePedicureMaster,

    /// <summary>Парикмахер</summary>
    [PostSourceCategoryRoute("/rabota/krasota-fitnes-sport/parikmakher/")]
    JobsBeautyFitnessSportHairdresser,

    /// <summary>Лешмейкер / бровист</summary>
    [PostSourceCategoryRoute("/rabota/krasota-fitnes-sport/leshmeyker-brovist/")]
    JobsBeautyFitnessSportLashBrowArtist,

    /// <summary>Стилист</summary>
    [PostSourceCategoryRoute("/rabota/krasota-fitnes-sport/stilist/")]
    JobsBeautyFitnessSportStylist,

    /// <summary>Администратор</summary>
    [PostSourceCategoryRoute("/rabota/krasota-fitnes-sport/administrator/")]
    JobsBeautyFitnessSportAdministrator,

    /// <summary>Косметолог</summary>
    [PostSourceCategoryRoute("/rabota/krasota-fitnes-sport/kosmetolog/")]
    JobsBeautyFitnessSportCosmetologist,

    /// <summary>Тренер / массажист</summary>
    [PostSourceCategoryRoute("/rabota/krasota-fitnes-sport/trener-massazhist/")]
    JobsBeautyFitnessSportTrainerMasseur,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/krasota-fitnes-sport/drugoe/")]
    JobsBeautyFitnessSportOther,

    /// <summary>Туризм / гостиницы / развлечения</summary>
    [PostSourceCategoryRoute("/rabota/turizm-otdyh-razvlecheniya/")]
    JobsTourismHotelsEntertainment,

    /// <summary>Горничная</summary>
    [PostSourceCategoryRoute("/rabota/turizm-otdyh-razvlecheniya/gornichnaya/")]
    JobsTourismHotelsEntertainmentHousemaid,

    /// <summary>Туроператор / менеджер по туризму</summary>
    [PostSourceCategoryRoute("/rabota/turizm-otdyh-razvlecheniya/turoperator/")]
    JobsTourismHotelsEntertainmentTourOperatorManager,

    /// <summary>Администратор</summary>
    [PostSourceCategoryRoute("/rabota/turizm-otdyh-razvlecheniya/administrator/")]
    JobsTourismHotelsEntertainmentAdministrator,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/turizm-otdyh-razvlecheniya/drugoe/")]
    JobsTourismHotelsEntertainmentOther,

    /// <summary>Образование</summary>
    [PostSourceCategoryRoute("/rabota/obrazovanie/")]
    JobsEducation,

    /// <summary>Преподаватель / учитель / педагог</summary>
    [PostSourceCategoryRoute("/rabota/obrazovanie/prepodavatel-uchitel-pedagog/")]
    JobsEducationTeacher,

    /// <summary>Воспитатель детского сада</summary>
    [PostSourceCategoryRoute("/rabota/obrazovanie/vospitatel-detskogo-sada/")]
    JobsEducationKindergartenTeacher,

    /// <summary>Репетитор</summary>
    [PostSourceCategoryRoute("/rabota/obrazovanie/repetitor/")]
    JobsEducationTutor,

    /// <summary>Администратор</summary>
    [PostSourceCategoryRoute("/rabota/obrazovanie/administrator/")]
    JobsEducationAdministrator,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/obrazovanie/drugoe/")]
    JobsEducationOther,

    /// <summary>Культура / искусство</summary>
    [PostSourceCategoryRoute("/rabota/kultura-iskusstvo/")]
    JobsCultureArt,

    /// <summary>Медицина / фармация</summary>
    [PostSourceCategoryRoute("/rabota/meditsina-farmatsiya/")]
    JobsMedicinePharmacy,

    /// <summary>Медсестра / медбрат</summary>
    [PostSourceCategoryRoute("/rabota/meditsina-farmatsiya/medsestra-medbrat/")]
    JobsMedicinePharmacyNurse,

    /// <summary>Фармацевт</summary>
    [PostSourceCategoryRoute("/rabota/meditsina-farmatsiya/farmacevt/")]
    JobsMedicinePharmacyPharmacist,

    /// <summary>Врач</summary>
    [PostSourceCategoryRoute("/rabota/meditsina-farmatsiya/vrach/")]
    JobsMedicinePharmacyDoctor,

    /// <summary>Стоматолог</summary>
    [PostSourceCategoryRoute("/rabota/meditsina-farmatsiya/stomatolog/")]
    JobsMedicinePharmacyDentist,

    /// <summary>Санитарка</summary>
    [PostSourceCategoryRoute("/rabota/meditsina-farmatsiya/sanitarka/")]
    JobsMedicinePharmacyOrderly,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/meditsina-farmatsiya/drugoe/")]
    JobsMedicinePharmacyOther,

    /// <summary>ИТ / телеком / компьютеры</summary>
    [PostSourceCategoryRoute("/rabota/it-telekom-kompyutery/")]
    JobsItTelecomComputers,

    /// <summary>Оператор колл центра</summary>
    [PostSourceCategoryRoute("/rabota/it-telekom-kompyutery/operator/")]
    JobsItTelecomComputersCallCenterOperator,

    /// <summary>Программист / разработчик</summary>
    [PostSourceCategoryRoute("/rabota/it-telekom-kompyutery/programmist-razrabotchik/")]
    JobsItTelecomComputersProgrammerDeveloper,

    /// <summary>Дизайнер</summary>
    [PostSourceCategoryRoute("/rabota/it-telekom-kompyutery/dizayner/")]
    JobsItTelecomComputersDesigner,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/it-telekom-kompyutery/drugoe/")]
    JobsItTelecomComputersOther,

    /// <summary>Недвижимость</summary>
    [PostSourceCategoryRoute("/rabota/nedvizhimost/")]
    JobsRealEstate,

    /// <summary>Маркетинг / реклама / дизайн</summary>
    [PostSourceCategoryRoute("/rabota/marketing-reklama-dizayn/")]
    JobsMarketingAdvertisingDesign,

    /// <summary>SMM / контент-менеджер / таргетолог</summary>
    [PostSourceCategoryRoute("/rabota/marketing-reklama-dizayn/smm-targetolog-kontent/")]
    JobsMarketingAdvertisingDesignSmmContentManagerTargeting,

    /// <summary>Дизайнер / видеомонтажер</summary>
    [PostSourceCategoryRoute("/rabota/marketing-reklama-dizayn/dizayner-videomontazher/")]
    JobsMarketingAdvertisingDesignDesignerVideoEditor,

    /// <summary>Мобилограф</summary>
    [PostSourceCategoryRoute("/rabota/marketing-reklama-dizayn/mobilograf/")]
    JobsMarketingAdvertisingDesignMobileVideographer,

    /// <summary>Маркетолог</summary>
    [PostSourceCategoryRoute("/rabota/marketing-reklama-dizayn/marketolog/")]
    JobsMarketingAdvertisingDesignMarketer,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/marketing-reklama-dizayn/drugoe/")]
    JobsMarketingAdvertisingDesignOther,

    /// <summary>Производство / энергетика</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/")]
    JobsManufacturingEnergy,

    /// <summary>Энергетик</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/energetik/")]
    JobsManufacturingEnergyPowerEngineer,

    /// <summary>Токарь</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/tokar/")]
    JobsManufacturingEnergyTurner,

    /// <summary>Мастер по мебели / дереву</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/master-mebeli/")]
    JobsManufacturingEnergyFurnitureWoodworkMaster,

    /// <summary>Швея / портной / закройщик</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/shveya-portnoy/")]
    JobsManufacturingEnergySeamstressTailorCutter,

    /// <summary>Разнорабочий</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/raznorabochiy/")]
    JobsManufacturingEnergyLaborer,

    /// <summary>Конструктор / технолог</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/konstruktor-tekhnolog/")]
    JobsManufacturingEnergyDesignerTechnologist,

    /// <summary>Маляр</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/malyar/")]
    JobsManufacturingEnergyPainter,

    /// <summary>Слесарь</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/slesar/")]
    JobsManufacturingEnergyLocksmith,

    /// <summary>Сборщик</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/sborshchik/")]
    JobsManufacturingEnergyAssembler,

    /// <summary>Механик</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/mekhanik/")]
    JobsManufacturingEnergyMechanic,

    /// <summary>Сварщик</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/svarshchik/")]
    JobsManufacturingEnergyWelder,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/rabota/proizvodstvo-energetika/drugoe/")]
    JobsManufacturingEnergyOther,

    /// <summary>Менеджмент / Управление персоналом / HR / офис</summary>
    [PostSourceCategoryRoute("/rabota/cekretariat-aho/")]
    JobsManagementHrOffice,

    /// <summary>Автосервис</summary>
    [PostSourceCategoryRoute("/rabota/avtoservis/")]
    JobsCarService,

    /// <summary>Сервис / быт / клининг</summary>
    [PostSourceCategoryRoute("/rabota/servis-i-byt/")]
    JobsServiceHouseholdCleaning,

    /// <summary>Другие сферы занятий</summary>
    [PostSourceCategoryRoute("/rabota/drugie-sfery-zanyatiy/")]
    JobsOtherFields,

    /// <summary>Частичная занятость</summary>
    [PostSourceCategoryRoute("/rabota/chastichnaya-zanyatost/")]
    JobsPartTimeWork,

    /// <summary>Мода и стиль</summary>
    [PostSourceCategoryRoute("/moda-i-stil/")]
    FashionAndStyle,

    /// <summary>Одежда/обувь</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/")]
    FashionAndStyleClothingFootwear,

    /// <summary>Женская одежда</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/")]
    FashionAndStyleClothingFootwearWomensClothing,

    /// <summary>Платья</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_dresses/")]
    FashionAndStyleClothingFootwearWomensClothingDresses,

    /// <summary>Боди</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_bodysuits/")]
    FashionAndStyleClothingFootwearWomensClothingBodysuits,

    /// <summary>Майки и футболки</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_tops_and_tshirts/")]
    FashionAndStyleClothingFootwearWomensClothingTankTopsTShirts,

    /// <summary>Блузы и рубашки</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_blouses_and_shirts/")]
    FashionAndStyleClothingFootwearWomensClothingBlousesAndShirts,

    /// <summary>Свитеры, кардиганы, худи</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_sweaters_cardigans_and_hoodies/")]
    FashionAndStyleClothingFootwearWomensClothingSweatersCardigansHoodies,

    /// <summary>Юбки</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_skirts/")]
    FashionAndStyleClothingFootwearWomensClothingSkirts,

    /// <summary>Верхняя одежда</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_outerwear/")]
    FashionAndStyleClothingFootwearWomensClothingOuterwear,

    /// <summary>Шорты</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_shorts/")]
    FashionAndStyleClothingFootwearWomensClothingShorts,

    /// <summary>Джинсы</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_jeans/")]
    FashionAndStyleClothingFootwearWomensClothingJeans,

    /// <summary>Брюки</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_pants/")]
    FashionAndStyleClothingFootwearWomensClothingTrousers,

    /// <summary>Комбинезоны</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_jumpsuits/")]
    FashionAndStyleClothingFootwearWomensClothingJumpsuits,

    /// <summary>Костюмы</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_suits/")]
    FashionAndStyleClothingFootwearWomensClothingSuits,

    /// <summary>Пиджаки и жакеты</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_blazers_and_jackets/")]
    FashionAndStyleClothingFootwearWomensClothingBlazersJackets,

    /// <summary>Одежда для дома</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_loungewear/")]
    FashionAndStyleClothingFootwearWomensClothingHomeClothing,

    /// <summary>Спортивная одежда</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_sportswear/")]
    FashionAndStyleClothingFootwearWomensClothingSportswear,

    /// <summary>Женская национальная одежда</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_traditional_clothing/")]
    FashionAndStyleClothingFootwearWomensClothingWomensNationalClothing,

    /// <summary>Мусульманская одежда для женщин</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_muslim_clothing/")]
    FashionAndStyleClothingFootwearWomensClothingWomensMuslimClothing,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_other/")]
    FashionAndStyleClothingFootwearWomensClothingOther,

    /// <summary>Женское белье, купальники</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwear,

    /// <summary>Пляжные платья и туники</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_beach_dresses_and_tunics/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBeachDressesTunics,

    /// <summary>Пляжные парео и накидки</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_pareos_and_cover_ups/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBeachSarongsCoverups,

    /// <summary>Купальники</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_swimwear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearSwimsuits,

    /// <summary>Трусы</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_panties/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearUnderpants,

    /// <summary>Бюстгальтеры</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_bras/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBras,

    /// <summary>Комплекты нижнего белья</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_lingerie_sets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearLingerieSets,

    /// <summary>Корректирующее белье</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_shapewear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearShapewear,

    /// <summary>Корректирующие корсеты</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_shaping_corsets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearCorrectiveCorsets,

    /// <summary>Корсеты</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_corsets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearCorsets,

    /// <summary>Носки / колготки / чулки</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_socks_tights_and_stockings/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearSocksTightsStockings,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_other_underwear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearOther,

    /// <summary>Женская обувь</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/zhenskaya-obuv/")]
    FashionAndStyleClothingFootwearWomensShoes,

    /// <summary>Одежда для беременных</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/odezhda-dlya-beremennyh/")]
    FashionAndStyleClothingFootwearMaternityClothing,

    /// <summary>Мужская одежда</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/muzhskaya-odezhda/")]
    FashionAndStyleClothingFootwearMensClothing,

    /// <summary>Мужское белье</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/muzhskoe-bele/")]
    FashionAndStyleClothingFootwearMensUnderwear,

    /// <summary>Мужская обувь</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/muzhskaya-obuv/")]
    FashionAndStyleClothingFootwearMensShoes,

    /// <summary>Головные уборы</summary>
    [PostSourceCategoryRoute("/moda-i-stil/odezhda/golovnye-ubory/")]
    FashionAndStyleClothingFootwearHeadwear,

    /// <summary>Для свадьбы</summary>
    [PostSourceCategoryRoute("/moda-i-stil/dlya-svadby/")]
    FashionAndStyleForWeddings,

    /// <summary>Свадебные аксессуары</summary>
    [PostSourceCategoryRoute("/moda-i-stil/dlya-svadby/svadebnye-aksessuary/")]
    FashionAndStyleForWeddingsWeddingAccessories,

    /// <summary>Свадебные платья</summary>
    [PostSourceCategoryRoute("/moda-i-stil/dlya-svadby/svadebnye-platya/")]
    FashionAndStyleForWeddingsWeddingDresses,

    /// <summary>Мода разное</summary>
    [PostSourceCategoryRoute("/moda-i-stil/moda-raznoe/")]
    FashionAndStyleFashionMisc,

    /// <summary>Наручные часы</summary>
    [PostSourceCategoryRoute("/moda-i-stil/naruchnye-chasy/")]
    FashionAndStyleWristwatches,

    /// <summary>Аксессуары</summary>
    [PostSourceCategoryRoute("/moda-i-stil/aksessuary/")]
    FashionAndStyleAccessories,

    /// <summary>Ювелирные изделия</summary>
    [PostSourceCategoryRoute("/moda-i-stil/aksessuary/yuvelirnye-izdeliya/")]
    FashionAndStyleAccessoriesJewelry,

    /// <summary>Сумки</summary>
    [PostSourceCategoryRoute("/moda-i-stil/aksessuary/sumki/")]
    FashionAndStyleAccessoriesBags,

    /// <summary>Бижутерия</summary>
    [PostSourceCategoryRoute("/moda-i-stil/aksessuary/bizhuteriya/")]
    FashionAndStyleAccessoriesCostumeJewelry,

    /// <summary>Другие аксессуары</summary>
    [PostSourceCategoryRoute("/moda-i-stil/aksessuary/drugie-aksessuary/")]
    FashionAndStyleAccessoriesOtherAccessories,

    /// <summary>Подарки</summary>
    [PostSourceCategoryRoute("/moda-i-stil/podarki/")]
    FashionAndStyleGifts,

    /// <summary>Красота / здоровье</summary>
    [PostSourceCategoryRoute("/moda-i-stil/krasota-zdorove/")]
    FashionAndStyleBeautyHealth,

    /// <summary>Косметика</summary>
    [PostSourceCategoryRoute("/moda-i-stil/krasota-zdorove/kosmetika/")]
    FashionAndStyleBeautyHealthCosmetics,

    /// <summary>Парфюмерия</summary>
    [PostSourceCategoryRoute("/moda-i-stil/krasota-zdorove/parfyumeriya/")]
    FashionAndStyleBeautyHealthPerfume,

    /// <summary>БАДы</summary>
    [PostSourceCategoryRoute("/moda-i-stil/krasota-zdorove/dietary_supplements/")]
    FashionAndStyleBeautyHealthDietarySupplements,

    /// <summary>Средства по уходу</summary>
    [PostSourceCategoryRoute("/moda-i-stil/krasota-zdorove/sredstva-po-uhodu/")]
    FashionAndStyleBeautyHealthCareProducts,

    /// <summary>Товары для инвалидов</summary>
    [PostSourceCategoryRoute("/moda-i-stil/krasota-zdorove/tovary-dlya-invalidov/")]
    FashionAndStyleBeautyHealthDisabilityAids,

    /// <summary>Прочие товары для красоты и здоровья</summary>
    [PostSourceCategoryRoute("/moda-i-stil/krasota-zdorove/prochie-tovary-dlya-krasoty-i-zdorovya/")]
    FashionAndStyleBeautyHealthOtherBeautyHealthGoods,

    /// <summary>Хобби, отдых и спорт</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/")]
    HobbiesLeisureSport,

    /// <summary>Антиквариат / коллекции</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/")]
    HobbiesLeisureSportAntiquesCollections,

    /// <summary>Антикварная мебель</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/antikvarnaya-mebel/")]
    HobbiesLeisureSportAntiquesCollectionsAntiqueFurniture,

    /// <summary>Букинистика</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/bukinistika/")]
    HobbiesLeisureSportAntiquesCollectionsSecondHandBooks,

    /// <summary>Живопись</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/zhivopis/")]
    HobbiesLeisureSportAntiquesCollectionsPaintings,

    /// <summary>Предметы искусства</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/predmety-iskusstva/")]
    HobbiesLeisureSportAntiquesCollectionsArtObjects,

    /// <summary>Коллекционирование</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/kollektsionirovanie/")]
    HobbiesLeisureSportAntiquesCollectionsCollecting,

    /// <summary>Поделки / рукоделие</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/podelki-rukodelie/")]
    HobbiesLeisureSportAntiquesCollectionsCraftsHandiwork,

    /// <summary>Музыкальные инструменты</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/")]
    HobbiesLeisureSportMusicalInstruments,

    /// <summary>Прочее</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/prochee/")]
    HobbiesLeisureSportMusicalInstrumentsMisc,

    /// <summary>Гитары</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/gitary/")]
    HobbiesLeisureSportMusicalInstrumentsGuitars,

    /// <summary>Пианино / фортепиано / рояли</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/pianino-fortepiano-royali/")]
    HobbiesLeisureSportMusicalInstrumentsPianos,

    /// <summary>Скрипки</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/skripki/")]
    HobbiesLeisureSportMusicalInstrumentsViolins,

    /// <summary>Духовые инструменты</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/duhovye-instrumenty/")]
    HobbiesLeisureSportMusicalInstrumentsWindInstruments,

    /// <summary>Комбоусилители</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/kombousiliteli/")]
    HobbiesLeisureSportMusicalInstrumentsComboAmplifiers,

    /// <summary>Синтезаторы</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/sintezatory/")]
    HobbiesLeisureSportMusicalInstrumentsSynthesizers,

    /// <summary>Ударные инструменты</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/udarnye-instrumenty/")]
    HobbiesLeisureSportMusicalInstrumentsPercussionInstruments,

    /// <summary>Студийное оборудование</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/studiynoe-oborudovanie/")]
    HobbiesLeisureSportMusicalInstrumentsStudioEquipment,

    /// <summary>Аксессуары для музыкальных инструментов</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/aksessuary-dlya-muzykalnyh-instrumentov/")]
    HobbiesLeisureSportMusicalInstrumentsMusicalInstrumentAccessories,

    /// <summary>Спорт / отдых</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/")]
    HobbiesLeisureSportSportLeisure,

    /// <summary>Вело</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/velo/")]
    HobbiesLeisureSportSportLeisureBicycles,

    /// <summary>Лыжи / сноуборды</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/lyzhi-snoubordy/")]
    HobbiesLeisureSportSportLeisureSkisSnowboards,

    /// <summary>Коньки</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/konki/")]
    HobbiesLeisureSportSportLeisureIceSkates,

    /// <summary>Роликовые коньки</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/rolikovye-konki/")]
    HobbiesLeisureSportSportLeisureRollerSkates,

    /// <summary>Атлетика / фитнес</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/atletika-fitnes/")]
    HobbiesLeisureSportSportLeisureAthleticsFitness,

    /// <summary>Радиоуправляемые модели</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/radioupravlyaemye-modeli/")]
    HobbiesLeisureSportSportLeisureRcModels,

    /// <summary>Спортивное питание</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/sportivnoe-pitanie/")]
    HobbiesLeisureSportSportLeisureSportsNutrition,

    /// <summary>Товары для туризма</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/tovari-dlya-turizma/")]
    HobbiesLeisureSportSportLeisureCampingGear,

    /// <summary>Охота / рыбалка</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/ohota-rybalka/")]
    HobbiesLeisureSportSportLeisureHuntingFishing,

    /// <summary>Игры с ракеткой</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/igry-s-raketkoy/")]
    HobbiesLeisureSportSportLeisureRacketSports,

    /// <summary>Водные виды спорта</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/vodnye-vidy-sporta/")]
    HobbiesLeisureSportSportLeisureWaterSports,

    /// <summary>Футбол</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/futbol/")]
    HobbiesLeisureSportSportLeisureFootball,

    /// <summary>Единоборства / бокс</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/edinoborstva-boks/")]
    HobbiesLeisureSportSportLeisureMartialArtsBoxing,

    /// <summary>Настольные игры</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/nastolnye-igry/")]
    HobbiesLeisureSportSportLeisureBoardGames,

    /// <summary>Прочие виды спорта</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/sport-otdyh/prochie-vidy-sporta/")]
    HobbiesLeisureSportSportLeisureOtherSports,

    /// <summary>Книги / журналы</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/knigi-zhurnaly/")]
    HobbiesLeisureSportBooksMagazines,

    /// <summary>CD / DVD / пластинки / кассеты</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/cd-dvd-plastinki/")]
    HobbiesLeisureSportCdDvdVinylCassettes,

    /// <summary>Билеты</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/bilety/")]
    HobbiesLeisureSportTickets,

    /// <summary>Другое</summary>
    [PostSourceCategoryRoute("/hobbi-otdyh-i-sport/drugoe/")]
    HobbiesLeisureSportOther,

    /// <summary>Отдам даром</summary>
    [PostSourceCategoryRoute("/otdam-darom/")]
    FreeGiveaway,

    /// <summary>Обмен</summary>
    [PostSourceCategoryRoute("/obmen-barter/")]
    Exchange,
}
