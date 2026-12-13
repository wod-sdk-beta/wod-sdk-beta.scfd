using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Refers to a category of OLX.uz's own tree; a member's summary holds OLX's Russian label.</summary>
[AppendOnly]
[EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
[JsonConverter(typeof(JsonStringEnumConverter<OlxExternalCategoryType>))]
public enum OlxExternalCategoryType
{
    /// <summary>Refers to OLX's «Электроника» category.</summary>
    [EnumDisplayName("Electronics")]
    [EnumRoute("/elektronika/")]
    Electronics,

    /// <summary>Refers to OLX's «Телефоны» category.</summary>
    [EnumDisplayName("Phones")]
    [EnumRoute("/elektronika/telefony/")]
    ElectronicsPhones,

    /// <summary>Refers to OLX's «Аксессуары» category.</summary>
    [EnumDisplayName("Accessories")]
    [EnumRoute("/elektronika/telefony/aksessuary/")]
    ElectronicsPhonesAccessories,

    /// <summary>Refers to OLX's «Мобильные телефоны» category.</summary>
    [EnumDisplayName("Mobile phones")]
    [EnumRoute("/elektronika/telefony/mobilnye-telefony/")]
    ElectronicsPhonesMobilePhones,

    /// <summary>Refers to OLX's «Сим-карты / тарифы / номера» category.</summary>
    [EnumDisplayName("SIM cards, tariffs and numbers")]
    [EnumRoute("/elektronika/telefony/sim-karty-tarify-nomera/")]
    ElectronicsPhonesSimCardsTariffsNumbers,

    /// <summary>Refers to OLX's «Стационарные телефоны» category.</summary>
    [EnumDisplayName("Landline phones")]
    [EnumRoute("/elektronika/telefony/statsionarnye-telefony/")]
    ElectronicsPhonesLandlinePhones,

    /// <summary>Refers to OLX's «Рации» category.</summary>
    [EnumDisplayName("Walkie-talkies")]
    [EnumRoute("/elektronika/telefony/walkie_talkies/")]
    ElectronicsPhonesWalkieTalkies,

    /// <summary>Refers to OLX's «Прочие телефоны» category.</summary>
    [EnumDisplayName("Other phones")]
    [EnumRoute("/elektronika/telefony/prochie-telefony/")]
    ElectronicsPhonesOtherPhones,

    /// <summary>Refers to OLX's «Компьютеры» category.</summary>
    [EnumDisplayName("Computers")]
    [EnumRoute("/elektronika/kompyutery/")]
    ElectronicsComputers,

    /// <summary>Refers to OLX's «Настольные» category.</summary>
    [EnumDisplayName("Desktops")]
    [EnumRoute("/elektronika/kompyutery/nastolnye/")]
    ElectronicsComputersDesktops,

    /// <summary>Refers to OLX's «Системный блок» category.</summary>
    [EnumDisplayName("PC towers")]
    [EnumRoute("/elektronika/kompyutery/nastolnye/desktop_pc/")]
    ElectronicsComputersDesktopsPcTowers,

    /// <summary>Refers to OLX's «Моноблок» category.</summary>
    [EnumDisplayName("All-in-one PC")]
    [EnumRoute("/elektronika/kompyutery/nastolnye/all_in_one_pc/")]
    ElectronicsComputersDesktopsAllInOnePc,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/elektronika/kompyutery/nastolnye/others_pc/")]
    ElectronicsComputersDesktopsOther,

    /// <summary>Refers to OLX's «Ноутбуки» category.</summary>
    [EnumDisplayName("Laptops")]
    [EnumRoute("/elektronika/kompyutery/noutbuki/")]
    ElectronicsComputersLaptops,

    /// <summary>Refers to OLX's «Планшетные компьютеры» category.</summary>
    [EnumDisplayName("Tablet computers")]
    [EnumRoute("/elektronika/kompyutery/planshetnye-kompyutery/")]
    ElectronicsComputersTablets,

    /// <summary>Refers to OLX's «Серверы» category.</summary>
    [EnumDisplayName("Servers")]
    [EnumRoute("/elektronika/kompyutery/servery/")]
    ElectronicsComputersServers,

    /// <summary>Refers to OLX's «Аксессуары» category.</summary>
    [EnumDisplayName("Accessories")]
    [EnumRoute("/elektronika/kompyutery/aksessuary/")]
    ElectronicsComputersAccessories,

    /// <summary>Refers to OLX's «Комплектующие» category.</summary>
    [EnumDisplayName("Components")]
    [EnumRoute("/elektronika/kompyutery/komplektuyuschie/")]
    ElectronicsComputersComponents,

    /// <summary>Refers to OLX's «Периферийные устройства» category.</summary>
    [EnumDisplayName("Peripherals")]
    [EnumRoute("/elektronika/kompyutery/periferiynye-ustroystva/")]
    ElectronicsComputersPeripherals,

    /// <summary>Refers to OLX's «Мониторы» category.</summary>
    [EnumDisplayName("Monitors")]
    [EnumRoute("/elektronika/kompyutery/monitory/")]
    ElectronicsComputersMonitors,

    /// <summary>Refers to OLX's «Внешние накопители» category.</summary>
    [EnumDisplayName("External storage")]
    [EnumRoute("/elektronika/kompyutery/vneshnie-nakopiteli/")]
    ElectronicsComputersExternalStorage,

    /// <summary>Refers to OLX's «Расходные материалы» category.</summary>
    [EnumDisplayName("Consumables")]
    [EnumRoute("/elektronika/kompyutery/rashodnye-materialy/")]
    ElectronicsComputersConsumables,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/elektronika/kompyutery/drugoe/")]
    ElectronicsComputersOther,

    /// <summary>Refers to OLX's «Фото / видео» category.</summary>
    [EnumDisplayName("Photo and video")]
    [EnumRoute("/elektronika/foto-video/")]
    ElectronicsPhotoVideo,

    /// <summary>Refers to OLX's «Пленочные фотоаппараты» category.</summary>
    [EnumDisplayName("Film cameras")]
    [EnumRoute("/elektronika/foto-video/plenochnye-fotoapparaty/")]
    ElectronicsPhotoVideoFilmCameras,

    /// <summary>Refers to OLX's «Цифровые фотоаппараты» category.</summary>
    [EnumDisplayName("Digital cameras")]
    [EnumRoute("/elektronika/foto-video/tsifrovye-fotoapparaty/")]
    ElectronicsPhotoVideoDigitalCameras,

    /// <summary>Refers to OLX's «Видеокамеры» category.</summary>
    [EnumDisplayName("Video cameras")]
    [EnumRoute("/elektronika/foto-video/videokamery/")]
    ElectronicsPhotoVideoCamcorders,

    /// <summary>Refers to OLX's «Объективы» category.</summary>
    [EnumDisplayName("Lenses")]
    [EnumRoute("/elektronika/foto-video/obektivy/")]
    ElectronicsPhotoVideoLenses,

    /// <summary>Refers to OLX's «Штативы / моноподы» category.</summary>
    [EnumDisplayName("Tripods and monopods")]
    [EnumRoute("/elektronika/foto-video/shtativy-monopody/")]
    ElectronicsPhotoVideoTripodsMonopods,

    /// <summary>Refers to OLX's «Фотовспышки» category.</summary>
    [EnumDisplayName("Camera flashes")]
    [EnumRoute("/elektronika/foto-video/fotovspyshki/")]
    ElectronicsPhotoVideoCameraFlashes,

    /// <summary>Refers to OLX's «Аксессуары для фото / видеокамер» category.</summary>
    [EnumDisplayName("Photo and video camera accessories")]
    [EnumRoute("/elektronika/foto-video/aksessuary-dlya-foto-videokamer/")]
    ElectronicsPhotoVideoPhotoVideoCameraAccessories,

    /// <summary>Refers to OLX's «Телескопы / бинокли» category.</summary>
    [EnumDisplayName("Telescopes and binoculars")]
    [EnumRoute("/elektronika/foto-video/teleskopy-binokli/")]
    ElectronicsPhotoVideoTelescopesBinoculars,

    /// <summary>Refers to OLX's «Тв / видеотехника» category.</summary>
    [EnumDisplayName("TV and video equipment")]
    [EnumRoute("/elektronika/tv-videotehnika/")]
    ElectronicsTvVideo,

    /// <summary>Refers to OLX's «Медиа проигрыватели» category.</summary>
    [EnumDisplayName("Media players")]
    [EnumRoute("/elektronika/tv-videotehnika/dvd-pleery/")]
    ElectronicsTvVideoMediaPlayers,

    /// <summary>Refers to OLX's «Телевизоры» category.</summary>
    [EnumDisplayName("Televisions")]
    [EnumRoute("/elektronika/tv-videotehnika/televizory/")]
    ElectronicsTvVideoTvs,

    /// <summary>Refers to OLX's «Аксессуары для ТВ/Видеотехники» category.</summary>
    [EnumDisplayName("TV and video equipment accessories")]
    [EnumRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/")]
    ElectronicsTvVideoTvVideoAccessories,

    /// <summary>Refers to OLX's «Кронштейны» category.</summary>
    [EnumDisplayName("Brackets")]
    [EnumRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/mounts/")]
    ElectronicsTvVideoTvVideoAccessoriesBrackets,

    /// <summary>Refers to OLX's «Кабели» category.</summary>
    [EnumDisplayName("Cables")]
    [EnumRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/cables/")]
    ElectronicsTvVideoTvVideoAccessoriesCables,

    /// <summary>Refers to OLX's «Smart TV боксы» category.</summary>
    [EnumDisplayName("Smart TV boxes")]
    [EnumRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/smart_tv_boxes/")]
    ElectronicsTvVideoTvVideoAccessoriesSmartTvBoxes,

    /// <summary>Refers to OLX's «Пульты» category.</summary>
    [EnumDisplayName("Remote controls")]
    [EnumRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/remote_controls/")]
    ElectronicsTvVideoTvVideoAccessoriesRemoteControls,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/others_tv_accessories/")]
    ElectronicsTvVideoTvVideoAccessoriesOther,

    /// <summary>Refers to OLX's «Спутниковое тв» category.</summary>
    [EnumDisplayName("Satellite TV")]
    [EnumRoute("/elektronika/tv-videotehnika/sputnikovoe-tv/")]
    ElectronicsTvVideoSatelliteTv,

    /// <summary>Refers to OLX's «Проекторы» category.</summary>
    [EnumDisplayName("Projectors")]
    [EnumRoute("/elektronika/tv-videotehnika/projectors/")]
    ElectronicsTvVideoProjectors,

    /// <summary>Refers to OLX's «Прочая тв / видеотехника» category.</summary>
    [EnumDisplayName("Other TV and video equipment")]
    [EnumRoute("/elektronika/tv-videotehnika/prochaya-tv-videotehnika/")]
    ElectronicsTvVideoOtherTvVideo,

    /// <summary>Refers to OLX's «Аудиотехника» category.</summary>
    [EnumDisplayName("Audio equipment")]
    [EnumRoute("/elektronika/audiotehnika/")]
    ElectronicsAudio,

    /// <summary>Refers to OLX's «Mp3 плееры» category.</summary>
    [EnumDisplayName("MP3 players")]
    [EnumRoute("/elektronika/audiotehnika/mp3-pleery/")]
    ElectronicsAudioMp3Players,

    /// <summary>Refers to OLX's «Магнитолы» category.</summary>
    [EnumDisplayName("Car stereos")]
    [EnumRoute("/elektronika/audiotehnika/magnitoly/")]
    ElectronicsAudioCarStereos,

    /// <summary>Refers to OLX's «Музыкальные центры» category.</summary>
    [EnumDisplayName("Music centers")]
    [EnumRoute("/elektronika/audiotehnika/muzykalnye-tsentry/")]
    ElectronicsAudioMusicCenters,

    /// <summary>Refers to OLX's «Акустические системы» category.</summary>
    [EnumDisplayName("Speaker systems")]
    [EnumRoute("/elektronika/audiotehnika/akusticheskie-sistemy/")]
    ElectronicsAudioSpeakerSystems,

    /// <summary>Refers to OLX's «Наушники» category.</summary>
    [EnumDisplayName("Headphones")]
    [EnumRoute("/elektronika/audiotehnika/naushniki/")]
    ElectronicsAudioHeadphones,

    /// <summary>Refers to OLX's «Радиоприемники» category.</summary>
    [EnumDisplayName("Radios")]
    [EnumRoute("/elektronika/audiotehnika/radiopriemniki/")]
    ElectronicsAudioRadios,

    /// <summary>Refers to OLX's «Портативная акустика» category.</summary>
    [EnumDisplayName("Portable speakers")]
    [EnumRoute("/elektronika/audiotehnika/portativnaya-akustika/")]
    ElectronicsAudioPortableSpeakers,

    /// <summary>Refers to OLX's «Усилители / ресиверы» category.</summary>
    [EnumDisplayName("Amplifiers and receivers")]
    [EnumRoute("/elektronika/audiotehnika/usiliteli-resivery/")]
    ElectronicsAudioAmplifiersReceivers,

    /// <summary>Refers to OLX's «Cd / md / виниловые проигрыватели» category.</summary>
    [EnumDisplayName("CD, MD and vinyl players")]
    [EnumRoute("/elektronika/audiotehnika/cd-md-vinilovye-proigryvateli/")]
    ElectronicsAudioCdMdVinylPlayers,

    /// <summary>Refers to OLX's «Прочая аудиотехника» category.</summary>
    [EnumDisplayName("Other audio equipment")]
    [EnumRoute("/elektronika/audiotehnika/prochaya-audiotehnika/")]
    ElectronicsAudioOtherAudio,

    /// <summary>Refers to OLX's «Умные устройства» category.</summary>
    [EnumDisplayName("Smart devices")]
    [EnumRoute("/elektronika/smart_devices/")]
    ElectronicsSmartDevices,

    /// <summary>Refers to OLX's «Смарт часы» category.</summary>
    [EnumDisplayName("Smartwatches")]
    [EnumRoute("/elektronika/smart_devices/smart_watches/")]
    ElectronicsSmartDevicesSmartwatches,

    /// <summary>Refers to OLX's «Фитнес-браслеты» category.</summary>
    [EnumDisplayName("Fitness bands")]
    [EnumRoute("/elektronika/smart_devices/fitness_trackers/")]
    ElectronicsSmartDevicesFitnessBands,

    /// <summary>Refers to OLX's «Умный дом» category.</summary>
    [EnumDisplayName("Smart home")]
    [EnumRoute("/elektronika/smart_devices/smart_home/")]
    ElectronicsSmartDevicesSmartHome,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/elektronika/smart_devices/other_smartcategory/")]
    ElectronicsSmartDevicesOther,

    /// <summary>Refers to OLX's «Игры и игровые приставки» category.</summary>
    [EnumDisplayName("Games and game consoles")]
    [EnumRoute("/elektronika/igry-i-igrovye-pristavki/")]
    ElectronicsGamesAndConsoles,

    /// <summary>Refers to OLX's «Игры для приставок» category.</summary>
    [EnumDisplayName("Console games")]
    [EnumRoute("/elektronika/igry-i-igrovye-pristavki/igry-dlya-pristavok/")]
    ElectronicsGamesAndConsolesConsoleGames,

    /// <summary>Refers to OLX's «Приставки» category.</summary>
    [EnumDisplayName("Consoles")]
    [EnumRoute("/elektronika/igry-i-igrovye-pristavki/pristavki/")]
    ElectronicsGamesAndConsolesConsoles,

    /// <summary>Refers to OLX's «Игры для PC» category.</summary>
    [EnumDisplayName("PC games")]
    [EnumRoute("/elektronika/igry-i-igrovye-pristavki/igry-dlya-pc/")]
    ElectronicsGamesAndConsolesPcGames,

    /// <summary>Refers to OLX's «Аксессуары» category.</summary>
    [EnumDisplayName("Accessories")]
    [EnumRoute("/elektronika/igry-i-igrovye-pristavki/aksessuary/")]
    ElectronicsGamesAndConsolesAccessories,

    /// <summary>Refers to OLX's «Техника для дома» category.</summary>
    [EnumDisplayName("Home appliances")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/")]
    ElectronicsHomeAppliancesSmall,

    /// <summary>Refers to OLX's «Пылесосы» category.</summary>
    [EnumDisplayName("Vacuum cleaners")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/pylesosy/")]
    ElectronicsHomeAppliancesSmallVacuumCleaners,

    /// <summary>Refers to OLX's «Утюги» category.</summary>
    [EnumDisplayName("Irons")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/utyugi/")]
    ElectronicsHomeAppliancesSmallIrons,

    /// <summary>Refers to OLX's «Стиральные машины» category.</summary>
    [EnumDisplayName("Washing machines")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/stiralnye-mashiny/")]
    ElectronicsHomeAppliancesSmallWashingMachines,

    /// <summary>Refers to OLX's «Швейные машины и оверлоки» category.</summary>
    [EnumDisplayName("Sewing machines and overlockers")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/shveynye-mashiny-i-overloki/")]
    ElectronicsHomeAppliancesSmallSewingMachinesOverlockers,

    /// <summary>Refers to OLX's «Вязальные машины» category.</summary>
    [EnumDisplayName("Knitting machines")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/vyazalnye-mashiny/")]
    ElectronicsHomeAppliancesSmallKnittingMachines,

    /// <summary>Refers to OLX's «Фильтры для воды» category.</summary>
    [EnumDisplayName("Water filters")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/")]
    ElectronicsHomeAppliancesSmallWaterFilters,

    /// <summary>Refers to OLX's «Кулеры для воды» category.</summary>
    [EnumDisplayName("Water coolers")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/water_coolers/")]
    ElectronicsHomeAppliancesSmallWaterFiltersWaterCoolers,

    /// <summary>Refers to OLX's «Фильтры для воды» category.</summary>
    [EnumDisplayName("Water filters")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/water_filters_filters/")]
    ElectronicsHomeAppliancesSmallWaterFiltersWaterFilters,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/filtry-dlya-vody/others_water_filters/")]
    ElectronicsHomeAppliancesSmallWaterFiltersOther,

    /// <summary>Refers to OLX's «Стабилизаторы напряжения» category.</summary>
    [EnumDisplayName("Voltage stabilizers")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/voltage_stabilizers/")]
    ElectronicsHomeAppliancesSmallVoltageStabilizers,

    /// <summary>Refers to OLX's «Прочая техника для дома» category.</summary>
    [EnumDisplayName("Other home appliances")]
    [EnumRoute("/elektronika/tehnika-dlya-doma/prochaya-tehnika-dlya-doma/")]
    ElectronicsHomeAppliancesSmallOtherHomeAppliances,

    /// <summary>Refers to OLX's «Техника для кухни» category.</summary>
    [EnumDisplayName("Kitchen appliances")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/")]
    ElectronicsKitchenAppliances,

    /// <summary>Refers to OLX's «Микроволновые печи» category.</summary>
    [EnumDisplayName("Microwave ovens")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/mikrovolnovye-pechi/")]
    ElectronicsKitchenAppliancesMicrowaves,

    /// <summary>Refers to OLX's «Холодильники» category.</summary>
    [EnumDisplayName("Refrigerators")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/holodilniki/")]
    ElectronicsKitchenAppliancesFridges,

    /// <summary>Refers to OLX's «Плиты / печи» category.</summary>
    [EnumDisplayName("Stoves and ovens")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/plity-pechi/")]
    ElectronicsKitchenAppliancesCookersOvens,

    /// <summary>Refers to OLX's «Электрочайники» category.</summary>
    [EnumDisplayName("Electric kettles")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/elektrochayniki/")]
    ElectronicsKitchenAppliancesElectricKettles,

    /// <summary>Refers to OLX's «Кофеварки / кофемолки» category.</summary>
    [EnumDisplayName("Coffee makers and grinders")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/kofevarki-kofemolki/")]
    ElectronicsKitchenAppliancesCoffeeMakersGrinders,

    /// <summary>Refers to OLX's «Кухонные комбайны и измельчители» category.</summary>
    [EnumDisplayName("Food processors and choppers")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/kuhonnye-kombayny-i-izmelchiteli/")]
    ElectronicsKitchenAppliancesFoodProcessorsChoppers,

    /// <summary>Refers to OLX's «Пароварки, мультиварки» category.</summary>
    [EnumDisplayName("Steamers and multicookers")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/parovarki/")]
    ElectronicsKitchenAppliancesSteamersMulticookers,

    /// <summary>Refers to OLX's «Хлебопечки» category.</summary>
    [EnumDisplayName("Bread makers")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/hlebopechki/")]
    ElectronicsKitchenAppliancesBreadMakers,

    /// <summary>Refers to OLX's «Посудомоечные машины» category.</summary>
    [EnumDisplayName("Dishwashers")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/posudomoechnye-mashiny/")]
    ElectronicsKitchenAppliancesDishwashers,

    /// <summary>Refers to OLX's «Вытяжки» category.</summary>
    [EnumDisplayName("Range hoods")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/vytyazhki/")]
    ElectronicsKitchenAppliancesRangeHoods,

    /// <summary>Refers to OLX's «Тостеры, вафельницы, бутербродницы» category.</summary>
    [EnumDisplayName("Toasters, waffle makers and sandwich makers")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/toasters_waffle_makers_sandwich_makers/")]
    ElectronicsKitchenAppliancesToastersWaffleSandwichMakers,

    /// <summary>Refers to OLX's «Аэрогрили, электрогрили» category.</summary>
    [EnumDisplayName("Air fryers and electric grills")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/air_fryers_electric_grills/")]
    ElectronicsKitchenAppliancesAirFryersElectricGrills,

    /// <summary>Refers to OLX's «Фритюрницы» category.</summary>
    [EnumDisplayName("Deep fryers")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/deep_fryers/")]
    ElectronicsKitchenAppliancesDeepFryers,

    /// <summary>Refers to OLX's «Прочая техника для кухни» category.</summary>
    [EnumDisplayName("Other kitchen appliances")]
    [EnumRoute("/elektronika/tehnika-dlya-kuhni/prochaya-tehnika-dlya-kuhni/")]
    ElectronicsKitchenAppliancesOtherKitchenAppliances,

    /// <summary>Refers to OLX's «Климатическое оборудование» category.</summary>
    [EnumDisplayName("Climate control equipment")]
    [EnumRoute("/elektronika/klimaticheskoe-oborudovanie/")]
    ElectronicsClimateAppliances,

    /// <summary>Refers to OLX's «Вентиляторы» category.</summary>
    [EnumDisplayName("Fans")]
    [EnumRoute("/elektronika/klimaticheskoe-oborudovanie/fans/")]
    ElectronicsClimateAppliancesFans,

    /// <summary>Refers to OLX's «Кондиционеры» category.</summary>
    [EnumDisplayName("Air conditioners")]
    [EnumRoute("/elektronika/klimaticheskoe-oborudovanie/air_conditioners/")]
    ElectronicsClimateAppliancesAirConditioners,

    /// <summary>Refers to OLX's «Обогреватели» category.</summary>
    [EnumDisplayName("Heaters")]
    [EnumRoute("/elektronika/klimaticheskoe-oborudovanie/heaters/")]
    ElectronicsClimateAppliancesHeaters,

    /// <summary>Refers to OLX's «Очистители воздуха и озонаторы» category.</summary>
    [EnumDisplayName("Air purifiers and ozonizers")]
    [EnumRoute("/elektronika/klimaticheskoe-oborudovanie/air_purifiers_and_ozonators/")]
    ElectronicsClimateAppliancesAirPurifiersOzonizers,

    /// <summary>Refers to OLX's «Увлажнители воздуха» category.</summary>
    [EnumDisplayName("Humidifiers")]
    [EnumRoute("/elektronika/klimaticheskoe-oborudovanie/air_humidifiers/")]
    ElectronicsClimateAppliancesHumidifiers,

    /// <summary>Refers to OLX's «Термометры и гигрометры» category.</summary>
    [EnumDisplayName("Thermometers and hygrometers")]
    [EnumRoute("/elektronika/klimaticheskoe-oborudovanie/thermometers_and_hygrometers/")]
    ElectronicsClimateAppliancesThermometersHygrometers,

    /// <summary>Refers to OLX's «Запчасти и аксессуары» category.</summary>
    [EnumDisplayName("Parts and accessories")]
    [EnumRoute("/elektronika/klimaticheskoe-oborudovanie/spare_parts_and_accessories/")]
    ElectronicsClimateAppliancesPartsAndAccessories,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/elektronika/klimaticheskoe-oborudovanie/others_climate_electronics/")]
    ElectronicsClimateAppliancesOther,

    /// <summary>Refers to OLX's «Индивидуальный уход» category.</summary>
    [EnumDisplayName("Personal care")]
    [EnumRoute("/elektronika/individualnyy-uhod/")]
    ElectronicsPersonalCare,

    /// <summary>Refers to OLX's «Бритвы, эпиляторы, машинки для стрижки» category.</summary>
    [EnumDisplayName("Shavers, epilators and hair clippers")]
    [EnumRoute("/elektronika/individualnyy-uhod/britvy-epilyatory-mashinki-dlya-strizhki/")]
    ElectronicsPersonalCareShaversEpilatorsClippers,

    /// <summary>Refers to OLX's «Фены, укладка волос» category.</summary>
    [EnumDisplayName("Hair dryers and hair styling")]
    [EnumRoute("/elektronika/individualnyy-uhod/feny-ukladka-volos/")]
    ElectronicsPersonalCareHairDryersStyling,

    /// <summary>Refers to OLX's «Весы» category.</summary>
    [EnumDisplayName("Scales")]
    [EnumRoute("/elektronika/individualnyy-uhod/vesy/")]
    ElectronicsPersonalCareScales,

    /// <summary>Refers to OLX's «Массажёры» category.</summary>
    [EnumDisplayName("Massagers")]
    [EnumRoute("/elektronika/individualnyy-uhod/massagers/")]
    ElectronicsPersonalCareMassagers,

    /// <summary>Refers to OLX's «Тонометры» category.</summary>
    [EnumDisplayName("Blood pressure monitors")]
    [EnumRoute("/elektronika/individualnyy-uhod/blood_pressure_monitors/")]
    ElectronicsPersonalCareBloodPressureMonitors,

    /// <summary>Refers to OLX's «Кислородные аппараты, концентраторы» category.</summary>
    [EnumDisplayName("Oxygen machines and concentrators")]
    [EnumRoute("/elektronika/individualnyy-uhod/oxygen_concentrators/")]
    ElectronicsPersonalCareOxygenConcentrators,

    /// <summary>Refers to OLX's «Ингаляторы» category.</summary>
    [EnumDisplayName("Inhalers")]
    [EnumRoute("/elektronika/individualnyy-uhod/nebulizers/")]
    ElectronicsPersonalCareInhalers,

    /// <summary>Refers to OLX's «Прочая техника для индивидуального ухода» category.</summary>
    [EnumDisplayName("Other personal care appliances")]
    [EnumRoute("/elektronika/individualnyy-uhod/prochaya-tehnika-dlya-individualnogo-uhoda/")]
    ElectronicsPersonalCareOtherPersonalCareAppliances,

    /// <summary>Refers to OLX's «Аксессуары и комплектующие» category.</summary>
    [EnumDisplayName("Accessories and components")]
    [EnumRoute("/elektronika/aksessuary-i-komplektuyuschie/")]
    ElectronicsAccessoriesAndComponents,

    /// <summary>Refers to OLX's «Прочая электроника» category.</summary>
    [EnumDisplayName("Other electronics")]
    [EnumRoute("/elektronika/prochaja-electronika/")]
    ElectronicsOtherElectronics,

    /// <summary>Refers to OLX's «Недвижимость» category.</summary>
    [EnumDisplayName("Real estate")]
    [EnumRoute("/nedvizhimost/")]
    RealEstate,

    /// <summary>Refers to OLX's «Посуточная аренда» category.</summary>
    [EnumDisplayName("Daily rent")]
    [EnumRoute("/nedvizhimost/posutochno_pochasovo/")]
    RealEstateDailyRent,

    /// <summary>Refers to OLX's «Хостелы» category.</summary>
    [EnumDisplayName("Hostels")]
    [EnumRoute("/nedvizhimost/posutochno_pochasovo/hostel/")]
    RealEstateDailyRentHostels,

    /// <summary>Refers to OLX's «Гостиницы / Отели» category.</summary>
    [EnumDisplayName("Hotels")]
    [EnumRoute("/nedvizhimost/posutochno_pochasovo/oteli/")]
    RealEstateDailyRentHotels,

    /// <summary>Refers to OLX's «Квартиры» category.</summary>
    [EnumDisplayName("Apartments")]
    [EnumRoute("/nedvizhimost/posutochno_pochasovo/kvartira/")]
    RealEstateDailyRentApartments,

    /// <summary>Refers to OLX's «Дома / Дачи» category.</summary>
    [EnumDisplayName("Houses and dachas")]
    [EnumRoute("/nedvizhimost/posutochno_pochasovo/dachi/")]
    RealEstateDailyRentHousesDachas,

    /// <summary>Refers to OLX's «Санатории / Дома отдыха» category.</summary>
    [EnumDisplayName("Sanatoriums and holiday resorts")]
    [EnumRoute("/nedvizhimost/posutochno_pochasovo/sanatorii/")]
    RealEstateDailyRentSanatoriumsResorts,

    /// <summary>Refers to OLX's «Квартиры» category.</summary>
    [EnumDisplayName("Apartments")]
    [EnumRoute("/nedvizhimost/kvartiry/")]
    RealEstateApartments,

    /// <summary>Refers to OLX's «Аренда долгосрочная» category.</summary>
    [EnumDisplayName("Long-term rent")]
    [EnumRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/")]
    RealEstateApartmentsLongTermRent,

    /// <summary>Refers to OLX's «Квартиры» category.</summary>
    [EnumDisplayName("Apartments")]
    [EnumRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/kvartiry_arenda/")]
    RealEstateApartmentsLongTermRentApartments,

    /// <summary>Refers to OLX's «Комнаты» category.</summary>
    [EnumDisplayName("Rooms")]
    [EnumRoute("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/")]
    RealEstateApartmentsLongTermRentRooms,

    /// <summary>Refers to OLX's «Продажа» category.</summary>
    [EnumDisplayName("Sale")]
    [EnumRoute("/nedvizhimost/kvartiry/prodazha/")]
    RealEstateApartmentsSale,

    /// <summary>Refers to OLX's «Обмен» category.</summary>
    [EnumDisplayName("Exchange")]
    [EnumRoute("/nedvizhimost/kvartiry/obmen/")]
    RealEstateApartmentsExchange,

    /// <summary>Refers to OLX's «Дома» category.</summary>
    [EnumDisplayName("Houses")]
    [EnumRoute("/nedvizhimost/doma/")]
    RealEstateHouses,

    /// <summary>Refers to OLX's «Аренда долгосрочная» category.</summary>
    [EnumDisplayName("Long-term rent")]
    [EnumRoute("/nedvizhimost/doma/arenda-dolgosrochnaya/")]
    RealEstateHousesLongTermRent,

    /// <summary>Refers to OLX's «Продажа» category.</summary>
    [EnumDisplayName("Sale")]
    [EnumRoute("/nedvizhimost/doma/prodazha/")]
    RealEstateHousesSale,

    /// <summary>Refers to OLX's «Обмен» category.</summary>
    [EnumDisplayName("Exchange")]
    [EnumRoute("/nedvizhimost/doma/obmen/")]
    RealEstateHousesExchange,

    /// <summary>Refers to OLX's «Земля» category.</summary>
    [EnumDisplayName("Land")]
    [EnumRoute("/nedvizhimost/zemlja/")]
    RealEstateLand,

    /// <summary>Refers to OLX's «Аренда» category.</summary>
    [EnumDisplayName("Rent")]
    [EnumRoute("/nedvizhimost/zemlja/arenda/")]
    RealEstateLandRent,

    /// <summary>Refers to OLX's «Продажа» category.</summary>
    [EnumDisplayName("Sale")]
    [EnumRoute("/nedvizhimost/zemlja/prodazha/")]
    RealEstateLandSale,

    /// <summary>Refers to OLX's «Гаражи / стоянки» category.</summary>
    [EnumDisplayName("Garages and parking")]
    [EnumRoute("/nedvizhimost/garazhi-stoyanki/")]
    RealEstateGaragesParking,

    /// <summary>Refers to OLX's «Аренда» category.</summary>
    [EnumDisplayName("Rent")]
    [EnumRoute("/nedvizhimost/garazhi-stoyanki/arenda/")]
    RealEstateGaragesParkingRent,

    /// <summary>Refers to OLX's «Продажа» category.</summary>
    [EnumDisplayName("Sale")]
    [EnumRoute("/nedvizhimost/garazhi-stoyanki/prodazha/")]
    RealEstateGaragesParkingSale,

    /// <summary>Refers to OLX's «Коммерческие помещения» category.</summary>
    [EnumDisplayName("Commercial premises")]
    [EnumRoute("/nedvizhimost/kommercheskie-pomeshcheniya/")]
    RealEstateCommercialPremises,

    /// <summary>Refers to OLX's «Аренда» category.</summary>
    [EnumDisplayName("Rent")]
    [EnumRoute("/nedvizhimost/kommercheskie-pomeshcheniya/arenda/")]
    RealEstateCommercialPremisesRent,

    /// <summary>Refers to OLX's «Продажа» category.</summary>
    [EnumDisplayName("Sale")]
    [EnumRoute("/nedvizhimost/kommercheskie-pomeshcheniya/prodazha/")]
    RealEstateCommercialPremisesSale,

    /// <summary>Refers to OLX's «Транспорт» category.</summary>
    [EnumDisplayName("Transport")]
    [EnumRoute("/transport/")]
    Transport,

    /// <summary>Refers to OLX's «Легковые автомобили» category.</summary>
    [EnumDisplayName("Cars")]
    [EnumRoute("/transport/legkovye-avtomobili/")]
    TransportCars,

    /// <summary>Refers to OLX's «Chevrolet» category.</summary>
    [EnumDisplayName("Chevrolet")]
    [EnumRoute("/transport/legkovye-avtomobili/chevrolet/")]
    TransportCarsChevrolet,

    /// <summary>Refers to OLX's «Daewoo» category.</summary>
    [EnumDisplayName("Daewoo")]
    [EnumRoute("/transport/legkovye-avtomobili/daewoo/")]
    TransportCarsDaewoo,

    /// <summary>Refers to OLX's «BYD» category.</summary>
    [EnumDisplayName("BYD")]
    [EnumRoute("/transport/legkovye-avtomobili/byd/")]
    TransportCarsByd,

    /// <summary>Refers to OLX's «Kia» category.</summary>
    [EnumDisplayName("Kia")]
    [EnumRoute("/transport/legkovye-avtomobili/kia/")]
    TransportCarsKia,

    /// <summary>Refers to OLX's «Hyundai» category.</summary>
    [EnumDisplayName("Hyundai")]
    [EnumRoute("/transport/legkovye-avtomobili/hyundai/")]
    TransportCarsHyundai,

    /// <summary>Refers to OLX's «Mercedes» category.</summary>
    [EnumDisplayName("Mercedes-Benz")]
    [EnumRoute("/transport/legkovye-avtomobili/mercedes/")]
    TransportCarsMercedes,

    /// <summary>Refers to OLX's «BMW» category.</summary>
    [EnumDisplayName("BMW")]
    [EnumRoute("/transport/legkovye-avtomobili/bmw/")]
    TransportCarsBmw,

    /// <summary>Refers to OLX's «Aito» category.</summary>
    [EnumDisplayName("Aito")]
    [EnumRoute("/transport/legkovye-avtomobili/aito/")]
    TransportCarsAito,

    /// <summary>Refers to OLX's «Audi» category.</summary>
    [EnumDisplayName("Audi")]
    [EnumRoute("/transport/legkovye-avtomobili/audi/")]
    TransportCarsAudi,

    /// <summary>Refers to OLX's «Avatr» category.</summary>
    [EnumDisplayName("Avatr")]
    [EnumRoute("/transport/legkovye-avtomobili/avatr/")]
    TransportCarsAvatr,

    /// <summary>Refers to OLX's «Baic» category.</summary>
    [EnumDisplayName("BAIC")]
    [EnumRoute("/transport/legkovye-avtomobili/baic/")]
    TransportCarsBaic,

    /// <summary>Refers to OLX's «Baw» category.</summary>
    [EnumDisplayName("BAW")]
    [EnumRoute("/transport/legkovye-avtomobili/baw/")]
    TransportCarsBaw,

    /// <summary>Refers to OLX's «Beijing» category.</summary>
    [EnumDisplayName("Beijing")]
    [EnumRoute("/transport/legkovye-avtomobili/beijing/")]
    TransportCarsBeijing,

    /// <summary>Refers to OLX's «Bestune» category.</summary>
    [EnumDisplayName("Bestune")]
    [EnumRoute("/transport/legkovye-avtomobili/bestune/")]
    TransportCarsBestune,

    /// <summary>Refers to OLX's «Buick» category.</summary>
    [EnumDisplayName("Buick")]
    [EnumRoute("/transport/legkovye-avtomobili/buick/")]
    TransportCarsBuick,

    /// <summary>Refers to OLX's «Cadillac» category.</summary>
    [EnumDisplayName("Cadillac")]
    [EnumRoute("/transport/legkovye-avtomobili/cadillac/")]
    TransportCarsCadillac,

    /// <summary>Refers to OLX's «Changan» category.</summary>
    [EnumDisplayName("Changan")]
    [EnumRoute("/transport/legkovye-avtomobili/changan/")]
    TransportCarsChangan,

    /// <summary>Refers to OLX's «Chery» category.</summary>
    [EnumDisplayName("Chery")]
    [EnumRoute("/transport/legkovye-avtomobili/cherry/")]
    TransportCarsChery,

    /// <summary>Refers to OLX's «Citroen» category.</summary>
    [EnumDisplayName("Citroën")]
    [EnumRoute("/transport/legkovye-avtomobili/citroen/")]
    TransportCarsCitroen,

    /// <summary>Refers to OLX's «Deepal» category.</summary>
    [EnumDisplayName("Deepal")]
    [EnumRoute("/transport/legkovye-avtomobili/deepal/")]
    TransportCarsDeepal,

    /// <summary>Refers to OLX's «Denza» category.</summary>
    [EnumDisplayName("Denza")]
    [EnumRoute("/transport/legkovye-avtomobili/denza/")]
    TransportCarsDenza,

    /// <summary>Refers to OLX's «Dongfeng» category.</summary>
    [EnumDisplayName("Dongfeng")]
    [EnumRoute("/transport/legkovye-avtomobili/donfeng/")]
    TransportCarsDongfeng,

    /// <summary>Refers to OLX's «Enovate» category.</summary>
    [EnumDisplayName("Enovate")]
    [EnumRoute("/transport/legkovye-avtomobili/enovate/")]
    TransportCarsEnovate,

    /// <summary>Refers to OLX's «Faw» category.</summary>
    [EnumDisplayName("FAW")]
    [EnumRoute("/transport/legkovye-avtomobili/faw/")]
    TransportCarsFaw,

    /// <summary>Refers to OLX's «Fiat» category.</summary>
    [EnumDisplayName("Fiat")]
    [EnumRoute("/transport/legkovye-avtomobili/fiat/")]
    TransportCarsFiat,

    /// <summary>Refers to OLX's «Foton» category.</summary>
    [EnumDisplayName("Foton")]
    [EnumRoute("/transport/legkovye-avtomobili/foton/")]
    TransportCarsFoton,

    /// <summary>Refers to OLX's «Ford» category.</summary>
    [EnumDisplayName("Ford")]
    [EnumRoute("/transport/legkovye-avtomobili/ford/")]
    TransportCarsFord,

    /// <summary>Refers to OLX's «GAC» category.</summary>
    [EnumDisplayName("GAC")]
    [EnumRoute("/transport/legkovye-avtomobili/gac/")]
    TransportCarsGac,

    /// <summary>Refers to OLX's «Geely» category.</summary>
    [EnumDisplayName("Geely")]
    [EnumRoute("/transport/legkovye-avtomobili/geely/")]
    TransportCarsGeely,

    /// <summary>Refers to OLX's «Genesis» category.</summary>
    [EnumDisplayName("Genesis")]
    [EnumRoute("/transport/legkovye-avtomobili/genesis/")]
    TransportCarsGenesis,

    /// <summary>Refers to OLX's «Great Wall» category.</summary>
    [EnumDisplayName("Great Wall")]
    [EnumRoute("/transport/legkovye-avtomobili/great_wall/")]
    TransportCarsGreatWall,

    /// <summary>Refers to OLX's «Haval» category.</summary>
    [EnumDisplayName("Haval")]
    [EnumRoute("/transport/legkovye-avtomobili/haval/")]
    TransportCarsHaval,

    /// <summary>Refers to OLX's «Honda» category.</summary>
    [EnumDisplayName("Honda")]
    [EnumRoute("/transport/legkovye-avtomobili/honda/")]
    TransportCarsHonda,

    /// <summary>Refers to OLX's «Hongqi» category.</summary>
    [EnumDisplayName("Hongqi")]
    [EnumRoute("/transport/legkovye-avtomobili/hongqi/")]
    TransportCarsHongqi,

    /// <summary>Refers to OLX's «Huawei» category.</summary>
    [EnumDisplayName("Huawei")]
    [EnumRoute("/transport/legkovye-avtomobili/huawei/")]
    TransportCarsHuawei,

    /// <summary>Refers to OLX's «Infiniti» category.</summary>
    [EnumDisplayName("Infiniti")]
    [EnumRoute("/transport/legkovye-avtomobili/infiniti/")]
    TransportCarsInfiniti,

    /// <summary>Refers to OLX's «Isuzu» category.</summary>
    [EnumDisplayName("Isuzu")]
    [EnumRoute("/transport/legkovye-avtomobili/isuzu/")]
    TransportCarsIsuzu,

    /// <summary>Refers to OLX's «JAC» category.</summary>
    [EnumDisplayName("JAC")]
    [EnumRoute("/transport/legkovye-avtomobili/jac/")]
    TransportCarsJac,

    /// <summary>Refers to OLX's «Jeep» category.</summary>
    [EnumDisplayName("Jeep")]
    [EnumRoute("/transport/legkovye-avtomobili/jeep/")]
    TransportCarsJeep,

    /// <summary>Refers to OLX's «Jetour» category.</summary>
    [EnumDisplayName("Jetour")]
    [EnumRoute("/transport/legkovye-avtomobili/jetour/")]
    TransportCarsJetour,

    /// <summary>Refers to OLX's «Kaiyi» category.</summary>
    [EnumDisplayName("Kaiyi")]
    [EnumRoute("/transport/legkovye-avtomobili/kaiyi/")]
    TransportCarsKaiyi,

    /// <summary>Refers to OLX's «KGM» category.</summary>
    [EnumDisplayName("KGM")]
    [EnumRoute("/transport/legkovye-avtomobili/kgm/")]
    TransportCarsKgm,

    /// <summary>Refers to OLX's «Land Rover» category.</summary>
    [EnumDisplayName("Land Rover")]
    [EnumRoute("/transport/legkovye-avtomobili/land_rover/")]
    TransportCarsLandRover,

    /// <summary>Refers to OLX's «Leapmotor» category.</summary>
    [EnumDisplayName("Leapmotor")]
    [EnumRoute("/transport/legkovye-avtomobili/leapmotor/")]
    TransportCarsLeapmotor,

    /// <summary>Refers to OLX's «Lexus» category.</summary>
    [EnumDisplayName("Lexus")]
    [EnumRoute("/transport/legkovye-avtomobili/lexus/")]
    TransportCarsLexus,

    /// <summary>Refers to OLX's «Li» category.</summary>
    [EnumDisplayName("Li Auto")]
    [EnumRoute("/transport/legkovye-avtomobili/li/")]
    TransportCarsLiAuto,

    /// <summary>Refers to OLX's «Lincoln» category.</summary>
    [EnumDisplayName("Lincoln")]
    [EnumRoute("/transport/legkovye-avtomobili/lincoln/")]
    TransportCarsLincoln,

    /// <summary>Refers to OLX's «Lynk» category.</summary>
    [EnumDisplayName("Lynk & Co")]
    [EnumRoute("/transport/legkovye-avtomobili/lynk/")]
    TransportCarsLynkCo,

    /// <summary>Refers to OLX's «Mazda» category.</summary>
    [EnumDisplayName("Mazda")]
    [EnumRoute("/transport/legkovye-avtomobili/mazda/")]
    TransportCarsMazda,

    /// <summary>Refers to OLX's «MG» category.</summary>
    [EnumDisplayName("MG")]
    [EnumRoute("/transport/legkovye-avtomobili/mg/")]
    TransportCarsMg,

    /// <summary>Refers to OLX's «Mitsubishi» category.</summary>
    [EnumDisplayName("Mitsubishi")]
    [EnumRoute("/transport/legkovye-avtomobili/mitsubishi/")]
    TransportCarsMitsubishi,

    /// <summary>Refers to OLX's «Neta» category.</summary>
    [EnumDisplayName("Neta")]
    [EnumRoute("/transport/legkovye-avtomobili/neta/")]
    TransportCarsNeta,

    /// <summary>Refers to OLX's «Nio» category.</summary>
    [EnumDisplayName("NIO")]
    [EnumRoute("/transport/legkovye-avtomobili/nio/")]
    TransportCarsNio,

    /// <summary>Refers to OLX's «Nissan» category.</summary>
    [EnumDisplayName("Nissan")]
    [EnumRoute("/transport/legkovye-avtomobili/nissan/")]
    TransportCarsNissan,

    /// <summary>Refers to OLX's «Opel» category.</summary>
    [EnumDisplayName("Opel")]
    [EnumRoute("/transport/legkovye-avtomobili/opel/")]
    TransportCarsOpel,

    /// <summary>Refers to OLX's «ORA» category.</summary>
    [EnumDisplayName("ORA")]
    [EnumRoute("/transport/legkovye-avtomobili/ora/")]
    TransportCarsOra,

    /// <summary>Refers to OLX's «Rang rover» category.</summary>
    [EnumDisplayName("Range Rover")]
    [EnumRoute("/transport/legkovye-avtomobili/rang_rover/")]
    TransportCarsRangeRover,

    /// <summary>Refers to OLX's «Renault» category.</summary>
    [EnumDisplayName("Renault")]
    [EnumRoute("/transport/legkovye-avtomobili/renault/")]
    TransportCarsRenault,

    /// <summary>Refers to OLX's «Rox Stone» category.</summary>
    [EnumDisplayName("Rox Stone")]
    [EnumRoute("/transport/legkovye-avtomobili/rox_stone/")]
    TransportCarsRoxStone,

    /// <summary>Refers to OLX's «Peugeot» category.</summary>
    [EnumDisplayName("Peugeot")]
    [EnumRoute("/transport/legkovye-avtomobili/peugeot/")]
    TransportCarsPeugeot,

    /// <summary>Refers to OLX's «Soueast» category.</summary>
    [EnumDisplayName("Soueast")]
    [EnumRoute("/transport/legkovye-avtomobili/soueast/")]
    TransportCarsSoueast,

    /// <summary>Refers to OLX's «Suzuki» category.</summary>
    [EnumDisplayName("Suzuki")]
    [EnumRoute("/transport/legkovye-avtomobili/suzuki/")]
    TransportCarsSuzuki,

    /// <summary>Refers to OLX's «SWM» category.</summary>
    [EnumDisplayName("SWM")]
    [EnumRoute("/transport/legkovye-avtomobili/swm/")]
    TransportCarsSwm,

    /// <summary>Refers to OLX's «Porsche» category.</summary>
    [EnumDisplayName("Porsche")]
    [EnumRoute("/transport/legkovye-avtomobili/porsche/")]
    TransportCarsPorsche,

    /// <summary>Refers to OLX's «Skoda» category.</summary>
    [EnumDisplayName("Škoda")]
    [EnumRoute("/transport/legkovye-avtomobili/skoda/")]
    TransportCarsSkoda,

    /// <summary>Refers to OLX's «Tesla» category.</summary>
    [EnumDisplayName("Tesla")]
    [EnumRoute("/transport/legkovye-avtomobili/tesla/")]
    TransportCarsTesla,

    /// <summary>Refers to OLX's «Volvo» category.</summary>
    [EnumDisplayName("Volvo")]
    [EnumRoute("/transport/legkovye-avtomobili/volvo/")]
    TransportCarsVolvo,

    /// <summary>Refers to OLX's «Voyah» category.</summary>
    [EnumDisplayName("Voyah")]
    [EnumRoute("/transport/legkovye-avtomobili/voyah/")]
    TransportCarsVoyah,

    /// <summary>Refers to OLX's «Weltmeister» category.</summary>
    [EnumDisplayName("Weltmeister")]
    [EnumRoute("/transport/legkovye-avtomobili/weltmeister/")]
    TransportCarsWeltmeister,

    /// <summary>Refers to OLX's «Wuling» category.</summary>
    [EnumDisplayName("Wuling")]
    [EnumRoute("/transport/legkovye-avtomobili/wuling/")]
    TransportCarsWuling,

    /// <summary>Refers to OLX's «Xiaomi» category.</summary>
    [EnumDisplayName("Xiaomi")]
    [EnumRoute("/transport/legkovye-avtomobili/xiaomi/")]
    TransportCarsXiaomi,

    /// <summary>Refers to OLX's «Toyota» category.</summary>
    [EnumDisplayName("Toyota")]
    [EnumRoute("/transport/legkovye-avtomobili/toyota/")]
    TransportCarsToyota,

    /// <summary>Refers to OLX's «Volkswagen» category.</summary>
    [EnumDisplayName("Volkswagen")]
    [EnumRoute("/transport/legkovye-avtomobili/volkswagen/")]
    TransportCarsVolkswagen,

    /// <summary>Refers to OLX's «Zeekr» category.</summary>
    [EnumDisplayName("Zeekr")]
    [EnumRoute("/transport/legkovye-avtomobili/zeekr/")]
    TransportCarsZeekr,

    /// <summary>Refers to OLX's «Xpeng» category.</summary>
    [EnumDisplayName("XPeng")]
    [EnumRoute("/transport/legkovye-avtomobili/xpeng/")]
    TransportCarsXpeng,

    /// <summary>Refers to OLX's «ВАЗ» category.</summary>
    [EnumDisplayName("VAZ")]
    [EnumRoute("/transport/legkovye-avtomobili/vaz/")]
    TransportCarsVaz,

    /// <summary>Refers to OLX's «ГАЗ» category.</summary>
    [EnumDisplayName("GAZ")]
    [EnumRoute("/transport/legkovye-avtomobili/gaz/")]
    TransportCarsGaz,

    /// <summary>Refers to OLX's «ЗАЗ» category.</summary>
    [EnumDisplayName("ZAZ")]
    [EnumRoute("/transport/legkovye-avtomobili/zaz/")]
    TransportCarsZaz,

    /// <summary>Refers to OLX's «ИЖ» category.</summary>
    [EnumDisplayName("IZH")]
    [EnumRoute("/transport/legkovye-avtomobili/izh/")]
    TransportCarsIzh,

    /// <summary>Refers to OLX's «Москвич» category.</summary>
    [EnumDisplayName("Moskvich")]
    [EnumRoute("/transport/legkovye-avtomobili/moskvich/")]
    TransportCarsMoskvich,

    /// <summary>Refers to OLX's «УАЗ» category.</summary>
    [EnumDisplayName("UAZ")]
    [EnumRoute("/transport/legkovye-avtomobili/uaz/")]
    TransportCarsUaz,

    /// <summary>Refers to OLX's «Другие» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/transport/legkovye-avtomobili/drugie/")]
    TransportCarsOther,

    /// <summary>Refers to OLX's «Автозапчасти и аксессуары» category.</summary>
    [EnumDisplayName("Car parts and accessories")]
    [EnumRoute("/transport/avtozapchasti-i-aksessuary/")]
    TransportCarPartsAndAccessories,

    /// <summary>Refers to OLX's «Автозапчасти» category.</summary>
    [EnumDisplayName("Car parts")]
    [EnumRoute("/transport/avtozapchasti-i-aksessuary/avtozapchasti/")]
    TransportCarPartsAndAccessoriesCarParts,

    /// <summary>Refers to OLX's «Аксессуары для авто» category.</summary>
    [EnumDisplayName("Car accessories")]
    [EnumRoute("/transport/avtozapchasti-i-aksessuary/aksessuary-dlya-avto/")]
    TransportCarPartsAndAccessoriesCarAccessories,

    /// <summary>Refers to OLX's «Автозвук» category.</summary>
    [EnumDisplayName("Car audio")]
    [EnumRoute("/transport/avtozapchasti-i-aksessuary/avtozvuk/")]
    TransportCarPartsAndAccessoriesCarAudio,

    /// <summary>Refers to OLX's «Транспорт на запчасти» category.</summary>
    [EnumDisplayName("Vehicles for parts")]
    [EnumRoute("/transport/avtozapchasti-i-aksessuary/transport-na-zapchasti/")]
    TransportCarPartsAndAccessoriesVehiclesForParts,

    /// <summary>Refers to OLX's «GPS-навигаторы / авторегистраторы» category.</summary>
    [EnumDisplayName("GPS navigators and dash cams")]
    [EnumRoute("/transport/avtozapchasti-i-aksessuary/gps-navigatory-avtoregistratory/")]
    TransportCarPartsAndAccessoriesGpsNavigatorsDashcams,

    /// <summary>Refers to OLX's «Шины, диски и колёса» category.</summary>
    [EnumDisplayName("Tires, rims and wheels")]
    [EnumRoute("/transport/shiny-diski-i-kolesa/")]
    TransportTiresRimsWheels,

    /// <summary>Refers to OLX's «Автошины» category.</summary>
    [EnumDisplayName("Car tires")]
    [EnumRoute("/transport/shiny-diski-i-kolesa/avtoshiny/")]
    TransportTiresRimsWheelsCarTires,

    /// <summary>Refers to OLX's «Мотошины» category.</summary>
    [EnumDisplayName("Motorcycle tires")]
    [EnumRoute("/transport/shiny-diski-i-kolesa/motoshiny/")]
    TransportTiresRimsWheelsMotoTires,

    /// <summary>Refers to OLX's «Диски» category.</summary>
    [EnumDisplayName("Rims")]
    [EnumRoute("/transport/shiny-diski-i-kolesa/diski/")]
    TransportTiresRimsWheelsDiscs,

    /// <summary>Refers to OLX's «Колеса в сборе» category.</summary>
    [EnumDisplayName("Assembled wheels")]
    [EnumRoute("/transport/shiny-diski-i-kolesa/kolesa-v-sbore/")]
    TransportTiresRimsWheelsWheelsAssembled,

    /// <summary>Refers to OLX's «Колпаки» category.</summary>
    [EnumDisplayName("Hubcaps")]
    [EnumRoute("/transport/shiny-diski-i-kolesa/kolpaki/")]
    TransportTiresRimsWheelsHubcaps,

    /// <summary>Refers to OLX's «Мото» category.</summary>
    [EnumDisplayName("Moto")]
    [EnumRoute("/transport/moto/")]
    TransportMoto,

    /// <summary>Refers to OLX's «Мопеды / скутеры» category.</summary>
    [EnumDisplayName("Mopeds and scooters")]
    [EnumRoute("/transport/moto/mopedy-skutery/")]
    TransportMotoMopedsScooters,

    /// <summary>Refers to OLX's «Квадроциклы» category.</summary>
    [EnumDisplayName("ATVs")]
    [EnumRoute("/transport/moto/kvadrotsikly/")]
    TransportMotoAtvs,

    /// <summary>Refers to OLX's «Мотоциклы» category.</summary>
    [EnumDisplayName("Motorcycles")]
    [EnumRoute("/transport/moto/mototsikly/")]
    TransportMotoMotorcycles,

    /// <summary>Refers to OLX's «Мото - прочее» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/transport/moto/moto-prochee/")]
    TransportMotoMotoOther,

    /// <summary>Refers to OLX's «Мотозапчасти и аксессуары» category.</summary>
    [EnumDisplayName("Moto parts and accessories")]
    [EnumRoute("/transport/motozapchasti-i-aksessuary/")]
    TransportMotoPartsAndAccessories,

    /// <summary>Refers to OLX's «Мотозапчасти» category.</summary>
    [EnumDisplayName("Moto parts")]
    [EnumRoute("/transport/motozapchasti-i-aksessuary/motozapchasti/")]
    TransportMotoPartsAndAccessoriesMotoParts,

    /// <summary>Refers to OLX's «Мотоэкипировка» category.</summary>
    [EnumDisplayName("Moto gear")]
    [EnumRoute("/transport/motozapchasti-i-aksessuary/motoekipirovka/")]
    TransportMotoPartsAndAccessoriesMotoGear,

    /// <summary>Refers to OLX's «Мото аксессуары» category.</summary>
    [EnumDisplayName("Moto accessories")]
    [EnumRoute("/transport/motozapchasti-i-aksessuary/moto-aksessuary/")]
    TransportMotoPartsAndAccessoriesMotoAccessories,

    /// <summary>Refers to OLX's «Другой транспорт» category.</summary>
    [EnumDisplayName("Other transport")]
    [EnumRoute("/transport/drugoy-transport/")]
    TransportOtherTransport,

    /// <summary>Refers to OLX's «Автобусы» category.</summary>
    [EnumDisplayName("Buses")]
    [EnumRoute("/transport/avtobusy/")]
    TransportBuses,

    /// <summary>Refers to OLX's «Грузовые автомобили» category.</summary>
    [EnumDisplayName("Cargo vehicles")]
    [EnumRoute("/transport/gruzovye-avtomobili/")]
    TransportCargoVehicles,

    /// <summary>Refers to OLX's «Прицепы» category.</summary>
    [EnumDisplayName("Trailers")]
    [EnumRoute("/transport/pritsepy/")]
    TransportTrailers,

    /// <summary>Refers to OLX's «Спецтехника» category.</summary>
    [EnumDisplayName("Heavy equipment")]
    [EnumRoute("/transport/spetstehnika/")]
    TransportSpecialMachinery,

    /// <summary>Refers to OLX's «Грузовики» category.</summary>
    [EnumDisplayName("Trucks")]
    [EnumRoute("/transport/spetstehnika/commercial/")]
    TransportSpecialMachineryTrucks,

    /// <summary>Refers to OLX's «Автокран» category.</summary>
    [EnumDisplayName("Truck cranes")]
    [EnumRoute("/transport/spetstehnika/avtocrane/")]
    TransportSpecialMachineryTruckCranes,

    /// <summary>Refers to OLX's «Погрузчик» category.</summary>
    [EnumDisplayName("Loaders")]
    [EnumRoute("/transport/spetstehnika/loaders/")]
    TransportSpecialMachineryLoaders,

    /// <summary>Refers to OLX's «Экскаваторы» category.</summary>
    [EnumDisplayName("Excavators")]
    [EnumRoute("/transport/spetstehnika/excavators/")]
    TransportSpecialMachineryExcavators,

    /// <summary>Refers to OLX's «Бетономешалки» category.</summary>
    [EnumDisplayName("Concrete mixers")]
    [EnumRoute("/transport/spetstehnika/concrete_mixer/")]
    TransportSpecialMachineryConcreteMixers,

    /// <summary>Refers to OLX's «Грейдеры» category.</summary>
    [EnumDisplayName("Graders")]
    [EnumRoute("/transport/spetstehnika/graders/")]
    TransportSpecialMachineryGraders,

    /// <summary>Refers to OLX's «Тягачи» category.</summary>
    [EnumDisplayName("Tractor units")]
    [EnumRoute("/transport/spetstehnika/hauler/")]
    TransportSpecialMachineryTractorUnits,

    /// <summary>Refers to OLX's «Другие» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/transport/spetstehnika/vehicle_others/")]
    TransportSpecialMachineryOther,

    /// <summary>Refers to OLX's «Сельхозтехника» category.</summary>
    [EnumDisplayName("Agricultural machinery")]
    [EnumRoute("/transport/selhoztehnika/")]
    TransportFarmMachinery,

    /// <summary>Refers to OLX's «Запчасти для спец / с.х. техники» category.</summary>
    [EnumDisplayName("Parts for heavy and agricultural machinery")]
    [EnumRoute("/transport/zapchasti-dlya-spets-sh-tehniki/")]
    TransportSpecialFarmMachineryParts,

    /// <summary>Refers to OLX's «Водный транспорт» category.</summary>
    [EnumDisplayName("Boats and watercraft")]
    [EnumRoute("/transport/vodnyy-transport/")]
    TransportWaterTransport,

    /// <summary>Refers to OLX's «Прочие запчасти» category.</summary>
    [EnumDisplayName("Other parts")]
    [EnumRoute("/transport/prochie-zapchasti/")]
    TransportOtherParts,

    /// <summary>Refers to OLX's «Дом и сад» category.</summary>
    [EnumDisplayName("Home and garden")]
    [EnumRoute("/dom-i-sad/")]
    HomeAndGarden,

    /// <summary>Refers to OLX's «Мебель» category.</summary>
    [EnumDisplayName("Furniture")]
    [EnumRoute("/dom-i-sad/mebel/")]
    HomeAndGardenFurniture,

    /// <summary>Refers to OLX's «Мебель для гостиной» category.</summary>
    [EnumDisplayName("Living room furniture")]
    [EnumRoute("/dom-i-sad/mebel/mebel-dlya-gostinoy/")]
    HomeAndGardenFurnitureLivingRoomFurniture,

    /// <summary>Refers to OLX's «Мебель для спальни» category.</summary>
    [EnumDisplayName("Bedroom furniture")]
    [EnumRoute("/dom-i-sad/mebel/mebel-dlya-spalni/")]
    HomeAndGardenFurnitureBedroomFurniture,

    /// <summary>Refers to OLX's «Мебель для прихожей» category.</summary>
    [EnumDisplayName("Hallway furniture")]
    [EnumRoute("/dom-i-sad/mebel/mebel-dlya-prihozhey/")]
    HomeAndGardenFurnitureHallwayFurniture,

    /// <summary>Refers to OLX's «Кухонная мебель» category.</summary>
    [EnumDisplayName("Kitchen furniture")]
    [EnumRoute("/dom-i-sad/mebel/kuhonnaya-mebel/")]
    HomeAndGardenFurnitureKitchenFurniture,

    /// <summary>Refers to OLX's «Мебель для ванной комнаты» category.</summary>
    [EnumDisplayName("Bathroom furniture")]
    [EnumRoute("/dom-i-sad/mebel/mebel-dlya-vannoy-komnaty/")]
    HomeAndGardenFurnitureBathroomFurniture,

    /// <summary>Refers to OLX's «Офисная мебель» category.</summary>
    [EnumDisplayName("Office furniture")]
    [EnumRoute("/dom-i-sad/mebel/ofisnaya-mebel/")]
    HomeAndGardenFurnitureOfficeFurniture,

    /// <summary>Refers to OLX's «Мебель на заказ» category.</summary>
    [EnumDisplayName("Custom furniture")]
    [EnumRoute("/dom-i-sad/mebel/mebel-na-zakaz/")]
    HomeAndGardenFurnitureCustomFurniture,

    /// <summary>Refers to OLX's «Садовая мебель» category.</summary>
    [EnumDisplayName("Garden furniture")]
    [EnumRoute("/dom-i-sad/mebel/sadovaya-mebel/")]
    HomeAndGardenFurnitureGardenFurniture,

    /// <summary>Refers to OLX's «Специализированная мебель» category.</summary>
    [EnumDisplayName("Specialized furniture")]
    [EnumRoute("/dom-i-sad/mebel/spetsializirovannaya-mebel/")]
    HomeAndGardenFurnitureSpecializedFurniture,

    /// <summary>Refers to OLX's «Сад / огород» category.</summary>
    [EnumDisplayName("Garden and vegetable garden")]
    [EnumRoute("/dom-i-sad/sad-ogorod/")]
    HomeAndGardenGarden,

    /// <summary>Refers to OLX's «Газон» category.</summary>
    [EnumDisplayName("Lawn")]
    [EnumRoute("/dom-i-sad/sad-ogorod/lawn/")]
    HomeAndGardenGardenLawn,

    /// <summary>Refers to OLX's «Семена и саженцы» category.</summary>
    [EnumDisplayName("Seeds and seedlings")]
    [EnumRoute("/dom-i-sad/sad-ogorod/seeds_and_seedlings/")]
    HomeAndGardenGardenSeedsSeedlings,

    /// <summary>Refers to OLX's «Микроклимат» category.</summary>
    [EnumDisplayName("Microclimate")]
    [EnumRoute("/dom-i-sad/sad-ogorod/microclimate/")]
    HomeAndGardenGardenMicroclimate,

    /// <summary>Refers to OLX's «Горшки и кашпо» category.</summary>
    [EnumDisplayName("Pots and planters")]
    [EnumRoute("/dom-i-sad/sad-ogorod/pots_and_planters/")]
    HomeAndGardenGardenPotsPlanters,

    /// <summary>Refers to OLX's «Удобрения» category.</summary>
    [EnumDisplayName("Fertilizers")]
    [EnumRoute("/dom-i-sad/sad-ogorod/fertilizers/")]
    HomeAndGardenGardenFertilizers,

    /// <summary>Refers to OLX's «Грунты и субстраты» category.</summary>
    [EnumDisplayName("Soils and substrates")]
    [EnumRoute("/dom-i-sad/sad-ogorod/soils_and_substrates/")]
    HomeAndGardenGardenSoilsSubstrates,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/sad-ogorod/garden_others/")]
    HomeAndGardenGardenOther,

    /// <summary>Refers to OLX's «Предметы интерьера» category.</summary>
    [EnumDisplayName("Interior items")]
    [EnumRoute("/dom-i-sad/predmety-interera/")]
    HomeAndGardenInteriorItems,

    /// <summary>Refers to OLX's «Светильники» category.</summary>
    [EnumDisplayName("Light fixtures")]
    [EnumRoute("/dom-i-sad/predmety-interera/svetilniki/")]
    HomeAndGardenInteriorItemsLightFixtures,

    /// <summary>Refers to OLX's «Потолочные и настенные» category.</summary>
    [EnumDisplayName("Ceiling and wall lights")]
    [EnumRoute("/dom-i-sad/predmety-interera/svetilniki/ceiling_and_wall_lights/")]
    HomeAndGardenInteriorItemsLightFixturesCeilingAndWallLamps,

    /// <summary>Refers to OLX's «Светодиодные» category.</summary>
    [EnumDisplayName("LED lights")]
    [EnumRoute("/dom-i-sad/predmety-interera/svetilniki/led_lights/")]
    HomeAndGardenInteriorItemsLightFixturesLed,

    /// <summary>Refers to OLX's «Настольные и напольные» category.</summary>
    [EnumDisplayName("Table and floor lamps")]
    [EnumRoute("/dom-i-sad/predmety-interera/svetilniki/table_and_floor_lamps/")]
    HomeAndGardenInteriorItemsLightFixturesTableAndFloorLamps,

    /// <summary>Refers to OLX's «Гирлянды» category.</summary>
    [EnumDisplayName("String lights")]
    [EnumRoute("/dom-i-sad/predmety-interera/svetilniki/string_lights/")]
    HomeAndGardenInteriorItemsLightFixturesGarlands,

    /// <summary>Refers to OLX's «Уличные» category.</summary>
    [EnumDisplayName("Outdoor lights")]
    [EnumRoute("/dom-i-sad/predmety-interera/svetilniki/outdoor_lights/")]
    HomeAndGardenInteriorItemsLightFixturesOutdoorLights,

    /// <summary>Refers to OLX's «Комплектующие» category.</summary>
    [EnumDisplayName("Components")]
    [EnumRoute("/dom-i-sad/predmety-interera/svetilniki/lighting_components/")]
    HomeAndGardenInteriorItemsLightFixturesComponents,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/predmety-interera/svetilniki/lighting_others/")]
    HomeAndGardenInteriorItemsLightFixturesOther,

    /// <summary>Refers to OLX's «Текстиль» category.</summary>
    [EnumDisplayName("Textiles")]
    [EnumRoute("/dom-i-sad/predmety-interera/tekstil/")]
    HomeAndGardenInteriorItemsTextiles,

    /// <summary>Refers to OLX's «Декор окон» category.</summary>
    [EnumDisplayName("Window decor")]
    [EnumRoute("/dom-i-sad/predmety-interera/dekor-okon/")]
    HomeAndGardenInteriorItemsWindowDecor,

    /// <summary>Refers to OLX's «Шторы» category.</summary>
    [EnumDisplayName("Curtains")]
    [EnumRoute("/dom-i-sad/predmety-interera/dekor-okon/curtains/")]
    HomeAndGardenInteriorItemsWindowDecorCurtains,

    /// <summary>Refers to OLX's «Жалюзи» category.</summary>
    [EnumDisplayName("Blinds")]
    [EnumRoute("/dom-i-sad/predmety-interera/dekor-okon/blinds/")]
    HomeAndGardenInteriorItemsWindowDecorBlinds,

    /// <summary>Refers to OLX's «Карнизы» category.</summary>
    [EnumDisplayName("Curtain rods")]
    [EnumRoute("/dom-i-sad/predmety-interera/dekor-okon/rods/")]
    HomeAndGardenInteriorItemsWindowDecorCurtainRods,

    /// <summary>Refers to OLX's «Ковры» category.</summary>
    [EnumDisplayName("Carpets")]
    [EnumRoute("/dom-i-sad/predmety-interera/rugs/")]
    HomeAndGardenInteriorItemsCarpets,

    /// <summary>Refers to OLX's «Картины, постеры и рамки» category.</summary>
    [EnumDisplayName("Paintings, posters and frames")]
    [EnumRoute("/dom-i-sad/predmety-interera/paintings_posters_and_frames/")]
    HomeAndGardenInteriorItemsPaintingsPostersFrames,

    /// <summary>Refers to OLX's «Вазы и искусственные цветы» category.</summary>
    [EnumDisplayName("Vases and artificial flowers")]
    [EnumRoute("/dom-i-sad/predmety-interera/vases_and_artificial_flowers/")]
    HomeAndGardenInteriorItemsVasesArtificialFlowers,

    /// <summary>Refers to OLX's «Ароматы для дома и свечи» category.</summary>
    [EnumDisplayName("Home fragrances and candles")]
    [EnumRoute("/dom-i-sad/predmety-interera/home_fragrances_and_candles/")]
    HomeAndGardenInteriorItemsHomeFragrancesCandles,

    /// <summary>Refers to OLX's «Предметы для хранения» category.</summary>
    [EnumDisplayName("Storage items")]
    [EnumRoute("/dom-i-sad/predmety-interera/storage_items/")]
    HomeAndGardenInteriorItemsStorageItems,

    /// <summary>Refers to OLX's «Праздничный декор» category.</summary>
    [EnumDisplayName("Holiday decor")]
    [EnumRoute("/dom-i-sad/predmety-interera/holiday_decor/")]
    HomeAndGardenInteriorItemsHolidayDecor,

    /// <summary>Refers to OLX's «Иные предметы интерьера» category.</summary>
    [EnumDisplayName("Other interior items")]
    [EnumRoute("/dom-i-sad/predmety-interera/inye-predmety-interera/")]
    HomeAndGardenInteriorItemsOtherInteriorItems,

    /// <summary>Refers to OLX's «Товары для строительства/ремонта» category.</summary>
    [EnumDisplayName("Construction and repair supplies")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/")]
    HomeAndGardenBuildingRepairSupplies,

    /// <summary>Refers to OLX's «Сантехника» category.</summary>
    [EnumDisplayName("Plumbing")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/")]
    HomeAndGardenBuildingRepairSuppliesPlumbing,

    /// <summary>Refers to OLX's «Канализация и водопровод» category.</summary>
    [EnumDisplayName("Sewerage and water supply")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/sewerage_and_plumbing/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingSewageWaterSupply,

    /// <summary>Refers to OLX's «Насосное оборудование» category.</summary>
    [EnumDisplayName("Pumping equipment")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/pumping_equipment/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingPumpingEquipment,

    /// <summary>Refers to OLX's «Раковины и мойки» category.</summary>
    [EnumDisplayName("Sinks and washbasins")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/sinks_and_basin/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingSinks,

    /// <summary>Refers to OLX's «Водонагреватели» category.</summary>
    [EnumDisplayName("Water heaters")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/water_heaters/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingWaterHeaters,

    /// <summary>Refers to OLX's «Смесители» category.</summary>
    [EnumDisplayName("Faucets")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/faucets/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingFaucets,

    /// <summary>Refers to OLX's «Унитазы, биде, писсуары» category.</summary>
    [EnumDisplayName("Toilets, bidets and urinals")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/toilets_bidets_urinals/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingToiletsBidetsUrinals,

    /// <summary>Refers to OLX's «Ванны» category.</summary>
    [EnumDisplayName("Bathtubs")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/bathtubs/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingBathtubs,

    /// <summary>Refers to OLX's «Душевое оборудование» category.</summary>
    [EnumDisplayName("Shower equipment")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/shower_equipment/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingShowerEquipment,

    /// <summary>Refers to OLX's «Магистральные фильтры для воды» category.</summary>
    [EnumDisplayName("Mainline water filters")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/main_water_filters/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingWaterMainFilters,

    /// <summary>Refers to OLX's «Полотенцесушители» category.</summary>
    [EnumDisplayName("Heated towel rails")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/towel_warmers/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingTowelWarmers,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/others_santexnika/")]
    HomeAndGardenBuildingRepairSuppliesPlumbingOther,

    /// <summary>Refers to OLX's «Вентиляция» category.</summary>
    [EnumDisplayName("Ventilation")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/")]
    HomeAndGardenBuildingRepairSuppliesVentilation,

    /// <summary>Refers to OLX's «Вытяжные вентиляторы» category.</summary>
    [EnumDisplayName("Exhaust fans")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/exhaust_fans/")]
    HomeAndGardenBuildingRepairSuppliesVentilationExhaustFans,

    /// <summary>Refers to OLX's «Воздуховоды» category.</summary>
    [EnumDisplayName("Air ducts")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/air_ducts/")]
    HomeAndGardenBuildingRepairSuppliesVentilationAirDucts,

    /// <summary>Refers to OLX's «Комплектующие для вентиляции» category.</summary>
    [EnumDisplayName("Ventilation components")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/ventilation_accessories/")]
    HomeAndGardenBuildingRepairSuppliesVentilationVentilationComponents,

    /// <summary>Refers to OLX's «Вентиляционные решетки» category.</summary>
    [EnumDisplayName("Ventilation grilles")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/ventilation_grilles/")]
    HomeAndGardenBuildingRepairSuppliesVentilationVentilationGrilles,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/others_ventilation/")]
    HomeAndGardenBuildingRepairSuppliesVentilationOther,

    /// <summary>Refers to OLX's «Отопление» category.</summary>
    [EnumDisplayName("Heating")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/")]
    HomeAndGardenBuildingRepairSuppliesHeating,

    /// <summary>Refers to OLX's «Печи и камины» category.</summary>
    [EnumDisplayName("Stoves and fireplaces")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/stoves_and_fireplaces/")]
    HomeAndGardenBuildingRepairSuppliesHeatingStovesFireplaces,

    /// <summary>Refers to OLX's «Радиаторы отопления» category.</summary>
    [EnumDisplayName("Heating radiators")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_radiators/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingRadiators,

    /// <summary>Refers to OLX's «Котлы отопления» category.</summary>
    [EnumDisplayName("Heating boilers")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_boilers/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingBoilers,

    /// <summary>Refers to OLX's «Автоматика для систем отопления» category.</summary>
    [EnumDisplayName("Automation for heating systems")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_system_automation/")]
    HomeAndGardenBuildingRepairSuppliesHeatingHeatingAutomation,

    /// <summary>Refers to OLX's «Теплый пол» category.</summary>
    [EnumDisplayName("Underfloor heating")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/underfloor_heating/")]
    HomeAndGardenBuildingRepairSuppliesHeatingUnderfloorHeating,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/others_heating/")]
    HomeAndGardenBuildingRepairSuppliesHeatingOther,

    /// <summary>Refers to OLX's «Электрика» category.</summary>
    [EnumDisplayName("Electrical")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/")]
    HomeAndGardenBuildingRepairSuppliesElectrical,

    /// <summary>Refers to OLX's «Кабели и комплектующие» category.</summary>
    [EnumDisplayName("Cables and components")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/cables_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesElectricalCablesAndComponents,

    /// <summary>Refers to OLX's «Защита электросети» category.</summary>
    [EnumDisplayName("Electrical protection")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/power_network_protection/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSurgeProtection,

    /// <summary>Refers to OLX's «Коммутация и управление» category.</summary>
    [EnumDisplayName("Switching and control")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/switching_and_control/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSwitchingAndControl,

    /// <summary>Refers to OLX's «Розетки и выключатели» category.</summary>
    [EnumDisplayName("Sockets and switches")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/sockets_and_switches/")]
    HomeAndGardenBuildingRepairSuppliesElectricalSocketsSwitches,

    /// <summary>Refers to OLX's «Щиты распределительные» category.</summary>
    [EnumDisplayName("Distribution boards")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/distribution_boards/")]
    HomeAndGardenBuildingRepairSuppliesElectricalDistributionBoards,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/others_electrics/")]
    HomeAndGardenBuildingRepairSuppliesElectricalOther,

    /// <summary>Refers to OLX's «Пиломатериалы» category.</summary>
    [EnumDisplayName("Lumber")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/")]
    HomeAndGardenBuildingRepairSuppliesLumber,

    /// <summary>Refers to OLX's «Древесные плиты» category.</summary>
    [EnumDisplayName("Wood panels")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/wood_boards/")]
    HomeAndGardenBuildingRepairSuppliesLumberWoodPanels,

    /// <summary>Refers to OLX's «Доски» category.</summary>
    [EnumDisplayName("Boards")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/planks/")]
    HomeAndGardenBuildingRepairSuppliesLumberBoards,

    /// <summary>Refers to OLX's «Вагонка» category.</summary>
    [EnumDisplayName("Wood paneling")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/wall_panels/")]
    HomeAndGardenBuildingRepairSuppliesLumberWoodPaneling,

    /// <summary>Refers to OLX's «Брус, рейки» category.</summary>
    [EnumDisplayName("Beams and battens")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/timber_and_slats/")]
    HomeAndGardenBuildingRepairSuppliesLumberBeamsBattens,

    /// <summary>Refers to OLX's «Бревна» category.</summary>
    [EnumDisplayName("Logs")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/logs/")]
    HomeAndGardenBuildingRepairSuppliesLumberLogs,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/others_lumber/")]
    HomeAndGardenBuildingRepairSuppliesLumberOther,

    /// <summary>Refers to OLX's «Отделочные и облицовочные материалы» category.</summary>
    [EnumDisplayName("Finishing and cladding materials")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterials,

    /// <summary>Refers to OLX's «Напольные покрытия» category.</summary>
    [EnumDisplayName("Flooring")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/floor_coverings/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsFlooring,

    /// <summary>Refers to OLX's «Фасадные материалы» category.</summary>
    [EnumDisplayName("Facade materials")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/facade_materials/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsFacadeMaterials,

    /// <summary>Refers to OLX's «Декоративные элементы» category.</summary>
    [EnumDisplayName("Decorative elements")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/decorative_elements/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsDecorativeElements,

    /// <summary>Refers to OLX's «Гипсокартон» category.</summary>
    [EnumDisplayName("Drywall")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/drywall/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsDrywall,

    /// <summary>Refers to OLX's «Плитка» category.</summary>
    [EnumDisplayName("Tiles")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/tiles/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsTiles,

    /// <summary>Refers to OLX's «Обои» category.</summary>
    [EnumDisplayName("Wallpaper")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/wallpaper/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsWallpaper,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/others_finishing/")]
    HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsOther,

    /// <summary>Refers to OLX's «Окна / двери / стеклo / зеркала» category.</summary>
    [EnumDisplayName("Windows, doors, glass and mirrors")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrors,

    /// <summary>Refers to OLX's «Окна и комплектующие» category.</summary>
    [EnumDisplayName("Windows and fittings")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/windows_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsWindowsAndFittings,

    /// <summary>Refers to OLX's «Двери и комплектующие» category.</summary>
    [EnumDisplayName("Doors and fittings")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/doors_and_accessories/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsDoorsAndFittings,

    /// <summary>Refers to OLX's «Стекла» category.</summary>
    [EnumDisplayName("Glass")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/glass/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsGlass,

    /// <summary>Refers to OLX's «Зеркала» category.</summary>
    [EnumDisplayName("Mirrors")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/mirrors/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsMirrors,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/others_windows_doors_etc/")]
    HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsOther,

    /// <summary>Refers to OLX's «Лакокрасочные материалы» category.</summary>
    [EnumDisplayName("Paints and coatings")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatings,

    /// <summary>Refers to OLX's «Растворители, очистители» category.</summary>
    [EnumDisplayName("Solvents and cleaners")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/solvents_and_cleaners/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsSolventsCleaners,

    /// <summary>Refers to OLX's «Краски» category.</summary>
    [EnumDisplayName("Paints")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/paints/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsPaints,

    /// <summary>Refers to OLX's «Масла, лаки, пропитки» category.</summary>
    [EnumDisplayName("Oils, varnishes and wood treatments")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/oils_varnishes_and_treatments/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsOilsVarnishesImpregnations,

    /// <summary>Refers to OLX's «Эмали» category.</summary>
    [EnumDisplayName("Enamels")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/enamels/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsEnamels,

    /// <summary>Refers to OLX's «Грунтовки» category.</summary>
    [EnumDisplayName("Primers")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/primers/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsPrimers,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/others_lakokrasochniye/")]
    HomeAndGardenBuildingRepairSuppliesPaintsCoatingsOther,

    /// <summary>Refers to OLX's «Металлопрокат / арматура» category.</summary>
    [EnumDisplayName("Rolled metal and rebar")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebar,

    /// <summary>Refers to OLX's «Арматура» category.</summary>
    [EnumDisplayName("Rebar")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/fittings/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarRebar,

    /// <summary>Refers to OLX's «Металлопрокат» category.</summary>
    [EnumDisplayName("Rolled metal")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/rolled_metal/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarRolledMetal,

    /// <summary>Refers to OLX's «Трубы металлические» category.</summary>
    [EnumDisplayName("Metal pipes")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/metal_pipes/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarMetalPipes,

    /// <summary>Refers to OLX's «Проволока и сетка» category.</summary>
    [EnumDisplayName("Wire and mesh")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/wire_and_mesh/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarWireAndMesh,

    /// <summary>Refers to OLX's «Фермы, каркасы, заготовки» category.</summary>
    [EnumDisplayName("Trusses, frames and blanks")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/trusses_frames_and_blanks/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarTrussesFramesBlanks,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/others_metalloprokat/")]
    HomeAndGardenBuildingRepairSuppliesRolledMetalRebarOther,

    /// <summary>Refers to OLX's «Элементы крепежа» category.</summary>
    [EnumDisplayName("Fasteners")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/")]
    HomeAndGardenBuildingRepairSuppliesFasteners,

    /// <summary>Refers to OLX's «Болты» category.</summary>
    [EnumDisplayName("Bolts")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/bolts/")]
    HomeAndGardenBuildingRepairSuppliesFastenersBolts,

    /// <summary>Refers to OLX's «Замки» category.</summary>
    [EnumDisplayName("Locks")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/locks/")]
    HomeAndGardenBuildingRepairSuppliesFastenersLocks,

    /// <summary>Refers to OLX's «Фиксаторы для арматуры» category.</summary>
    [EnumDisplayName("Rebar spacers")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/rebar_clips/")]
    HomeAndGardenBuildingRepairSuppliesFastenersRebarFixings,

    /// <summary>Refers to OLX's «Зажимы» category.</summary>
    [EnumDisplayName("Clamps")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/clamps/")]
    HomeAndGardenBuildingRepairSuppliesFastenersClamps,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/others_krepezh/")]
    HomeAndGardenBuildingRepairSuppliesFastenersOther,

    /// <summary>Refers to OLX's «Кирпич / бетон / пеноблоки» category.</summary>
    [EnumDisplayName("Bricks, concrete and foam blocks")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocks,

    /// <summary>Refers to OLX's «Кирпич» category.</summary>
    [EnumDisplayName("Bricks")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/bricks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksBricks,

    /// <summary>Refers to OLX's «Цемент и сухие смеси» category.</summary>
    [EnumDisplayName("Cement and dry mixes")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/cement_and_dry_mix/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksCementDryMixes,

    /// <summary>Refers to OLX's «Бетон и бетонные изделия» category.</summary>
    [EnumDisplayName("Concrete and concrete products")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/concrete_and_concrete_products/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksConcreteProducts,

    /// <summary>Refers to OLX's «Пеноблоки и газоблоки» category.</summary>
    [EnumDisplayName("Foam and aerated concrete blocks")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/foam_and_aerated_blocks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksFoamGasBlocks,

    /// <summary>Refers to OLX's «Шлакоблоки» category.</summary>
    [EnumDisplayName("Cinder blocks")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/cinder_blocks/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksCinderBlocks,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/others_cement_bricks_etc/")]
    HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksOther,

    /// <summary>Refers to OLX's «Сетки и армирующие материалы» category.</summary>
    [EnumDisplayName("Meshes and reinforcement materials")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/meshes_and_reinforcing_materials/")]
    HomeAndGardenBuildingRepairSuppliesMeshesReinforcement,

    /// <summary>Refers to OLX's «Пластики / поликарбонат / листовые материалы» category.</summary>
    [EnumDisplayName("Plastics, polycarbonate and sheet materials")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/plastics_polycarbonate_and_sheet_materials/")]
    HomeAndGardenBuildingRepairSuppliesPlasticsPolycarbonateSheets,

    /// <summary>Refers to OLX's «Прочие стройматериалы» category.</summary>
    [EnumDisplayName("Other building materials")]
    [EnumRoute("/dom-i-sad/tovari-dlya-stroitelstva-remonta/prochie-stroymaterialy/")]
    HomeAndGardenBuildingRepairSuppliesOtherBuildingMaterials,

    /// <summary>Refers to OLX's «Инструменты» category.</summary>
    [EnumDisplayName("Tools")]
    [EnumRoute("/dom-i-sad/instrumenty/")]
    HomeAndGardenTools,

    /// <summary>Refers to OLX's «Ручной инструмент» category.</summary>
    [EnumDisplayName("Hand tools")]
    [EnumRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/")]
    HomeAndGardenToolsHandTools,

    /// <summary>Refers to OLX's «Домкраты» category.</summary>
    [EnumDisplayName("Jacks")]
    [EnumRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/jacks/")]
    HomeAndGardenToolsHandToolsJacks,

    /// <summary>Refers to OLX's «Малярные инструменты» category.</summary>
    [EnumDisplayName("Painting tools")]
    [EnumRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/painting_tools/")]
    HomeAndGardenToolsHandToolsPaintingTools,

    /// <summary>Refers to OLX's «Наборы инструментов» category.</summary>
    [EnumDisplayName("Tool sets")]
    [EnumRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/tool_sets/")]
    HomeAndGardenToolsHandToolsToolSets,

    /// <summary>Refers to OLX's «Столярно-слесарные инструменты» category.</summary>
    [EnumDisplayName("Carpentry and metalworking tools")]
    [EnumRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/carpentry_and_locksmith_tools/")]
    HomeAndGardenToolsHandToolsCarpentryMetalworkTools,

    /// <summary>Refers to OLX's «Ударно-рычажные инструменты» category.</summary>
    [EnumDisplayName("Striking and lever tools")]
    [EnumRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/impact_and_lever_tools/")]
    HomeAndGardenToolsHandToolsStrikingLeverTools,

    /// <summary>Refers to OLX's «Режущие инструменты» category.</summary>
    [EnumDisplayName("Cutting tools")]
    [EnumRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/cutting_tools/")]
    HomeAndGardenToolsHandToolsCuttingTools,

    /// <summary>Refers to OLX's «Шарнирно-губцевый инструмент» category.</summary>
    [EnumDisplayName("Pliers and hinged-jaw tools")]
    [EnumRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/pliers_and_joint_tools/")]
    HomeAndGardenToolsHandToolsPliersTools,

    /// <summary>Refers to OLX's «Электромонтажные инструменты» category.</summary>
    [EnumDisplayName("Electrical installation tools")]
    [EnumRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/electrical_installation_tools/")]
    HomeAndGardenToolsHandToolsElectricalTools,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/instrumenty/ruchnoy-instrument/others_ruchnoy_tool/")]
    HomeAndGardenToolsHandToolsOther,

    /// <summary>Refers to OLX's «Бензоинструмент» category.</summary>
    [EnumDisplayName("Gasoline-powered tools")]
    [EnumRoute("/dom-i-sad/instrumenty/benzoinstrument/")]
    HomeAndGardenToolsPetrolTools,

    /// <summary>Refers to OLX's «Электроинструмент» category.</summary>
    [EnumDisplayName("Power tools")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/")]
    HomeAndGardenToolsPowerTools,

    /// <summary>Refers to OLX's «Гайковёрты» category.</summary>
    [EnumDisplayName("Impact wrenches")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/impact_wrenches/")]
    HomeAndGardenToolsPowerToolsImpactWrenches,

    /// <summary>Refers to OLX's «Дрели и шуруповёрты» category.</summary>
    [EnumDisplayName("Drills and screwdrivers")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/drills_and_screwdrivers/")]
    HomeAndGardenToolsPowerToolsDrillsScrewdrivers,

    /// <summary>Refers to OLX's «Болгарки (УШМ)» category.</summary>
    [EnumDisplayName("Angle grinders")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/angle_grinders/")]
    HomeAndGardenToolsPowerToolsAngleGrinders,

    /// <summary>Refers to OLX's «Перфораторы» category.</summary>
    [EnumDisplayName("Rotary hammers")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/rotary_hammers/")]
    HomeAndGardenToolsPowerToolsRotaryHammers,

    /// <summary>Refers to OLX's «Пилы» category.</summary>
    [EnumDisplayName("Saws")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/saws/")]
    HomeAndGardenToolsPowerToolsSaws,

    /// <summary>Refers to OLX's «Отбойные молотки» category.</summary>
    [EnumDisplayName("Jackhammers")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/jackhammers/")]
    HomeAndGardenToolsPowerToolsJackhammers,

    /// <summary>Refers to OLX's «Плиткорезы» category.</summary>
    [EnumDisplayName("Tile cutters")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/tile_cutters/")]
    HomeAndGardenToolsPowerToolsTileCutters,

    /// <summary>Refers to OLX's «Строительные пылесосы» category.</summary>
    [EnumDisplayName("Construction vacuum cleaners")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/construction_vacuum_cleaners/")]
    HomeAndGardenToolsPowerToolsConstructionVacuums,

    /// <summary>Refers to OLX's «Строительные миксеры» category.</summary>
    [EnumDisplayName("Construction mixers")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/construction_mixers/")]
    HomeAndGardenToolsPowerToolsConstructionMixers,

    /// <summary>Refers to OLX's «Строительные фены» category.</summary>
    [EnumDisplayName("Heat guns")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/heat_guns/")]
    HomeAndGardenToolsPowerToolsHeatGuns,

    /// <summary>Refers to OLX's «Фрезеры» category.</summary>
    [EnumDisplayName("Routers")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/routers/")]
    HomeAndGardenToolsPowerToolsRoutersMilling,

    /// <summary>Refers to OLX's «Запчасти и комплектующие» category.</summary>
    [EnumDisplayName("Parts and components")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/spare_parts_and_accessories_electro/")]
    HomeAndGardenToolsPowerToolsPartsAndComponents,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/instrumenty/elektroinstrument/others_electrotools/")]
    HomeAndGardenToolsPowerToolsOther,

    /// <summary>Refers to OLX's «Пневмоинструмент» category.</summary>
    [EnumDisplayName("Pneumatic tools")]
    [EnumRoute("/dom-i-sad/instrumenty/pnevmoinstrument/")]
    HomeAndGardenToolsPneumaticTools,

    /// <summary>Refers to OLX's «Измерительные инструменты» category.</summary>
    [EnumDisplayName("Measuring tools")]
    [EnumRoute("/dom-i-sad/instrumenty/measuring_tools/")]
    HomeAndGardenToolsMeasuringTools,

    /// <summary>Refers to OLX's «Сварочное оборудование» category.</summary>
    [EnumDisplayName("Welding equipment")]
    [EnumRoute("/dom-i-sad/instrumenty/welding_equipment/")]
    HomeAndGardenToolsWeldingEquipment,

    /// <summary>Refers to OLX's «Прочий инструмент» category.</summary>
    [EnumDisplayName("Other tools")]
    [EnumRoute("/dom-i-sad/instrumenty/prochiy-instrument/")]
    HomeAndGardenToolsOtherTools,

    /// <summary>Refers to OLX's «Комнатные растения» category.</summary>
    [EnumDisplayName("Houseplants")]
    [EnumRoute("/dom-i-sad/komnatnye-rasteniya/")]
    HomeAndGardenHouseplants,

    /// <summary>Refers to OLX's «Пальмы и фикусы» category.</summary>
    [EnumDisplayName("Palms and ficuses")]
    [EnumRoute("/dom-i-sad/komnatnye-rasteniya/palms_and_ficus/")]
    HomeAndGardenHouseplantsPalmsFicuses,

    /// <summary>Refers to OLX's «Кактусы и суккуленты» category.</summary>
    [EnumDisplayName("Cacti and succulents")]
    [EnumRoute("/dom-i-sad/komnatnye-rasteniya/cacti_and_succulents/")]
    HomeAndGardenHouseplantsCactiSucculents,

    /// <summary>Refers to OLX's «Монстеры» category.</summary>
    [EnumDisplayName("Monsteras")]
    [EnumRoute("/dom-i-sad/komnatnye-rasteniya/monsteras/")]
    HomeAndGardenHouseplantsMonsteras,

    /// <summary>Refers to OLX's «Орхидеи» category.</summary>
    [EnumDisplayName("Orchids")]
    [EnumRoute("/dom-i-sad/komnatnye-rasteniya/orchids/")]
    HomeAndGardenHouseplantsOrchids,

    /// <summary>Refers to OLX's «Денежное дерево» category.</summary>
    [EnumDisplayName("Money tree")]
    [EnumRoute("/dom-i-sad/komnatnye-rasteniya/money_tree/")]
    HomeAndGardenHouseplantsMoneyTree,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/komnatnye-rasteniya/others_komnatnye_rasteniya/")]
    HomeAndGardenHouseplantsOther,

    /// <summary>Refers to OLX's «Посуда / кухонная утварь» category.</summary>
    [EnumDisplayName("Dishes and kitchen utensils")]
    [EnumRoute("/dom-i-sad/posuda-kuhonnaya-utvar/")]
    HomeAndGardenTablewareKitchenware,

    /// <summary>Refers to OLX's «Кухонная посуда» category.</summary>
    [EnumDisplayName("Cookware")]
    [EnumRoute("/dom-i-sad/posuda-kuhonnaya-utvar/kitchen_cookware/")]
    HomeAndGardenTablewareKitchenwareCookware,

    /// <summary>Refers to OLX's «Столовая посуда» category.</summary>
    [EnumDisplayName("Tableware")]
    [EnumRoute("/dom-i-sad/posuda-kuhonnaya-utvar/dining_tableware/")]
    HomeAndGardenTablewareKitchenwareTableware,

    /// <summary>Refers to OLX's «Кухонные аксессуары» category.</summary>
    [EnumDisplayName("Kitchen accessories")]
    [EnumRoute("/dom-i-sad/posuda-kuhonnaya-utvar/kitchen_accessories/")]
    HomeAndGardenTablewareKitchenwareKitchenAccessories,

    /// <summary>Refers to OLX's «Одноразовая посуда» category.</summary>
    [EnumDisplayName("Disposable tableware")]
    [EnumRoute("/dom-i-sad/posuda-kuhonnaya-utvar/disposable_tableware/")]
    HomeAndGardenTablewareKitchenwareDisposableTableware,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/posuda-kuhonnaya-utvar/others_posuda_utvar/")]
    HomeAndGardenTablewareKitchenwareOther,

    /// <summary>Refers to OLX's «Садовый инвентарь» category.</summary>
    [EnumDisplayName("Garden tools")]
    [EnumRoute("/dom-i-sad/sadovyy-inventar/")]
    HomeAndGardenGardenTools,

    /// <summary>Refers to OLX's «Садовые зонты и тенты от солнца» category.</summary>
    [EnumDisplayName("Garden umbrellas and sun awnings")]
    [EnumRoute("/dom-i-sad/sadovyy-inventar/garden_umbrellas_and_sun_canopies/")]
    HomeAndGardenGardenToolsGardenUmbrellasAwnings,

    /// <summary>Refers to OLX's «Стремянки и лестницы» category.</summary>
    [EnumDisplayName("Stepladders and ladders")]
    [EnumRoute("/dom-i-sad/sadovyy-inventar/step_ladders_and_ladders/")]
    HomeAndGardenGardenToolsStepladdersLadders,

    /// <summary>Refers to OLX's «Газонокосилки» category.</summary>
    [EnumDisplayName("Lawn mowers")]
    [EnumRoute("/dom-i-sad/sadovyy-inventar/lawn_mowers/")]
    HomeAndGardenGardenToolsLawnMowers,

    /// <summary>Refers to OLX's «Шланги для полива» category.</summary>
    [EnumDisplayName("Watering hoses")]
    [EnumRoute("/dom-i-sad/sadovyy-inventar/watering_hoses/")]
    HomeAndGardenGardenToolsGardenHoses,

    /// <summary>Refers to OLX's «Насосы» category.</summary>
    [EnumDisplayName("Pumps")]
    [EnumRoute("/dom-i-sad/sadovyy-inventar/pumps/")]
    HomeAndGardenGardenToolsPumps,

    /// <summary>Refers to OLX's «Опрыскиватели» category.</summary>
    [EnumDisplayName("Sprayers")]
    [EnumRoute("/dom-i-sad/sadovyy-inventar/sprayers/")]
    HomeAndGardenGardenToolsSprayers,

    /// <summary>Refers to OLX's «Мангалы и грили» category.</summary>
    [EnumDisplayName("Barbecues and grills")]
    [EnumRoute("/dom-i-sad/sadovyy-inventar/barbecues_and_grills/")]
    HomeAndGardenGardenToolsGrillsBarbecues,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/sadovyy-inventar/others_garden_inventory/")]
    HomeAndGardenGardenToolsOther,

    /// <summary>Refers to OLX's «Хозяйственный инвентарь / бытовая химия» category.</summary>
    [EnumDisplayName("Household goods and chemicals")]
    [EnumRoute("/dom-i-sad/hozyaystvennyy-inventar/")]
    HomeAndGardenHouseholdGoodsChemicals,

    /// <summary>Refers to OLX's «Для уборки» category.</summary>
    [EnumDisplayName("For cleaning")]
    [EnumRoute("/dom-i-sad/hozyaystvennyy-inventar/cleaning_supplies/")]
    HomeAndGardenHouseholdGoodsChemicalsCleaningSupplies,

    /// <summary>Refers to OLX's «Для стирки и сушки» category.</summary>
    [EnumDisplayName("For washing and drying")]
    [EnumRoute("/dom-i-sad/hozyaystvennyy-inventar/laundry_and_drying/")]
    HomeAndGardenHouseholdGoodsChemicalsLaundryDrying,

    /// <summary>Refers to OLX's «Для бассейнов» category.</summary>
    [EnumDisplayName("For pools")]
    [EnumRoute("/dom-i-sad/hozyaystvennyy-inventar/for_pools/")]
    HomeAndGardenHouseholdGoodsChemicalsForPools,

    /// <summary>Refers to OLX's «Контейнеры и ёмкости» category.</summary>
    [EnumDisplayName("Containers and tanks")]
    [EnumRoute("/dom-i-sad/hozyaystvennyy-inventar/containers_and_storage/")]
    HomeAndGardenHouseholdGoodsChemicalsContainersTanks,

    /// <summary>Refers to OLX's «Освежители и дезинфекция» category.</summary>
    [EnumDisplayName("Air fresheners and disinfection")]
    [EnumRoute("/dom-i-sad/hozyaystvennyy-inventar/air_fresheners_and_disinfectants/")]
    HomeAndGardenHouseholdGoodsChemicalsAirFreshenersDisinfection,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/hozyaystvennyy-inventar/others_xoz_inventory/")]
    HomeAndGardenHouseholdGoodsChemicalsOther,

    /// <summary>Refers to OLX's «Канцтовары / расходные материалы» category.</summary>
    [EnumDisplayName("Stationery and consumables")]
    [EnumRoute("/dom-i-sad/kantstovary-rashodnye-materialy/")]
    HomeAndGardenStationeryConsumables,

    /// <summary>Refers to OLX's «Письменные принадлежности» category.</summary>
    [EnumDisplayName("Writing supplies")]
    [EnumRoute("/dom-i-sad/kantstovary-rashodnye-materialy/writing_supplies/")]
    HomeAndGardenStationeryConsumablesWritingSupplies,

    /// <summary>Refers to OLX's «Бумажная продукция» category.</summary>
    [EnumDisplayName("Paper products")]
    [EnumRoute("/dom-i-sad/kantstovary-rashodnye-materialy/paper_products/")]
    HomeAndGardenStationeryConsumablesPaperProducts,

    /// <summary>Refers to OLX's «Офисные принадлежности» category.</summary>
    [EnumDisplayName("Office supplies")]
    [EnumRoute("/dom-i-sad/kantstovary-rashodnye-materialy/office_supplies/")]
    HomeAndGardenStationeryConsumablesOfficeSupplies,

    /// <summary>Refers to OLX's «Расходные материалы» category.</summary>
    [EnumDisplayName("Consumables")]
    [EnumRoute("/dom-i-sad/kantstovary-rashodnye-materialy/consumables/")]
    HomeAndGardenStationeryConsumablesConsumables,

    /// <summary>Refers to OLX's «Творчество и хобби» category.</summary>
    [EnumDisplayName("Crafts and hobbies")]
    [EnumRoute("/dom-i-sad/kantstovary-rashodnye-materialy/arts_and_crafts/")]
    HomeAndGardenStationeryConsumablesArtsAndHobbies,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/kantstovary-rashodnye-materialy/others_stationery/")]
    HomeAndGardenStationeryConsumablesOther,

    /// <summary>Refers to OLX's «Продукты питания / Напитки» category.</summary>
    [EnumDisplayName("Food and drinks")]
    [EnumRoute("/dom-i-sad/produkty-pitaniya-napitki/")]
    HomeAndGardenFoodDrinks,

    /// <summary>Refers to OLX's «Чай, кофе, какао» category.</summary>
    [EnumDisplayName("Tea, coffee and cocoa")]
    [EnumRoute("/dom-i-sad/produkty-pitaniya-napitki/tea_coffee_cocoa/")]
    HomeAndGardenFoodDrinksTeaCoffeeCocoa,

    /// <summary>Refers to OLX's «Напитки» category.</summary>
    [EnumDisplayName("Drinks")]
    [EnumRoute("/dom-i-sad/produkty-pitaniya-napitki/beverages/")]
    HomeAndGardenFoodDrinksDrinks,

    /// <summary>Refers to OLX's «Кондитерские изделия» category.</summary>
    [EnumDisplayName("Confectionery")]
    [EnumRoute("/dom-i-sad/produkty-pitaniya-napitki/confectionery/")]
    HomeAndGardenFoodDrinksConfectionery,

    /// <summary>Refers to OLX's «Мёд» category.</summary>
    [EnumDisplayName("Honey")]
    [EnumRoute("/dom-i-sad/produkty-pitaniya-napitki/honey/")]
    HomeAndGardenFoodDrinksHoney,

    /// <summary>Refers to OLX's «Бакалея» category.</summary>
    [EnumDisplayName("Pantry staples")]
    [EnumRoute("/dom-i-sad/produkty-pitaniya-napitki/groceries/")]
    HomeAndGardenFoodDrinksGroceries,

    /// <summary>Refers to OLX's «Овощи и зелень» category.</summary>
    [EnumDisplayName("Vegetables and fresh herbs")]
    [EnumRoute("/dom-i-sad/produkty-pitaniya-napitki/vegetables_and_greens/")]
    HomeAndGardenFoodDrinksVegetablesGreens,

    /// <summary>Refers to OLX's «Молочные продукты, сыры, яйца» category.</summary>
    [EnumDisplayName("Dairy, cheese and eggs")]
    [EnumRoute("/dom-i-sad/produkty-pitaniya-napitki/dairy_cheese_and_eggs/")]
    HomeAndGardenFoodDrinksDairyCheeseEggs,

    /// <summary>Refers to OLX's «Фрукты и ягоды» category.</summary>
    [EnumDisplayName("Fruits and berries")]
    [EnumRoute("/dom-i-sad/produkty-pitaniya-napitki/fruits_and_berries/")]
    HomeAndGardenFoodDrinksFruitsBerries,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/dom-i-sad/produkty-pitaniya-napitki/others_food_drinks/")]
    HomeAndGardenFoodDrinksOther,

    /// <summary>Refers to OLX's «Бассейны» category.</summary>
    [EnumDisplayName("Pools")]
    [EnumRoute("/dom-i-sad/pools/")]
    HomeAndGardenPools,

    /// <summary>Refers to OLX's «Прочие товары для дома» category.</summary>
    [EnumDisplayName("Other home goods")]
    [EnumRoute("/dom-i-sad/prochie-tovary-dlya-doma/")]
    HomeAndGardenOtherHomeGoods,

    /// <summary>Refers to OLX's «Бизнес и услуги» category.</summary>
    [EnumDisplayName("Business and services")]
    [EnumRoute("/uslugi/")]
    BusinessAndServices,

    /// <summary>Refers to OLX's «Авто / мото услуги» category.</summary>
    [EnumDisplayName("Auto and moto services")]
    [EnumRoute("/uslugi/avto-moto-uslugi/")]
    BusinessAndServicesAutoMotoServices,

    /// <summary>Refers to OLX's «Ремонт авто» category.</summary>
    [EnumDisplayName("Car repair")]
    [EnumRoute("/uslugi/avto-moto-uslugi/remont-avto/")]
    BusinessAndServicesAutoMotoServicesCarRepair,

    /// <summary>Refers to OLX's «Услуги автоэлектрика» category.</summary>
    [EnumDisplayName("Auto electrician services")]
    [EnumRoute("/uslugi/avto-moto-uslugi/avtoelektrik/")]
    BusinessAndServicesAutoMotoServicesAutoElectricianServices,

    /// <summary>Refers to OLX's «Кузовной ремонт / малярные работы» category.</summary>
    [EnumDisplayName("Bodywork and painting")]
    [EnumRoute("/uslugi/avto-moto-uslugi/kuzovnoy-remont-malyarka/")]
    BusinessAndServicesAutoMotoServicesBodyworkPainting,

    /// <summary>Refers to OLX's «Автомойки / химчистки / детейлинг» category.</summary>
    [EnumDisplayName("Car washes, interior cleaning and detailing")]
    [EnumRoute("/uslugi/avto-moto-uslugi/avtomoyki-himchistki/")]
    BusinessAndServicesAutoMotoServicesCarWashDetailing,

    /// <summary>Refers to OLX's «Ремонт мото / вело / электротранспорта» category.</summary>
    [EnumDisplayName("Moto, bicycle and electric vehicle repair")]
    [EnumRoute("/uslugi/avto-moto-uslugi/remont-moto-velo-elektrotransporta/")]
    BusinessAndServicesAutoMotoServicesMotoBikeEvRepair,

    /// <summary>Refers to OLX's «Другие авто / мото услуги» category.</summary>
    [EnumDisplayName("Other auto and moto services")]
    [EnumRoute("/uslugi/avto-moto-uslugi/drugoe/")]
    BusinessAndServicesAutoMotoServicesOtherAutoMotoServices,

    /// <summary>Refers to OLX's «Красота / здоровье» category.</summary>
    [EnumDisplayName("Beauty and health")]
    [EnumRoute("/uslugi/krasota-zdorove/")]
    BusinessAndServicesBeautyHealth,

    /// <summary>Refers to OLX's «Ногтевой сервис» category.</summary>
    [EnumDisplayName("Nail services")]
    [EnumRoute("/uslugi/krasota-zdorove/nogtevoy-servis/")]
    BusinessAndServicesBeautyHealthNailServices,

    /// <summary>Refers to OLX's «Уход за бровями и ресницами» category.</summary>
    [EnumDisplayName("Eyebrow and eyelash care")]
    [EnumRoute("/uslugi/krasota-zdorove/uhod-brovi-resnitsy/")]
    BusinessAndServicesBeautyHealthBrowLashCare,

    /// <summary>Refers to OLX's «Эпиляция / депиляция» category.</summary>
    [EnumDisplayName("Epilation and depilation")]
    [EnumRoute("/uslugi/krasota-zdorove/epilyatsiya-depilyatsiya/")]
    BusinessAndServicesBeautyHealthHairRemoval,

    /// <summary>Refers to OLX's «Парикмахерские услуги» category.</summary>
    [EnumDisplayName("Hairdressing services")]
    [EnumRoute("/uslugi/krasota-zdorove/parikmaher/")]
    BusinessAndServicesBeautyHealthHairdressingServices,

    /// <summary>Refers to OLX's «Сауны / бани / SPA» category.</summary>
    [EnumDisplayName("Saunas, bathhouses and spa")]
    [EnumRoute("/uslugi/krasota-zdorove/sauny-bani-spa/")]
    BusinessAndServicesBeautyHealthSaunasBathsSpa,

    /// <summary>Refers to OLX's «Услуги психолога» category.</summary>
    [EnumDisplayName("Psychologist services")]
    [EnumRoute("/uslugi/krasota-zdorove/psiholog/")]
    BusinessAndServicesBeautyHealthPsychologistServices,

    /// <summary>Refers to OLX's «Медицинские услуги / косметология» category.</summary>
    [EnumDisplayName("Medical services and cosmetology")]
    [EnumRoute("/uslugi/krasota-zdorove/meditsina-kosmetologiya/")]
    BusinessAndServicesBeautyHealthMedicalCosmetologyServices,

    /// <summary>Refers to OLX's «Тату / пирсинг» category.</summary>
    [EnumDisplayName("Tattoo and piercing")]
    [EnumRoute("/uslugi/krasota-zdorove/tatu-pirsing/")]
    BusinessAndServicesBeautyHealthTattooPiercing,

    /// <summary>Refers to OLX's «Услуги стилиста / визажиста» category.</summary>
    [EnumDisplayName("Stylist and makeup artist services")]
    [EnumRoute("/uslugi/krasota-zdorove/stilist-vizazhist/")]
    BusinessAndServicesBeautyHealthStylistMakeupServices,

    /// <summary>Refers to OLX's «Другие бьюти-услуги» category.</summary>
    [EnumDisplayName("Other beauty services")]
    [EnumRoute("/uslugi/krasota-zdorove/drugoe/")]
    BusinessAndServicesBeautyHealthOtherBeautyServices,

    /// <summary>Refers to OLX's «Уборка / вывоз мусора / дезинфекция» category.</summary>
    [EnumDisplayName("Cleaning, waste removal and disinfection")]
    [EnumRoute("/uslugi/uborka-vyvoz-musora/")]
    BusinessAndServicesCleaningWasteDisinfection,

    /// <summary>Refers to OLX's «Уборка / клининг» category.</summary>
    [EnumDisplayName("Cleaning")]
    [EnumRoute("/uslugi/uborka-vyvoz-musora/uborka-klining/")]
    BusinessAndServicesCleaningWasteDisinfectionCleaning,

    /// <summary>Refers to OLX's «Химчистка / стирка» category.</summary>
    [EnumDisplayName("Dry cleaning and laundry")]
    [EnumRoute("/uslugi/uborka-vyvoz-musora/himchistka-stirka/")]
    BusinessAndServicesCleaningWasteDisinfectionDryCleaningLaundry,

    /// <summary>Refers to OLX's «Вывоз мусора / услуги ассенизатора» category.</summary>
    [EnumDisplayName("Waste removal and sewage services")]
    [EnumRoute("/uslugi/uborka-vyvoz-musora/vyvoz-musora-assenizator/")]
    BusinessAndServicesCleaningWasteDisinfectionWasteRemovalSewageServices,

    /// <summary>Refers to OLX's «Дезинфекция / дезинсекция» category.</summary>
    [EnumDisplayName("Disinfection and pest control")]
    [EnumRoute("/uslugi/uborka-vyvoz-musora/dezinfektsiya-dezinsektsiya/")]
    BusinessAndServicesCleaningWasteDisinfectionDisinfectionPestControl,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/uslugi/uborka-vyvoz-musora/drugoe/")]
    BusinessAndServicesCleaningWasteDisinfectionOther,

    /// <summary>Refers to OLX's «Бытовые услуги» category.</summary>
    [EnumDisplayName("Household services")]
    [EnumRoute("/uslugi/bytovye-uslugi/")]
    BusinessAndServicesHouseholdServices,

    /// <summary>Refers to OLX's «Реставрация / разборка / сборка мебели» category.</summary>
    [EnumDisplayName("Furniture restoration, disassembly and assembly")]
    [EnumRoute("/uslugi/bytovye-uslugi/restavratsiya-razborka-sborka-mebeli/")]
    BusinessAndServicesHouseholdServicesFurnitureRestorationAssembly,

    /// <summary>Refers to OLX's «Изготовление ключей / вскрытие замков» category.</summary>
    [EnumDisplayName("Key cutting and lock opening")]
    [EnumRoute("/uslugi/bytovye-uslugi/izgotovlenie-klyuchey-vskrytie-zamkov/")]
    BusinessAndServicesHouseholdServicesKeyCuttingLockOpening,

    /// <summary>Refers to OLX's «Пошив / ремонт одежды / обуви» category.</summary>
    [EnumDisplayName("Tailoring and repair of clothing and shoes")]
    [EnumRoute("/uslugi/bytovye-uslugi/poshiv-remont-odezhdy-obuvi/")]
    BusinessAndServicesHouseholdServicesTailoringClothingShoeRepair,

    /// <summary>Refers to OLX's «Ремонт часов» category.</summary>
    [EnumDisplayName("Watch repair")]
    [EnumRoute("/uslugi/bytovye-uslugi/remont-chasov/")]
    BusinessAndServicesHouseholdServicesWatchRepair,

    /// <summary>Refers to OLX's «Мастер на час» category.</summary>
    [EnumDisplayName("Handyman")]
    [EnumRoute("/uslugi/bytovye-uslugi/master-na-chas/")]
    BusinessAndServicesHouseholdServicesHandyman,

    /// <summary>Refers to OLX's «Другие бытовые услуги» category.</summary>
    [EnumDisplayName("Other household services")]
    [EnumRoute("/uslugi/bytovye-uslugi/drugoe/")]
    BusinessAndServicesHouseholdServicesOtherHouseholdServices,

    /// <summary>Refers to OLX's «Услуги нянь / сиделок» category.</summary>
    [EnumDisplayName("Nanny and caregiver services")]
    [EnumRoute("/uslugi/nyani-sidelki/")]
    BusinessAndServicesNannyCaregiverServices,

    /// <summary>Refers to OLX's «Продажа оборудования» category.</summary>
    [EnumDisplayName("Equipment for sale")]
    [EnumRoute("/uslugi/oborudovanie/")]
    BusinessAndServicesEquipmentForSale,

    /// <summary>Refers to OLX's «Медицинское оборудование» category.</summary>
    [EnumDisplayName("Medical equipment")]
    [EnumRoute("/uslugi/oborudovanie/medical_equipment/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipment,

    /// <summary>Refers to OLX's «Ультразвуковое оборудование» category.</summary>
    [EnumDisplayName("Ultrasound equipment")]
    [EnumRoute("/uslugi/oborudovanie/medical_equipment/ultrasound_equipment/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentUltrasoundEquipment,

    /// <summary>Refers to OLX's «Электрофорез» category.</summary>
    [EnumDisplayName("Electrophoresis")]
    [EnumRoute("/uslugi/oborudovanie/medical_equipment/electrophoresis/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentElectrophoresis,

    /// <summary>Refers to OLX's «Медицинские кровати» category.</summary>
    [EnumDisplayName("Medical beds")]
    [EnumRoute("/uslugi/oborudovanie/medical_equipment/medical_beds/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentMedicalBeds,

    /// <summary>Refers to OLX's «Другое медицинское оборудование» category.</summary>
    [EnumDisplayName("Other medical equipment")]
    [EnumRoute("/uslugi/oborudovanie/medical_equipment/drugoe/")]
    BusinessAndServicesEquipmentForSaleMedicalEquipmentOtherMedicalEquipment,

    /// <summary>Refers to OLX's «Станки» category.</summary>
    [EnumDisplayName("Machine tools")]
    [EnumRoute("/uslugi/oborudovanie/stanki/")]
    BusinessAndServicesEquipmentForSaleMachineTools,

    /// <summary>Refers to OLX's «Генераторы и трансформаторы» category.</summary>
    [EnumDisplayName("Generators and transformers")]
    [EnumRoute("/uslugi/oborudovanie/generatory-transformatory/")]
    BusinessAndServicesEquipmentForSaleGeneratorsTransformers,

    /// <summary>Refers to OLX's «Компрессоры» category.</summary>
    [EnumDisplayName("Compressors")]
    [EnumRoute("/uslugi/oborudovanie/kompressory/")]
    BusinessAndServicesEquipmentForSaleCompressors,

    /// <summary>Refers to OLX's «Стеллажи и витрины» category.</summary>
    [EnumDisplayName("Shelving and display cases")]
    [EnumRoute("/uslugi/oborudovanie/stellazhi-vitriny/")]
    BusinessAndServicesEquipmentForSaleShelvingDisplays,

    /// <summary>Refers to OLX's «Пищевое оборудование» category.</summary>
    [EnumDisplayName("Food equipment")]
    [EnumRoute("/uslugi/oborudovanie/pishchevoe-oborudovanie/")]
    BusinessAndServicesEquipmentForSaleFoodEquipment,

    /// <summary>Refers to OLX's «Дробилки, измельчители» category.</summary>
    [EnumDisplayName("Crushers and shredders")]
    [EnumRoute("/uslugi/oborudovanie/drobilki-izmelchiteli/")]
    BusinessAndServicesEquipmentForSaleShreddersChippers,

    /// <summary>Refers to OLX's «Другое оборудование» category.</summary>
    [EnumDisplayName("Other equipment")]
    [EnumRoute("/uslugi/oborudovanie/drugoe/")]
    BusinessAndServicesEquipmentForSaleOtherEquipment,

    /// <summary>Refers to OLX's «Продажа бизнеса» category.</summary>
    [EnumDisplayName("Businesses for sale")]
    [EnumRoute("/uslugi/prodazha-biznesa/")]
    BusinessAndServicesBusinessForSale,

    /// <summary>Refers to OLX's «Сырьё / материалы» category.</summary>
    [EnumDisplayName("Raw materials")]
    [EnumRoute("/uslugi/syre-materialy/")]
    BusinessAndServicesRawMaterials,

    /// <summary>Refers to OLX's «Обслуживание / ремонт техники» category.</summary>
    [EnumDisplayName("Appliance servicing and repair")]
    [EnumRoute("/uslugi/obsluzhivanie-remont-tehniki/")]
    BusinessAndServicesApplianceRepair,

    /// <summary>Refers to OLX's «Ремонт и установка спутникового ТВ» category.</summary>
    [EnumDisplayName("Satellite TV repair and installation")]
    [EnumRoute("/uslugi/obsluzhivanie-remont-tehniki/remont-i-ustanovka-sputnikovogo-tv/")]
    BusinessAndServicesApplianceRepairSatelliteTvRepairInstall,

    /// <summary>Refers to OLX's «Бытовая техника» category.</summary>
    [EnumDisplayName("Home appliances")]
    [EnumRoute("/uslugi/obsluzhivanie-remont-tehniki/bytovaya-tehnika/")]
    BusinessAndServicesApplianceRepairHomeAppliances,

    /// <summary>Refers to OLX's «Мобильные телефоны / планшеты» category.</summary>
    [EnumDisplayName("Mobile phones and tablets")]
    [EnumRoute("/uslugi/obsluzhivanie-remont-tehniki/mobilnye-ustroystva-telefoniya/")]
    BusinessAndServicesApplianceRepairMobilePhonesTablets,

    /// <summary>Refers to OLX's «Ноутбуки / компьютерная техника» category.</summary>
    [EnumDisplayName("Laptops and computer equipment")]
    [EnumRoute("/uslugi/obsluzhivanie-remont-tehniki/kompyuternaya-tehnika-igrovye-pristavki/")]
    BusinessAndServicesApplianceRepairLaptopsComputers,

    /// <summary>Refers to OLX's «Фото / видео / аудио техника» category.</summary>
    [EnumDisplayName("Photo, video and audio equipment")]
    [EnumRoute("/uslugi/obsluzhivanie-remont-tehniki/foto-video-audio-tehnika/")]
    BusinessAndServicesApplianceRepairPhotoVideoAudioEquipment,

    /// <summary>Refers to OLX's «Климатическая техника» category.</summary>
    [EnumDisplayName("Climate control equipment")]
    [EnumRoute("/uslugi/obsluzhivanie-remont-tehniki/klimaticheskaya-tehnika/")]
    BusinessAndServicesApplianceRepairClimateEquipment,

    /// <summary>Refers to OLX's «Ремонт другой техники» category.</summary>
    [EnumDisplayName("Repair of other equipment")]
    [EnumRoute("/uslugi/obsluzhivanie-remont-tehniki/postavka-remont-obsluzhivanie-oborudovaniya/")]
    BusinessAndServicesApplianceRepairOtherEquipmentRepair,

    /// <summary>Refers to OLX's «Игровые приставки» category.</summary>
    [EnumDisplayName("Game consoles")]
    [EnumRoute("/uslugi/obsluzhivanie-remont-tehniki/igrovye-pristavki/")]
    BusinessAndServicesApplianceRepairGameConsoles,

    /// <summary>Refers to OLX's «Перевозки / аренда транспорта» category.</summary>
    [EnumDisplayName("Transportation and vehicle rental")]
    [EnumRoute("/uslugi/perevozki-arenda-transporta/")]
    BusinessAndServicesTransportVehicleRental,

    /// <summary>Refers to OLX's «Прокат авто» category.</summary>
    [EnumDisplayName("Car rental")]
    [EnumRoute("/uslugi/perevozki-arenda-transporta/prokat-avto/")]
    BusinessAndServicesTransportVehicleRentalCarRental,

    /// <summary>Refers to OLX's «Прокат спецтехники» category.</summary>
    [EnumDisplayName("Heavy equipment rental")]
    [EnumRoute("/uslugi/perevozki-arenda-transporta/prokat-spetstehniki/")]
    BusinessAndServicesTransportVehicleRentalSpecialMachineryRental,

    /// <summary>Refers to OLX's «Грузоперевозки» category.</summary>
    [EnumDisplayName("Freight transportation")]
    [EnumRoute("/uslugi/perevozki-arenda-transporta/gruzoperevozki/")]
    BusinessAndServicesTransportVehicleRentalFreightTransport,

    /// <summary>Refers to OLX's «Пассажирские перевозки» category.</summary>
    [EnumDisplayName("Passenger transportation")]
    [EnumRoute("/uslugi/perevozki-arenda-transporta/passazhirskie-perevozki/")]
    BusinessAndServicesTransportVehicleRentalPassengerTransport,

    /// <summary>Refers to OLX's «Услуги эвакуатора» category.</summary>
    [EnumDisplayName("Tow truck services")]
    [EnumRoute("/uslugi/perevozki-arenda-transporta/evakuator/")]
    BusinessAndServicesTransportVehicleRentalTowTruckServices,

    /// <summary>Refers to OLX's «Услуги грузчиков» category.</summary>
    [EnumDisplayName("Mover services")]
    [EnumRoute("/uslugi/perevozki-arenda-transporta/gruzchiki/")]
    BusinessAndServicesTransportVehicleRentalMoversServices,

    /// <summary>Refers to OLX's «Такси / трансфер» category.</summary>
    [EnumDisplayName("Taxi and transfer")]
    [EnumRoute("/uslugi/perevozki-arenda-transporta/taksi-transfer/")]
    BusinessAndServicesTransportVehicleRentalTaxiTransfer,

    /// <summary>Refers to OLX's «Трезвый водитель / перегон» category.</summary>
    [EnumDisplayName("Designated driver and vehicle delivery")]
    [EnumRoute("/uslugi/perevozki-arenda-transporta/trezviy-voditel-peregon/")]
    BusinessAndServicesTransportVehicleRentalSoberDriverCarDelivery,

    /// <summary>Refers to OLX's «Другие транспортные услуги» category.</summary>
    [EnumDisplayName("Other transport services")]
    [EnumRoute("/uslugi/perevozki-arenda-transporta/drugoe/")]
    BusinessAndServicesTransportVehicleRentalOtherTransportServices,

    /// <summary>Refers to OLX's «Прокат товаров» category.</summary>
    [EnumDisplayName("Goods rental")]
    [EnumRoute("/uslugi/prokat-tovarov/")]
    BusinessAndServicesGoodsRental,

    /// <summary>Refers to OLX's «Прокат инструментов и оборудования» category.</summary>
    [EnumDisplayName("Tool and equipment rental")]
    [EnumRoute("/uslugi/prokat-tovarov/instrument-oborudovaniye/")]
    BusinessAndServicesGoodsRentalToolEquipmentRental,

    /// <summary>Refers to OLX's «Прокат одежды» category.</summary>
    [EnumDisplayName("Clothing rental")]
    [EnumRoute("/uslugi/prokat-tovarov/odezhda/")]
    BusinessAndServicesGoodsRentalClothingRental,

    /// <summary>Refers to OLX's «Прокат электроники» category.</summary>
    [EnumDisplayName("Electronics rental")]
    [EnumRoute("/uslugi/prokat-tovarov/elektronika/")]
    BusinessAndServicesGoodsRentalElectronicsRental,

    /// <summary>Refers to OLX's «Прокат товаров для мероприятий» category.</summary>
    [EnumDisplayName("Event goods rental")]
    [EnumRoute("/uslugi/prokat-tovarov/tovary-dlya-meropriyatiy/")]
    BusinessAndServicesGoodsRentalEventGoodsRental,

    /// <summary>Refers to OLX's «Прокат прочих товаров» category.</summary>
    [EnumDisplayName("Other goods rental")]
    [EnumRoute("/uslugi/prokat-tovarov/drugoe/")]
    BusinessAndServicesGoodsRentalOtherGoodsRental,

    /// <summary>Refers to OLX's «Строительство / ремонт / отделка» category.</summary>
    [EnumDisplayName("Construction, repair and finishing")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/")]
    BusinessAndServicesConstructionRepairFinishing,

    /// <summary>Refers to OLX's «Cтроительные услуги» category.</summary>
    [EnumDisplayName("Construction services")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServices,

    /// <summary>Refers to OLX's «Строительство под ключ» category.</summary>
    [EnumDisplayName("Turnkey construction")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/pod-klyuch/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesTurnkeyConstruction,

    /// <summary>Refers to OLX's «Стяжка пола» category.</summary>
    [EnumDisplayName("Floor screed")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/styazhka-pola/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesFloorScreed,

    /// <summary>Refers to OLX's «Сварочные работы» category.</summary>
    [EnumDisplayName("Welding work")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/svarochnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesWeldingWorks,

    /// <summary>Refers to OLX's «Земляные работы» category.</summary>
    [EnumDisplayName("Earthworks")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/zemlyanye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesEarthworks,

    /// <summary>Refers to OLX's «Кровельные работы» category.</summary>
    [EnumDisplayName("Roofing work")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/krovelnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesRoofing,

    /// <summary>Refers to OLX's «Алмазное бурение / резка» category.</summary>
    [EnumDisplayName("Diamond drilling and cutting")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/almaznoe-burenie-rezka/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesDiamondDrillingCutting,

    /// <summary>Refers to OLX's «Фундаментные работы» category.</summary>
    [EnumDisplayName("Foundation work")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/fundamentnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesFoundationWorks,

    /// <summary>Refers to OLX's «Асфальтирование» category.</summary>
    [EnumDisplayName("Asphalting")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/asfaltirovanie/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesAsphalting,

    /// <summary>Refers to OLX's «Кладочные работы» category.</summary>
    [EnumDisplayName("Masonry work")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/kladochnye-raboty/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesMasonry,

    /// <summary>Refers to OLX's «Другие строительные услуги» category.</summary>
    [EnumDisplayName("Other construction services")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/drugoe_1/")]
    BusinessAndServicesConstructionRepairFinishingConstructionServicesOtherConstructionServices,

    /// <summary>Refers to OLX's «Архитектура / дизайн» category.</summary>
    [EnumDisplayName("Architecture and design")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/dizayn-arhitektura/")]
    BusinessAndServicesConstructionRepairFinishingArchitectureDesign,

    /// <summary>Refers to OLX's «Отделка / ремонт» category.</summary>
    [EnumDisplayName("Finishing and renovation")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/otdelka-remont/")]
    BusinessAndServicesConstructionRepairFinishingFinishingRenovation,

    /// <summary>Refers to OLX's «Изготовление / монтаж окон, дверей, балконов» category.</summary>
    [EnumDisplayName("Manufacture and installation of windows, doors and balconies")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/okna-dveri-balkony/")]
    BusinessAndServicesConstructionRepairFinishingWindowsDoorsBalconiesInstall,

    /// <summary>Refers to OLX's «Сантехника / коммуникации / отопление» category.</summary>
    [EnumDisplayName("Plumbing, utilities and heating")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/santehnika-kommunikatsii/")]
    BusinessAndServicesConstructionRepairFinishingPlumbingUtilitiesHeating,

    /// <summary>Refers to OLX's «Вентиляция / кондиционирование» category.</summary>
    [EnumDisplayName("Ventilation and air conditioning")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/ventilyatsiya-konditsionirovanie/")]
    BusinessAndServicesConstructionRepairFinishingVentilationAirConditioning,

    /// <summary>Refers to OLX's «Электрика / электромонтаж» category.</summary>
    [EnumDisplayName("Electrical work and installation")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/elektrika/")]
    BusinessAndServicesConstructionRepairFinishingElectricalInstallation,

    /// <summary>Refers to OLX's «Готовые конструкции» category.</summary>
    [EnumDisplayName("Ready-made structures")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/gotovye-konstruktsii/")]
    BusinessAndServicesConstructionRepairFinishingReadyStructures,

    /// <summary>Refers to OLX's «Другие услуги строительства и ремонта» category.</summary>
    [EnumDisplayName("Other construction and repair services")]
    [EnumRoute("/uslugi/stroitelstvo-otdelka-remont/drugoe/")]
    BusinessAndServicesConstructionRepairFinishingOtherConstructionRepairServices,

    /// <summary>Refers to OLX's «Деловые услуги / маркетинг» category.</summary>
    [EnumDisplayName("Business services and marketing")]
    [EnumRoute("/uslugi/delovye-uslugi/")]
    BusinessAndServicesBusinessServicesMarketing,

    /// <summary>Refers to OLX's «Создание сайтов / автоматизация» category.</summary>
    [EnumDisplayName("Website creation and automation")]
    [EnumRoute("/uslugi/delovye-uslugi/sozdanie-saytov-avtomatizatsiya/")]
    BusinessAndServicesBusinessServicesMarketingWebsitesAutomation,

    /// <summary>Refers to OLX's «Полиграфия / дизайн / печать» category.</summary>
    [EnumDisplayName("Print production, design and printing")]
    [EnumRoute("/uslugi/delovye-uslugi/poligrafiya-dizayn-pechat/")]
    BusinessAndServicesBusinessServicesMarketingPrintingDesign,

    /// <summary>Refers to OLX's «Наружная реклама / вывески» category.</summary>
    [EnumDisplayName("Outdoor advertising and signs")]
    [EnumRoute("/uslugi/delovye-uslugi/naruzhnaya-reklama-vyveski/")]
    BusinessAndServicesBusinessServicesMarketingOutdoorAdvertisingSigns,

    /// <summary>Refers to OLX's «Маркетинговые услуги» category.</summary>
    [EnumDisplayName("Marketing services")]
    [EnumRoute("/uslugi/delovye-uslugi/marketing/")]
    BusinessAndServicesBusinessServicesMarketingMarketingServices,

    /// <summary>Refers to OLX's «Другие деловые услуги» category.</summary>
    [EnumDisplayName("Other business services")]
    [EnumRoute("/uslugi/delovye-uslugi/drugoe/")]
    BusinessAndServicesBusinessServicesMarketingOtherBusinessServices,

    /// <summary>Refers to OLX's «Образование / курсы / репетиторство / спорт» category.</summary>
    [EnumDisplayName("Education, courses, tutoring and sports")]
    [EnumRoute("/uslugi/obrazovanie/")]
    BusinessAndServicesEducationCoursesTutoringSport,

    /// <summary>Refers to OLX's «Языковые курсы» category.</summary>
    [EnumDisplayName("Language courses")]
    [EnumRoute("/uslugi/obrazovanie/yazykovye-kursy/")]
    BusinessAndServicesEducationCoursesTutoringSportLanguageCourses,

    /// <summary>Refers to OLX's «Репетиторы» category.</summary>
    [EnumDisplayName("Tutors")]
    [EnumRoute("/uslugi/obrazovanie/repetitory/")]
    BusinessAndServicesEducationCoursesTutoringSportTutors,

    /// <summary>Refers to OLX's «IT курсы» category.</summary>
    [EnumDisplayName("IT courses")]
    [EnumRoute("/uslugi/obrazovanie/it-kursy/")]
    BusinessAndServicesEducationCoursesTutoringSportItCourses,

    /// <summary>Refers to OLX's «Уроки музыки» category.</summary>
    [EnumDisplayName("Music lessons")]
    [EnumRoute("/uslugi/obrazovanie/uroki-muzyki/")]
    BusinessAndServicesEducationCoursesTutoringSportMusicLessons,

    /// <summary>Refers to OLX's «Спортивные секции / танцы» category.</summary>
    [EnumDisplayName("Sports clubs and dance")]
    [EnumRoute("/uslugi/obrazovanie/sportivnye-sektsii-tantsy/")]
    BusinessAndServicesEducationCoursesTutoringSportSportsClassesDance,

    /// <summary>Refers to OLX's «Автошколы / автоинструкторы» category.</summary>
    [EnumDisplayName("Driving schools and instructors")]
    [EnumRoute("/uslugi/obrazovanie/avtoshkoly-avtoinstruktory/")]
    BusinessAndServicesEducationCoursesTutoringSportDrivingSchoolsInstructors,

    /// <summary>Refers to OLX's «Другие услуги образования» category.</summary>
    [EnumDisplayName("Other education services")]
    [EnumRoute("/uslugi/obrazovanie/drugoe/")]
    BusinessAndServicesEducationCoursesTutoringSportOtherEducationServices,

    /// <summary>Refers to OLX's «Бухгалтерские / финансовые услуги» category.</summary>
    [EnumDisplayName("Accounting and financial services")]
    [EnumRoute("/uslugi/finansovye-uslugi/")]
    BusinessAndServicesAccountingFinancialServices,

    /// <summary>Refers to OLX's «Услуги для животных» category.</summary>
    [EnumDisplayName("Pet services")]
    [EnumRoute("/uslugi/uslugi-dlya-zhivotnyh/")]
    BusinessAndServicesPetServices,

    /// <summary>Refers to OLX's «Услуги перевода / набор текста» category.</summary>
    [EnumDisplayName("Translation and typing services")]
    [EnumRoute("/uslugi/uslugi-perevodchikov-nabor-teksta/")]
    BusinessAndServicesTranslationTypingServices,

    /// <summary>Refers to OLX's «Организация мероприятий / фото / видео» category.</summary>
    [EnumDisplayName("Event organization, photo and video")]
    [EnumRoute("/uslugi/razvlechenie-foto-video/")]
    BusinessAndServicesEventsPhotoVideo,

    /// <summary>Refers to OLX's «Организация мероприятий» category.</summary>
    [EnumDisplayName("Event organization")]
    [EnumRoute("/uslugi/razvlechenie-foto-video/organizatsiya-meropriyatiy/")]
    BusinessAndServicesEventsPhotoVideoEventOrganization,

    /// <summary>Refers to OLX's «Фото / видео услуги» category.</summary>
    [EnumDisplayName("Photo and video services")]
    [EnumRoute("/uslugi/razvlechenie-foto-video/foto-video/")]
    BusinessAndServicesEventsPhotoVideoPhotoVideoServices,

    /// <summary>Refers to OLX's «Кулинарные услуги» category.</summary>
    [EnumDisplayName("Culinary services")]
    [EnumRoute("/uslugi/razvlechenie-foto-video/kulinarnye-uslugi/")]
    BusinessAndServicesEventsPhotoVideoCookingServices,

    /// <summary>Refers to OLX's «Другие услуги для мероприятий» category.</summary>
    [EnumDisplayName("Other event services")]
    [EnumRoute("/uslugi/razvlechenie-foto-video/drugoe/")]
    BusinessAndServicesEventsPhotoVideoOtherEventServices,

    /// <summary>Refers to OLX's «Туризм» category.</summary>
    [EnumDisplayName("Tourism")]
    [EnumRoute("/uslugi/turizm/")]
    BusinessAndServicesTourism,

    /// <summary>Refers to OLX's «Горящий туры / Тур пакет» category.</summary>
    [EnumDisplayName("Last-minute tours and tour packages")]
    [EnumRoute("/uslugi/turizm/goryashchiy-tury-pakety/")]
    BusinessAndServicesTourismLastMinuteToursPackages,

    /// <summary>Refers to OLX's «Внутренний туризм» category.</summary>
    [EnumDisplayName("Domestic tourism")]
    [EnumRoute("/uslugi/turizm/vnutrenniy-turizm/")]
    BusinessAndServicesTourismDomesticTourism,

    /// <summary>Refers to OLX's «Оформление виз / иммиграция» category.</summary>
    [EnumDisplayName("Visa processing and immigration")]
    [EnumRoute("/uslugi/turizm/vizy-immigratsiya/")]
    BusinessAndServicesTourismVisaImmigrationServices,

    /// <summary>Refers to OLX's «Гиды / экскурсоводы» category.</summary>
    [EnumDisplayName("Guides and tour guides")]
    [EnumRoute("/uslugi/turizm/gidy-ekskursovody/")]
    BusinessAndServicesTourismTourGuides,

    /// <summary>Refers to OLX's «Паломничество» category.</summary>
    [EnumDisplayName("Pilgrimage")]
    [EnumRoute("/uslugi/turizm/palomnichestvo/")]
    BusinessAndServicesTourismPilgrimage,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/uslugi/turizm/drugoe/")]
    BusinessAndServicesTourismOther,

    /// <summary>Refers to OLX's «Юридические услуги» category.</summary>
    [EnumDisplayName("Legal services")]
    [EnumRoute("/uslugi/yuridicheskie-uslugi/")]
    BusinessAndServicesLegalServices,

    /// <summary>Refers to OLX's «Доставка еды» category.</summary>
    [EnumDisplayName("Food delivery")]
    [EnumRoute("/uslugi/dostavka-edy/")]
    BusinessAndServicesFoodDelivery,

    /// <summary>Refers to OLX's «Спортивные комплексы» category.</summary>
    [EnumDisplayName("Sports complexes")]
    [EnumRoute("/uslugi/sportivnye-kompleksy/")]
    BusinessAndServicesSportsComplexes,

    /// <summary>Refers to OLX's «Прочие услуги» category.</summary>
    [EnumDisplayName("Other services")]
    [EnumRoute("/uslugi/prochie-usligi/")]
    BusinessAndServicesOtherServices,

    /// <summary>Refers to OLX's «Детский мир» category.</summary>
    [EnumDisplayName("Children's world")]
    [EnumRoute("/detskiy-mir/")]
    KidsWorld,

    /// <summary>Refers to OLX's «Детская одежда» category.</summary>
    [EnumDisplayName("Children's clothing")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/")]
    KidsWorldKidsClothing,

    /// <summary>Refers to OLX's «Одежда для мальчиков» category.</summary>
    [EnumDisplayName("Boys' clothing")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/")]
    KidsWorldKidsClothingBoysClothing,

    /// <summary>Refers to OLX's «Верхняя одежда» category.</summary>
    [EnumDisplayName("Outerwear")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/outerwear/")]
    KidsWorldKidsClothingBoysClothingOuterwear,

    /// <summary>Refers to OLX's «Брюки и шорты» category.</summary>
    [EnumDisplayName("Trousers and shorts")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/trousers_and_shorts/")]
    KidsWorldKidsClothingBoysClothingTrousersAndShorts,

    /// <summary>Refers to OLX's «Комбинезоны» category.</summary>
    [EnumDisplayName("Jumpsuits")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/jumpsuit/")]
    KidsWorldKidsClothingBoysClothingJumpsuits,

    /// <summary>Refers to OLX's «Свитеры и толстовки» category.</summary>
    [EnumDisplayName("Sweaters and sweatshirts")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/sweaters_and_hoodies/")]
    KidsWorldKidsClothingBoysClothingSweatersHoodies,

    /// <summary>Refers to OLX's «Футболки и майки» category.</summary>
    [EnumDisplayName("T-shirts and tank tops")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/t-shirts/")]
    KidsWorldKidsClothingBoysClothingTShirtsTankTops,

    /// <summary>Refers to OLX's «Рубашки» category.</summary>
    [EnumDisplayName("Shirts")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/shirts/")]
    KidsWorldKidsClothingBoysClothingShirts,

    /// <summary>Refers to OLX's «Пиджаки и костюмы» category.</summary>
    [EnumDisplayName("Blazers and suits")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/jackets_and_suits/")]
    KidsWorldKidsClothingBoysClothingBlazersSuits,

    /// <summary>Refers to OLX's «Белье и домашняя одежда» category.</summary>
    [EnumDisplayName("Underwear and loungewear")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/linen_and_home_clothes/")]
    KidsWorldKidsClothingBoysClothingUnderwearLoungewear,

    /// <summary>Refers to OLX's «Пляжная одежда» category.</summary>
    [EnumDisplayName("Beachwear")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/beachwear/")]
    KidsWorldKidsClothingBoysClothingBeachwear,

    /// <summary>Refers to OLX's «Аксессуары» category.</summary>
    [EnumDisplayName("Accessories")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/accessories/")]
    KidsWorldKidsClothingBoysClothingAccessories,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/other/")]
    KidsWorldKidsClothingBoysClothingOther,

    /// <summary>Refers to OLX's «Одежда для девочек» category.</summary>
    [EnumDisplayName("Girls' clothing")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/")]
    KidsWorldKidsClothingGirlsClothing,

    /// <summary>Refers to OLX's «Верхняя одежда» category.</summary>
    [EnumDisplayName("Outerwear")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/outerwear_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingOuterwear,

    /// <summary>Refers to OLX's «Платья и юбки» category.</summary>
    [EnumDisplayName("Dresses and skirts")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/dresses_and_trousers_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingDressesSkirts,

    /// <summary>Refers to OLX's «Брюки и шорты» category.</summary>
    [EnumDisplayName("Trousers and shorts")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/trousers_and_shortskids_girls/")]
    KidsWorldKidsClothingGirlsClothingTrousersAndShorts,

    /// <summary>Refers to OLX's «Комбинезоны» category.</summary>
    [EnumDisplayName("Jumpsuits")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/jumpsuit_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingJumpsuits,

    /// <summary>Refers to OLX's «Свитеры и толстовки» category.</summary>
    [EnumDisplayName("Sweaters and sweatshirts")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/sweaters_and_hoodies_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingSweatersHoodies,

    /// <summary>Refers to OLX's «Футболки и топы» category.</summary>
    [EnumDisplayName("T-shirts and tops")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/t-shirts_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingTShirtsTops,

    /// <summary>Refers to OLX's «Блузки и рубашки» category.</summary>
    [EnumDisplayName("Blouses and shirts")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/blouses_and_shirts_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBlousesShirts,

    /// <summary>Refers to OLX's «Пиджаки и костюмы» category.</summary>
    [EnumDisplayName("Blazers and suits")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/jackets_and_suits_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBlazersSuits,

    /// <summary>Refers to OLX's «Бельё и домашняя одежда» category.</summary>
    [EnumDisplayName("Underwear and loungewear")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/underwear_and_home_clothes_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingUnderwearAndLoungewear,

    /// <summary>Refers to OLX's «Пляжная одежда» category.</summary>
    [EnumDisplayName("Beachwear")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/beachwear_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingBeachwear,

    /// <summary>Refers to OLX's «Аксессуары» category.</summary>
    [EnumDisplayName("Accessories")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/accessories_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingAccessories,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/other_kids_girls/")]
    KidsWorldKidsClothingGirlsClothingOther,

    /// <summary>Refers to OLX's «Одежда для новорожденных» category.</summary>
    [EnumDisplayName("Newborn clothing")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/")]
    KidsWorldKidsClothingNewbornClothing,

    /// <summary>Refers to OLX's «Комбинезоны» category.</summary>
    [EnumDisplayName("Jumpsuits")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/jumpsuit_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingJumpsuits,

    /// <summary>Refers to OLX's «Комплекты» category.</summary>
    [EnumDisplayName("Sets")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/sets_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingSets,

    /// <summary>Refers to OLX's «Слипы и боди» category.</summary>
    [EnumDisplayName("Sleepsuits and bodysuits")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/slips_and_bodysuits/")]
    KidsWorldKidsClothingNewbornClothingSleepsuitsBodysuits,

    /// <summary>Refers to OLX's «Верхняя одежда» category.</summary>
    [EnumDisplayName("Outerwear")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/outerwear_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingOuterwear,

    /// <summary>Refers to OLX's «Конверт на выписку» category.</summary>
    [EnumDisplayName("Hospital discharge swaddles")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/envelope_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingNewbornSwaddleEnvelopes,

    /// <summary>Refers to OLX's «Аксессуары» category.</summary>
    [EnumDisplayName("Accessories")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/accessories_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingAccessories,

    /// <summary>Refers to OLX's «Сапоги» category.</summary>
    [EnumDisplayName("Boots")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/boots_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingHighBoots,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/other_kids_newborns/")]
    KidsWorldKidsClothingNewbornClothingOther,

    /// <summary>Refers to OLX's «Детская обувь» category.</summary>
    [EnumDisplayName("Children's shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/")]
    KidsWorldKidsShoes,

    /// <summary>Refers to OLX's «Обувь для девочек» category.</summary>
    [EnumDisplayName("Girls' shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/")]
    KidsWorldKidsShoesGirlsShoes,

    /// <summary>Refers to OLX's «Кроссовки и кеды» category.</summary>
    [EnumDisplayName("Sneakers and canvas shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sneakers_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSneakers,

    /// <summary>Refers to OLX's «Сапоги и ботинки» category.</summary>
    [EnumDisplayName("Boots and ankle boots")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/boots_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesBootsAndAnkleBoots,

    /// <summary>Refers to OLX's «Туфли и босоножки» category.</summary>
    [EnumDisplayName("Shoes and sandals")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesShoesAndSandals,

    /// <summary>Refers to OLX's «Сандалии и сланцы» category.</summary>
    [EnumDisplayName("Sandals and flip-flops")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sandals_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSandalsFlipFlops,

    /// <summary>Refers to OLX's «Спортивная обувь» category.</summary>
    [EnumDisplayName("Sports shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sport_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesSportsShoes,

    /// <summary>Refers to OLX's «Домашняя обувь» category.</summary>
    [EnumDisplayName("House shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/home_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesHomeFootwear,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/other_shoes_kids_girls/")]
    KidsWorldKidsShoesGirlsShoesOther,

    /// <summary>Refers to OLX's «Обувь для мальчиков» category.</summary>
    [EnumDisplayName("Boys' shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/")]
    KidsWorldKidsShoesBoysShoes,

    /// <summary>Refers to OLX's «Сапоги» category.</summary>
    [EnumDisplayName("Boots")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/boots_kids_boys/")]
    KidsWorldKidsShoesBoysShoesHighBoots,

    /// <summary>Refers to OLX's «Ботинки и туфли» category.</summary>
    [EnumDisplayName("Ankle boots and shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesShoesAndBoots,

    /// <summary>Refers to OLX's «Кроссовки и кеды» category.</summary>
    [EnumDisplayName("Sneakers and canvas shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sneakers_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSneakers,

    /// <summary>Refers to OLX's «Сандалии и сланцы» category.</summary>
    [EnumDisplayName("Sandals and flip-flops")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sandals_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSandalsFlipFlops,

    /// <summary>Refers to OLX's «Спортивная обувь» category.</summary>
    [EnumDisplayName("Sports shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sport_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesSportsShoes,

    /// <summary>Refers to OLX's «Домашняя обувь» category.</summary>
    [EnumDisplayName("House shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/home_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesHomeFootwear,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/other_shoes_kids_boys/")]
    KidsWorldKidsShoesBoysShoesOther,

    /// <summary>Refers to OLX's «Обувь для малышей» category.</summary>
    [EnumDisplayName("Baby shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/")]
    KidsWorldKidsShoesBabyShoes,

    /// <summary>Refers to OLX's «Сапоги» category.</summary>
    [EnumDisplayName("Boots")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/boots_kids_baby/")]
    KidsWorldKidsShoesBabyShoesHighBoots,

    /// <summary>Refers to OLX's «Ботинки» category.</summary>
    [EnumDisplayName("Ankle boots")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/shoes_kids_baby/")]
    KidsWorldKidsShoesBabyShoesBoots,

    /// <summary>Refers to OLX's «Сандалии и сланцы» category.</summary>
    [EnumDisplayName("Sandals and flip-flops")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/sandals_kids_baby/")]
    KidsWorldKidsShoesBabyShoesSandalsFlipFlops,

    /// <summary>Refers to OLX's «Кроссовки и кеды для малышей» category.</summary>
    [EnumDisplayName("Baby sneakers and canvas shoes")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/sneakers_kids_baby_shoes/")]
    KidsWorldKidsShoesBabyShoesBabySneakers,

    /// <summary>Refers to OLX's «Пинетки» category.</summary>
    [EnumDisplayName("Booties")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/pinets_kids_baby/")]
    KidsWorldKidsShoesBabyShoesBabyBooties,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/others_kids_baby_shoes/")]
    KidsWorldKidsShoesBabyShoesOther,

    /// <summary>Refers to OLX's «Детские коляски» category.</summary>
    [EnumDisplayName("Children's strollers")]
    [EnumRoute("/detskiy-mir/detskie-kolyaski/")]
    KidsWorldStrollers,

    /// <summary>Refers to OLX's «Обычные коляски» category.</summary>
    [EnumDisplayName("Regular strollers")]
    [EnumRoute("/detskiy-mir/detskie-kolyaski/simple_strollers/")]
    KidsWorldStrollersRegularStrollers,

    /// <summary>Refers to OLX's «Коляски-трансформеры» category.</summary>
    [EnumDisplayName("Convertible strollers")]
    [EnumRoute("/detskiy-mir/detskie-kolyaski/transformer_strollers/")]
    KidsWorldStrollersConvertibleStrollers,

    /// <summary>Refers to OLX's «Коляски-люльки» category.</summary>
    [EnumDisplayName("Pram strollers")]
    [EnumRoute("/detskiy-mir/detskie-kolyaski/basinnet_strollers/")]
    KidsWorldStrollersPramStrollers,

    /// <summary>Refers to OLX's «Коляски для двойни» category.</summary>
    [EnumDisplayName("Twin strollers")]
    [EnumRoute("/detskiy-mir/detskie-kolyaski/twin_strollers/")]
    KidsWorldStrollersTwinStrollers,

    /// <summary>Refers to OLX's «Аксессуары и комплектующие» category.</summary>
    [EnumDisplayName("Accessories and components")]
    [EnumRoute("/detskiy-mir/detskie-kolyaski/accessories_strollers/")]
    KidsWorldStrollersAccessoriesAndComponents,

    /// <summary>Refers to OLX's «Детские автокресла» category.</summary>
    [EnumDisplayName("Children's car seats")]
    [EnumRoute("/detskiy-mir/detskie-avtokresla/")]
    KidsWorldCarSeats,

    /// <summary>Refers to OLX's «Детская мебель» category.</summary>
    [EnumDisplayName("Children's furniture")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/")]
    KidsWorldKidsFurniture,

    /// <summary>Refers to OLX's «Манежи для детей» category.</summary>
    [EnumDisplayName("Playpens")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/manej_kids_furniture/")]
    KidsWorldKidsFurniturePlaypens,

    /// <summary>Refers to OLX's «Детские кровати и колыбели» category.</summary>
    [EnumDisplayName("Children's beds and cradles")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/cradles_kids_furniture/")]
    KidsWorldKidsFurnitureCribsCradles,

    /// <summary>Refers to OLX's «Детские столы и стулья» category.</summary>
    [EnumDisplayName("Children's tables and chairs")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/seats_chairs_kids_furniture/")]
    KidsWorldKidsFurnitureKidsTablesChairs,

    /// <summary>Refers to OLX's «Детские гарнитуры» category.</summary>
    [EnumDisplayName("Children's room sets")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/headsets_kids_furniture/")]
    KidsWorldKidsFurnitureKidsHeadsets,

    /// <summary>Refers to OLX's «Комплекты детской мебели» category.</summary>
    [EnumDisplayName("Children's furniture sets")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/complect_kids_furniture/")]
    KidsWorldKidsFurnitureKidsFurnitureSets,

    /// <summary>Refers to OLX's «Детские матрасы» category.</summary>
    [EnumDisplayName("Children's mattresses")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/mattress_kids_furniture/")]
    KidsWorldKidsFurnitureKidsMattresses,

    /// <summary>Refers to OLX's «Детские шезлонги» category.</summary>
    [EnumDisplayName("Baby bouncers")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/lounge_kids_furniture/")]
    KidsWorldKidsFurnitureBabyBouncers,

    /// <summary>Refers to OLX's «Детские шкафы» category.</summary>
    [EnumDisplayName("Children's wardrobes")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/closets_kids_furniture/")]
    KidsWorldKidsFurnitureKidsWardrobes,

    /// <summary>Refers to OLX's «Детские кресла» category.</summary>
    [EnumDisplayName("Children's armchairs")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/seats_kids_furniture/")]
    KidsWorldKidsFurnitureKidsChairs,

    /// <summary>Refers to OLX's «Детские комоды» category.</summary>
    [EnumDisplayName("Children's dressers")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/dressers_kids_furniture/")]
    KidsWorldKidsFurnitureKidsDressers,

    /// <summary>Refers to OLX's «Бортики на кровать» category.</summary>
    [EnumDisplayName("Crib bumpers")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/bumpers_kids_furniture/")]
    KidsWorldKidsFurnitureCribBumpers,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/detskaya-mebel/others_kids_furniture/")]
    KidsWorldKidsFurnitureOther,

    /// <summary>Refers to OLX's «Игрушки» category.</summary>
    [EnumDisplayName("Toys")]
    [EnumRoute("/detskiy-mir/igrushki/")]
    KidsWorldToys,

    /// <summary>Refers to OLX's «Конструкторы» category.</summary>
    [EnumDisplayName("Building sets")]
    [EnumRoute("/detskiy-mir/igrushki/constructors_toys/")]
    KidsWorldToysConstructionToys,

    /// <summary>Refers to OLX's «Куклы и аксессуары» category.</summary>
    [EnumDisplayName("Dolls and accessories")]
    [EnumRoute("/detskiy-mir/igrushki/barbie_accessories_toys/")]
    KidsWorldToysDollsAccessories,

    /// <summary>Refers to OLX's «Погремушки и прорезыватели» category.</summary>
    [EnumDisplayName("Rattles and teethers")]
    [EnumRoute("/detskiy-mir/igrushki/rattles_toys/")]
    KidsWorldToysRattlesTeethers,

    /// <summary>Refers to OLX's «Мягкие игрушки» category.</summary>
    [EnumDisplayName("Plush toys")]
    [EnumRoute("/detskiy-mir/igrushki/soft_toys/")]
    KidsWorldToysPlushToys,

    /// <summary>Refers to OLX's «Машинки и техника» category.</summary>
    [EnumDisplayName("Toy cars and vehicles")]
    [EnumRoute("/detskiy-mir/igrushki/cars_toys/")]
    KidsWorldToysToyCarsVehicles,

    /// <summary>Refers to OLX's «Товары для творчества» category.</summary>
    [EnumDisplayName("Craft supplies")]
    [EnumRoute("/detskiy-mir/igrushki/creator_toys/")]
    KidsWorldToysCraftSupplies,

    /// <summary>Refers to OLX's «Игрушечное оружие» category.</summary>
    [EnumDisplayName("Toy weapons")]
    [EnumRoute("/detskiy-mir/igrushki/weapons_toys/")]
    KidsWorldToysToyWeapons,

    /// <summary>Refers to OLX's «Игрушки для малышей (развивающие)» category.</summary>
    [EnumDisplayName("Toys for toddlers (educational)")]
    [EnumRoute("/detskiy-mir/igrushki/developing_toys/")]
    KidsWorldToysBabyToysEducational,

    /// <summary>Refers to OLX's «Пазлы и головоломки» category.</summary>
    [EnumDisplayName("Puzzles and brain teasers")]
    [EnumRoute("/detskiy-mir/igrushki/puzzles_toys/")]
    KidsWorldToysPuzzles,

    /// <summary>Refers to OLX's «Настольные игры» category.</summary>
    [EnumDisplayName("Board games")]
    [EnumRoute("/detskiy-mir/igrushki/table_toys/")]
    KidsWorldToysBoardGames,

    /// <summary>Refers to OLX's «Игровые фигурки» category.</summary>
    [EnumDisplayName("Toy figurines")]
    [EnumRoute("/detskiy-mir/igrushki/figures_toys/")]
    KidsWorldToysActionFigures,

    /// <summary>Refers to OLX's «Роботы и трансформеры» category.</summary>
    [EnumDisplayName("Robots and transformers")]
    [EnumRoute("/detskiy-mir/igrushki/robots_toys/")]
    KidsWorldToysRobotsTransformers,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/igrushki/others_toys/")]
    KidsWorldToysOther,

    /// <summary>Refers to OLX's «Детский транспорт» category.</summary>
    [EnumDisplayName("Children's transport")]
    [EnumRoute("/detskiy-mir/detskiy-transport/")]
    KidsWorldKidsTransport,

    /// <summary>Refers to OLX's «Детские самокаты» category.</summary>
    [EnumDisplayName("Children's scooters")]
    [EnumRoute("/detskiy-mir/detskiy-transport/scooters_children/")]
    KidsWorldKidsTransportKidsScooters,

    /// <summary>Refers to OLX's «Детские велосипеды и беговелы» category.</summary>
    [EnumDisplayName("Children's bicycles and balance bikes")]
    [EnumRoute("/detskiy-mir/detskiy-transport/bicycles_children/")]
    KidsWorldKidsTransportKidsBikesBalanceBikes,

    /// <summary>Refers to OLX's «Детские электромобили» category.</summary>
    [EnumDisplayName("Children's electric cars")]
    [EnumRoute("/detskiy-mir/detskiy-transport/electro_children/")]
    KidsWorldKidsTransportKidsElectricCars,

    /// <summary>Refers to OLX's «Детские ролики» category.</summary>
    [EnumDisplayName("Children's roller skates")]
    [EnumRoute("/detskiy-mir/detskiy-transport/rollers_children/")]
    KidsWorldKidsTransportKidsRollerSkates,

    /// <summary>Refers to OLX's «Детские ходунки» category.</summary>
    [EnumDisplayName("Baby walkers")]
    [EnumRoute("/detskiy-mir/detskiy-transport/walkers_children/")]
    KidsWorldKidsTransportBabyWalkers,

    /// <summary>Refers to OLX's «Запчасти и аксессуары» category.</summary>
    [EnumDisplayName("Parts and accessories")]
    [EnumRoute("/detskiy-mir/detskiy-transport/parts_children/")]
    KidsWorldKidsTransportPartsAndAccessories,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/detskiy-transport/others_children_transport/")]
    KidsWorldKidsTransportOther,

    /// <summary>Refers to OLX's «Кормление» category.</summary>
    [EnumDisplayName("Feeding")]
    [EnumRoute("/detskiy-mir/kormlenie/")]
    KidsWorldFeeding,

    /// <summary>Refers to OLX's «Детское питание» category.</summary>
    [EnumDisplayName("Baby food")]
    [EnumRoute("/detskiy-mir/kormlenie/baby_food/")]
    KidsWorldFeedingBabyFood,

    /// <summary>Refers to OLX's «Детские витамины» category.</summary>
    [EnumDisplayName("Children's vitamins")]
    [EnumRoute("/detskiy-mir/kormlenie/kids_vitamins/")]
    KidsWorldFeedingKidsVitamins,

    /// <summary>Refers to OLX's «Молокоотсосы» category.</summary>
    [EnumDisplayName("Breast pumps")]
    [EnumRoute("/detskiy-mir/kormlenie/breast_pumps/")]
    KidsWorldFeedingBreastPumps,

    /// <summary>Refers to OLX's «Детские бутылочки и соски» category.</summary>
    [EnumDisplayName("Baby bottles and pacifiers")]
    [EnumRoute("/detskiy-mir/kormlenie/baby_bottles_and_nipples/")]
    KidsWorldFeedingBabyBottlesPacifiers,

    /// <summary>Refers to OLX's «Подогреватель для бутылочек и стерилизатор» category.</summary>
    [EnumDisplayName("Bottle warmer and sterilizer")]
    [EnumRoute("/detskiy-mir/kormlenie/bottle_warmer_sterilizer/")]
    KidsWorldFeedingBottleWarmersSterilizers,

    /// <summary>Refers to OLX's «Детская посуда» category.</summary>
    [EnumDisplayName("Children's tableware")]
    [EnumRoute("/detskiy-mir/kormlenie/kids_tableware/")]
    KidsWorldFeedingKidsTableware,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/kormlenie/others_children_feeding/")]
    KidsWorldFeedingOther,

    /// <summary>Refers to OLX's «Товары для школьников» category.</summary>
    [EnumDisplayName("School supplies")]
    [EnumRoute("/detskiy-mir/tovary-dlya-shkolnikov/")]
    KidsWorldSchoolSupplies,

    /// <summary>Refers to OLX's «Школьные рюкзаки» category.</summary>
    [EnumDisplayName("School backpacks")]
    [EnumRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_backpacks/")]
    KidsWorldSchoolSuppliesSchoolBackpacks,

    /// <summary>Refers to OLX's «Школьная канцелярия» category.</summary>
    [EnumDisplayName("School stationery")]
    [EnumRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_stationery/")]
    KidsWorldSchoolSuppliesSchoolStationery,

    /// <summary>Refers to OLX's «Товары для рисования» category.</summary>
    [EnumDisplayName("Drawing supplies")]
    [EnumRoute("/detskiy-mir/tovary-dlya-shkolnikov/drawing_supplies/")]
    KidsWorldSchoolSuppliesDrawingSupplies,

    /// <summary>Refers to OLX's «Школьные учебники и учебные пособия» category.</summary>
    [EnumDisplayName("School textbooks and study aids")]
    [EnumRoute("/detskiy-mir/tovary-dlya-shkolnikov/school_textbooks_and_study_guides/")]
    KidsWorldSchoolSuppliesSchoolTextbooks,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/detskiy-mir/tovary-dlya-shkolnikov/others_goods_for_school/")]
    KidsWorldSchoolSuppliesOther,

    /// <summary>Refers to OLX's «Прочие детские товары» category.</summary>
    [EnumDisplayName("Other children's goods")]
    [EnumRoute("/detskiy-mir/prochie-detskie-tovary/")]
    KidsWorldOtherKidsGoods,

    /// <summary>Refers to OLX's «Животные» category.</summary>
    [EnumDisplayName("Animals")]
    [EnumRoute("/zhivotnye/")]
    Animals,

    /// <summary>Refers to OLX's «Собаки» category.</summary>
    [EnumDisplayName("Dogs")]
    [EnumRoute("/zhivotnye/sobaki/")]
    AnimalsDogs,

    /// <summary>Refers to OLX's «Кошки» category.</summary>
    [EnumDisplayName("Cats")]
    [EnumRoute("/zhivotnye/koshki/")]
    AnimalsCats,

    /// <summary>Refers to OLX's «Аквариумистика» category.</summary>
    [EnumDisplayName("Aquariums and fish")]
    [EnumRoute("/zhivotnye/akvariumnye-rybki/")]
    AnimalsAquaristics,

    /// <summary>Refers to OLX's «Птицы» category.</summary>
    [EnumDisplayName("Birds")]
    [EnumRoute("/zhivotnye/ptitsy/")]
    AnimalsBirds,

    /// <summary>Refers to OLX's «Грызуны» category.</summary>
    [EnumDisplayName("Rodents")]
    [EnumRoute("/zhivotnye/gryzuny/")]
    AnimalsRodents,

    /// <summary>Refers to OLX's «Сельхоз животные» category.</summary>
    [EnumDisplayName("Farm animals")]
    [EnumRoute("/zhivotnye/selskohozyaystvennye-zhivotnye/")]
    AnimalsFarmAnimals,

    /// <summary>Refers to OLX's «Зоотовары» category.</summary>
    [EnumDisplayName("Pet supplies")]
    [EnumRoute("/zhivotnye/tovary-dlya-zhivotnyh/")]
    AnimalsPetSupplies,

    /// <summary>Refers to OLX's «Корм для животных» category.</summary>
    [EnumDisplayName("Pet food")]
    [EnumRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_food/")]
    AnimalsPetSuppliesPetFood,

    /// <summary>Refers to OLX's «Переноски для животных» category.</summary>
    [EnumDisplayName("Pet carriers")]
    [EnumRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_carriers/")]
    AnimalsPetSuppliesPetCarriers,

    /// <summary>Refers to OLX's «Домик для животных» category.</summary>
    [EnumDisplayName("Pet houses")]
    [EnumRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_house/")]
    AnimalsPetSuppliesPetHouses,

    /// <summary>Refers to OLX's «Одежда для животных» category.</summary>
    [EnumDisplayName("Pet clothing")]
    [EnumRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_clothing/")]
    AnimalsPetSuppliesPetClothing,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/zhivotnye/tovary-dlya-zhivotnyh/pet_others/")]
    AnimalsPetSuppliesOther,

    /// <summary>Refers to OLX's «Вязка» category.</summary>
    [EnumDisplayName("Breeding and stud services")]
    [EnumRoute("/zhivotnye/vyazka/")]
    AnimalsBreeding,

    /// <summary>Refers to OLX's «Бюро находок» category.</summary>
    [EnumDisplayName("Lost and found")]
    [EnumRoute("/zhivotnye/byuro-nahodok/")]
    AnimalsLostAndFound,

    /// <summary>Refers to OLX's «Другие животные» category.</summary>
    [EnumDisplayName("Other animals")]
    [EnumRoute("/zhivotnye/drugie-zhivotnye/")]
    AnimalsOtherAnimals,

    /// <summary>Refers to OLX's «Животные даром» category.</summary>
    [EnumDisplayName("Free animals")]
    [EnumRoute("/zhivotnye/zhivotnye-darom/")]
    AnimalsFreeAnimals,

    /// <summary>Refers to OLX's «Работа» category.</summary>
    [EnumDisplayName("Jobs")]
    [EnumRoute("/rabota/")]
    Jobs,

    /// <summary>Refers to OLX's «Розничная торговля / Продажи» category.</summary>
    [EnumDisplayName("Retail and sales")]
    [EnumRoute("/rabota/roznichnaya-torgovlya-prodazhi/")]
    JobsRetailSales,

    /// <summary>Refers to OLX's «Оператор / менеджер по продажам» category.</summary>
    [EnumDisplayName("Sales operator and manager")]
    [EnumRoute("/rabota/roznichnaya-torgovlya-prodazhi/operator-menedzher-prodazh/")]
    JobsRetailSalesSalesOperatorManager,

    /// <summary>Refers to OLX's «Продавец-консультант» category.</summary>
    [EnumDisplayName("Sales consultant")]
    [EnumRoute("/rabota/roznichnaya-torgovlya-prodazhi/prodavec-konsultant/")]
    JobsRetailSalesSalesConsultant,

    /// <summary>Refers to OLX's «Кассир» category.</summary>
    [EnumDisplayName("Cashier")]
    [EnumRoute("/rabota/roznichnaya-torgovlya-prodazhi/kassir/")]
    JobsRetailSalesCashier,

    /// <summary>Refers to OLX's «Торговый представитель» category.</summary>
    [EnumDisplayName("Sales representative")]
    [EnumRoute("/rabota/roznichnaya-torgovlya-prodazhi/torgoviy-predstavitel/")]
    JobsRetailSalesSalesRepresentative,

    /// <summary>Refers to OLX's «Менеджер магазина / супервайзер» category.</summary>
    [EnumDisplayName("Store manager and supervisor")]
    [EnumRoute("/rabota/roznichnaya-torgovlya-prodazhi/menedzher-supervayzer/")]
    JobsRetailSalesStoreManagerSupervisor,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/roznichnaya-torgovlya-prodazhi/drugoe/")]
    JobsRetailSalesOther,

    /// <summary>Refers to OLX's «Транспорт / логистика / склад» category.</summary>
    [EnumDisplayName("Transport, logistics and warehouse")]
    [EnumRoute("/rabota/transport-logistika/")]
    JobsTransportLogisticsWarehouse,

    /// <summary>Refers to OLX's «Водитель» category.</summary>
    [EnumDisplayName("Driver")]
    [EnumRoute("/rabota/transport-logistika/voditel/")]
    JobsTransportLogisticsWarehouseDriver,

    /// <summary>Refers to OLX's «Курьер» category.</summary>
    [EnumDisplayName("Courier")]
    [EnumRoute("/rabota/transport-logistika/kurer/")]
    JobsTransportLogisticsWarehouseCourier,

    /// <summary>Refers to OLX's «Таксист» category.</summary>
    [EnumDisplayName("Taxi driver")]
    [EnumRoute("/rabota/transport-logistika/taksist/")]
    JobsTransportLogisticsWarehouseTaxiDriver,

    /// <summary>Refers to OLX's «Экспедитор» category.</summary>
    [EnumDisplayName("Freight forwarder")]
    [EnumRoute("/rabota/transport-logistika/ekspeditor/")]
    JobsTransportLogisticsWarehouseFreightForwarder,

    /// <summary>Refers to OLX's «Диспетчер / логист» category.</summary>
    [EnumDisplayName("Dispatcher and logistician")]
    [EnumRoute("/rabota/transport-logistika/dispetcher/")]
    JobsTransportLogisticsWarehouseDispatcherLogistician,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/transport-logistika/drugoe/")]
    JobsTransportLogisticsWarehouseOther,

    /// <summary>Refers to OLX's «Строительство» category.</summary>
    [EnumDisplayName("Construction")]
    [EnumRoute("/rabota/stroitelstvo/")]
    JobsConstruction,

    /// <summary>Refers to OLX's «Сантехник» category.</summary>
    [EnumDisplayName("Plumber")]
    [EnumRoute("/rabota/stroitelstvo/santekhnik/")]
    JobsConstructionPlumber,

    /// <summary>Refers to OLX's «Маляр-штукатур» category.</summary>
    [EnumDisplayName("Painter-plasterer")]
    [EnumRoute("/rabota/stroitelstvo/malyar-shtukatur/")]
    JobsConstructionPainterPlasterer,

    /// <summary>Refers to OLX's «Электрик» category.</summary>
    [EnumDisplayName("Electrician")]
    [EnumRoute("/rabota/stroitelstvo/elektrik/")]
    JobsConstructionElectrician,

    /// <summary>Refers to OLX's «Сварщик» category.</summary>
    [EnumDisplayName("Welder")]
    [EnumRoute("/rabota/stroitelstvo/svarshchik/")]
    JobsConstructionWelder,

    /// <summary>Refers to OLX's «Разнорабочий / подсобник» category.</summary>
    [EnumDisplayName("Laborer and helper")]
    [EnumRoute("/rabota/stroitelstvo/raznorabochiy-podsobnik/")]
    JobsConstructionLaborerHelper,

    /// <summary>Refers to OLX's «Инженер» category.</summary>
    [EnumDisplayName("Engineer")]
    [EnumRoute("/rabota/stroitelstvo/inzhener/")]
    JobsConstructionEngineer,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/stroitelstvo/drugoe/")]
    JobsConstructionOther,

    /// <summary>Refers to OLX's «Бары / рестораны» category.</summary>
    [EnumDisplayName("Bars and restaurants")]
    [EnumRoute("/rabota/bary-restorany-razvlecheniya/")]
    JobsBarsRestaurants,

    /// <summary>Refers to OLX's «Шеф-повар / повар» category.</summary>
    [EnumDisplayName("Head chef and cook")]
    [EnumRoute("/rabota/bary-restorany-razvlecheniya/povar/")]
    JobsBarsRestaurantsChefCook,

    /// <summary>Refers to OLX's «Официант» category.</summary>
    [EnumDisplayName("Waiter")]
    [EnumRoute("/rabota/bary-restorany-razvlecheniya/oficiant/")]
    JobsBarsRestaurantsWaiter,

    /// <summary>Refers to OLX's «Бармен / бариста» category.</summary>
    [EnumDisplayName("Bartender and barista")]
    [EnumRoute("/rabota/bary-restorany-razvlecheniya/barmen-barista/")]
    JobsBarsRestaurantsBartenderBarista,

    /// <summary>Refers to OLX's «Шашлычник / мангальщик / фаст фуд» category.</summary>
    [EnumDisplayName("Kebab cook, grill cook and fast food")]
    [EnumRoute("/rabota/bary-restorany-razvlecheniya/shashlychnik-mangalshchik-fast-fud/")]
    JobsBarsRestaurantsGrillCookFastFood,

    /// <summary>Refers to OLX's «Уборщица / посудомойщица» category.</summary>
    [EnumDisplayName("Cleaner and dishwasher")]
    [EnumRoute("/rabota/bary-restorany-razvlecheniya/uborshchica/")]
    JobsBarsRestaurantsCleanerDishwasher,

    /// <summary>Refers to OLX's «Пекарь / кондитер» category.</summary>
    [EnumDisplayName("Baker and pastry chef")]
    [EnumRoute("/rabota/bary-restorany-razvlecheniya/pekar-konditer/")]
    JobsBarsRestaurantsBakerPastryChef,

    /// <summary>Refers to OLX's «Администратор / менеджер» category.</summary>
    [EnumDisplayName("Administrator and manager")]
    [EnumRoute("/rabota/bary-restorany-razvlecheniya/administrator-restorana/")]
    JobsBarsRestaurantsAdministratorManager,

    /// <summary>Refers to OLX's «Кассир» category.</summary>
    [EnumDisplayName("Cashier")]
    [EnumRoute("/rabota/bary-restorany-razvlecheniya/kassir/")]
    JobsBarsRestaurantsCashier,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/bary-restorany-razvlecheniya/drugoe/")]
    JobsBarsRestaurantsOther,

    /// <summary>Refers to OLX's «Юриспруденция / бухгалтерия / финансы» category.</summary>
    [EnumDisplayName("Law, accounting and finance")]
    [EnumRoute("/rabota/yurisprudentsiya-i-buhgalteriya/")]
    JobsLawAccountingFinance,

    /// <summary>Refers to OLX's «Охрана / безопасность» category.</summary>
    [EnumDisplayName("Security")]
    [EnumRoute("/rabota/ohrana-bezopasnost/")]
    JobsSecurity,

    /// <summary>Refers to OLX's «Домашний персонал» category.</summary>
    [EnumDisplayName("Domestic staff")]
    [EnumRoute("/rabota/domashniy-personal/")]
    JobsDomesticStaff,

    /// <summary>Refers to OLX's «Няня / сиделка» category.</summary>
    [EnumDisplayName("Nanny and caregiver")]
    [EnumRoute("/rabota/domashniy-personal/nyanya/")]
    JobsDomesticStaffNannyCaregiver,

    /// <summary>Refers to OLX's «Домработница» category.</summary>
    [EnumDisplayName("Housekeeper")]
    [EnumRoute("/rabota/domashniy-personal/domrabotnica/")]
    JobsDomesticStaffHousekeeper,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/domashniy-personal/drugoe/")]
    JobsDomesticStaffOther,

    /// <summary>Refers to OLX's «Красота / фитнес / спорт» category.</summary>
    [EnumDisplayName("Beauty, fitness and sports")]
    [EnumRoute("/rabota/krasota-fitnes-sport/")]
    JobsBeautyFitnessSport,

    /// <summary>Refers to OLX's «Мастер маникюра и педикюра» category.</summary>
    [EnumDisplayName("Manicure and pedicure technician")]
    [EnumRoute("/rabota/krasota-fitnes-sport/master-manikyura-pedikyura/")]
    JobsBeautyFitnessSportManicurePedicureMaster,

    /// <summary>Refers to OLX's «Парикмахер» category.</summary>
    [EnumDisplayName("Hairdresser")]
    [EnumRoute("/rabota/krasota-fitnes-sport/parikmakher/")]
    JobsBeautyFitnessSportHairdresser,

    /// <summary>Refers to OLX's «Лешмейкер / бровист» category.</summary>
    [EnumDisplayName("Lash maker and brow artist")]
    [EnumRoute("/rabota/krasota-fitnes-sport/leshmeyker-brovist/")]
    JobsBeautyFitnessSportLashBrowArtist,

    /// <summary>Refers to OLX's «Стилист» category.</summary>
    [EnumDisplayName("Stylist")]
    [EnumRoute("/rabota/krasota-fitnes-sport/stilist/")]
    JobsBeautyFitnessSportStylist,

    /// <summary>Refers to OLX's «Администратор» category.</summary>
    [EnumDisplayName("Administrator")]
    [EnumRoute("/rabota/krasota-fitnes-sport/administrator/")]
    JobsBeautyFitnessSportAdministrator,

    /// <summary>Refers to OLX's «Косметолог» category.</summary>
    [EnumDisplayName("Cosmetologist")]
    [EnumRoute("/rabota/krasota-fitnes-sport/kosmetolog/")]
    JobsBeautyFitnessSportCosmetologist,

    /// <summary>Refers to OLX's «Тренер / массажист» category.</summary>
    [EnumDisplayName("Trainer and masseur")]
    [EnumRoute("/rabota/krasota-fitnes-sport/trener-massazhist/")]
    JobsBeautyFitnessSportTrainerMasseur,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/krasota-fitnes-sport/drugoe/")]
    JobsBeautyFitnessSportOther,

    /// <summary>Refers to OLX's «Туризм / гостиницы / развлечения» category.</summary>
    [EnumDisplayName("Tourism, hotels and entertainment")]
    [EnumRoute("/rabota/turizm-otdyh-razvlecheniya/")]
    JobsTourismHotelsEntertainment,

    /// <summary>Refers to OLX's «Горничная» category.</summary>
    [EnumDisplayName("Housemaid")]
    [EnumRoute("/rabota/turizm-otdyh-razvlecheniya/gornichnaya/")]
    JobsTourismHotelsEntertainmentHousemaid,

    /// <summary>Refers to OLX's «Туроператор / менеджер по туризму» category.</summary>
    [EnumDisplayName("Tour operator and tourism manager")]
    [EnumRoute("/rabota/turizm-otdyh-razvlecheniya/turoperator/")]
    JobsTourismHotelsEntertainmentTourOperatorManager,

    /// <summary>Refers to OLX's «Администратор» category.</summary>
    [EnumDisplayName("Administrator")]
    [EnumRoute("/rabota/turizm-otdyh-razvlecheniya/administrator/")]
    JobsTourismHotelsEntertainmentAdministrator,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/turizm-otdyh-razvlecheniya/drugoe/")]
    JobsTourismHotelsEntertainmentOther,

    /// <summary>Refers to OLX's «Образование» category.</summary>
    [EnumDisplayName("Education")]
    [EnumRoute("/rabota/obrazovanie/")]
    JobsEducation,

    /// <summary>Refers to OLX's «Преподаватель / учитель / педагог» category.</summary>
    [EnumDisplayName("Lecturer, teacher and educator")]
    [EnumRoute("/rabota/obrazovanie/prepodavatel-uchitel-pedagog/")]
    JobsEducationTeacher,

    /// <summary>Refers to OLX's «Воспитатель детского сада» category.</summary>
    [EnumDisplayName("Kindergarten teacher")]
    [EnumRoute("/rabota/obrazovanie/vospitatel-detskogo-sada/")]
    JobsEducationKindergartenTeacher,

    /// <summary>Refers to OLX's «Репетитор» category.</summary>
    [EnumDisplayName("Tutor")]
    [EnumRoute("/rabota/obrazovanie/repetitor/")]
    JobsEducationTutor,

    /// <summary>Refers to OLX's «Администратор» category.</summary>
    [EnumDisplayName("Administrator")]
    [EnumRoute("/rabota/obrazovanie/administrator/")]
    JobsEducationAdministrator,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/obrazovanie/drugoe/")]
    JobsEducationOther,

    /// <summary>Refers to OLX's «Культура / искусство» category.</summary>
    [EnumDisplayName("Culture and art")]
    [EnumRoute("/rabota/kultura-iskusstvo/")]
    JobsCultureArt,

    /// <summary>Refers to OLX's «Медицина / фармация» category.</summary>
    [EnumDisplayName("Medicine and pharmacy")]
    [EnumRoute("/rabota/meditsina-farmatsiya/")]
    JobsMedicinePharmacy,

    /// <summary>Refers to OLX's «Медсестра / медбрат» category.</summary>
    [EnumDisplayName("Nurse")]
    [EnumRoute("/rabota/meditsina-farmatsiya/medsestra-medbrat/")]
    JobsMedicinePharmacyNurse,

    /// <summary>Refers to OLX's «Фармацевт» category.</summary>
    [EnumDisplayName("Pharmacist")]
    [EnumRoute("/rabota/meditsina-farmatsiya/farmacevt/")]
    JobsMedicinePharmacyPharmacist,

    /// <summary>Refers to OLX's «Врач» category.</summary>
    [EnumDisplayName("Doctor")]
    [EnumRoute("/rabota/meditsina-farmatsiya/vrach/")]
    JobsMedicinePharmacyDoctor,

    /// <summary>Refers to OLX's «Стоматолог» category.</summary>
    [EnumDisplayName("Dentist")]
    [EnumRoute("/rabota/meditsina-farmatsiya/stomatolog/")]
    JobsMedicinePharmacyDentist,

    /// <summary>Refers to OLX's «Санитарка» category.</summary>
    [EnumDisplayName("Orderly")]
    [EnumRoute("/rabota/meditsina-farmatsiya/sanitarka/")]
    JobsMedicinePharmacyOrderly,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/meditsina-farmatsiya/drugoe/")]
    JobsMedicinePharmacyOther,

    /// <summary>Refers to OLX's «ИТ / телеком / компьютеры» category.</summary>
    [EnumDisplayName("IT, telecom and computers")]
    [EnumRoute("/rabota/it-telekom-kompyutery/")]
    JobsItTelecomComputers,

    /// <summary>Refers to OLX's «Оператор колл центра» category.</summary>
    [EnumDisplayName("Call center operator")]
    [EnumRoute("/rabota/it-telekom-kompyutery/operator/")]
    JobsItTelecomComputersCallCenterOperator,

    /// <summary>Refers to OLX's «Программист / разработчик» category.</summary>
    [EnumDisplayName("Programmer and developer")]
    [EnumRoute("/rabota/it-telekom-kompyutery/programmist-razrabotchik/")]
    JobsItTelecomComputersProgrammerDeveloper,

    /// <summary>Refers to OLX's «Дизайнер» category.</summary>
    [EnumDisplayName("Designer")]
    [EnumRoute("/rabota/it-telekom-kompyutery/dizayner/")]
    JobsItTelecomComputersDesigner,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/it-telekom-kompyutery/drugoe/")]
    JobsItTelecomComputersOther,

    /// <summary>Refers to OLX's «Недвижимость» category.</summary>
    [EnumDisplayName("Real estate")]
    [EnumRoute("/rabota/nedvizhimost/")]
    JobsRealEstate,

    /// <summary>Refers to OLX's «Маркетинг / реклама / дизайн» category.</summary>
    [EnumDisplayName("Marketing, advertising and design")]
    [EnumRoute("/rabota/marketing-reklama-dizayn/")]
    JobsMarketingAdvertisingDesign,

    /// <summary>Refers to OLX's «SMM / контент-менеджер / таргетолог» category.</summary>
    [EnumDisplayName("SMM, content manager and paid ads specialist")]
    [EnumRoute("/rabota/marketing-reklama-dizayn/smm-targetolog-kontent/")]
    JobsMarketingAdvertisingDesignSmmContentManagerTargeting,

    /// <summary>Refers to OLX's «Дизайнер / видеомонтажер» category.</summary>
    [EnumDisplayName("Designer and video editor")]
    [EnumRoute("/rabota/marketing-reklama-dizayn/dizayner-videomontazher/")]
    JobsMarketingAdvertisingDesignDesignerVideoEditor,

    /// <summary>Refers to OLX's «Мобилограф» category.</summary>
    [EnumDisplayName("Smartphone videographer")]
    [EnumRoute("/rabota/marketing-reklama-dizayn/mobilograf/")]
    JobsMarketingAdvertisingDesignMobileVideographer,

    /// <summary>Refers to OLX's «Маркетолог» category.</summary>
    [EnumDisplayName("Marketer")]
    [EnumRoute("/rabota/marketing-reklama-dizayn/marketolog/")]
    JobsMarketingAdvertisingDesignMarketer,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/marketing-reklama-dizayn/drugoe/")]
    JobsMarketingAdvertisingDesignOther,

    /// <summary>Refers to OLX's «Производство / энергетика» category.</summary>
    [EnumDisplayName("Manufacturing and energy")]
    [EnumRoute("/rabota/proizvodstvo-energetika/")]
    JobsManufacturingEnergy,

    /// <summary>Refers to OLX's «Энергетик» category.</summary>
    [EnumDisplayName("Power engineer")]
    [EnumRoute("/rabota/proizvodstvo-energetika/energetik/")]
    JobsManufacturingEnergyPowerEngineer,

    /// <summary>Refers to OLX's «Токарь» category.</summary>
    [EnumDisplayName("Lathe operator")]
    [EnumRoute("/rabota/proizvodstvo-energetika/tokar/")]
    JobsManufacturingEnergyTurner,

    /// <summary>Refers to OLX's «Мастер по мебели / дереву» category.</summary>
    [EnumDisplayName("Furniture and woodwork craftsman")]
    [EnumRoute("/rabota/proizvodstvo-energetika/master-mebeli/")]
    JobsManufacturingEnergyFurnitureWoodworkMaster,

    /// <summary>Refers to OLX's «Швея / портной / закройщик» category.</summary>
    [EnumDisplayName("Seamstress, tailor and cutter")]
    [EnumRoute("/rabota/proizvodstvo-energetika/shveya-portnoy/")]
    JobsManufacturingEnergySeamstressTailorCutter,

    /// <summary>Refers to OLX's «Разнорабочий» category.</summary>
    [EnumDisplayName("Laborer")]
    [EnumRoute("/rabota/proizvodstvo-energetika/raznorabochiy/")]
    JobsManufacturingEnergyLaborer,

    /// <summary>Refers to OLX's «Конструктор / технолог» category.</summary>
    [EnumDisplayName("Design engineer and technologist")]
    [EnumRoute("/rabota/proizvodstvo-energetika/konstruktor-tekhnolog/")]
    JobsManufacturingEnergyDesignerTechnologist,

    /// <summary>Refers to OLX's «Маляр» category.</summary>
    [EnumDisplayName("Painter")]
    [EnumRoute("/rabota/proizvodstvo-energetika/malyar/")]
    JobsManufacturingEnergyPainter,

    /// <summary>Refers to OLX's «Слесарь» category.</summary>
    [EnumDisplayName("Fitter")]
    [EnumRoute("/rabota/proizvodstvo-energetika/slesar/")]
    JobsManufacturingEnergyLocksmith,

    /// <summary>Refers to OLX's «Сборщик» category.</summary>
    [EnumDisplayName("Assembler")]
    [EnumRoute("/rabota/proizvodstvo-energetika/sborshchik/")]
    JobsManufacturingEnergyAssembler,

    /// <summary>Refers to OLX's «Механик» category.</summary>
    [EnumDisplayName("Mechanic")]
    [EnumRoute("/rabota/proizvodstvo-energetika/mekhanik/")]
    JobsManufacturingEnergyMechanic,

    /// <summary>Refers to OLX's «Сварщик» category.</summary>
    [EnumDisplayName("Welder")]
    [EnumRoute("/rabota/proizvodstvo-energetika/svarshchik/")]
    JobsManufacturingEnergyWelder,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/rabota/proizvodstvo-energetika/drugoe/")]
    JobsManufacturingEnergyOther,

    /// <summary>Refers to OLX's «Менеджмент / Управление персоналом / HR / офис» category.</summary>
    [EnumDisplayName("Management, personnel management, HR and office")]
    [EnumRoute("/rabota/cekretariat-aho/")]
    JobsManagementHrOffice,

    /// <summary>Refers to OLX's «Автосервис» category.</summary>
    [EnumDisplayName("Auto repair and service")]
    [EnumRoute("/rabota/avtoservis/")]
    JobsCarService,

    /// <summary>Refers to OLX's «Сервис / быт / клининг» category.</summary>
    [EnumDisplayName("Service, household and cleaning")]
    [EnumRoute("/rabota/servis-i-byt/")]
    JobsServiceHouseholdCleaning,

    /// <summary>Refers to OLX's «Другие сферы занятий» category.</summary>
    [EnumDisplayName("Other fields of work")]
    [EnumRoute("/rabota/drugie-sfery-zanyatiy/")]
    JobsOtherFields,

    /// <summary>Refers to OLX's «Частичная занятость» category.</summary>
    [EnumDisplayName("Part-time work")]
    [EnumRoute("/rabota/chastichnaya-zanyatost/")]
    JobsPartTimeWork,

    /// <summary>Refers to OLX's «Мода и стиль» category.</summary>
    [EnumDisplayName("Fashion and style")]
    [EnumRoute("/moda-i-stil/")]
    FashionAndStyle,

    /// <summary>Refers to OLX's «Одежда/обувь» category.</summary>
    [EnumDisplayName("Clothing and footwear")]
    [EnumRoute("/moda-i-stil/odezhda/")]
    FashionAndStyleClothingFootwear,

    /// <summary>Refers to OLX's «Женская одежда» category.</summary>
    [EnumDisplayName("Women's clothing")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/")]
    FashionAndStyleClothingFootwearWomensClothing,

    /// <summary>Refers to OLX's «Платья» category.</summary>
    [EnumDisplayName("Dresses")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_dresses/")]
    FashionAndStyleClothingFootwearWomensClothingDresses,

    /// <summary>Refers to OLX's «Боди» category.</summary>
    [EnumDisplayName("Bodysuits")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_bodysuits/")]
    FashionAndStyleClothingFootwearWomensClothingBodysuits,

    /// <summary>Refers to OLX's «Майки и футболки» category.</summary>
    [EnumDisplayName("Tank tops and T-shirts")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_tops_and_tshirts/")]
    FashionAndStyleClothingFootwearWomensClothingTankTopsTShirts,

    /// <summary>Refers to OLX's «Блузы и рубашки» category.</summary>
    [EnumDisplayName("Blouses and shirts")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_blouses_and_shirts/")]
    FashionAndStyleClothingFootwearWomensClothingBlousesAndShirts,

    /// <summary>Refers to OLX's «Свитеры, кардиганы, худи» category.</summary>
    [EnumDisplayName("Sweaters, cardigans and hoodies")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_sweaters_cardigans_and_hoodies/")]
    FashionAndStyleClothingFootwearWomensClothingSweatersCardigansHoodies,

    /// <summary>Refers to OLX's «Юбки» category.</summary>
    [EnumDisplayName("Skirts")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_skirts/")]
    FashionAndStyleClothingFootwearWomensClothingSkirts,

    /// <summary>Refers to OLX's «Верхняя одежда» category.</summary>
    [EnumDisplayName("Outerwear")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_outerwear/")]
    FashionAndStyleClothingFootwearWomensClothingOuterwear,

    /// <summary>Refers to OLX's «Шорты» category.</summary>
    [EnumDisplayName("Shorts")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_shorts/")]
    FashionAndStyleClothingFootwearWomensClothingShorts,

    /// <summary>Refers to OLX's «Джинсы» category.</summary>
    [EnumDisplayName("Jeans")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_jeans/")]
    FashionAndStyleClothingFootwearWomensClothingJeans,

    /// <summary>Refers to OLX's «Брюки» category.</summary>
    [EnumDisplayName("Trousers")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_pants/")]
    FashionAndStyleClothingFootwearWomensClothingTrousers,

    /// <summary>Refers to OLX's «Комбинезоны» category.</summary>
    [EnumDisplayName("Jumpsuits")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_jumpsuits/")]
    FashionAndStyleClothingFootwearWomensClothingJumpsuits,

    /// <summary>Refers to OLX's «Костюмы» category.</summary>
    [EnumDisplayName("Suits")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_suits/")]
    FashionAndStyleClothingFootwearWomensClothingSuits,

    /// <summary>Refers to OLX's «Пиджаки и жакеты» category.</summary>
    [EnumDisplayName("Blazers and jackets")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_blazers_and_jackets/")]
    FashionAndStyleClothingFootwearWomensClothingBlazersJackets,

    /// <summary>Refers to OLX's «Одежда для дома» category.</summary>
    [EnumDisplayName("Loungewear")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_loungewear/")]
    FashionAndStyleClothingFootwearWomensClothingHomeClothing,

    /// <summary>Refers to OLX's «Спортивная одежда» category.</summary>
    [EnumDisplayName("Sportswear")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_sportswear/")]
    FashionAndStyleClothingFootwearWomensClothingSportswear,

    /// <summary>Refers to OLX's «Женская национальная одежда» category.</summary>
    [EnumDisplayName("Women's traditional clothing")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_traditional_clothing/")]
    FashionAndStyleClothingFootwearWomensClothingWomensNationalClothing,

    /// <summary>Refers to OLX's «Мусульманская одежда для женщин» category.</summary>
    [EnumDisplayName("Muslim clothing for women")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_muslim_clothing/")]
    FashionAndStyleClothingFootwearWomensClothingWomensMuslimClothing,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-odezhda/women_other/")]
    FashionAndStyleClothingFootwearWomensClothingOther,

    /// <summary>Refers to OLX's «Женское белье, купальники» category.</summary>
    [EnumDisplayName("Women's lingerie and swimwear")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwear,

    /// <summary>Refers to OLX's «Пляжные платья и туники» category.</summary>
    [EnumDisplayName("Beach dresses and tunics")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_beach_dresses_and_tunics/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBeachDressesTunics,

    /// <summary>Refers to OLX's «Пляжные парео и накидки» category.</summary>
    [EnumDisplayName("Beach sarongs and cover-ups")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_pareos_and_cover_ups/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBeachSarongsCoverups,

    /// <summary>Refers to OLX's «Купальники» category.</summary>
    [EnumDisplayName("Swimsuits")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_swimwear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearSwimsuits,

    /// <summary>Refers to OLX's «Трусы» category.</summary>
    [EnumDisplayName("Panties")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_panties/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearUnderpants,

    /// <summary>Refers to OLX's «Бюстгальтеры» category.</summary>
    [EnumDisplayName("Bras")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_bras/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearBras,

    /// <summary>Refers to OLX's «Комплекты нижнего белья» category.</summary>
    [EnumDisplayName("Underwear sets")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_lingerie_sets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearLingerieSets,

    /// <summary>Refers to OLX's «Корректирующее белье» category.</summary>
    [EnumDisplayName("Shapewear")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_shapewear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearShapewear,

    /// <summary>Refers to OLX's «Корректирующие корсеты» category.</summary>
    [EnumDisplayName("Corrective corsets")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_shaping_corsets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearCorrectiveCorsets,

    /// <summary>Refers to OLX's «Корсеты» category.</summary>
    [EnumDisplayName("Corsets")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_corsets/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearCorsets,

    /// <summary>Refers to OLX's «Носки / колготки / чулки» category.</summary>
    [EnumDisplayName("Socks, tights and stockings")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_socks_tights_and_stockings/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearSocksTightsStockings,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_other_underwear/")]
    FashionAndStyleClothingFootwearWomensLingerieSwimwearOther,

    /// <summary>Refers to OLX's «Женская обувь» category.</summary>
    [EnumDisplayName("Women's shoes")]
    [EnumRoute("/moda-i-stil/odezhda/zhenskaya-obuv/")]
    FashionAndStyleClothingFootwearWomensShoes,

    /// <summary>Refers to OLX's «Одежда для беременных» category.</summary>
    [EnumDisplayName("Maternity clothing")]
    [EnumRoute("/moda-i-stil/odezhda/odezhda-dlya-beremennyh/")]
    FashionAndStyleClothingFootwearMaternityClothing,

    /// <summary>Refers to OLX's «Мужская одежда» category.</summary>
    [EnumDisplayName("Men's clothing")]
    [EnumRoute("/moda-i-stil/odezhda/muzhskaya-odezhda/")]
    FashionAndStyleClothingFootwearMensClothing,

    /// <summary>Refers to OLX's «Мужское белье» category.</summary>
    [EnumDisplayName("Men's underwear")]
    [EnumRoute("/moda-i-stil/odezhda/muzhskoe-bele/")]
    FashionAndStyleClothingFootwearMensUnderwear,

    /// <summary>Refers to OLX's «Мужская обувь» category.</summary>
    [EnumDisplayName("Men's shoes")]
    [EnumRoute("/moda-i-stil/odezhda/muzhskaya-obuv/")]
    FashionAndStyleClothingFootwearMensShoes,

    /// <summary>Refers to OLX's «Головные уборы» category.</summary>
    [EnumDisplayName("Headwear")]
    [EnumRoute("/moda-i-stil/odezhda/golovnye-ubory/")]
    FashionAndStyleClothingFootwearHeadwear,

    /// <summary>Refers to OLX's «Для свадьбы» category.</summary>
    [EnumDisplayName("For weddings")]
    [EnumRoute("/moda-i-stil/dlya-svadby/")]
    FashionAndStyleForWeddings,

    /// <summary>Refers to OLX's «Свадебные аксессуары» category.</summary>
    [EnumDisplayName("Wedding accessories")]
    [EnumRoute("/moda-i-stil/dlya-svadby/svadebnye-aksessuary/")]
    FashionAndStyleForWeddingsWeddingAccessories,

    /// <summary>Refers to OLX's «Свадебные платья» category.</summary>
    [EnumDisplayName("Wedding dresses")]
    [EnumRoute("/moda-i-stil/dlya-svadby/svadebnye-platya/")]
    FashionAndStyleForWeddingsWeddingDresses,

    /// <summary>Refers to OLX's «Мода разное» category.</summary>
    [EnumDisplayName("Miscellaneous fashion")]
    [EnumRoute("/moda-i-stil/moda-raznoe/")]
    FashionAndStyleFashionMisc,

    /// <summary>Refers to OLX's «Наручные часы» category.</summary>
    [EnumDisplayName("Wristwatches")]
    [EnumRoute("/moda-i-stil/naruchnye-chasy/")]
    FashionAndStyleWristwatches,

    /// <summary>Refers to OLX's «Аксессуары» category.</summary>
    [EnumDisplayName("Accessories")]
    [EnumRoute("/moda-i-stil/aksessuary/")]
    FashionAndStyleAccessories,

    /// <summary>Refers to OLX's «Ювелирные изделия» category.</summary>
    [EnumDisplayName("Jewelry")]
    [EnumRoute("/moda-i-stil/aksessuary/yuvelirnye-izdeliya/")]
    FashionAndStyleAccessoriesJewelry,

    /// <summary>Refers to OLX's «Сумки» category.</summary>
    [EnumDisplayName("Bags")]
    [EnumRoute("/moda-i-stil/aksessuary/sumki/")]
    FashionAndStyleAccessoriesBags,

    /// <summary>Refers to OLX's «Бижутерия» category.</summary>
    [EnumDisplayName("Costume jewelry")]
    [EnumRoute("/moda-i-stil/aksessuary/bizhuteriya/")]
    FashionAndStyleAccessoriesCostumeJewelry,

    /// <summary>Refers to OLX's «Другие аксессуары» category.</summary>
    [EnumDisplayName("Other accessories")]
    [EnumRoute("/moda-i-stil/aksessuary/drugie-aksessuary/")]
    FashionAndStyleAccessoriesOtherAccessories,

    /// <summary>Refers to OLX's «Подарки» category.</summary>
    [EnumDisplayName("Gifts")]
    [EnumRoute("/moda-i-stil/podarki/")]
    FashionAndStyleGifts,

    /// <summary>Refers to OLX's «Красота / здоровье» category.</summary>
    [EnumDisplayName("Beauty and health")]
    [EnumRoute("/moda-i-stil/krasota-zdorove/")]
    FashionAndStyleBeautyHealth,

    /// <summary>Refers to OLX's «Косметика» category.</summary>
    [EnumDisplayName("Cosmetics")]
    [EnumRoute("/moda-i-stil/krasota-zdorove/kosmetika/")]
    FashionAndStyleBeautyHealthCosmetics,

    /// <summary>Refers to OLX's «Парфюмерия» category.</summary>
    [EnumDisplayName("Perfumery")]
    [EnumRoute("/moda-i-stil/krasota-zdorove/parfyumeriya/")]
    FashionAndStyleBeautyHealthPerfume,

    /// <summary>Refers to OLX's «БАДы» category.</summary>
    [EnumDisplayName("Dietary supplements")]
    [EnumRoute("/moda-i-stil/krasota-zdorove/dietary_supplements/")]
    FashionAndStyleBeautyHealthDietarySupplements,

    /// <summary>Refers to OLX's «Средства по уходу» category.</summary>
    [EnumDisplayName("Care products")]
    [EnumRoute("/moda-i-stil/krasota-zdorove/sredstva-po-uhodu/")]
    FashionAndStyleBeautyHealthCareProducts,

    /// <summary>Refers to OLX's «Товары для инвалидов» category.</summary>
    [EnumDisplayName("Goods for people with disabilities")]
    [EnumRoute("/moda-i-stil/krasota-zdorove/tovary-dlya-invalidov/")]
    FashionAndStyleBeautyHealthDisabilityAids,

    /// <summary>Refers to OLX's «Прочие товары для красоты и здоровья» category.</summary>
    [EnumDisplayName("Other beauty and health goods")]
    [EnumRoute("/moda-i-stil/krasota-zdorove/prochie-tovary-dlya-krasoty-i-zdorovya/")]
    FashionAndStyleBeautyHealthOtherBeautyHealthGoods,

    /// <summary>Refers to OLX's «Хобби, отдых и спорт» category.</summary>
    [EnumDisplayName("Hobbies, leisure and sports")]
    [EnumRoute("/hobbi-otdyh-i-sport/")]
    HobbiesLeisureSport,

    /// <summary>Refers to OLX's «Антиквариат / коллекции» category.</summary>
    [EnumDisplayName("Antiques and collections")]
    [EnumRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/")]
    HobbiesLeisureSportAntiquesCollections,

    /// <summary>Refers to OLX's «Антикварная мебель» category.</summary>
    [EnumDisplayName("Antique furniture")]
    [EnumRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/antikvarnaya-mebel/")]
    HobbiesLeisureSportAntiquesCollectionsAntiqueFurniture,

    /// <summary>Refers to OLX's «Букинистика» category.</summary>
    [EnumDisplayName("Secondhand books")]
    [EnumRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/bukinistika/")]
    HobbiesLeisureSportAntiquesCollectionsSecondHandBooks,

    /// <summary>Refers to OLX's «Живопись» category.</summary>
    [EnumDisplayName("Paintings")]
    [EnumRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/zhivopis/")]
    HobbiesLeisureSportAntiquesCollectionsPaintings,

    /// <summary>Refers to OLX's «Предметы искусства» category.</summary>
    [EnumDisplayName("Art objects")]
    [EnumRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/predmety-iskusstva/")]
    HobbiesLeisureSportAntiquesCollectionsArtObjects,

    /// <summary>Refers to OLX's «Коллекционирование» category.</summary>
    [EnumDisplayName("Collectibles")]
    [EnumRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/kollektsionirovanie/")]
    HobbiesLeisureSportAntiquesCollectionsCollecting,

    /// <summary>Refers to OLX's «Поделки / рукоделие» category.</summary>
    [EnumDisplayName("Crafts and handiwork")]
    [EnumRoute("/hobbi-otdyh-i-sport/antikvariat-kollektsii/podelki-rukodelie/")]
    HobbiesLeisureSportAntiquesCollectionsCraftsHandiwork,

    /// <summary>Refers to OLX's «Музыкальные инструменты» category.</summary>
    [EnumDisplayName("Musical instruments")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/")]
    HobbiesLeisureSportMusicalInstruments,

    /// <summary>Refers to OLX's «Прочее» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/prochee/")]
    HobbiesLeisureSportMusicalInstrumentsMisc,

    /// <summary>Refers to OLX's «Гитары» category.</summary>
    [EnumDisplayName("Guitars")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/gitary/")]
    HobbiesLeisureSportMusicalInstrumentsGuitars,

    /// <summary>Refers to OLX's «Пианино / фортепиано / рояли» category.</summary>
    [EnumDisplayName("Upright and grand pianos")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/pianino-fortepiano-royali/")]
    HobbiesLeisureSportMusicalInstrumentsPianos,

    /// <summary>Refers to OLX's «Скрипки» category.</summary>
    [EnumDisplayName("Violins")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/skripki/")]
    HobbiesLeisureSportMusicalInstrumentsViolins,

    /// <summary>Refers to OLX's «Духовые инструменты» category.</summary>
    [EnumDisplayName("Wind instruments")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/duhovye-instrumenty/")]
    HobbiesLeisureSportMusicalInstrumentsWindInstruments,

    /// <summary>Refers to OLX's «Комбоусилители» category.</summary>
    [EnumDisplayName("Combo amplifiers")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/kombousiliteli/")]
    HobbiesLeisureSportMusicalInstrumentsComboAmplifiers,

    /// <summary>Refers to OLX's «Синтезаторы» category.</summary>
    [EnumDisplayName("Synthesizers")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/sintezatory/")]
    HobbiesLeisureSportMusicalInstrumentsSynthesizers,

    /// <summary>Refers to OLX's «Ударные инструменты» category.</summary>
    [EnumDisplayName("Percussion instruments")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/udarnye-instrumenty/")]
    HobbiesLeisureSportMusicalInstrumentsPercussionInstruments,

    /// <summary>Refers to OLX's «Студийное оборудование» category.</summary>
    [EnumDisplayName("Studio equipment")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/studiynoe-oborudovanie/")]
    HobbiesLeisureSportMusicalInstrumentsStudioEquipment,

    /// <summary>Refers to OLX's «Аксессуары для музыкальных инструментов» category.</summary>
    [EnumDisplayName("Musical instrument accessories")]
    [EnumRoute("/hobbi-otdyh-i-sport/muzykalnye-instrumenty/aksessuary-dlya-muzykalnyh-instrumentov/")]
    HobbiesLeisureSportMusicalInstrumentsMusicalInstrumentAccessories,

    /// <summary>Refers to OLX's «Спорт / отдых» category.</summary>
    [EnumDisplayName("Sports and leisure")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/")]
    HobbiesLeisureSportSportLeisure,

    /// <summary>Refers to OLX's «Вело» category.</summary>
    [EnumDisplayName("Cycling")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/velo/")]
    HobbiesLeisureSportSportLeisureBicycles,

    /// <summary>Refers to OLX's «Лыжи / сноуборды» category.</summary>
    [EnumDisplayName("Skis and snowboards")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/lyzhi-snoubordy/")]
    HobbiesLeisureSportSportLeisureSkisSnowboards,

    /// <summary>Refers to OLX's «Коньки» category.</summary>
    [EnumDisplayName("Ice skates")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/konki/")]
    HobbiesLeisureSportSportLeisureIceSkates,

    /// <summary>Refers to OLX's «Роликовые коньки» category.</summary>
    [EnumDisplayName("Roller skates")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/rolikovye-konki/")]
    HobbiesLeisureSportSportLeisureRollerSkates,

    /// <summary>Refers to OLX's «Атлетика / фитнес» category.</summary>
    [EnumDisplayName("Gym and fitness")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/atletika-fitnes/")]
    HobbiesLeisureSportSportLeisureAthleticsFitness,

    /// <summary>Refers to OLX's «Радиоуправляемые модели» category.</summary>
    [EnumDisplayName("Radio-controlled models")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/radioupravlyaemye-modeli/")]
    HobbiesLeisureSportSportLeisureRcModels,

    /// <summary>Refers to OLX's «Спортивное питание» category.</summary>
    [EnumDisplayName("Sports nutrition")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/sportivnoe-pitanie/")]
    HobbiesLeisureSportSportLeisureSportsNutrition,

    /// <summary>Refers to OLX's «Товары для туризма» category.</summary>
    [EnumDisplayName("Hiking and camping gear")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/tovari-dlya-turizma/")]
    HobbiesLeisureSportSportLeisureCampingGear,

    /// <summary>Refers to OLX's «Охота / рыбалка» category.</summary>
    [EnumDisplayName("Hunting and fishing")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/ohota-rybalka/")]
    HobbiesLeisureSportSportLeisureHuntingFishing,

    /// <summary>Refers to OLX's «Игры с ракеткой» category.</summary>
    [EnumDisplayName("Racket sports")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/igry-s-raketkoy/")]
    HobbiesLeisureSportSportLeisureRacketSports,

    /// <summary>Refers to OLX's «Водные виды спорта» category.</summary>
    [EnumDisplayName("Water sports")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/vodnye-vidy-sporta/")]
    HobbiesLeisureSportSportLeisureWaterSports,

    /// <summary>Refers to OLX's «Футбол» category.</summary>
    [EnumDisplayName("Football")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/futbol/")]
    HobbiesLeisureSportSportLeisureFootball,

    /// <summary>Refers to OLX's «Единоборства / бокс» category.</summary>
    [EnumDisplayName("Martial arts and boxing")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/edinoborstva-boks/")]
    HobbiesLeisureSportSportLeisureMartialArtsBoxing,

    /// <summary>Refers to OLX's «Настольные игры» category.</summary>
    [EnumDisplayName("Board games")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/nastolnye-igry/")]
    HobbiesLeisureSportSportLeisureBoardGames,

    /// <summary>Refers to OLX's «Прочие виды спорта» category.</summary>
    [EnumDisplayName("Other sports")]
    [EnumRoute("/hobbi-otdyh-i-sport/sport-otdyh/prochie-vidy-sporta/")]
    HobbiesLeisureSportSportLeisureOtherSports,

    /// <summary>Refers to OLX's «Книги / журналы» category.</summary>
    [EnumDisplayName("Books and magazines")]
    [EnumRoute("/hobbi-otdyh-i-sport/knigi-zhurnaly/")]
    HobbiesLeisureSportBooksMagazines,

    /// <summary>Refers to OLX's «CD / DVD / пластинки / кассеты» category.</summary>
    [EnumDisplayName("CDs, DVDs, vinyl records and cassettes")]
    [EnumRoute("/hobbi-otdyh-i-sport/cd-dvd-plastinki/")]
    HobbiesLeisureSportCdDvdVinylCassettes,

    /// <summary>Refers to OLX's «Билеты» category.</summary>
    [EnumDisplayName("Tickets")]
    [EnumRoute("/hobbi-otdyh-i-sport/bilety/")]
    HobbiesLeisureSportTickets,

    /// <summary>Refers to OLX's «Другое» category.</summary>
    [EnumDisplayName("Other")]
    [EnumRoute("/hobbi-otdyh-i-sport/drugoe/")]
    HobbiesLeisureSportOther,

    /// <summary>Refers to OLX's «Отдам даром» category.</summary>
    [EnumDisplayName("Free giveaway")]
    [EnumRoute("/otdam-darom/")]
    FreeGiveaway,

    /// <summary>Refers to OLX's «Обмен» category.</summary>
    [EnumDisplayName("Exchange")]
    [EnumRoute("/obmen-barter/")]
    Exchange,
}
