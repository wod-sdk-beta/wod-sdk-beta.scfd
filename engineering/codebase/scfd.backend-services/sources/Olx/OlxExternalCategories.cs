#nullable enable

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Holds one constant per category of OLX.uz's own tree, nested as the tree nests, such as
/// <c>OlxExternalCategories.RealEstate.Apartments.Sale</c>.</summary>
public static class OlxExternalCategories
{
    /// <summary>Электроника: <c>/elektronika/</c>.</summary>
    public static ElectronicsNode Electronics { get; } = new();

    /// <summary>Недвижимость: <c>/nedvizhimost/</c>.</summary>
    public static RealEstateNode RealEstate { get; } = new();

    /// <summary>Транспорт: <c>/transport/</c>.</summary>
    public static TransportNode Transport { get; } = new();

    /// <summary>Дом и сад: <c>/dom-i-sad/</c>.</summary>
    public static HomeAndGardenNode HomeAndGarden { get; } = new();

    /// <summary>Бизнес и услуги: <c>/uslugi/</c>.</summary>
    public static BusinessAndServicesNode BusinessAndServices { get; } = new();

    /// <summary>Детский мир: <c>/detskiy-mir/</c>.</summary>
    public static KidsWorldNode KidsWorld { get; } = new();

    /// <summary>Животные: <c>/zhivotnye/</c>.</summary>
    public static AnimalsNode Animals { get; } = new();

    /// <summary>Работа: <c>/rabota/</c>.</summary>
    public static JobsNode Jobs { get; } = new();

    /// <summary>Мода и стиль: <c>/moda-i-stil/</c>.</summary>
    public static FashionAndStyleNode FashionAndStyle { get; } = new();

    /// <summary>Хобби, отдых и спорт: <c>/hobbi-otdyh-i-sport/</c>.</summary>
    public static HobbiesLeisureSportNode HobbiesLeisureSport { get; } = new();

    /// <summary>Отдам даром: <c>/otdam-darom/</c>.</summary>
    public static OlxExternalCategory FreeGiveaway { get; } = new("free-giveaway");

    /// <summary>Обмен: <c>/obmen-barter/</c>.</summary>
    public static OlxExternalCategory Exchange { get; } = new("exchange");

    /// <summary>Электроника: <c>/elektronika/</c>, with its child categories.</summary>
    public sealed class ElectronicsNode : OlxExternalCategory
    {
        internal ElectronicsNode()
            : base("electronics")
        {
        }

        /// <summary>Телефоны: <c>/elektronika/telefony/</c>.</summary>
        public ElectronicsPhonesNode Phones { get; } = new();

        /// <summary>Компьютеры: <c>/elektronika/kompyutery/</c>.</summary>
        public ElectronicsComputersNode Computers { get; } = new();

        /// <summary>Фото / видео: <c>/elektronika/foto-video/</c>.</summary>
        public ElectronicsPhotoVideoNode PhotoVideo { get; } = new();

        /// <summary>Тв / видеотехника: <c>/elektronika/tv-videotehnika/</c>.</summary>
        public ElectronicsTvVideoNode TvVideo { get; } = new();

        /// <summary>Аудиотехника: <c>/elektronika/audiotehnika/</c>.</summary>
        public ElectronicsAudioNode Audio { get; } = new();

        /// <summary>Умные устройства: <c>/elektronika/smart_devices/</c>.</summary>
        public ElectronicsSmartDevicesNode SmartDevices { get; } = new();

        /// <summary>Игры и игровые приставки: <c>/elektronika/igry-i-igrovye-pristavki/</c>.</summary>
        public ElectronicsGamesAndConsolesNode GamesAndConsoles { get; } = new();

        /// <summary>Техника для дома: <c>/elektronika/tehnika-dlya-doma/</c>.</summary>
        public ElectronicsHomeAppliancesSmallNode HomeAppliancesSmall { get; } = new();

        /// <summary>Техника для кухни: <c>/elektronika/tehnika-dlya-kuhni/</c>.</summary>
        public ElectronicsKitchenAppliancesNode KitchenAppliances { get; } = new();

        /// <summary>Климатическое оборудование: <c>/elektronika/klimaticheskoe-oborudovanie/</c>.</summary>
        public ElectronicsClimateAppliancesNode ClimateAppliances { get; } = new();

        /// <summary>Индивидуальный уход: <c>/elektronika/individualnyy-uhod/</c>.</summary>
        public ElectronicsPersonalCareNode PersonalCare { get; } = new();

        /// <summary>Аксессуары и комплектующие: <c>/elektronika/aksessuary-i-komplektuyuschie/</c>.</summary>
        public OlxExternalCategory AccessoriesAndComponents { get; } = new("electronics/accessories-and-components");

        /// <summary>Прочая электроника: <c>/elektronika/prochaja-electronika/</c>.</summary>
        public OlxExternalCategory OtherElectronics { get; } = new("electronics/other-electronics");
    }

    /// <summary>Телефоны: <c>/elektronika/telefony/</c>, with its child categories.</summary>
    public sealed class ElectronicsPhonesNode : OlxExternalCategory
    {
        internal ElectronicsPhonesNode()
            : base("electronics/phones")
        {
        }

        /// <summary>Аксессуары: <c>/elektronika/telefony/aksessuary/</c>.</summary>
        public OlxExternalCategory Accessories { get; } = new("electronics/phones/accessories");

        /// <summary>Мобильные телефоны: <c>/elektronika/telefony/mobilnye-telefony/</c>.</summary>
        public OlxExternalCategory MobilePhones { get; } = new("electronics/phones/mobile-phones");

        /// <summary>Сим-карты / тарифы / номера: <c>/elektronika/telefony/sim-karty-tarify-nomera/</c>.</summary>
        public OlxExternalCategory SimCardsTariffsNumbers { get; } = new("electronics/phones/sim-cards-tariffs-numbers");

        /// <summary>Стационарные телефоны: <c>/elektronika/telefony/statsionarnye-telefony/</c>.</summary>
        public OlxExternalCategory LandlinePhones { get; } = new("electronics/phones/landline-phones");

        /// <summary>Рации: <c>/elektronika/telefony/walkie_talkies/</c>.</summary>
        public OlxExternalCategory WalkieTalkies { get; } = new("electronics/phones/walkie-talkies");

        /// <summary>Прочие телефоны: <c>/elektronika/telefony/prochie-telefony/</c>.</summary>
        public OlxExternalCategory OtherPhones { get; } = new("electronics/phones/other-phones");
    }

    /// <summary>Компьютеры: <c>/elektronika/kompyutery/</c>, with its child categories.</summary>
    public sealed class ElectronicsComputersNode : OlxExternalCategory
    {
        internal ElectronicsComputersNode()
            : base("electronics/computers")
        {
        }

        /// <summary>Настольные: <c>/elektronika/kompyutery/nastolnye/</c>.</summary>
        public ElectronicsComputersDesktopsNode Desktops { get; } = new();

        /// <summary>Ноутбуки: <c>/elektronika/kompyutery/noutbuki/</c>.</summary>
        public OlxExternalCategory Laptops { get; } = new("electronics/computers/laptops");

        /// <summary>Планшетные компьютеры: <c>/elektronika/kompyutery/planshetnye-kompyutery/</c>.</summary>
        public OlxExternalCategory Tablets { get; } = new("electronics/computers/tablets");

        /// <summary>Серверы: <c>/elektronika/kompyutery/servery/</c>.</summary>
        public OlxExternalCategory Servers { get; } = new("electronics/computers/servers");

        /// <summary>Аксессуары: <c>/elektronika/kompyutery/aksessuary/</c>.</summary>
        public OlxExternalCategory Accessories { get; } = new("electronics/computers/accessories");

        /// <summary>Комплектующие: <c>/elektronika/kompyutery/komplektuyuschie/</c>.</summary>
        public OlxExternalCategory Components { get; } = new("electronics/computers/components");

        /// <summary>Периферийные устройства: <c>/elektronika/kompyutery/periferiynye-ustroystva/</c>.</summary>
        public OlxExternalCategory Peripherals { get; } = new("electronics/computers/peripherals");

        /// <summary>Мониторы: <c>/elektronika/kompyutery/monitory/</c>.</summary>
        public OlxExternalCategory Monitors { get; } = new("electronics/computers/monitors");

        /// <summary>Внешние накопители: <c>/elektronika/kompyutery/vneshnie-nakopiteli/</c>.</summary>
        public OlxExternalCategory ExternalStorage { get; } = new("electronics/computers/external-storage");

        /// <summary>Расходные материалы: <c>/elektronika/kompyutery/rashodnye-materialy/</c>.</summary>
        public OlxExternalCategory Consumables { get; } = new("electronics/computers/consumables");

        /// <summary>Другое: <c>/elektronika/kompyutery/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("electronics/computers/other");
    }

    /// <summary>Настольные: <c>/elektronika/kompyutery/nastolnye/</c>, with its child categories.</summary>
    public sealed class ElectronicsComputersDesktopsNode : OlxExternalCategory
    {
        internal ElectronicsComputersDesktopsNode()
            : base("electronics/computers/desktops")
        {
        }

        /// <summary>Системный блок: <c>/elektronika/kompyutery/nastolnye/desktop_pc/</c>.</summary>
        public OlxExternalCategory PcTowers { get; } = new("electronics/computers/desktops/pc-towers");

        /// <summary>Моноблок: <c>/elektronika/kompyutery/nastolnye/all_in_one_pc/</c>.</summary>
        public OlxExternalCategory AllInOnePc { get; } = new("electronics/computers/desktops/all-in-one-pc");

        /// <summary>Другое: <c>/elektronika/kompyutery/nastolnye/others_pc/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("electronics/computers/desktops/other");
    }

    /// <summary>Фото / видео: <c>/elektronika/foto-video/</c>, with its child categories.</summary>
    public sealed class ElectronicsPhotoVideoNode : OlxExternalCategory
    {
        internal ElectronicsPhotoVideoNode()
            : base("electronics/photo-video")
        {
        }

        /// <summary>Пленочные фотоаппараты: <c>/elektronika/foto-video/plenochnye-fotoapparaty/</c>.</summary>
        public OlxExternalCategory FilmCameras { get; } = new("electronics/photo-video/film-cameras");

        /// <summary>Цифровые фотоаппараты: <c>/elektronika/foto-video/tsifrovye-fotoapparaty/</c>.</summary>
        public OlxExternalCategory DigitalCameras { get; } = new("electronics/photo-video/digital-cameras");

        /// <summary>Видеокамеры: <c>/elektronika/foto-video/videokamery/</c>.</summary>
        public OlxExternalCategory Camcorders { get; } = new("electronics/photo-video/camcorders");

        /// <summary>Объективы: <c>/elektronika/foto-video/obektivy/</c>.</summary>
        public OlxExternalCategory Lenses { get; } = new("electronics/photo-video/lenses");

        /// <summary>Штативы / моноподы: <c>/elektronika/foto-video/shtativy-monopody/</c>.</summary>
        public OlxExternalCategory TripodsMonopods { get; } = new("electronics/photo-video/tripods-monopods");

        /// <summary>Фотовспышки: <c>/elektronika/foto-video/fotovspyshki/</c>.</summary>
        public OlxExternalCategory CameraFlashes { get; } = new("electronics/photo-video/camera-flashes");

        /// <summary>Аксессуары для фото / видеокамер: <c>/elektronika/foto-video/aksessuary-dlya-foto-videokamer/</c>.</summary>
        public OlxExternalCategory PhotoVideoCameraAccessories { get; } = new("electronics/photo-video/photo-video-camera-accessories");

        /// <summary>Телескопы / бинокли: <c>/elektronika/foto-video/teleskopy-binokli/</c>.</summary>
        public OlxExternalCategory TelescopesBinoculars { get; } = new("electronics/photo-video/telescopes-binoculars");
    }

    /// <summary>Тв / видеотехника: <c>/elektronika/tv-videotehnika/</c>, with its child categories.</summary>
    public sealed class ElectronicsTvVideoNode : OlxExternalCategory
    {
        internal ElectronicsTvVideoNode()
            : base("electronics/tv-video")
        {
        }

        /// <summary>Медиа проигрыватели: <c>/elektronika/tv-videotehnika/dvd-pleery/</c>.</summary>
        public OlxExternalCategory MediaPlayers { get; } = new("electronics/tv-video/media-players");

        /// <summary>Телевизоры: <c>/elektronika/tv-videotehnika/televizory/</c>.</summary>
        public OlxExternalCategory Tvs { get; } = new("electronics/tv-video/tvs");

        /// <summary>Аксессуары для ТВ/Видеотехники: <c>/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/</c>.</summary>
        public ElectronicsTvVideoTvVideoAccessoriesNode TvVideoAccessories { get; } = new();

        /// <summary>Спутниковое тв: <c>/elektronika/tv-videotehnika/sputnikovoe-tv/</c>.</summary>
        public OlxExternalCategory SatelliteTv { get; } = new("electronics/tv-video/satellite-tv");

        /// <summary>Проекторы: <c>/elektronika/tv-videotehnika/projectors/</c>.</summary>
        public OlxExternalCategory Projectors { get; } = new("electronics/tv-video/projectors");

        /// <summary>Прочая тв / видеотехника: <c>/elektronika/tv-videotehnika/prochaya-tv-videotehnika/</c>.</summary>
        public OlxExternalCategory OtherTvVideo { get; } = new("electronics/tv-video/other-tv-video");
    }

    /// <summary>Аксессуары для ТВ/Видеотехники: <c>/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/</c>, with its child categories.</summary>
    public sealed class ElectronicsTvVideoTvVideoAccessoriesNode : OlxExternalCategory
    {
        internal ElectronicsTvVideoTvVideoAccessoriesNode()
            : base("electronics/tv-video/tv-video-accessories")
        {
        }

        /// <summary>Кронштейны: <c>/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/mounts/</c>.</summary>
        public OlxExternalCategory Brackets { get; } = new("electronics/tv-video/tv-video-accessories/brackets");

        /// <summary>Кабели: <c>/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/cables/</c>.</summary>
        public OlxExternalCategory Cables { get; } = new("electronics/tv-video/tv-video-accessories/cables");

        /// <summary>Smart TV боксы: <c>/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/smart_tv_boxes/</c>.</summary>
        public OlxExternalCategory SmartTvBoxes { get; } = new("electronics/tv-video/tv-video-accessories/smart-tv-boxes");

        /// <summary>Пульты: <c>/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/remote_controls/</c>.</summary>
        public OlxExternalCategory RemoteControls { get; } = new("electronics/tv-video/tv-video-accessories/remote-controls");

        /// <summary>Другое: <c>/elektronika/tv-videotehnika/aksessuary-dlya-tv-videotehniki/others_tv_accessories/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("electronics/tv-video/tv-video-accessories/other");
    }

    /// <summary>Аудиотехника: <c>/elektronika/audiotehnika/</c>, with its child categories.</summary>
    public sealed class ElectronicsAudioNode : OlxExternalCategory
    {
        internal ElectronicsAudioNode()
            : base("electronics/audio")
        {
        }

        /// <summary>Mp3 плееры: <c>/elektronika/audiotehnika/mp3-pleery/</c>.</summary>
        public OlxExternalCategory Mp3Players { get; } = new("electronics/audio/mp3-players");

        /// <summary>Магнитолы: <c>/elektronika/audiotehnika/magnitoly/</c>.</summary>
        public OlxExternalCategory CarStereos { get; } = new("electronics/audio/car-stereos");

        /// <summary>Музыкальные центры: <c>/elektronika/audiotehnika/muzykalnye-tsentry/</c>.</summary>
        public OlxExternalCategory MusicCenters { get; } = new("electronics/audio/music-centers");

        /// <summary>Акустические системы: <c>/elektronika/audiotehnika/akusticheskie-sistemy/</c>.</summary>
        public OlxExternalCategory SpeakerSystems { get; } = new("electronics/audio/speaker-systems");

        /// <summary>Наушники: <c>/elektronika/audiotehnika/naushniki/</c>.</summary>
        public OlxExternalCategory Headphones { get; } = new("electronics/audio/headphones");

        /// <summary>Радиоприемники: <c>/elektronika/audiotehnika/radiopriemniki/</c>.</summary>
        public OlxExternalCategory Radios { get; } = new("electronics/audio/radios");

        /// <summary>Портативная акустика: <c>/elektronika/audiotehnika/portativnaya-akustika/</c>.</summary>
        public OlxExternalCategory PortableSpeakers { get; } = new("electronics/audio/portable-speakers");

        /// <summary>Усилители / ресиверы: <c>/elektronika/audiotehnika/usiliteli-resivery/</c>.</summary>
        public OlxExternalCategory AmplifiersReceivers { get; } = new("electronics/audio/amplifiers-receivers");

        /// <summary>Cd / md / виниловые проигрыватели: <c>/elektronika/audiotehnika/cd-md-vinilovye-proigryvateli/</c>.</summary>
        public OlxExternalCategory CdMdVinylPlayers { get; } = new("electronics/audio/cd-md-vinyl-players");

        /// <summary>Прочая аудиотехника: <c>/elektronika/audiotehnika/prochaya-audiotehnika/</c>.</summary>
        public OlxExternalCategory OtherAudio { get; } = new("electronics/audio/other-audio");
    }

    /// <summary>Умные устройства: <c>/elektronika/smart_devices/</c>, with its child categories.</summary>
    public sealed class ElectronicsSmartDevicesNode : OlxExternalCategory
    {
        internal ElectronicsSmartDevicesNode()
            : base("electronics/smart-devices")
        {
        }

        /// <summary>Смарт часы: <c>/elektronika/smart_devices/smart_watches/</c>.</summary>
        public OlxExternalCategory Smartwatches { get; } = new("electronics/smart-devices/smartwatches");

        /// <summary>Фитнес-браслеты: <c>/elektronika/smart_devices/fitness_trackers/</c>.</summary>
        public OlxExternalCategory FitnessBands { get; } = new("electronics/smart-devices/fitness-bands");

        /// <summary>Умный дом: <c>/elektronika/smart_devices/smart_home/</c>.</summary>
        public OlxExternalCategory SmartHome { get; } = new("electronics/smart-devices/smart-home");

        /// <summary>Другое: <c>/elektronika/smart_devices/other_smartcategory/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("electronics/smart-devices/other");
    }

    /// <summary>Игры и игровые приставки: <c>/elektronika/igry-i-igrovye-pristavki/</c>, with its child categories.</summary>
    public sealed class ElectronicsGamesAndConsolesNode : OlxExternalCategory
    {
        internal ElectronicsGamesAndConsolesNode()
            : base("electronics/games-and-consoles")
        {
        }

        /// <summary>Игры для приставок: <c>/elektronika/igry-i-igrovye-pristavki/igry-dlya-pristavok/</c>.</summary>
        public OlxExternalCategory ConsoleGames { get; } = new("electronics/games-and-consoles/console-games");

        /// <summary>Приставки: <c>/elektronika/igry-i-igrovye-pristavki/pristavki/</c>.</summary>
        public OlxExternalCategory Consoles { get; } = new("electronics/games-and-consoles/consoles");

        /// <summary>Игры для PC: <c>/elektronika/igry-i-igrovye-pristavki/igry-dlya-pc/</c>.</summary>
        public OlxExternalCategory PcGames { get; } = new("electronics/games-and-consoles/pc-games");

        /// <summary>Аксессуары: <c>/elektronika/igry-i-igrovye-pristavki/aksessuary/</c>.</summary>
        public OlxExternalCategory Accessories { get; } = new("electronics/games-and-consoles/accessories");
    }

    /// <summary>Техника для дома: <c>/elektronika/tehnika-dlya-doma/</c>, with its child categories.</summary>
    public sealed class ElectronicsHomeAppliancesSmallNode : OlxExternalCategory
    {
        internal ElectronicsHomeAppliancesSmallNode()
            : base("electronics/home-appliances-small")
        {
        }

        /// <summary>Пылесосы: <c>/elektronika/tehnika-dlya-doma/pylesosy/</c>.</summary>
        public OlxExternalCategory VacuumCleaners { get; } = new("electronics/home-appliances-small/vacuum-cleaners");

        /// <summary>Утюги: <c>/elektronika/tehnika-dlya-doma/utyugi/</c>.</summary>
        public OlxExternalCategory Irons { get; } = new("electronics/home-appliances-small/irons");

        /// <summary>Стиральные машины: <c>/elektronika/tehnika-dlya-doma/stiralnye-mashiny/</c>.</summary>
        public OlxExternalCategory WashingMachines { get; } = new("electronics/home-appliances-small/washing-machines");

        /// <summary>Швейные машины и оверлоки: <c>/elektronika/tehnika-dlya-doma/shveynye-mashiny-i-overloki/</c>.</summary>
        public OlxExternalCategory SewingMachinesOverlockers { get; } = new("electronics/home-appliances-small/sewing-machines-overlockers");

        /// <summary>Вязальные машины: <c>/elektronika/tehnika-dlya-doma/vyazalnye-mashiny/</c>.</summary>
        public OlxExternalCategory KnittingMachines { get; } = new("electronics/home-appliances-small/knitting-machines");

        /// <summary>Фильтры для воды: <c>/elektronika/tehnika-dlya-doma/filtry-dlya-vody/</c>.</summary>
        public ElectronicsHomeAppliancesSmallWaterFiltersNode WaterFilters { get; } = new();

        /// <summary>Стабилизаторы напряжения: <c>/elektronika/tehnika-dlya-doma/voltage_stabilizers/</c>.</summary>
        public OlxExternalCategory VoltageStabilizers { get; } = new("electronics/home-appliances-small/voltage-stabilizers");

        /// <summary>Прочая техника для дома: <c>/elektronika/tehnika-dlya-doma/prochaya-tehnika-dlya-doma/</c>.</summary>
        public OlxExternalCategory OtherHomeAppliances { get; } = new("electronics/home-appliances-small/other-home-appliances");
    }

    /// <summary>Фильтры для воды: <c>/elektronika/tehnika-dlya-doma/filtry-dlya-vody/</c>, with its child categories.</summary>
    public sealed class ElectronicsHomeAppliancesSmallWaterFiltersNode : OlxExternalCategory
    {
        internal ElectronicsHomeAppliancesSmallWaterFiltersNode()
            : base("electronics/home-appliances-small/water-filters")
        {
        }

        /// <summary>Кулеры для воды: <c>/elektronika/tehnika-dlya-doma/filtry-dlya-vody/water_coolers/</c>.</summary>
        public OlxExternalCategory WaterCoolers { get; } = new("electronics/home-appliances-small/water-filters/water-coolers");

        /// <summary>Фильтры для воды: <c>/elektronika/tehnika-dlya-doma/filtry-dlya-vody/water_filters_filters/</c>.</summary>
        public OlxExternalCategory WaterFilters { get; } = new("electronics/home-appliances-small/water-filters/water-filters");

        /// <summary>Другое: <c>/elektronika/tehnika-dlya-doma/filtry-dlya-vody/others_water_filters/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("electronics/home-appliances-small/water-filters/other");
    }

    /// <summary>Техника для кухни: <c>/elektronika/tehnika-dlya-kuhni/</c>, with its child categories.</summary>
    public sealed class ElectronicsKitchenAppliancesNode : OlxExternalCategory
    {
        internal ElectronicsKitchenAppliancesNode()
            : base("electronics/kitchen-appliances")
        {
        }

        /// <summary>Микроволновые печи: <c>/elektronika/tehnika-dlya-kuhni/mikrovolnovye-pechi/</c>.</summary>
        public OlxExternalCategory Microwaves { get; } = new("electronics/kitchen-appliances/microwaves");

        /// <summary>Холодильники: <c>/elektronika/tehnika-dlya-kuhni/holodilniki/</c>.</summary>
        public OlxExternalCategory Fridges { get; } = new("electronics/kitchen-appliances/fridges");

        /// <summary>Плиты / печи: <c>/elektronika/tehnika-dlya-kuhni/plity-pechi/</c>.</summary>
        public OlxExternalCategory CookersOvens { get; } = new("electronics/kitchen-appliances/cookers-ovens");

        /// <summary>Электрочайники: <c>/elektronika/tehnika-dlya-kuhni/elektrochayniki/</c>.</summary>
        public OlxExternalCategory ElectricKettles { get; } = new("electronics/kitchen-appliances/electric-kettles");

        /// <summary>Кофеварки / кофемолки: <c>/elektronika/tehnika-dlya-kuhni/kofevarki-kofemolki/</c>.</summary>
        public OlxExternalCategory CoffeeMakersGrinders { get; } = new("electronics/kitchen-appliances/coffee-makers-grinders");

        /// <summary>Кухонные комбайны и измельчители: <c>/elektronika/tehnika-dlya-kuhni/kuhonnye-kombayny-i-izmelchiteli/</c>.</summary>
        public OlxExternalCategory FoodProcessorsChoppers { get; } = new("electronics/kitchen-appliances/food-processors-choppers");

        /// <summary>Пароварки, мультиварки: <c>/elektronika/tehnika-dlya-kuhni/parovarki/</c>.</summary>
        public OlxExternalCategory SteamersMulticookers { get; } = new("electronics/kitchen-appliances/steamers-multicookers");

        /// <summary>Хлебопечки: <c>/elektronika/tehnika-dlya-kuhni/hlebopechki/</c>.</summary>
        public OlxExternalCategory BreadMakers { get; } = new("electronics/kitchen-appliances/bread-makers");

        /// <summary>Посудомоечные машины: <c>/elektronika/tehnika-dlya-kuhni/posudomoechnye-mashiny/</c>.</summary>
        public OlxExternalCategory Dishwashers { get; } = new("electronics/kitchen-appliances/dishwashers");

        /// <summary>Вытяжки: <c>/elektronika/tehnika-dlya-kuhni/vytyazhki/</c>.</summary>
        public OlxExternalCategory RangeHoods { get; } = new("electronics/kitchen-appliances/range-hoods");

        /// <summary>Тостеры, вафельницы, бутербродницы: <c>/elektronika/tehnika-dlya-kuhni/toasters_waffle_makers_sandwich_makers/</c>.</summary>
        public OlxExternalCategory ToastersWaffleSandwichMakers { get; } = new("electronics/kitchen-appliances/toasters-waffle-sandwich-makers");

        /// <summary>Аэрогрили, электрогрили: <c>/elektronika/tehnika-dlya-kuhni/air_fryers_electric_grills/</c>.</summary>
        public OlxExternalCategory AirFryersElectricGrills { get; } = new("electronics/kitchen-appliances/air-fryers-electric-grills");

        /// <summary>Фритюрницы: <c>/elektronika/tehnika-dlya-kuhni/deep_fryers/</c>.</summary>
        public OlxExternalCategory DeepFryers { get; } = new("electronics/kitchen-appliances/deep-fryers");

        /// <summary>Прочая техника для кухни: <c>/elektronika/tehnika-dlya-kuhni/prochaya-tehnika-dlya-kuhni/</c>.</summary>
        public OlxExternalCategory OtherKitchenAppliances { get; } = new("electronics/kitchen-appliances/other-kitchen-appliances");
    }

    /// <summary>Климатическое оборудование: <c>/elektronika/klimaticheskoe-oborudovanie/</c>, with its child categories.</summary>
    public sealed class ElectronicsClimateAppliancesNode : OlxExternalCategory
    {
        internal ElectronicsClimateAppliancesNode()
            : base("electronics/climate-appliances")
        {
        }

        /// <summary>Вентиляторы: <c>/elektronika/klimaticheskoe-oborudovanie/fans/</c>.</summary>
        public OlxExternalCategory Fans { get; } = new("electronics/climate-appliances/fans");

        /// <summary>Кондиционеры: <c>/elektronika/klimaticheskoe-oborudovanie/air_conditioners/</c>.</summary>
        public OlxExternalCategory AirConditioners { get; } = new("electronics/climate-appliances/air-conditioners");

        /// <summary>Обогреватели: <c>/elektronika/klimaticheskoe-oborudovanie/heaters/</c>.</summary>
        public OlxExternalCategory Heaters { get; } = new("electronics/climate-appliances/heaters");

        /// <summary>Очистители воздуха и озонаторы: <c>/elektronika/klimaticheskoe-oborudovanie/air_purifiers_and_ozonators/</c>.</summary>
        public OlxExternalCategory AirPurifiersOzonizers { get; } = new("electronics/climate-appliances/air-purifiers-ozonizers");

        /// <summary>Увлажнители воздуха: <c>/elektronika/klimaticheskoe-oborudovanie/air_humidifiers/</c>.</summary>
        public OlxExternalCategory Humidifiers { get; } = new("electronics/climate-appliances/humidifiers");

        /// <summary>Термометры и гигрометры: <c>/elektronika/klimaticheskoe-oborudovanie/thermometers_and_hygrometers/</c>.</summary>
        public OlxExternalCategory ThermometersHygrometers { get; } = new("electronics/climate-appliances/thermometers-hygrometers");

        /// <summary>Запчасти и аксессуары: <c>/elektronika/klimaticheskoe-oborudovanie/spare_parts_and_accessories/</c>.</summary>
        public OlxExternalCategory PartsAndAccessories { get; } = new("electronics/climate-appliances/parts-and-accessories");

        /// <summary>Другое: <c>/elektronika/klimaticheskoe-oborudovanie/others_climate_electronics/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("electronics/climate-appliances/other");
    }

    /// <summary>Индивидуальный уход: <c>/elektronika/individualnyy-uhod/</c>, with its child categories.</summary>
    public sealed class ElectronicsPersonalCareNode : OlxExternalCategory
    {
        internal ElectronicsPersonalCareNode()
            : base("electronics/personal-care")
        {
        }

        /// <summary>Бритвы, эпиляторы, машинки для стрижки: <c>/elektronika/individualnyy-uhod/britvy-epilyatory-mashinki-dlya-strizhki/</c>.</summary>
        public OlxExternalCategory ShaversEpilatorsClippers { get; } = new("electronics/personal-care/shavers-epilators-clippers");

        /// <summary>Фены, укладка волос: <c>/elektronika/individualnyy-uhod/feny-ukladka-volos/</c>.</summary>
        public OlxExternalCategory HairDryersStyling { get; } = new("electronics/personal-care/hair-dryers-styling");

        /// <summary>Весы: <c>/elektronika/individualnyy-uhod/vesy/</c>.</summary>
        public OlxExternalCategory Scales { get; } = new("electronics/personal-care/scales");

        /// <summary>Массажёры: <c>/elektronika/individualnyy-uhod/massagers/</c>.</summary>
        public OlxExternalCategory Massagers { get; } = new("electronics/personal-care/massagers");

        /// <summary>Тонометры: <c>/elektronika/individualnyy-uhod/blood_pressure_monitors/</c>.</summary>
        public OlxExternalCategory BloodPressureMonitors { get; } = new("electronics/personal-care/blood-pressure-monitors");

        /// <summary>Кислородные аппараты, концентраторы: <c>/elektronika/individualnyy-uhod/oxygen_concentrators/</c>.</summary>
        public OlxExternalCategory OxygenConcentrators { get; } = new("electronics/personal-care/oxygen-concentrators");

        /// <summary>Ингаляторы: <c>/elektronika/individualnyy-uhod/nebulizers/</c>.</summary>
        public OlxExternalCategory Inhalers { get; } = new("electronics/personal-care/inhalers");

        /// <summary>Прочая техника для индивидуального ухода: <c>/elektronika/individualnyy-uhod/prochaya-tehnika-dlya-individualnogo-uhoda/</c>.</summary>
        public OlxExternalCategory OtherPersonalCareAppliances { get; } = new("electronics/personal-care/other-personal-care-appliances");
    }

    /// <summary>Недвижимость: <c>/nedvizhimost/</c>, with its child categories.</summary>
    public sealed class RealEstateNode : OlxExternalCategory
    {
        internal RealEstateNode()
            : base("real-estate")
        {
        }

        /// <summary>Посуточная аренда: <c>/nedvizhimost/posutochno_pochasovo/</c>.</summary>
        public RealEstateDailyRentNode DailyRent { get; } = new();

        /// <summary>Квартиры: <c>/nedvizhimost/kvartiry/</c>.</summary>
        public RealEstateApartmentsNode Apartments { get; } = new();

        /// <summary>Дома: <c>/nedvizhimost/doma/</c>.</summary>
        public RealEstateHousesNode Houses { get; } = new();

        /// <summary>Земля: <c>/nedvizhimost/zemlja/</c>.</summary>
        public RealEstateLandNode Land { get; } = new();

        /// <summary>Гаражи / стоянки: <c>/nedvizhimost/garazhi-stoyanki/</c>.</summary>
        public RealEstateGaragesParkingNode GaragesParking { get; } = new();

        /// <summary>Коммерческие помещения: <c>/nedvizhimost/kommercheskie-pomeshcheniya/</c>.</summary>
        public RealEstateCommercialPremisesNode CommercialPremises { get; } = new();
    }

    /// <summary>Посуточная аренда: <c>/nedvizhimost/posutochno_pochasovo/</c>, with its child categories.</summary>
    public sealed class RealEstateDailyRentNode : OlxExternalCategory
    {
        internal RealEstateDailyRentNode()
            : base("real-estate/daily-rent")
        {
        }

        /// <summary>Хостелы: <c>/nedvizhimost/posutochno_pochasovo/hostel/</c>.</summary>
        public OlxExternalCategory Hostels { get; } = new("real-estate/daily-rent/hostels");

        /// <summary>Гостиницы / Отели: <c>/nedvizhimost/posutochno_pochasovo/oteli/</c>.</summary>
        public OlxExternalCategory Hotels { get; } = new("real-estate/daily-rent/hotels");

        /// <summary>Квартиры: <c>/nedvizhimost/posutochno_pochasovo/kvartira/</c>.</summary>
        public OlxExternalCategory Apartments { get; } = new("real-estate/daily-rent/apartments");

        /// <summary>Дома / Дачи: <c>/nedvizhimost/posutochno_pochasovo/dachi/</c>.</summary>
        public OlxExternalCategory HousesDachas { get; } = new("real-estate/daily-rent/houses-dachas");

        /// <summary>Санатории / Дома отдыха: <c>/nedvizhimost/posutochno_pochasovo/sanatorii/</c>.</summary>
        public OlxExternalCategory SanatoriumsResorts { get; } = new("real-estate/daily-rent/sanatoriums-resorts");
    }

    /// <summary>Квартиры: <c>/nedvizhimost/kvartiry/</c>, with its child categories.</summary>
    public sealed class RealEstateApartmentsNode : OlxExternalCategory
    {
        internal RealEstateApartmentsNode()
            : base("real-estate/apartments")
        {
        }

        /// <summary>Аренда долгосрочная: <c>/nedvizhimost/kvartiry/arenda-dolgosrochnaya/</c>.</summary>
        public RealEstateApartmentsLongTermRentNode LongTermRent { get; } = new();

        /// <summary>Продажа: <c>/nedvizhimost/kvartiry/prodazha/</c>.</summary>
        public OlxExternalCategory Sale { get; } = new("real-estate/apartments/sale");

        /// <summary>Обмен: <c>/nedvizhimost/kvartiry/obmen/</c>.</summary>
        public OlxExternalCategory Exchange { get; } = new("real-estate/apartments/exchange");
    }

    /// <summary>Аренда долгосрочная: <c>/nedvizhimost/kvartiry/arenda-dolgosrochnaya/</c>, with its child categories.</summary>
    public sealed class RealEstateApartmentsLongTermRentNode : OlxExternalCategory
    {
        internal RealEstateApartmentsLongTermRentNode()
            : base("real-estate/apartments/long-term-rent")
        {
        }

        /// <summary>Квартиры: <c>/nedvizhimost/kvartiry/arenda-dolgosrochnaya/kvartiry_arenda/</c>.</summary>
        public OlxExternalCategory Apartments { get; } = new("real-estate/apartments/long-term-rent/apartments");

        /// <summary>Комнаты: <c>/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/</c>.</summary>
        public OlxExternalCategory Rooms { get; } = new("real-estate/apartments/long-term-rent/rooms");
    }

    /// <summary>Дома: <c>/nedvizhimost/doma/</c>, with its child categories.</summary>
    public sealed class RealEstateHousesNode : OlxExternalCategory
    {
        internal RealEstateHousesNode()
            : base("real-estate/houses")
        {
        }

        /// <summary>Аренда долгосрочная: <c>/nedvizhimost/doma/arenda-dolgosrochnaya/</c>.</summary>
        public OlxExternalCategory LongTermRent { get; } = new("real-estate/houses/long-term-rent");

        /// <summary>Продажа: <c>/nedvizhimost/doma/prodazha/</c>.</summary>
        public OlxExternalCategory Sale { get; } = new("real-estate/houses/sale");

        /// <summary>Обмен: <c>/nedvizhimost/doma/obmen/</c>.</summary>
        public OlxExternalCategory Exchange { get; } = new("real-estate/houses/exchange");
    }

    /// <summary>Земля: <c>/nedvizhimost/zemlja/</c>, with its child categories.</summary>
    public sealed class RealEstateLandNode : OlxExternalCategory
    {
        internal RealEstateLandNode()
            : base("real-estate/land")
        {
        }

        /// <summary>Аренда: <c>/nedvizhimost/zemlja/arenda/</c>.</summary>
        public OlxExternalCategory Rent { get; } = new("real-estate/land/rent");

        /// <summary>Продажа: <c>/nedvizhimost/zemlja/prodazha/</c>.</summary>
        public OlxExternalCategory Sale { get; } = new("real-estate/land/sale");
    }

    /// <summary>Гаражи / стоянки: <c>/nedvizhimost/garazhi-stoyanki/</c>, with its child categories.</summary>
    public sealed class RealEstateGaragesParkingNode : OlxExternalCategory
    {
        internal RealEstateGaragesParkingNode()
            : base("real-estate/garages-parking")
        {
        }

        /// <summary>Аренда: <c>/nedvizhimost/garazhi-stoyanki/arenda/</c>.</summary>
        public OlxExternalCategory Rent { get; } = new("real-estate/garages-parking/rent");

        /// <summary>Продажа: <c>/nedvizhimost/garazhi-stoyanki/prodazha/</c>.</summary>
        public OlxExternalCategory Sale { get; } = new("real-estate/garages-parking/sale");
    }

    /// <summary>Коммерческие помещения: <c>/nedvizhimost/kommercheskie-pomeshcheniya/</c>, with its child categories.</summary>
    public sealed class RealEstateCommercialPremisesNode : OlxExternalCategory
    {
        internal RealEstateCommercialPremisesNode()
            : base("real-estate/commercial-premises")
        {
        }

        /// <summary>Аренда: <c>/nedvizhimost/kommercheskie-pomeshcheniya/arenda/</c>.</summary>
        public OlxExternalCategory Rent { get; } = new("real-estate/commercial-premises/rent");

        /// <summary>Продажа: <c>/nedvizhimost/kommercheskie-pomeshcheniya/prodazha/</c>.</summary>
        public OlxExternalCategory Sale { get; } = new("real-estate/commercial-premises/sale");
    }

    /// <summary>Транспорт: <c>/transport/</c>, with its child categories.</summary>
    public sealed class TransportNode : OlxExternalCategory
    {
        internal TransportNode()
            : base("transport")
        {
        }

        /// <summary>Легковые автомобили: <c>/transport/legkovye-avtomobili/</c>.</summary>
        public TransportCarsNode Cars { get; } = new();

        /// <summary>Автозапчасти и аксессуары: <c>/transport/avtozapchasti-i-aksessuary/</c>.</summary>
        public TransportCarPartsAndAccessoriesNode CarPartsAndAccessories { get; } = new();

        /// <summary>Шины, диски и колёса: <c>/transport/shiny-diski-i-kolesa/</c>.</summary>
        public TransportTiresRimsWheelsNode TiresRimsWheels { get; } = new();

        /// <summary>Мото: <c>/transport/moto/</c>.</summary>
        public TransportMotoNode Moto { get; } = new();

        /// <summary>Мотозапчасти и аксессуары: <c>/transport/motozapchasti-i-aksessuary/</c>.</summary>
        public TransportMotoPartsAndAccessoriesNode MotoPartsAndAccessories { get; } = new();

        /// <summary>Другой транспорт: <c>/transport/drugoy-transport/</c>.</summary>
        public OlxExternalCategory OtherTransport { get; } = new("transport/other-transport");

        /// <summary>Автобусы: <c>/transport/avtobusy/</c>.</summary>
        public OlxExternalCategory Buses { get; } = new("transport/buses");

        /// <summary>Грузовые автомобили: <c>/transport/gruzovye-avtomobili/</c>.</summary>
        public OlxExternalCategory CargoVehicles { get; } = new("transport/cargo-vehicles");

        /// <summary>Прицепы: <c>/transport/pritsepy/</c>.</summary>
        public OlxExternalCategory Trailers { get; } = new("transport/trailers");

        /// <summary>Спецтехника: <c>/transport/spetstehnika/</c>.</summary>
        public TransportSpecialMachineryNode SpecialMachinery { get; } = new();

        /// <summary>Сельхозтехника: <c>/transport/selhoztehnika/</c>.</summary>
        public OlxExternalCategory FarmMachinery { get; } = new("transport/farm-machinery");

        /// <summary>Запчасти для спец / с.х. техники: <c>/transport/zapchasti-dlya-spets-sh-tehniki/</c>.</summary>
        public OlxExternalCategory SpecialFarmMachineryParts { get; } = new("transport/special-farm-machinery-parts");

        /// <summary>Водный транспорт: <c>/transport/vodnyy-transport/</c>.</summary>
        public OlxExternalCategory WaterTransport { get; } = new("transport/water-transport");

        /// <summary>Прочие запчасти: <c>/transport/prochie-zapchasti/</c>.</summary>
        public OlxExternalCategory OtherParts { get; } = new("transport/other-parts");
    }

    /// <summary>Легковые автомобили: <c>/transport/legkovye-avtomobili/</c>, with its child categories.</summary>
    public sealed class TransportCarsNode : OlxExternalCategory
    {
        internal TransportCarsNode()
            : base("transport/cars")
        {
        }

        /// <summary>Chevrolet: <c>/transport/legkovye-avtomobili/chevrolet/</c>.</summary>
        public OlxExternalCategory Chevrolet { get; } = new("transport/cars/chevrolet");

        /// <summary>Daewoo: <c>/transport/legkovye-avtomobili/daewoo/</c>.</summary>
        public OlxExternalCategory Daewoo { get; } = new("transport/cars/daewoo");

        /// <summary>BYD: <c>/transport/legkovye-avtomobili/byd/</c>.</summary>
        public OlxExternalCategory Byd { get; } = new("transport/cars/byd");

        /// <summary>Kia: <c>/transport/legkovye-avtomobili/kia/</c>.</summary>
        public OlxExternalCategory Kia { get; } = new("transport/cars/kia");

        /// <summary>Hyundai: <c>/transport/legkovye-avtomobili/hyundai/</c>.</summary>
        public OlxExternalCategory Hyundai { get; } = new("transport/cars/hyundai");

        /// <summary>Mercedes: <c>/transport/legkovye-avtomobili/mercedes/</c>.</summary>
        public OlxExternalCategory Mercedes { get; } = new("transport/cars/mercedes");

        /// <summary>BMW: <c>/transport/legkovye-avtomobili/bmw/</c>.</summary>
        public OlxExternalCategory Bmw { get; } = new("transport/cars/bmw");

        /// <summary>Aito: <c>/transport/legkovye-avtomobili/aito/</c>.</summary>
        public OlxExternalCategory Aito { get; } = new("transport/cars/aito");

        /// <summary>Audi: <c>/transport/legkovye-avtomobili/audi/</c>.</summary>
        public OlxExternalCategory Audi { get; } = new("transport/cars/audi");

        /// <summary>Avatr: <c>/transport/legkovye-avtomobili/avatr/</c>.</summary>
        public OlxExternalCategory Avatr { get; } = new("transport/cars/avatr");

        /// <summary>Baic: <c>/transport/legkovye-avtomobili/baic/</c>.</summary>
        public OlxExternalCategory Baic { get; } = new("transport/cars/baic");

        /// <summary>Baw: <c>/transport/legkovye-avtomobili/baw/</c>.</summary>
        public OlxExternalCategory Baw { get; } = new("transport/cars/baw");

        /// <summary>Beijing: <c>/transport/legkovye-avtomobili/beijing/</c>.</summary>
        public OlxExternalCategory Beijing { get; } = new("transport/cars/beijing");

        /// <summary>Bestune: <c>/transport/legkovye-avtomobili/bestune/</c>.</summary>
        public OlxExternalCategory Bestune { get; } = new("transport/cars/bestune");

        /// <summary>Buick: <c>/transport/legkovye-avtomobili/buick/</c>.</summary>
        public OlxExternalCategory Buick { get; } = new("transport/cars/buick");

        /// <summary>Cadillac: <c>/transport/legkovye-avtomobili/cadillac/</c>.</summary>
        public OlxExternalCategory Cadillac { get; } = new("transport/cars/cadillac");

        /// <summary>Changan: <c>/transport/legkovye-avtomobili/changan/</c>.</summary>
        public OlxExternalCategory Changan { get; } = new("transport/cars/changan");

        /// <summary>Chery: <c>/transport/legkovye-avtomobili/cherry/</c>.</summary>
        public OlxExternalCategory Chery { get; } = new("transport/cars/chery");

        /// <summary>Citroen: <c>/transport/legkovye-avtomobili/citroen/</c>.</summary>
        public OlxExternalCategory Citroen { get; } = new("transport/cars/citroen");

        /// <summary>Deepal: <c>/transport/legkovye-avtomobili/deepal/</c>.</summary>
        public OlxExternalCategory Deepal { get; } = new("transport/cars/deepal");

        /// <summary>Denza: <c>/transport/legkovye-avtomobili/denza/</c>.</summary>
        public OlxExternalCategory Denza { get; } = new("transport/cars/denza");

        /// <summary>Dongfeng: <c>/transport/legkovye-avtomobili/donfeng/</c>.</summary>
        public OlxExternalCategory Dongfeng { get; } = new("transport/cars/dongfeng");

        /// <summary>Enovate: <c>/transport/legkovye-avtomobili/enovate/</c>.</summary>
        public OlxExternalCategory Enovate { get; } = new("transport/cars/enovate");

        /// <summary>Faw: <c>/transport/legkovye-avtomobili/faw/</c>.</summary>
        public OlxExternalCategory Faw { get; } = new("transport/cars/faw");

        /// <summary>Fiat: <c>/transport/legkovye-avtomobili/fiat/</c>.</summary>
        public OlxExternalCategory Fiat { get; } = new("transport/cars/fiat");

        /// <summary>Foton: <c>/transport/legkovye-avtomobili/foton/</c>.</summary>
        public OlxExternalCategory Foton { get; } = new("transport/cars/foton");

        /// <summary>Ford: <c>/transport/legkovye-avtomobili/ford/</c>.</summary>
        public OlxExternalCategory Ford { get; } = new("transport/cars/ford");

        /// <summary>GAC: <c>/transport/legkovye-avtomobili/gac/</c>.</summary>
        public OlxExternalCategory Gac { get; } = new("transport/cars/gac");

        /// <summary>Geely: <c>/transport/legkovye-avtomobili/geely/</c>.</summary>
        public OlxExternalCategory Geely { get; } = new("transport/cars/geely");

        /// <summary>Genesis: <c>/transport/legkovye-avtomobili/genesis/</c>.</summary>
        public OlxExternalCategory Genesis { get; } = new("transport/cars/genesis");

        /// <summary>Great Wall: <c>/transport/legkovye-avtomobili/great_wall/</c>.</summary>
        public OlxExternalCategory GreatWall { get; } = new("transport/cars/great-wall");

        /// <summary>Haval: <c>/transport/legkovye-avtomobili/haval/</c>.</summary>
        public OlxExternalCategory Haval { get; } = new("transport/cars/haval");

        /// <summary>Honda: <c>/transport/legkovye-avtomobili/honda/</c>.</summary>
        public OlxExternalCategory Honda { get; } = new("transport/cars/honda");

        /// <summary>Hongqi: <c>/transport/legkovye-avtomobili/hongqi/</c>.</summary>
        public OlxExternalCategory Hongqi { get; } = new("transport/cars/hongqi");

        /// <summary>Huawei: <c>/transport/legkovye-avtomobili/huawei/</c>.</summary>
        public OlxExternalCategory Huawei { get; } = new("transport/cars/huawei");

        /// <summary>Infiniti: <c>/transport/legkovye-avtomobili/infiniti/</c>.</summary>
        public OlxExternalCategory Infiniti { get; } = new("transport/cars/infiniti");

        /// <summary>Isuzu: <c>/transport/legkovye-avtomobili/isuzu/</c>.</summary>
        public OlxExternalCategory Isuzu { get; } = new("transport/cars/isuzu");

        /// <summary>JAC: <c>/transport/legkovye-avtomobili/jac/</c>.</summary>
        public OlxExternalCategory Jac { get; } = new("transport/cars/jac");

        /// <summary>Jeep: <c>/transport/legkovye-avtomobili/jeep/</c>.</summary>
        public OlxExternalCategory Jeep { get; } = new("transport/cars/jeep");

        /// <summary>Jetour: <c>/transport/legkovye-avtomobili/jetour/</c>.</summary>
        public OlxExternalCategory Jetour { get; } = new("transport/cars/jetour");

        /// <summary>Kaiyi: <c>/transport/legkovye-avtomobili/kaiyi/</c>.</summary>
        public OlxExternalCategory Kaiyi { get; } = new("transport/cars/kaiyi");

        /// <summary>KGM: <c>/transport/legkovye-avtomobili/kgm/</c>.</summary>
        public OlxExternalCategory Kgm { get; } = new("transport/cars/kgm");

        /// <summary>Land Rover: <c>/transport/legkovye-avtomobili/land_rover/</c>.</summary>
        public OlxExternalCategory LandRover { get; } = new("transport/cars/land-rover");

        /// <summary>Leapmotor: <c>/transport/legkovye-avtomobili/leapmotor/</c>.</summary>
        public OlxExternalCategory Leapmotor { get; } = new("transport/cars/leapmotor");

        /// <summary>Lexus: <c>/transport/legkovye-avtomobili/lexus/</c>.</summary>
        public OlxExternalCategory Lexus { get; } = new("transport/cars/lexus");

        /// <summary>Li: <c>/transport/legkovye-avtomobili/li/</c>.</summary>
        public OlxExternalCategory LiAuto { get; } = new("transport/cars/li-auto");

        /// <summary>Lincoln: <c>/transport/legkovye-avtomobili/lincoln/</c>.</summary>
        public OlxExternalCategory Lincoln { get; } = new("transport/cars/lincoln");

        /// <summary>Lynk: <c>/transport/legkovye-avtomobili/lynk/</c>.</summary>
        public OlxExternalCategory LynkCo { get; } = new("transport/cars/lynk-co");

        /// <summary>Mazda: <c>/transport/legkovye-avtomobili/mazda/</c>.</summary>
        public OlxExternalCategory Mazda { get; } = new("transport/cars/mazda");

        /// <summary>MG: <c>/transport/legkovye-avtomobili/mg/</c>.</summary>
        public OlxExternalCategory Mg { get; } = new("transport/cars/mg");

        /// <summary>Mitsubishi: <c>/transport/legkovye-avtomobili/mitsubishi/</c>.</summary>
        public OlxExternalCategory Mitsubishi { get; } = new("transport/cars/mitsubishi");

        /// <summary>Neta: <c>/transport/legkovye-avtomobili/neta/</c>.</summary>
        public OlxExternalCategory Neta { get; } = new("transport/cars/neta");

        /// <summary>Nio: <c>/transport/legkovye-avtomobili/nio/</c>.</summary>
        public OlxExternalCategory Nio { get; } = new("transport/cars/nio");

        /// <summary>Nissan: <c>/transport/legkovye-avtomobili/nissan/</c>.</summary>
        public OlxExternalCategory Nissan { get; } = new("transport/cars/nissan");

        /// <summary>Opel: <c>/transport/legkovye-avtomobili/opel/</c>.</summary>
        public OlxExternalCategory Opel { get; } = new("transport/cars/opel");

        /// <summary>ORA: <c>/transport/legkovye-avtomobili/ora/</c>.</summary>
        public OlxExternalCategory Ora { get; } = new("transport/cars/ora");

        /// <summary>Rang rover: <c>/transport/legkovye-avtomobili/rang_rover/</c>.</summary>
        public OlxExternalCategory RangeRover { get; } = new("transport/cars/range-rover");

        /// <summary>Renault: <c>/transport/legkovye-avtomobili/renault/</c>.</summary>
        public OlxExternalCategory Renault { get; } = new("transport/cars/renault");

        /// <summary>Rox Stone: <c>/transport/legkovye-avtomobili/rox_stone/</c>.</summary>
        public OlxExternalCategory RoxStone { get; } = new("transport/cars/rox-stone");

        /// <summary>Peugeot: <c>/transport/legkovye-avtomobili/peugeot/</c>.</summary>
        public OlxExternalCategory Peugeot { get; } = new("transport/cars/peugeot");

        /// <summary>Soueast: <c>/transport/legkovye-avtomobili/soueast/</c>.</summary>
        public OlxExternalCategory Soueast { get; } = new("transport/cars/soueast");

        /// <summary>Suzuki: <c>/transport/legkovye-avtomobili/suzuki/</c>.</summary>
        public OlxExternalCategory Suzuki { get; } = new("transport/cars/suzuki");

        /// <summary>SWM: <c>/transport/legkovye-avtomobili/swm/</c>.</summary>
        public OlxExternalCategory Swm { get; } = new("transport/cars/swm");

        /// <summary>Porsche: <c>/transport/legkovye-avtomobili/porsche/</c>.</summary>
        public OlxExternalCategory Porsche { get; } = new("transport/cars/porsche");

        /// <summary>Skoda: <c>/transport/legkovye-avtomobili/skoda/</c>.</summary>
        public OlxExternalCategory Skoda { get; } = new("transport/cars/skoda");

        /// <summary>Tesla: <c>/transport/legkovye-avtomobili/tesla/</c>.</summary>
        public OlxExternalCategory Tesla { get; } = new("transport/cars/tesla");

        /// <summary>Volvo: <c>/transport/legkovye-avtomobili/volvo/</c>.</summary>
        public OlxExternalCategory Volvo { get; } = new("transport/cars/volvo");

        /// <summary>Voyah: <c>/transport/legkovye-avtomobili/voyah/</c>.</summary>
        public OlxExternalCategory Voyah { get; } = new("transport/cars/voyah");

        /// <summary>Weltmeister: <c>/transport/legkovye-avtomobili/weltmeister/</c>.</summary>
        public OlxExternalCategory Weltmeister { get; } = new("transport/cars/weltmeister");

        /// <summary>Wuling: <c>/transport/legkovye-avtomobili/wuling/</c>.</summary>
        public OlxExternalCategory Wuling { get; } = new("transport/cars/wuling");

        /// <summary>Xiaomi: <c>/transport/legkovye-avtomobili/xiaomi/</c>.</summary>
        public OlxExternalCategory Xiaomi { get; } = new("transport/cars/xiaomi");

        /// <summary>Toyota: <c>/transport/legkovye-avtomobili/toyota/</c>.</summary>
        public OlxExternalCategory Toyota { get; } = new("transport/cars/toyota");

        /// <summary>Volkswagen: <c>/transport/legkovye-avtomobili/volkswagen/</c>.</summary>
        public OlxExternalCategory Volkswagen { get; } = new("transport/cars/volkswagen");

        /// <summary>Zeekr: <c>/transport/legkovye-avtomobili/zeekr/</c>.</summary>
        public OlxExternalCategory Zeekr { get; } = new("transport/cars/zeekr");

        /// <summary>Xpeng: <c>/transport/legkovye-avtomobili/xpeng/</c>.</summary>
        public OlxExternalCategory Xpeng { get; } = new("transport/cars/xpeng");

        /// <summary>ВАЗ: <c>/transport/legkovye-avtomobili/vaz/</c>.</summary>
        public OlxExternalCategory Vaz { get; } = new("transport/cars/vaz");

        /// <summary>ГАЗ: <c>/transport/legkovye-avtomobili/gaz/</c>.</summary>
        public OlxExternalCategory Gaz { get; } = new("transport/cars/gaz");

        /// <summary>ЗАЗ: <c>/transport/legkovye-avtomobili/zaz/</c>.</summary>
        public OlxExternalCategory Zaz { get; } = new("transport/cars/zaz");

        /// <summary>ИЖ: <c>/transport/legkovye-avtomobili/izh/</c>.</summary>
        public OlxExternalCategory Izh { get; } = new("transport/cars/izh");

        /// <summary>Москвич: <c>/transport/legkovye-avtomobili/moskvich/</c>.</summary>
        public OlxExternalCategory Moskvich { get; } = new("transport/cars/moskvich");

        /// <summary>УАЗ: <c>/transport/legkovye-avtomobili/uaz/</c>.</summary>
        public OlxExternalCategory Uaz { get; } = new("transport/cars/uaz");

        /// <summary>Другие: <c>/transport/legkovye-avtomobili/drugie/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("transport/cars/other");
    }

    /// <summary>Автозапчасти и аксессуары: <c>/transport/avtozapchasti-i-aksessuary/</c>, with its child categories.</summary>
    public sealed class TransportCarPartsAndAccessoriesNode : OlxExternalCategory
    {
        internal TransportCarPartsAndAccessoriesNode()
            : base("transport/car-parts-and-accessories")
        {
        }

        /// <summary>Автозапчасти: <c>/transport/avtozapchasti-i-aksessuary/avtozapchasti/</c>.</summary>
        public OlxExternalCategory CarParts { get; } = new("transport/car-parts-and-accessories/car-parts");

        /// <summary>Аксессуары для авто: <c>/transport/avtozapchasti-i-aksessuary/aksessuary-dlya-avto/</c>.</summary>
        public OlxExternalCategory CarAccessories { get; } = new("transport/car-parts-and-accessories/car-accessories");

        /// <summary>Автозвук: <c>/transport/avtozapchasti-i-aksessuary/avtozvuk/</c>.</summary>
        public OlxExternalCategory CarAudio { get; } = new("transport/car-parts-and-accessories/car-audio");

        /// <summary>Транспорт на запчасти: <c>/transport/avtozapchasti-i-aksessuary/transport-na-zapchasti/</c>.</summary>
        public OlxExternalCategory VehiclesForParts { get; } = new("transport/car-parts-and-accessories/vehicles-for-parts");

        /// <summary>GPS-навигаторы / авторегистраторы: <c>/transport/avtozapchasti-i-aksessuary/gps-navigatory-avtoregistratory/</c>.</summary>
        public OlxExternalCategory GpsNavigatorsDashcams { get; } = new("transport/car-parts-and-accessories/gps-navigators-dashcams");
    }

    /// <summary>Шины, диски и колёса: <c>/transport/shiny-diski-i-kolesa/</c>, with its child categories.</summary>
    public sealed class TransportTiresRimsWheelsNode : OlxExternalCategory
    {
        internal TransportTiresRimsWheelsNode()
            : base("transport/tires-rims-wheels")
        {
        }

        /// <summary>Автошины: <c>/transport/shiny-diski-i-kolesa/avtoshiny/</c>.</summary>
        public OlxExternalCategory CarTires { get; } = new("transport/tires-rims-wheels/car-tires");

        /// <summary>Мотошины: <c>/transport/shiny-diski-i-kolesa/motoshiny/</c>.</summary>
        public OlxExternalCategory MotoTires { get; } = new("transport/tires-rims-wheels/moto-tires");

        /// <summary>Диски: <c>/transport/shiny-diski-i-kolesa/diski/</c>.</summary>
        public OlxExternalCategory Discs { get; } = new("transport/tires-rims-wheels/discs");

        /// <summary>Колеса в сборе: <c>/transport/shiny-diski-i-kolesa/kolesa-v-sbore/</c>.</summary>
        public OlxExternalCategory WheelsAssembled { get; } = new("transport/tires-rims-wheels/wheels-assembled");

        /// <summary>Колпаки: <c>/transport/shiny-diski-i-kolesa/kolpaki/</c>.</summary>
        public OlxExternalCategory Hubcaps { get; } = new("transport/tires-rims-wheels/hubcaps");
    }

    /// <summary>Мото: <c>/transport/moto/</c>, with its child categories.</summary>
    public sealed class TransportMotoNode : OlxExternalCategory
    {
        internal TransportMotoNode()
            : base("transport/moto")
        {
        }

        /// <summary>Мопеды / скутеры: <c>/transport/moto/mopedy-skutery/</c>.</summary>
        public OlxExternalCategory MopedsScooters { get; } = new("transport/moto/mopeds-scooters");

        /// <summary>Квадроциклы: <c>/transport/moto/kvadrotsikly/</c>.</summary>
        public OlxExternalCategory Atvs { get; } = new("transport/moto/atvs");

        /// <summary>Мотоциклы: <c>/transport/moto/mototsikly/</c>.</summary>
        public OlxExternalCategory Motorcycles { get; } = new("transport/moto/motorcycles");

        /// <summary>Мото - прочее: <c>/transport/moto/moto-prochee/</c>.</summary>
        public OlxExternalCategory MotoOther { get; } = new("transport/moto/moto-other");
    }

    /// <summary>Мотозапчасти и аксессуары: <c>/transport/motozapchasti-i-aksessuary/</c>, with its child categories.</summary>
    public sealed class TransportMotoPartsAndAccessoriesNode : OlxExternalCategory
    {
        internal TransportMotoPartsAndAccessoriesNode()
            : base("transport/moto-parts-and-accessories")
        {
        }

        /// <summary>Мотозапчасти: <c>/transport/motozapchasti-i-aksessuary/motozapchasti/</c>.</summary>
        public OlxExternalCategory MotoParts { get; } = new("transport/moto-parts-and-accessories/moto-parts");

        /// <summary>Мотоэкипировка: <c>/transport/motozapchasti-i-aksessuary/motoekipirovka/</c>.</summary>
        public OlxExternalCategory MotoGear { get; } = new("transport/moto-parts-and-accessories/moto-gear");

        /// <summary>Мото аксессуары: <c>/transport/motozapchasti-i-aksessuary/moto-aksessuary/</c>.</summary>
        public OlxExternalCategory MotoAccessories { get; } = new("transport/moto-parts-and-accessories/moto-accessories");
    }

    /// <summary>Спецтехника: <c>/transport/spetstehnika/</c>, with its child categories.</summary>
    public sealed class TransportSpecialMachineryNode : OlxExternalCategory
    {
        internal TransportSpecialMachineryNode()
            : base("transport/special-machinery")
        {
        }

        /// <summary>Грузовики: <c>/transport/spetstehnika/commercial/</c>.</summary>
        public OlxExternalCategory Trucks { get; } = new("transport/special-machinery/trucks");

        /// <summary>Автокран: <c>/transport/spetstehnika/avtocrane/</c>.</summary>
        public OlxExternalCategory TruckCranes { get; } = new("transport/special-machinery/truck-cranes");

        /// <summary>Погрузчик: <c>/transport/spetstehnika/loaders/</c>.</summary>
        public OlxExternalCategory Loaders { get; } = new("transport/special-machinery/loaders");

        /// <summary>Экскаваторы: <c>/transport/spetstehnika/excavators/</c>.</summary>
        public OlxExternalCategory Excavators { get; } = new("transport/special-machinery/excavators");

        /// <summary>Бетономешалки: <c>/transport/spetstehnika/concrete_mixer/</c>.</summary>
        public OlxExternalCategory ConcreteMixers { get; } = new("transport/special-machinery/concrete-mixers");

        /// <summary>Грейдеры: <c>/transport/spetstehnika/graders/</c>.</summary>
        public OlxExternalCategory Graders { get; } = new("transport/special-machinery/graders");

        /// <summary>Тягачи: <c>/transport/spetstehnika/hauler/</c>.</summary>
        public OlxExternalCategory TractorUnits { get; } = new("transport/special-machinery/tractor-units");

        /// <summary>Другие: <c>/transport/spetstehnika/vehicle_others/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("transport/special-machinery/other");
    }

    /// <summary>Дом и сад: <c>/dom-i-sad/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenNode : OlxExternalCategory
    {
        internal HomeAndGardenNode()
            : base("home-and-garden")
        {
        }

        /// <summary>Мебель: <c>/dom-i-sad/mebel/</c>.</summary>
        public HomeAndGardenFurnitureNode Furniture { get; } = new();

        /// <summary>Сад / огород: <c>/dom-i-sad/sad-ogorod/</c>.</summary>
        public HomeAndGardenGardenNode Garden { get; } = new();

        /// <summary>Предметы интерьера: <c>/dom-i-sad/predmety-interera/</c>.</summary>
        public HomeAndGardenInteriorItemsNode InteriorItems { get; } = new();

        /// <summary>Товары для строительства/ремонта: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesNode BuildingRepairSupplies { get; } = new();

        /// <summary>Инструменты: <c>/dom-i-sad/instrumenty/</c>.</summary>
        public HomeAndGardenToolsNode Tools { get; } = new();

        /// <summary>Комнатные растения: <c>/dom-i-sad/komnatnye-rasteniya/</c>.</summary>
        public HomeAndGardenHouseplantsNode Houseplants { get; } = new();

        /// <summary>Посуда / кухонная утварь: <c>/dom-i-sad/posuda-kuhonnaya-utvar/</c>.</summary>
        public HomeAndGardenTablewareKitchenwareNode TablewareKitchenware { get; } = new();

        /// <summary>Садовый инвентарь: <c>/dom-i-sad/sadovyy-inventar/</c>.</summary>
        public HomeAndGardenGardenToolsNode GardenTools { get; } = new();

        /// <summary>Хозяйственный инвентарь / бытовая химия: <c>/dom-i-sad/hozyaystvennyy-inventar/</c>.</summary>
        public HomeAndGardenHouseholdGoodsChemicalsNode HouseholdGoodsChemicals { get; } = new();

        /// <summary>Канцтовары / расходные материалы: <c>/dom-i-sad/kantstovary-rashodnye-materialy/</c>.</summary>
        public HomeAndGardenStationeryConsumablesNode StationeryConsumables { get; } = new();

        /// <summary>Продукты питания / Напитки: <c>/dom-i-sad/produkty-pitaniya-napitki/</c>.</summary>
        public HomeAndGardenFoodDrinksNode FoodDrinks { get; } = new();

        /// <summary>Бассейны: <c>/dom-i-sad/pools/</c>.</summary>
        public OlxExternalCategory Pools { get; } = new("home-and-garden/pools");

        /// <summary>Прочие товары для дома: <c>/dom-i-sad/prochie-tovary-dlya-doma/</c>.</summary>
        public OlxExternalCategory OtherHomeGoods { get; } = new("home-and-garden/other-home-goods");
    }

    /// <summary>Мебель: <c>/dom-i-sad/mebel/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenFurnitureNode : OlxExternalCategory
    {
        internal HomeAndGardenFurnitureNode()
            : base("home-and-garden/furniture")
        {
        }

        /// <summary>Мебель для гостиной: <c>/dom-i-sad/mebel/mebel-dlya-gostinoy/</c>.</summary>
        public OlxExternalCategory LivingRoomFurniture { get; } = new("home-and-garden/furniture/living-room-furniture");

        /// <summary>Мебель для спальни: <c>/dom-i-sad/mebel/mebel-dlya-spalni/</c>.</summary>
        public OlxExternalCategory BedroomFurniture { get; } = new("home-and-garden/furniture/bedroom-furniture");

        /// <summary>Мебель для прихожей: <c>/dom-i-sad/mebel/mebel-dlya-prihozhey/</c>.</summary>
        public OlxExternalCategory HallwayFurniture { get; } = new("home-and-garden/furniture/hallway-furniture");

        /// <summary>Кухонная мебель: <c>/dom-i-sad/mebel/kuhonnaya-mebel/</c>.</summary>
        public OlxExternalCategory KitchenFurniture { get; } = new("home-and-garden/furniture/kitchen-furniture");

        /// <summary>Мебель для ванной комнаты: <c>/dom-i-sad/mebel/mebel-dlya-vannoy-komnaty/</c>.</summary>
        public OlxExternalCategory BathroomFurniture { get; } = new("home-and-garden/furniture/bathroom-furniture");

        /// <summary>Офисная мебель: <c>/dom-i-sad/mebel/ofisnaya-mebel/</c>.</summary>
        public OlxExternalCategory OfficeFurniture { get; } = new("home-and-garden/furniture/office-furniture");

        /// <summary>Мебель на заказ: <c>/dom-i-sad/mebel/mebel-na-zakaz/</c>.</summary>
        public OlxExternalCategory CustomFurniture { get; } = new("home-and-garden/furniture/custom-furniture");

        /// <summary>Садовая мебель: <c>/dom-i-sad/mebel/sadovaya-mebel/</c>.</summary>
        public OlxExternalCategory GardenFurniture { get; } = new("home-and-garden/furniture/garden-furniture");

        /// <summary>Специализированная мебель: <c>/dom-i-sad/mebel/spetsializirovannaya-mebel/</c>.</summary>
        public OlxExternalCategory SpecializedFurniture { get; } = new("home-and-garden/furniture/specialized-furniture");
    }

    /// <summary>Сад / огород: <c>/dom-i-sad/sad-ogorod/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenGardenNode : OlxExternalCategory
    {
        internal HomeAndGardenGardenNode()
            : base("home-and-garden/garden")
        {
        }

        /// <summary>Газон: <c>/dom-i-sad/sad-ogorod/lawn/</c>.</summary>
        public OlxExternalCategory Lawn { get; } = new("home-and-garden/garden/lawn");

        /// <summary>Семена и саженцы: <c>/dom-i-sad/sad-ogorod/seeds_and_seedlings/</c>.</summary>
        public OlxExternalCategory SeedsSeedlings { get; } = new("home-and-garden/garden/seeds-seedlings");

        /// <summary>Микроклимат: <c>/dom-i-sad/sad-ogorod/microclimate/</c>.</summary>
        public OlxExternalCategory Microclimate { get; } = new("home-and-garden/garden/microclimate");

        /// <summary>Горшки и кашпо: <c>/dom-i-sad/sad-ogorod/pots_and_planters/</c>.</summary>
        public OlxExternalCategory PotsPlanters { get; } = new("home-and-garden/garden/pots-planters");

        /// <summary>Удобрения: <c>/dom-i-sad/sad-ogorod/fertilizers/</c>.</summary>
        public OlxExternalCategory Fertilizers { get; } = new("home-and-garden/garden/fertilizers");

        /// <summary>Грунты и субстраты: <c>/dom-i-sad/sad-ogorod/soils_and_substrates/</c>.</summary>
        public OlxExternalCategory SoilsSubstrates { get; } = new("home-and-garden/garden/soils-substrates");

        /// <summary>Другое: <c>/dom-i-sad/sad-ogorod/garden_others/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/garden/other");
    }

    /// <summary>Предметы интерьера: <c>/dom-i-sad/predmety-interera/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenInteriorItemsNode : OlxExternalCategory
    {
        internal HomeAndGardenInteriorItemsNode()
            : base("home-and-garden/interior-items")
        {
        }

        /// <summary>Светильники: <c>/dom-i-sad/predmety-interera/svetilniki/</c>.</summary>
        public HomeAndGardenInteriorItemsLightFixturesNode LightFixtures { get; } = new();

        /// <summary>Текстиль: <c>/dom-i-sad/predmety-interera/tekstil/</c>.</summary>
        public OlxExternalCategory Textiles { get; } = new("home-and-garden/interior-items/textiles");

        /// <summary>Декор окон: <c>/dom-i-sad/predmety-interera/dekor-okon/</c>.</summary>
        public HomeAndGardenInteriorItemsWindowDecorNode WindowDecor { get; } = new();

        /// <summary>Ковры: <c>/dom-i-sad/predmety-interera/rugs/</c>.</summary>
        public OlxExternalCategory Carpets { get; } = new("home-and-garden/interior-items/carpets");

        /// <summary>Картины, постеры и рамки: <c>/dom-i-sad/predmety-interera/paintings_posters_and_frames/</c>.</summary>
        public OlxExternalCategory PaintingsPostersFrames { get; } = new("home-and-garden/interior-items/paintings-posters-frames");

        /// <summary>Вазы и искусственные цветы: <c>/dom-i-sad/predmety-interera/vases_and_artificial_flowers/</c>.</summary>
        public OlxExternalCategory VasesArtificialFlowers { get; } = new("home-and-garden/interior-items/vases-artificial-flowers");

        /// <summary>Ароматы для дома и свечи: <c>/dom-i-sad/predmety-interera/home_fragrances_and_candles/</c>.</summary>
        public OlxExternalCategory HomeFragrancesCandles { get; } = new("home-and-garden/interior-items/home-fragrances-candles");

        /// <summary>Предметы для хранения: <c>/dom-i-sad/predmety-interera/storage_items/</c>.</summary>
        public OlxExternalCategory StorageItems { get; } = new("home-and-garden/interior-items/storage-items");

        /// <summary>Праздничный декор: <c>/dom-i-sad/predmety-interera/holiday_decor/</c>.</summary>
        public OlxExternalCategory HolidayDecor { get; } = new("home-and-garden/interior-items/holiday-decor");

        /// <summary>Иные предметы интерьера: <c>/dom-i-sad/predmety-interera/inye-predmety-interera/</c>.</summary>
        public OlxExternalCategory OtherInteriorItems { get; } = new("home-and-garden/interior-items/other-interior-items");
    }

    /// <summary>Светильники: <c>/dom-i-sad/predmety-interera/svetilniki/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenInteriorItemsLightFixturesNode : OlxExternalCategory
    {
        internal HomeAndGardenInteriorItemsLightFixturesNode()
            : base("home-and-garden/interior-items/light-fixtures")
        {
        }

        /// <summary>Потолочные и настенные: <c>/dom-i-sad/predmety-interera/svetilniki/ceiling_and_wall_lights/</c>.</summary>
        public OlxExternalCategory CeilingAndWallLamps { get; } = new("home-and-garden/interior-items/light-fixtures/ceiling-and-wall-lamps");

        /// <summary>Светодиодные: <c>/dom-i-sad/predmety-interera/svetilniki/led_lights/</c>.</summary>
        public OlxExternalCategory Led { get; } = new("home-and-garden/interior-items/light-fixtures/led");

        /// <summary>Настольные и напольные: <c>/dom-i-sad/predmety-interera/svetilniki/table_and_floor_lamps/</c>.</summary>
        public OlxExternalCategory TableAndFloorLamps { get; } = new("home-and-garden/interior-items/light-fixtures/table-and-floor-lamps");

        /// <summary>Гирлянды: <c>/dom-i-sad/predmety-interera/svetilniki/string_lights/</c>.</summary>
        public OlxExternalCategory Garlands { get; } = new("home-and-garden/interior-items/light-fixtures/garlands");

        /// <summary>Уличные: <c>/dom-i-sad/predmety-interera/svetilniki/outdoor_lights/</c>.</summary>
        public OlxExternalCategory OutdoorLights { get; } = new("home-and-garden/interior-items/light-fixtures/outdoor-lights");

        /// <summary>Комплектующие: <c>/dom-i-sad/predmety-interera/svetilniki/lighting_components/</c>.</summary>
        public OlxExternalCategory Components { get; } = new("home-and-garden/interior-items/light-fixtures/components");

        /// <summary>Другое: <c>/dom-i-sad/predmety-interera/svetilniki/lighting_others/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/interior-items/light-fixtures/other");
    }

    /// <summary>Декор окон: <c>/dom-i-sad/predmety-interera/dekor-okon/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenInteriorItemsWindowDecorNode : OlxExternalCategory
    {
        internal HomeAndGardenInteriorItemsWindowDecorNode()
            : base("home-and-garden/interior-items/window-decor")
        {
        }

        /// <summary>Шторы: <c>/dom-i-sad/predmety-interera/dekor-okon/curtains/</c>.</summary>
        public OlxExternalCategory Curtains { get; } = new("home-and-garden/interior-items/window-decor/curtains");

        /// <summary>Жалюзи: <c>/dom-i-sad/predmety-interera/dekor-okon/blinds/</c>.</summary>
        public OlxExternalCategory Blinds { get; } = new("home-and-garden/interior-items/window-decor/blinds");

        /// <summary>Карнизы: <c>/dom-i-sad/predmety-interera/dekor-okon/rods/</c>.</summary>
        public OlxExternalCategory CurtainRods { get; } = new("home-and-garden/interior-items/window-decor/curtain-rods");
    }

    /// <summary>Товары для строительства/ремонта: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesNode()
            : base("home-and-garden/building-repair-supplies")
        {
        }

        /// <summary>Сантехника: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesPlumbingNode Plumbing { get; } = new();

        /// <summary>Вентиляция: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesVentilationNode Ventilation { get; } = new();

        /// <summary>Отопление: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesHeatingNode Heating { get; } = new();

        /// <summary>Электрика: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesElectricalNode Electrical { get; } = new();

        /// <summary>Пиломатериалы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesLumberNode Lumber { get; } = new();

        /// <summary>Отделочные и облицовочные материалы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsNode FinishingCladdingMaterials { get; } = new();

        /// <summary>Окна / двери / стеклo / зеркала: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsNode WindowsDoorsGlassMirrors { get; } = new();

        /// <summary>Лакокрасочные материалы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesPaintsCoatingsNode PaintsCoatings { get; } = new();

        /// <summary>Металлопрокат / арматура: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesRolledMetalRebarNode RolledMetalRebar { get; } = new();

        /// <summary>Элементы крепежа: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesFastenersNode Fasteners { get; } = new();

        /// <summary>Кирпич / бетон / пеноблоки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/</c>.</summary>
        public HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksNode BricksConcreteFoamBlocks { get; } = new();

        /// <summary>Сетки и армирующие материалы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/meshes_and_reinforcing_materials/</c>.</summary>
        public OlxExternalCategory MeshesReinforcement { get; } = new("home-and-garden/building-repair-supplies/meshes-reinforcement");

        /// <summary>Пластики / поликарбонат / листовые материалы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/plastics_polycarbonate_and_sheet_materials/</c>.</summary>
        public OlxExternalCategory PlasticsPolycarbonateSheets { get; } = new("home-and-garden/building-repair-supplies/plastics-polycarbonate-sheets");

        /// <summary>Прочие стройматериалы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/prochie-stroymaterialy/</c>.</summary>
        public OlxExternalCategory OtherBuildingMaterials { get; } = new("home-and-garden/building-repair-supplies/other-building-materials");
    }

    /// <summary>Сантехника: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesPlumbingNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesPlumbingNode()
            : base("home-and-garden/building-repair-supplies/plumbing")
        {
        }

        /// <summary>Канализация и водопровод: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/sewerage_and_plumbing/</c>.</summary>
        public OlxExternalCategory SewageWaterSupply { get; } = new("home-and-garden/building-repair-supplies/plumbing/sewage-water-supply");

        /// <summary>Насосное оборудование: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/pumping_equipment/</c>.</summary>
        public OlxExternalCategory PumpingEquipment { get; } = new("home-and-garden/building-repair-supplies/plumbing/pumping-equipment");

        /// <summary>Раковины и мойки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/sinks_and_basin/</c>.</summary>
        public OlxExternalCategory Sinks { get; } = new("home-and-garden/building-repair-supplies/plumbing/sinks");

        /// <summary>Водонагреватели: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/water_heaters/</c>.</summary>
        public OlxExternalCategory WaterHeaters { get; } = new("home-and-garden/building-repair-supplies/plumbing/water-heaters");

        /// <summary>Смесители: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/faucets/</c>.</summary>
        public OlxExternalCategory Faucets { get; } = new("home-and-garden/building-repair-supplies/plumbing/faucets");

        /// <summary>Унитазы, биде, писсуары: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/toilets_bidets_urinals/</c>.</summary>
        public OlxExternalCategory ToiletsBidetsUrinals { get; } = new("home-and-garden/building-repair-supplies/plumbing/toilets-bidets-urinals");

        /// <summary>Ванны: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/bathtubs/</c>.</summary>
        public OlxExternalCategory Bathtubs { get; } = new("home-and-garden/building-repair-supplies/plumbing/bathtubs");

        /// <summary>Душевое оборудование: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/shower_equipment/</c>.</summary>
        public OlxExternalCategory ShowerEquipment { get; } = new("home-and-garden/building-repair-supplies/plumbing/shower-equipment");

        /// <summary>Магистральные фильтры для воды: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/main_water_filters/</c>.</summary>
        public OlxExternalCategory WaterMainFilters { get; } = new("home-and-garden/building-repair-supplies/plumbing/water-main-filters");

        /// <summary>Полотенцесушители: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/towel_warmers/</c>.</summary>
        public OlxExternalCategory TowelWarmers { get; } = new("home-and-garden/building-repair-supplies/plumbing/towel-warmers");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/santehnika/others_santexnika/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/plumbing/other");
    }

    /// <summary>Вентиляция: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesVentilationNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesVentilationNode()
            : base("home-and-garden/building-repair-supplies/ventilation")
        {
        }

        /// <summary>Вытяжные вентиляторы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/exhaust_fans/</c>.</summary>
        public OlxExternalCategory ExhaustFans { get; } = new("home-and-garden/building-repair-supplies/ventilation/exhaust-fans");

        /// <summary>Воздуховоды: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/air_ducts/</c>.</summary>
        public OlxExternalCategory AirDucts { get; } = new("home-and-garden/building-repair-supplies/ventilation/air-ducts");

        /// <summary>Комплектующие для вентиляции: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/ventilation_accessories/</c>.</summary>
        public OlxExternalCategory VentilationComponents { get; } = new("home-and-garden/building-repair-supplies/ventilation/ventilation-components");

        /// <summary>Вентиляционные решетки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/ventilation_grilles/</c>.</summary>
        public OlxExternalCategory VentilationGrilles { get; } = new("home-and-garden/building-repair-supplies/ventilation/ventilation-grilles");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/ventilyatsiya/others_ventilation/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/ventilation/other");
    }

    /// <summary>Отопление: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesHeatingNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesHeatingNode()
            : base("home-and-garden/building-repair-supplies/heating")
        {
        }

        /// <summary>Печи и камины: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/stoves_and_fireplaces/</c>.</summary>
        public OlxExternalCategory StovesFireplaces { get; } = new("home-and-garden/building-repair-supplies/heating/stoves-fireplaces");

        /// <summary>Радиаторы отопления: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_radiators/</c>.</summary>
        public OlxExternalCategory HeatingRadiators { get; } = new("home-and-garden/building-repair-supplies/heating/heating-radiators");

        /// <summary>Котлы отопления: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_boilers/</c>.</summary>
        public OlxExternalCategory HeatingBoilers { get; } = new("home-and-garden/building-repair-supplies/heating/heating-boilers");

        /// <summary>Автоматика для систем отопления: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/heating_system_automation/</c>.</summary>
        public OlxExternalCategory HeatingAutomation { get; } = new("home-and-garden/building-repair-supplies/heating/heating-automation");

        /// <summary>Теплый пол: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/underfloor_heating/</c>.</summary>
        public OlxExternalCategory UnderfloorHeating { get; } = new("home-and-garden/building-repair-supplies/heating/underfloor-heating");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otoplenie/others_heating/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/heating/other");
    }

    /// <summary>Электрика: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesElectricalNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesElectricalNode()
            : base("home-and-garden/building-repair-supplies/electrical")
        {
        }

        /// <summary>Кабели и комплектующие: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/cables_and_accessories/</c>.</summary>
        public OlxExternalCategory CablesAndComponents { get; } = new("home-and-garden/building-repair-supplies/electrical/cables-and-components");

        /// <summary>Защита электросети: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/power_network_protection/</c>.</summary>
        public OlxExternalCategory SurgeProtection { get; } = new("home-and-garden/building-repair-supplies/electrical/surge-protection");

        /// <summary>Коммутация и управление: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/switching_and_control/</c>.</summary>
        public OlxExternalCategory SwitchingAndControl { get; } = new("home-and-garden/building-repair-supplies/electrical/switching-and-control");

        /// <summary>Розетки и выключатели: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/sockets_and_switches/</c>.</summary>
        public OlxExternalCategory SocketsSwitches { get; } = new("home-and-garden/building-repair-supplies/electrical/sockets-switches");

        /// <summary>Щиты распределительные: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/distribution_boards/</c>.</summary>
        public OlxExternalCategory DistributionBoards { get; } = new("home-and-garden/building-repair-supplies/electrical/distribution-boards");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elektrika/others_electrics/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/electrical/other");
    }

    /// <summary>Пиломатериалы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesLumberNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesLumberNode()
            : base("home-and-garden/building-repair-supplies/lumber")
        {
        }

        /// <summary>Древесные плиты: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/wood_boards/</c>.</summary>
        public OlxExternalCategory WoodPanels { get; } = new("home-and-garden/building-repair-supplies/lumber/wood-panels");

        /// <summary>Доски: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/planks/</c>.</summary>
        public OlxExternalCategory Boards { get; } = new("home-and-garden/building-repair-supplies/lumber/boards");

        /// <summary>Вагонка: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/wall_panels/</c>.</summary>
        public OlxExternalCategory WoodPaneling { get; } = new("home-and-garden/building-repair-supplies/lumber/wood-paneling");

        /// <summary>Брус, рейки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/timber_and_slats/</c>.</summary>
        public OlxExternalCategory BeamsBattens { get; } = new("home-and-garden/building-repair-supplies/lumber/beams-battens");

        /// <summary>Бревна: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/logs/</c>.</summary>
        public OlxExternalCategory Logs { get; } = new("home-and-garden/building-repair-supplies/lumber/logs");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/pilomaterialy/others_lumber/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/lumber/other");
    }

    /// <summary>Отделочные и облицовочные материалы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesFinishingCladdingMaterialsNode()
            : base("home-and-garden/building-repair-supplies/finishing-cladding-materials")
        {
        }

        /// <summary>Напольные покрытия: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/floor_coverings/</c>.</summary>
        public OlxExternalCategory Flooring { get; } = new("home-and-garden/building-repair-supplies/finishing-cladding-materials/flooring");

        /// <summary>Фасадные материалы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/facade_materials/</c>.</summary>
        public OlxExternalCategory FacadeMaterials { get; } = new("home-and-garden/building-repair-supplies/finishing-cladding-materials/facade-materials");

        /// <summary>Декоративные элементы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/decorative_elements/</c>.</summary>
        public OlxExternalCategory DecorativeElements { get; } = new("home-and-garden/building-repair-supplies/finishing-cladding-materials/decorative-elements");

        /// <summary>Гипсокартон: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/drywall/</c>.</summary>
        public OlxExternalCategory Drywall { get; } = new("home-and-garden/building-repair-supplies/finishing-cladding-materials/drywall");

        /// <summary>Плитка: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/tiles/</c>.</summary>
        public OlxExternalCategory Tiles { get; } = new("home-and-garden/building-repair-supplies/finishing-cladding-materials/tiles");

        /// <summary>Обои: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/wallpaper/</c>.</summary>
        public OlxExternalCategory Wallpaper { get; } = new("home-and-garden/building-repair-supplies/finishing-cladding-materials/wallpaper");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/otdelochnye-i-oblitsovochnye-materialy/others_finishing/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/finishing-cladding-materials/other");
    }

    /// <summary>Окна / двери / стеклo / зеркала: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesWindowsDoorsGlassMirrorsNode()
            : base("home-and-garden/building-repair-supplies/windows-doors-glass-mirrors")
        {
        }

        /// <summary>Окна и комплектующие: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/windows_and_accessories/</c>.</summary>
        public OlxExternalCategory WindowsAndFittings { get; } = new("home-and-garden/building-repair-supplies/windows-doors-glass-mirrors/windows-and-fittings");

        /// <summary>Двери и комплектующие: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/doors_and_accessories/</c>.</summary>
        public OlxExternalCategory DoorsAndFittings { get; } = new("home-and-garden/building-repair-supplies/windows-doors-glass-mirrors/doors-and-fittings");

        /// <summary>Стекла: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/glass/</c>.</summary>
        public OlxExternalCategory Glass { get; } = new("home-and-garden/building-repair-supplies/windows-doors-glass-mirrors/glass");

        /// <summary>Зеркала: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/mirrors/</c>.</summary>
        public OlxExternalCategory Mirrors { get; } = new("home-and-garden/building-repair-supplies/windows-doors-glass-mirrors/mirrors");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/okna-steklo-zerkala/others_windows_doors_etc/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/windows-doors-glass-mirrors/other");
    }

    /// <summary>Лакокрасочные материалы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesPaintsCoatingsNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesPaintsCoatingsNode()
            : base("home-and-garden/building-repair-supplies/paints-coatings")
        {
        }

        /// <summary>Растворители, очистители: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/solvents_and_cleaners/</c>.</summary>
        public OlxExternalCategory SolventsCleaners { get; } = new("home-and-garden/building-repair-supplies/paints-coatings/solvents-cleaners");

        /// <summary>Краски: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/paints/</c>.</summary>
        public OlxExternalCategory Paints { get; } = new("home-and-garden/building-repair-supplies/paints-coatings/paints");

        /// <summary>Масла, лаки, пропитки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/oils_varnishes_and_treatments/</c>.</summary>
        public OlxExternalCategory OilsVarnishesImpregnations { get; } = new("home-and-garden/building-repair-supplies/paints-coatings/oils-varnishes-impregnations");

        /// <summary>Эмали: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/enamels/</c>.</summary>
        public OlxExternalCategory Enamels { get; } = new("home-and-garden/building-repair-supplies/paints-coatings/enamels");

        /// <summary>Грунтовки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/primers/</c>.</summary>
        public OlxExternalCategory Primers { get; } = new("home-and-garden/building-repair-supplies/paints-coatings/primers");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/lakokrasochnye-materialy/others_lakokrasochniye/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/paints-coatings/other");
    }

    /// <summary>Металлопрокат / арматура: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesRolledMetalRebarNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesRolledMetalRebarNode()
            : base("home-and-garden/building-repair-supplies/rolled-metal-rebar")
        {
        }

        /// <summary>Арматура: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/fittings/</c>.</summary>
        public OlxExternalCategory Rebar { get; } = new("home-and-garden/building-repair-supplies/rolled-metal-rebar/rebar");

        /// <summary>Металлопрокат: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/rolled_metal/</c>.</summary>
        public OlxExternalCategory RolledMetal { get; } = new("home-and-garden/building-repair-supplies/rolled-metal-rebar/rolled-metal");

        /// <summary>Трубы металлические: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/metal_pipes/</c>.</summary>
        public OlxExternalCategory MetalPipes { get; } = new("home-and-garden/building-repair-supplies/rolled-metal-rebar/metal-pipes");

        /// <summary>Проволока и сетка: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/wire_and_mesh/</c>.</summary>
        public OlxExternalCategory WireAndMesh { get; } = new("home-and-garden/building-repair-supplies/rolled-metal-rebar/wire-and-mesh");

        /// <summary>Фермы, каркасы, заготовки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/trusses_frames_and_blanks/</c>.</summary>
        public OlxExternalCategory TrussesFramesBlanks { get; } = new("home-and-garden/building-repair-supplies/rolled-metal-rebar/trusses-frames-blanks");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/metalloprokat-armatura/others_metalloprokat/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/rolled-metal-rebar/other");
    }

    /// <summary>Элементы крепежа: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesFastenersNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesFastenersNode()
            : base("home-and-garden/building-repair-supplies/fasteners")
        {
        }

        /// <summary>Болты: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/bolts/</c>.</summary>
        public OlxExternalCategory Bolts { get; } = new("home-and-garden/building-repair-supplies/fasteners/bolts");

        /// <summary>Замки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/locks/</c>.</summary>
        public OlxExternalCategory Locks { get; } = new("home-and-garden/building-repair-supplies/fasteners/locks");

        /// <summary>Фиксаторы для арматуры: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/rebar_clips/</c>.</summary>
        public OlxExternalCategory RebarFixings { get; } = new("home-and-garden/building-repair-supplies/fasteners/rebar-fixings");

        /// <summary>Зажимы: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/clamps/</c>.</summary>
        public OlxExternalCategory Clamps { get; } = new("home-and-garden/building-repair-supplies/fasteners/clamps");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/elementy-krepezha/others_krepezh/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/fasteners/other");
    }

    /// <summary>Кирпич / бетон / пеноблоки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksNode : OlxExternalCategory
    {
        internal HomeAndGardenBuildingRepairSuppliesBricksConcreteFoamBlocksNode()
            : base("home-and-garden/building-repair-supplies/bricks-concrete-foam-blocks")
        {
        }

        /// <summary>Кирпич: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/bricks/</c>.</summary>
        public OlxExternalCategory Bricks { get; } = new("home-and-garden/building-repair-supplies/bricks-concrete-foam-blocks/bricks");

        /// <summary>Цемент и сухие смеси: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/cement_and_dry_mix/</c>.</summary>
        public OlxExternalCategory CementDryMixes { get; } = new("home-and-garden/building-repair-supplies/bricks-concrete-foam-blocks/cement-dry-mixes");

        /// <summary>Бетон и бетонные изделия: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/concrete_and_concrete_products/</c>.</summary>
        public OlxExternalCategory ConcreteProducts { get; } = new("home-and-garden/building-repair-supplies/bricks-concrete-foam-blocks/concrete-products");

        /// <summary>Пеноблоки и газоблоки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/foam_and_aerated_blocks/</c>.</summary>
        public OlxExternalCategory FoamGasBlocks { get; } = new("home-and-garden/building-repair-supplies/bricks-concrete-foam-blocks/foam-gas-blocks");

        /// <summary>Шлакоблоки: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/cinder_blocks/</c>.</summary>
        public OlxExternalCategory CinderBlocks { get; } = new("home-and-garden/building-repair-supplies/bricks-concrete-foam-blocks/cinder-blocks");

        /// <summary>Другое: <c>/dom-i-sad/tovari-dlya-stroitelstva-remonta/kirpich-beton-penobloki/others_cement_bricks_etc/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/building-repair-supplies/bricks-concrete-foam-blocks/other");
    }

    /// <summary>Инструменты: <c>/dom-i-sad/instrumenty/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenToolsNode : OlxExternalCategory
    {
        internal HomeAndGardenToolsNode()
            : base("home-and-garden/tools")
        {
        }

        /// <summary>Ручной инструмент: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/</c>.</summary>
        public HomeAndGardenToolsHandToolsNode HandTools { get; } = new();

        /// <summary>Бензоинструмент: <c>/dom-i-sad/instrumenty/benzoinstrument/</c>.</summary>
        public OlxExternalCategory PetrolTools { get; } = new("home-and-garden/tools/petrol-tools");

        /// <summary>Электроинструмент: <c>/dom-i-sad/instrumenty/elektroinstrument/</c>.</summary>
        public HomeAndGardenToolsPowerToolsNode PowerTools { get; } = new();

        /// <summary>Пневмоинструмент: <c>/dom-i-sad/instrumenty/pnevmoinstrument/</c>.</summary>
        public OlxExternalCategory PneumaticTools { get; } = new("home-and-garden/tools/pneumatic-tools");

        /// <summary>Измерительные инструменты: <c>/dom-i-sad/instrumenty/measuring_tools/</c>.</summary>
        public OlxExternalCategory MeasuringTools { get; } = new("home-and-garden/tools/measuring-tools");

        /// <summary>Сварочное оборудование: <c>/dom-i-sad/instrumenty/welding_equipment/</c>.</summary>
        public OlxExternalCategory WeldingEquipment { get; } = new("home-and-garden/tools/welding-equipment");

        /// <summary>Прочий инструмент: <c>/dom-i-sad/instrumenty/prochiy-instrument/</c>.</summary>
        public OlxExternalCategory OtherTools { get; } = new("home-and-garden/tools/other-tools");
    }

    /// <summary>Ручной инструмент: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenToolsHandToolsNode : OlxExternalCategory
    {
        internal HomeAndGardenToolsHandToolsNode()
            : base("home-and-garden/tools/hand-tools")
        {
        }

        /// <summary>Домкраты: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/jacks/</c>.</summary>
        public OlxExternalCategory Jacks { get; } = new("home-and-garden/tools/hand-tools/jacks");

        /// <summary>Малярные инструменты: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/painting_tools/</c>.</summary>
        public OlxExternalCategory PaintingTools { get; } = new("home-and-garden/tools/hand-tools/painting-tools");

        /// <summary>Наборы инструментов: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/tool_sets/</c>.</summary>
        public OlxExternalCategory ToolSets { get; } = new("home-and-garden/tools/hand-tools/tool-sets");

        /// <summary>Столярно-слесарные инструменты: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/carpentry_and_locksmith_tools/</c>.</summary>
        public OlxExternalCategory CarpentryMetalworkTools { get; } = new("home-and-garden/tools/hand-tools/carpentry-metalwork-tools");

        /// <summary>Ударно-рычажные инструменты: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/impact_and_lever_tools/</c>.</summary>
        public OlxExternalCategory StrikingLeverTools { get; } = new("home-and-garden/tools/hand-tools/striking-lever-tools");

        /// <summary>Режущие инструменты: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/cutting_tools/</c>.</summary>
        public OlxExternalCategory CuttingTools { get; } = new("home-and-garden/tools/hand-tools/cutting-tools");

        /// <summary>Шарнирно-губцевый инструмент: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/pliers_and_joint_tools/</c>.</summary>
        public OlxExternalCategory PliersTools { get; } = new("home-and-garden/tools/hand-tools/pliers-tools");

        /// <summary>Электромонтажные инструменты: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/electrical_installation_tools/</c>.</summary>
        public OlxExternalCategory ElectricalTools { get; } = new("home-and-garden/tools/hand-tools/electrical-tools");

        /// <summary>Другое: <c>/dom-i-sad/instrumenty/ruchnoy-instrument/others_ruchnoy_tool/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/tools/hand-tools/other");
    }

    /// <summary>Электроинструмент: <c>/dom-i-sad/instrumenty/elektroinstrument/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenToolsPowerToolsNode : OlxExternalCategory
    {
        internal HomeAndGardenToolsPowerToolsNode()
            : base("home-and-garden/tools/power-tools")
        {
        }

        /// <summary>Гайковёрты: <c>/dom-i-sad/instrumenty/elektroinstrument/impact_wrenches/</c>.</summary>
        public OlxExternalCategory ImpactWrenches { get; } = new("home-and-garden/tools/power-tools/impact-wrenches");

        /// <summary>Дрели и шуруповёрты: <c>/dom-i-sad/instrumenty/elektroinstrument/drills_and_screwdrivers/</c>.</summary>
        public OlxExternalCategory DrillsScrewdrivers { get; } = new("home-and-garden/tools/power-tools/drills-screwdrivers");

        /// <summary>Болгарки (УШМ): <c>/dom-i-sad/instrumenty/elektroinstrument/angle_grinders/</c>.</summary>
        public OlxExternalCategory AngleGrinders { get; } = new("home-and-garden/tools/power-tools/angle-grinders");

        /// <summary>Перфораторы: <c>/dom-i-sad/instrumenty/elektroinstrument/rotary_hammers/</c>.</summary>
        public OlxExternalCategory RotaryHammers { get; } = new("home-and-garden/tools/power-tools/rotary-hammers");

        /// <summary>Пилы: <c>/dom-i-sad/instrumenty/elektroinstrument/saws/</c>.</summary>
        public OlxExternalCategory Saws { get; } = new("home-and-garden/tools/power-tools/saws");

        /// <summary>Отбойные молотки: <c>/dom-i-sad/instrumenty/elektroinstrument/jackhammers/</c>.</summary>
        public OlxExternalCategory Jackhammers { get; } = new("home-and-garden/tools/power-tools/jackhammers");

        /// <summary>Плиткорезы: <c>/dom-i-sad/instrumenty/elektroinstrument/tile_cutters/</c>.</summary>
        public OlxExternalCategory TileCutters { get; } = new("home-and-garden/tools/power-tools/tile-cutters");

        /// <summary>Строительные пылесосы: <c>/dom-i-sad/instrumenty/elektroinstrument/construction_vacuum_cleaners/</c>.</summary>
        public OlxExternalCategory ConstructionVacuums { get; } = new("home-and-garden/tools/power-tools/construction-vacuums");

        /// <summary>Строительные миксеры: <c>/dom-i-sad/instrumenty/elektroinstrument/construction_mixers/</c>.</summary>
        public OlxExternalCategory ConstructionMixers { get; } = new("home-and-garden/tools/power-tools/construction-mixers");

        /// <summary>Строительные фены: <c>/dom-i-sad/instrumenty/elektroinstrument/heat_guns/</c>.</summary>
        public OlxExternalCategory HeatGuns { get; } = new("home-and-garden/tools/power-tools/heat-guns");

        /// <summary>Фрезеры: <c>/dom-i-sad/instrumenty/elektroinstrument/routers/</c>.</summary>
        public OlxExternalCategory RoutersMilling { get; } = new("home-and-garden/tools/power-tools/routers-milling");

        /// <summary>Запчасти и комплектующие: <c>/dom-i-sad/instrumenty/elektroinstrument/spare_parts_and_accessories_electro/</c>.</summary>
        public OlxExternalCategory PartsAndComponents { get; } = new("home-and-garden/tools/power-tools/parts-and-components");

        /// <summary>Другое: <c>/dom-i-sad/instrumenty/elektroinstrument/others_electrotools/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/tools/power-tools/other");
    }

    /// <summary>Комнатные растения: <c>/dom-i-sad/komnatnye-rasteniya/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenHouseplantsNode : OlxExternalCategory
    {
        internal HomeAndGardenHouseplantsNode()
            : base("home-and-garden/houseplants")
        {
        }

        /// <summary>Пальмы и фикусы: <c>/dom-i-sad/komnatnye-rasteniya/palms_and_ficus/</c>.</summary>
        public OlxExternalCategory PalmsFicuses { get; } = new("home-and-garden/houseplants/palms-ficuses");

        /// <summary>Кактусы и суккуленты: <c>/dom-i-sad/komnatnye-rasteniya/cacti_and_succulents/</c>.</summary>
        public OlxExternalCategory CactiSucculents { get; } = new("home-and-garden/houseplants/cacti-succulents");

        /// <summary>Монстеры: <c>/dom-i-sad/komnatnye-rasteniya/monsteras/</c>.</summary>
        public OlxExternalCategory Monsteras { get; } = new("home-and-garden/houseplants/monsteras");

        /// <summary>Орхидеи: <c>/dom-i-sad/komnatnye-rasteniya/orchids/</c>.</summary>
        public OlxExternalCategory Orchids { get; } = new("home-and-garden/houseplants/orchids");

        /// <summary>Денежное дерево: <c>/dom-i-sad/komnatnye-rasteniya/money_tree/</c>.</summary>
        public OlxExternalCategory MoneyTree { get; } = new("home-and-garden/houseplants/money-tree");

        /// <summary>Другое: <c>/dom-i-sad/komnatnye-rasteniya/others_komnatnye_rasteniya/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/houseplants/other");
    }

    /// <summary>Посуда / кухонная утварь: <c>/dom-i-sad/posuda-kuhonnaya-utvar/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenTablewareKitchenwareNode : OlxExternalCategory
    {
        internal HomeAndGardenTablewareKitchenwareNode()
            : base("home-and-garden/tableware-kitchenware")
        {
        }

        /// <summary>Кухонная посуда: <c>/dom-i-sad/posuda-kuhonnaya-utvar/kitchen_cookware/</c>.</summary>
        public OlxExternalCategory Cookware { get; } = new("home-and-garden/tableware-kitchenware/cookware");

        /// <summary>Столовая посуда: <c>/dom-i-sad/posuda-kuhonnaya-utvar/dining_tableware/</c>.</summary>
        public OlxExternalCategory Tableware { get; } = new("home-and-garden/tableware-kitchenware/tableware");

        /// <summary>Кухонные аксессуары: <c>/dom-i-sad/posuda-kuhonnaya-utvar/kitchen_accessories/</c>.</summary>
        public OlxExternalCategory KitchenAccessories { get; } = new("home-and-garden/tableware-kitchenware/kitchen-accessories");

        /// <summary>Одноразовая посуда: <c>/dom-i-sad/posuda-kuhonnaya-utvar/disposable_tableware/</c>.</summary>
        public OlxExternalCategory DisposableTableware { get; } = new("home-and-garden/tableware-kitchenware/disposable-tableware");

        /// <summary>Другое: <c>/dom-i-sad/posuda-kuhonnaya-utvar/others_posuda_utvar/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/tableware-kitchenware/other");
    }

    /// <summary>Садовый инвентарь: <c>/dom-i-sad/sadovyy-inventar/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenGardenToolsNode : OlxExternalCategory
    {
        internal HomeAndGardenGardenToolsNode()
            : base("home-and-garden/garden-tools")
        {
        }

        /// <summary>Садовые зонты и тенты от солнца: <c>/dom-i-sad/sadovyy-inventar/garden_umbrellas_and_sun_canopies/</c>.</summary>
        public OlxExternalCategory GardenUmbrellasAwnings { get; } = new("home-and-garden/garden-tools/garden-umbrellas-awnings");

        /// <summary>Стремянки и лестницы: <c>/dom-i-sad/sadovyy-inventar/step_ladders_and_ladders/</c>.</summary>
        public OlxExternalCategory StepladdersLadders { get; } = new("home-and-garden/garden-tools/stepladders-ladders");

        /// <summary>Газонокосилки: <c>/dom-i-sad/sadovyy-inventar/lawn_mowers/</c>.</summary>
        public OlxExternalCategory LawnMowers { get; } = new("home-and-garden/garden-tools/lawn-mowers");

        /// <summary>Шланги для полива: <c>/dom-i-sad/sadovyy-inventar/watering_hoses/</c>.</summary>
        public OlxExternalCategory GardenHoses { get; } = new("home-and-garden/garden-tools/garden-hoses");

        /// <summary>Насосы: <c>/dom-i-sad/sadovyy-inventar/pumps/</c>.</summary>
        public OlxExternalCategory Pumps { get; } = new("home-and-garden/garden-tools/pumps");

        /// <summary>Опрыскиватели: <c>/dom-i-sad/sadovyy-inventar/sprayers/</c>.</summary>
        public OlxExternalCategory Sprayers { get; } = new("home-and-garden/garden-tools/sprayers");

        /// <summary>Мангалы и грили: <c>/dom-i-sad/sadovyy-inventar/barbecues_and_grills/</c>.</summary>
        public OlxExternalCategory GrillsBarbecues { get; } = new("home-and-garden/garden-tools/grills-barbecues");

        /// <summary>Другое: <c>/dom-i-sad/sadovyy-inventar/others_garden_inventory/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/garden-tools/other");
    }

    /// <summary>Хозяйственный инвентарь / бытовая химия: <c>/dom-i-sad/hozyaystvennyy-inventar/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenHouseholdGoodsChemicalsNode : OlxExternalCategory
    {
        internal HomeAndGardenHouseholdGoodsChemicalsNode()
            : base("home-and-garden/household-goods-chemicals")
        {
        }

        /// <summary>Для уборки: <c>/dom-i-sad/hozyaystvennyy-inventar/cleaning_supplies/</c>.</summary>
        public OlxExternalCategory CleaningSupplies { get; } = new("home-and-garden/household-goods-chemicals/cleaning-supplies");

        /// <summary>Для стирки и сушки: <c>/dom-i-sad/hozyaystvennyy-inventar/laundry_and_drying/</c>.</summary>
        public OlxExternalCategory LaundryDrying { get; } = new("home-and-garden/household-goods-chemicals/laundry-drying");

        /// <summary>Для бассейнов: <c>/dom-i-sad/hozyaystvennyy-inventar/for_pools/</c>.</summary>
        public OlxExternalCategory ForPools { get; } = new("home-and-garden/household-goods-chemicals/for-pools");

        /// <summary>Контейнеры и ёмкости: <c>/dom-i-sad/hozyaystvennyy-inventar/containers_and_storage/</c>.</summary>
        public OlxExternalCategory ContainersTanks { get; } = new("home-and-garden/household-goods-chemicals/containers-tanks");

        /// <summary>Освежители и дезинфекция: <c>/dom-i-sad/hozyaystvennyy-inventar/air_fresheners_and_disinfectants/</c>.</summary>
        public OlxExternalCategory AirFreshenersDisinfection { get; } = new("home-and-garden/household-goods-chemicals/air-fresheners-disinfection");

        /// <summary>Другое: <c>/dom-i-sad/hozyaystvennyy-inventar/others_xoz_inventory/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/household-goods-chemicals/other");
    }

    /// <summary>Канцтовары / расходные материалы: <c>/dom-i-sad/kantstovary-rashodnye-materialy/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenStationeryConsumablesNode : OlxExternalCategory
    {
        internal HomeAndGardenStationeryConsumablesNode()
            : base("home-and-garden/stationery-consumables")
        {
        }

        /// <summary>Письменные принадлежности: <c>/dom-i-sad/kantstovary-rashodnye-materialy/writing_supplies/</c>.</summary>
        public OlxExternalCategory WritingSupplies { get; } = new("home-and-garden/stationery-consumables/writing-supplies");

        /// <summary>Бумажная продукция: <c>/dom-i-sad/kantstovary-rashodnye-materialy/paper_products/</c>.</summary>
        public OlxExternalCategory PaperProducts { get; } = new("home-and-garden/stationery-consumables/paper-products");

        /// <summary>Офисные принадлежности: <c>/dom-i-sad/kantstovary-rashodnye-materialy/office_supplies/</c>.</summary>
        public OlxExternalCategory OfficeSupplies { get; } = new("home-and-garden/stationery-consumables/office-supplies");

        /// <summary>Расходные материалы: <c>/dom-i-sad/kantstovary-rashodnye-materialy/consumables/</c>.</summary>
        public OlxExternalCategory Consumables { get; } = new("home-and-garden/stationery-consumables/consumables");

        /// <summary>Творчество и хобби: <c>/dom-i-sad/kantstovary-rashodnye-materialy/arts_and_crafts/</c>.</summary>
        public OlxExternalCategory ArtsAndHobbies { get; } = new("home-and-garden/stationery-consumables/arts-and-hobbies");

        /// <summary>Другое: <c>/dom-i-sad/kantstovary-rashodnye-materialy/others_stationery/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/stationery-consumables/other");
    }

    /// <summary>Продукты питания / Напитки: <c>/dom-i-sad/produkty-pitaniya-napitki/</c>, with its child categories.</summary>
    public sealed class HomeAndGardenFoodDrinksNode : OlxExternalCategory
    {
        internal HomeAndGardenFoodDrinksNode()
            : base("home-and-garden/food-drinks")
        {
        }

        /// <summary>Чай, кофе, какао: <c>/dom-i-sad/produkty-pitaniya-napitki/tea_coffee_cocoa/</c>.</summary>
        public OlxExternalCategory TeaCoffeeCocoa { get; } = new("home-and-garden/food-drinks/tea-coffee-cocoa");

        /// <summary>Напитки: <c>/dom-i-sad/produkty-pitaniya-napitki/beverages/</c>.</summary>
        public OlxExternalCategory Drinks { get; } = new("home-and-garden/food-drinks/drinks");

        /// <summary>Кондитерские изделия: <c>/dom-i-sad/produkty-pitaniya-napitki/confectionery/</c>.</summary>
        public OlxExternalCategory Confectionery { get; } = new("home-and-garden/food-drinks/confectionery");

        /// <summary>Мёд: <c>/dom-i-sad/produkty-pitaniya-napitki/honey/</c>.</summary>
        public OlxExternalCategory Honey { get; } = new("home-and-garden/food-drinks/honey");

        /// <summary>Бакалея: <c>/dom-i-sad/produkty-pitaniya-napitki/groceries/</c>.</summary>
        public OlxExternalCategory Groceries { get; } = new("home-and-garden/food-drinks/groceries");

        /// <summary>Овощи и зелень: <c>/dom-i-sad/produkty-pitaniya-napitki/vegetables_and_greens/</c>.</summary>
        public OlxExternalCategory VegetablesGreens { get; } = new("home-and-garden/food-drinks/vegetables-greens");

        /// <summary>Молочные продукты, сыры, яйца: <c>/dom-i-sad/produkty-pitaniya-napitki/dairy_cheese_and_eggs/</c>.</summary>
        public OlxExternalCategory DairyCheeseEggs { get; } = new("home-and-garden/food-drinks/dairy-cheese-eggs");

        /// <summary>Фрукты и ягоды: <c>/dom-i-sad/produkty-pitaniya-napitki/fruits_and_berries/</c>.</summary>
        public OlxExternalCategory FruitsBerries { get; } = new("home-and-garden/food-drinks/fruits-berries");

        /// <summary>Другое: <c>/dom-i-sad/produkty-pitaniya-napitki/others_food_drinks/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("home-and-garden/food-drinks/other");
    }

    /// <summary>Бизнес и услуги: <c>/uslugi/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesNode : OlxExternalCategory
    {
        internal BusinessAndServicesNode()
            : base("business-and-services")
        {
        }

        /// <summary>Авто / мото услуги: <c>/uslugi/avto-moto-uslugi/</c>.</summary>
        public BusinessAndServicesAutoMotoServicesNode AutoMotoServices { get; } = new();

        /// <summary>Красота / здоровье: <c>/uslugi/krasota-zdorove/</c>.</summary>
        public BusinessAndServicesBeautyHealthNode BeautyHealth { get; } = new();

        /// <summary>Уборка / вывоз мусора / дезинфекция: <c>/uslugi/uborka-vyvoz-musora/</c>.</summary>
        public BusinessAndServicesCleaningWasteDisinfectionNode CleaningWasteDisinfection { get; } = new();

        /// <summary>Бытовые услуги: <c>/uslugi/bytovye-uslugi/</c>.</summary>
        public BusinessAndServicesHouseholdServicesNode HouseholdServices { get; } = new();

        /// <summary>Услуги нянь / сиделок: <c>/uslugi/nyani-sidelki/</c>.</summary>
        public OlxExternalCategory NannyCaregiverServices { get; } = new("business-and-services/nanny-caregiver-services");

        /// <summary>Продажа оборудования: <c>/uslugi/oborudovanie/</c>.</summary>
        public BusinessAndServicesEquipmentForSaleNode EquipmentForSale { get; } = new();

        /// <summary>Продажа бизнеса: <c>/uslugi/prodazha-biznesa/</c>.</summary>
        public OlxExternalCategory BusinessForSale { get; } = new("business-and-services/business-for-sale");

        /// <summary>Сырьё / материалы: <c>/uslugi/syre-materialy/</c>.</summary>
        public OlxExternalCategory RawMaterials { get; } = new("business-and-services/raw-materials");

        /// <summary>Обслуживание / ремонт техники: <c>/uslugi/obsluzhivanie-remont-tehniki/</c>.</summary>
        public BusinessAndServicesApplianceRepairNode ApplianceRepair { get; } = new();

        /// <summary>Перевозки / аренда транспорта: <c>/uslugi/perevozki-arenda-transporta/</c>.</summary>
        public BusinessAndServicesTransportVehicleRentalNode TransportVehicleRental { get; } = new();

        /// <summary>Прокат товаров: <c>/uslugi/prokat-tovarov/</c>.</summary>
        public BusinessAndServicesGoodsRentalNode GoodsRental { get; } = new();

        /// <summary>Строительство / ремонт / отделка: <c>/uslugi/stroitelstvo-otdelka-remont/</c>.</summary>
        public BusinessAndServicesConstructionRepairFinishingNode ConstructionRepairFinishing { get; } = new();

        /// <summary>Деловые услуги / маркетинг: <c>/uslugi/delovye-uslugi/</c>.</summary>
        public BusinessAndServicesBusinessServicesMarketingNode BusinessServicesMarketing { get; } = new();

        /// <summary>Образование / курсы / репетиторство / спорт: <c>/uslugi/obrazovanie/</c>.</summary>
        public BusinessAndServicesEducationCoursesTutoringSportNode EducationCoursesTutoringSport { get; } = new();

        /// <summary>Бухгалтерские / финансовые услуги: <c>/uslugi/finansovye-uslugi/</c>.</summary>
        public OlxExternalCategory AccountingFinancialServices { get; } = new("business-and-services/accounting-financial-services");

        /// <summary>Услуги для животных: <c>/uslugi/uslugi-dlya-zhivotnyh/</c>.</summary>
        public OlxExternalCategory PetServices { get; } = new("business-and-services/pet-services");

        /// <summary>Услуги перевода / набор текста: <c>/uslugi/uslugi-perevodchikov-nabor-teksta/</c>.</summary>
        public OlxExternalCategory TranslationTypingServices { get; } = new("business-and-services/translation-typing-services");

        /// <summary>Организация мероприятий / фото / видео: <c>/uslugi/razvlechenie-foto-video/</c>.</summary>
        public BusinessAndServicesEventsPhotoVideoNode EventsPhotoVideo { get; } = new();

        /// <summary>Туризм: <c>/uslugi/turizm/</c>.</summary>
        public BusinessAndServicesTourismNode Tourism { get; } = new();

        /// <summary>Юридические услуги: <c>/uslugi/yuridicheskie-uslugi/</c>.</summary>
        public OlxExternalCategory LegalServices { get; } = new("business-and-services/legal-services");

        /// <summary>Доставка еды: <c>/uslugi/dostavka-edy/</c>.</summary>
        public OlxExternalCategory FoodDelivery { get; } = new("business-and-services/food-delivery");

        /// <summary>Спортивные комплексы: <c>/uslugi/sportivnye-kompleksy/</c>.</summary>
        public OlxExternalCategory SportsComplexes { get; } = new("business-and-services/sports-complexes");

        /// <summary>Прочие услуги: <c>/uslugi/prochie-usligi/</c>.</summary>
        public OlxExternalCategory OtherServices { get; } = new("business-and-services/other-services");
    }

    /// <summary>Авто / мото услуги: <c>/uslugi/avto-moto-uslugi/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesAutoMotoServicesNode : OlxExternalCategory
    {
        internal BusinessAndServicesAutoMotoServicesNode()
            : base("business-and-services/auto-moto-services")
        {
        }

        /// <summary>Ремонт авто: <c>/uslugi/avto-moto-uslugi/remont-avto/</c>.</summary>
        public OlxExternalCategory CarRepair { get; } = new("business-and-services/auto-moto-services/car-repair");

        /// <summary>Услуги автоэлектрика: <c>/uslugi/avto-moto-uslugi/avtoelektrik/</c>.</summary>
        public OlxExternalCategory AutoElectricianServices { get; } = new("business-and-services/auto-moto-services/auto-electrician-services");

        /// <summary>Кузовной ремонт / малярные работы: <c>/uslugi/avto-moto-uslugi/kuzovnoy-remont-malyarka/</c>.</summary>
        public OlxExternalCategory BodyworkPainting { get; } = new("business-and-services/auto-moto-services/bodywork-painting");

        /// <summary>Автомойки / химчистки / детейлинг: <c>/uslugi/avto-moto-uslugi/avtomoyki-himchistki/</c>.</summary>
        public OlxExternalCategory CarWashDetailing { get; } = new("business-and-services/auto-moto-services/car-wash-detailing");

        /// <summary>Ремонт мото / вело / электротранспорта: <c>/uslugi/avto-moto-uslugi/remont-moto-velo-elektrotransporta/</c>.</summary>
        public OlxExternalCategory MotoBikeEvRepair { get; } = new("business-and-services/auto-moto-services/moto-bike-ev-repair");

        /// <summary>Другие авто / мото услуги: <c>/uslugi/avto-moto-uslugi/drugoe/</c>.</summary>
        public OlxExternalCategory OtherAutoMotoServices { get; } = new("business-and-services/auto-moto-services/other-auto-moto-services");
    }

    /// <summary>Красота / здоровье: <c>/uslugi/krasota-zdorove/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesBeautyHealthNode : OlxExternalCategory
    {
        internal BusinessAndServicesBeautyHealthNode()
            : base("business-and-services/beauty-health")
        {
        }

        /// <summary>Ногтевой сервис: <c>/uslugi/krasota-zdorove/nogtevoy-servis/</c>.</summary>
        public OlxExternalCategory NailServices { get; } = new("business-and-services/beauty-health/nail-services");

        /// <summary>Уход за бровями и ресницами: <c>/uslugi/krasota-zdorove/uhod-brovi-resnitsy/</c>.</summary>
        public OlxExternalCategory BrowLashCare { get; } = new("business-and-services/beauty-health/brow-lash-care");

        /// <summary>Эпиляция / депиляция: <c>/uslugi/krasota-zdorove/epilyatsiya-depilyatsiya/</c>.</summary>
        public OlxExternalCategory HairRemoval { get; } = new("business-and-services/beauty-health/hair-removal");

        /// <summary>Парикмахерские услуги: <c>/uslugi/krasota-zdorove/parikmaher/</c>.</summary>
        public OlxExternalCategory HairdressingServices { get; } = new("business-and-services/beauty-health/hairdressing-services");

        /// <summary>Сауны / бани / SPA: <c>/uslugi/krasota-zdorove/sauny-bani-spa/</c>.</summary>
        public OlxExternalCategory SaunasBathsSpa { get; } = new("business-and-services/beauty-health/saunas-baths-spa");

        /// <summary>Услуги психолога: <c>/uslugi/krasota-zdorove/psiholog/</c>.</summary>
        public OlxExternalCategory PsychologistServices { get; } = new("business-and-services/beauty-health/psychologist-services");

        /// <summary>Медицинские услуги / косметология: <c>/uslugi/krasota-zdorove/meditsina-kosmetologiya/</c>.</summary>
        public OlxExternalCategory MedicalCosmetologyServices { get; } = new("business-and-services/beauty-health/medical-cosmetology-services");

        /// <summary>Тату / пирсинг: <c>/uslugi/krasota-zdorove/tatu-pirsing/</c>.</summary>
        public OlxExternalCategory TattooPiercing { get; } = new("business-and-services/beauty-health/tattoo-piercing");

        /// <summary>Услуги стилиста / визажиста: <c>/uslugi/krasota-zdorove/stilist-vizazhist/</c>.</summary>
        public OlxExternalCategory StylistMakeupServices { get; } = new("business-and-services/beauty-health/stylist-makeup-services");

        /// <summary>Другие бьюти-услуги: <c>/uslugi/krasota-zdorove/drugoe/</c>.</summary>
        public OlxExternalCategory OtherBeautyServices { get; } = new("business-and-services/beauty-health/other-beauty-services");
    }

    /// <summary>Уборка / вывоз мусора / дезинфекция: <c>/uslugi/uborka-vyvoz-musora/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesCleaningWasteDisinfectionNode : OlxExternalCategory
    {
        internal BusinessAndServicesCleaningWasteDisinfectionNode()
            : base("business-and-services/cleaning-waste-disinfection")
        {
        }

        /// <summary>Уборка / клининг: <c>/uslugi/uborka-vyvoz-musora/uborka-klining/</c>.</summary>
        public OlxExternalCategory Cleaning { get; } = new("business-and-services/cleaning-waste-disinfection/cleaning");

        /// <summary>Химчистка / стирка: <c>/uslugi/uborka-vyvoz-musora/himchistka-stirka/</c>.</summary>
        public OlxExternalCategory DryCleaningLaundry { get; } = new("business-and-services/cleaning-waste-disinfection/dry-cleaning-laundry");

        /// <summary>Вывоз мусора / услуги ассенизатора: <c>/uslugi/uborka-vyvoz-musora/vyvoz-musora-assenizator/</c>.</summary>
        public OlxExternalCategory WasteRemovalSewageServices { get; } = new("business-and-services/cleaning-waste-disinfection/waste-removal-sewage-services");

        /// <summary>Дезинфекция / дезинсекция: <c>/uslugi/uborka-vyvoz-musora/dezinfektsiya-dezinsektsiya/</c>.</summary>
        public OlxExternalCategory DisinfectionPestControl { get; } = new("business-and-services/cleaning-waste-disinfection/disinfection-pest-control");

        /// <summary>Другое: <c>/uslugi/uborka-vyvoz-musora/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("business-and-services/cleaning-waste-disinfection/other");
    }

    /// <summary>Бытовые услуги: <c>/uslugi/bytovye-uslugi/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesHouseholdServicesNode : OlxExternalCategory
    {
        internal BusinessAndServicesHouseholdServicesNode()
            : base("business-and-services/household-services")
        {
        }

        /// <summary>Реставрация / разборка / сборка мебели: <c>/uslugi/bytovye-uslugi/restavratsiya-razborka-sborka-mebeli/</c>.</summary>
        public OlxExternalCategory FurnitureRestorationAssembly { get; } = new("business-and-services/household-services/furniture-restoration-assembly");

        /// <summary>Изготовление ключей / вскрытие замков: <c>/uslugi/bytovye-uslugi/izgotovlenie-klyuchey-vskrytie-zamkov/</c>.</summary>
        public OlxExternalCategory KeyCuttingLockOpening { get; } = new("business-and-services/household-services/key-cutting-lock-opening");

        /// <summary>Пошив / ремонт одежды / обуви: <c>/uslugi/bytovye-uslugi/poshiv-remont-odezhdy-obuvi/</c>.</summary>
        public OlxExternalCategory TailoringClothingShoeRepair { get; } = new("business-and-services/household-services/tailoring-clothing-shoe-repair");

        /// <summary>Ремонт часов: <c>/uslugi/bytovye-uslugi/remont-chasov/</c>.</summary>
        public OlxExternalCategory WatchRepair { get; } = new("business-and-services/household-services/watch-repair");

        /// <summary>Мастер на час: <c>/uslugi/bytovye-uslugi/master-na-chas/</c>.</summary>
        public OlxExternalCategory Handyman { get; } = new("business-and-services/household-services/handyman");

        /// <summary>Другие бытовые услуги: <c>/uslugi/bytovye-uslugi/drugoe/</c>.</summary>
        public OlxExternalCategory OtherHouseholdServices { get; } = new("business-and-services/household-services/other-household-services");
    }

    /// <summary>Продажа оборудования: <c>/uslugi/oborudovanie/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesEquipmentForSaleNode : OlxExternalCategory
    {
        internal BusinessAndServicesEquipmentForSaleNode()
            : base("business-and-services/equipment-for-sale")
        {
        }

        /// <summary>Медицинское оборудование: <c>/uslugi/oborudovanie/medical_equipment/</c>.</summary>
        public BusinessAndServicesEquipmentForSaleMedicalEquipmentNode MedicalEquipment { get; } = new();

        /// <summary>Станки: <c>/uslugi/oborudovanie/stanki/</c>.</summary>
        public OlxExternalCategory MachineTools { get; } = new("business-and-services/equipment-for-sale/machine-tools");

        /// <summary>Генераторы и трансформаторы: <c>/uslugi/oborudovanie/generatory-transformatory/</c>.</summary>
        public OlxExternalCategory GeneratorsTransformers { get; } = new("business-and-services/equipment-for-sale/generators-transformers");

        /// <summary>Компрессоры: <c>/uslugi/oborudovanie/kompressory/</c>.</summary>
        public OlxExternalCategory Compressors { get; } = new("business-and-services/equipment-for-sale/compressors");

        /// <summary>Стеллажи и витрины: <c>/uslugi/oborudovanie/stellazhi-vitriny/</c>.</summary>
        public OlxExternalCategory ShelvingDisplays { get; } = new("business-and-services/equipment-for-sale/shelving-displays");

        /// <summary>Пищевое оборудование: <c>/uslugi/oborudovanie/pishchevoe-oborudovanie/</c>.</summary>
        public OlxExternalCategory FoodEquipment { get; } = new("business-and-services/equipment-for-sale/food-equipment");

        /// <summary>Дробилки, измельчители: <c>/uslugi/oborudovanie/drobilki-izmelchiteli/</c>.</summary>
        public OlxExternalCategory ShreddersChippers { get; } = new("business-and-services/equipment-for-sale/shredders-chippers");

        /// <summary>Другое оборудование: <c>/uslugi/oborudovanie/drugoe/</c>.</summary>
        public OlxExternalCategory OtherEquipment { get; } = new("business-and-services/equipment-for-sale/other-equipment");
    }

    /// <summary>Медицинское оборудование: <c>/uslugi/oborudovanie/medical_equipment/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesEquipmentForSaleMedicalEquipmentNode : OlxExternalCategory
    {
        internal BusinessAndServicesEquipmentForSaleMedicalEquipmentNode()
            : base("business-and-services/equipment-for-sale/medical-equipment")
        {
        }

        /// <summary>Ультразвуковое оборудование: <c>/uslugi/oborudovanie/medical_equipment/ultrasound_equipment/</c>.</summary>
        public OlxExternalCategory UltrasoundEquipment { get; } = new("business-and-services/equipment-for-sale/medical-equipment/ultrasound-equipment");

        /// <summary>Электрофорез: <c>/uslugi/oborudovanie/medical_equipment/electrophoresis/</c>.</summary>
        public OlxExternalCategory Electrophoresis { get; } = new("business-and-services/equipment-for-sale/medical-equipment/electrophoresis");

        /// <summary>Медицинские кровати: <c>/uslugi/oborudovanie/medical_equipment/medical_beds/</c>.</summary>
        public OlxExternalCategory MedicalBeds { get; } = new("business-and-services/equipment-for-sale/medical-equipment/medical-beds");

        /// <summary>Другое медицинское оборудование: <c>/uslugi/oborudovanie/medical_equipment/drugoe/</c>.</summary>
        public OlxExternalCategory OtherMedicalEquipment { get; } = new("business-and-services/equipment-for-sale/medical-equipment/other-medical-equipment");
    }

    /// <summary>Обслуживание / ремонт техники: <c>/uslugi/obsluzhivanie-remont-tehniki/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesApplianceRepairNode : OlxExternalCategory
    {
        internal BusinessAndServicesApplianceRepairNode()
            : base("business-and-services/appliance-repair")
        {
        }

        /// <summary>Ремонт и установка спутникового ТВ: <c>/uslugi/obsluzhivanie-remont-tehniki/remont-i-ustanovka-sputnikovogo-tv/</c>.</summary>
        public OlxExternalCategory SatelliteTvRepairInstall { get; } = new("business-and-services/appliance-repair/satellite-tv-repair-install");

        /// <summary>Бытовая техника: <c>/uslugi/obsluzhivanie-remont-tehniki/bytovaya-tehnika/</c>.</summary>
        public OlxExternalCategory HomeAppliances { get; } = new("business-and-services/appliance-repair/home-appliances");

        /// <summary>Мобильные телефоны / планшеты: <c>/uslugi/obsluzhivanie-remont-tehniki/mobilnye-ustroystva-telefoniya/</c>.</summary>
        public OlxExternalCategory MobilePhonesTablets { get; } = new("business-and-services/appliance-repair/mobile-phones-tablets");

        /// <summary>Ноутбуки / компьютерная техника: <c>/uslugi/obsluzhivanie-remont-tehniki/kompyuternaya-tehnika-igrovye-pristavki/</c>.</summary>
        public OlxExternalCategory LaptopsComputers { get; } = new("business-and-services/appliance-repair/laptops-computers");

        /// <summary>Фото / видео / аудио техника: <c>/uslugi/obsluzhivanie-remont-tehniki/foto-video-audio-tehnika/</c>.</summary>
        public OlxExternalCategory PhotoVideoAudioEquipment { get; } = new("business-and-services/appliance-repair/photo-video-audio-equipment");

        /// <summary>Климатическая техника: <c>/uslugi/obsluzhivanie-remont-tehniki/klimaticheskaya-tehnika/</c>.</summary>
        public OlxExternalCategory ClimateEquipment { get; } = new("business-and-services/appliance-repair/climate-equipment");

        /// <summary>Ремонт другой техники: <c>/uslugi/obsluzhivanie-remont-tehniki/postavka-remont-obsluzhivanie-oborudovaniya/</c>.</summary>
        public OlxExternalCategory OtherEquipmentRepair { get; } = new("business-and-services/appliance-repair/other-equipment-repair");

        /// <summary>Игровые приставки: <c>/uslugi/obsluzhivanie-remont-tehniki/igrovye-pristavki/</c>.</summary>
        public OlxExternalCategory GameConsoles { get; } = new("business-and-services/appliance-repair/game-consoles");
    }

    /// <summary>Перевозки / аренда транспорта: <c>/uslugi/perevozki-arenda-transporta/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesTransportVehicleRentalNode : OlxExternalCategory
    {
        internal BusinessAndServicesTransportVehicleRentalNode()
            : base("business-and-services/transport-vehicle-rental")
        {
        }

        /// <summary>Прокат авто: <c>/uslugi/perevozki-arenda-transporta/prokat-avto/</c>.</summary>
        public OlxExternalCategory CarRental { get; } = new("business-and-services/transport-vehicle-rental/car-rental");

        /// <summary>Прокат спецтехники: <c>/uslugi/perevozki-arenda-transporta/prokat-spetstehniki/</c>.</summary>
        public OlxExternalCategory SpecialMachineryRental { get; } = new("business-and-services/transport-vehicle-rental/special-machinery-rental");

        /// <summary>Грузоперевозки: <c>/uslugi/perevozki-arenda-transporta/gruzoperevozki/</c>.</summary>
        public OlxExternalCategory FreightTransport { get; } = new("business-and-services/transport-vehicle-rental/freight-transport");

        /// <summary>Пассажирские перевозки: <c>/uslugi/perevozki-arenda-transporta/passazhirskie-perevozki/</c>.</summary>
        public OlxExternalCategory PassengerTransport { get; } = new("business-and-services/transport-vehicle-rental/passenger-transport");

        /// <summary>Услуги эвакуатора: <c>/uslugi/perevozki-arenda-transporta/evakuator/</c>.</summary>
        public OlxExternalCategory TowTruckServices { get; } = new("business-and-services/transport-vehicle-rental/tow-truck-services");

        /// <summary>Услуги грузчиков: <c>/uslugi/perevozki-arenda-transporta/gruzchiki/</c>.</summary>
        public OlxExternalCategory MoversServices { get; } = new("business-and-services/transport-vehicle-rental/movers-services");

        /// <summary>Такси / трансфер: <c>/uslugi/perevozki-arenda-transporta/taksi-transfer/</c>.</summary>
        public OlxExternalCategory TaxiTransfer { get; } = new("business-and-services/transport-vehicle-rental/taxi-transfer");

        /// <summary>Трезвый водитель / перегон: <c>/uslugi/perevozki-arenda-transporta/trezviy-voditel-peregon/</c>.</summary>
        public OlxExternalCategory SoberDriverCarDelivery { get; } = new("business-and-services/transport-vehicle-rental/sober-driver-car-delivery");

        /// <summary>Другие транспортные услуги: <c>/uslugi/perevozki-arenda-transporta/drugoe/</c>.</summary>
        public OlxExternalCategory OtherTransportServices { get; } = new("business-and-services/transport-vehicle-rental/other-transport-services");
    }

    /// <summary>Прокат товаров: <c>/uslugi/prokat-tovarov/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesGoodsRentalNode : OlxExternalCategory
    {
        internal BusinessAndServicesGoodsRentalNode()
            : base("business-and-services/goods-rental")
        {
        }

        /// <summary>Прокат инструментов и оборудования: <c>/uslugi/prokat-tovarov/instrument-oborudovaniye/</c>.</summary>
        public OlxExternalCategory ToolEquipmentRental { get; } = new("business-and-services/goods-rental/tool-equipment-rental");

        /// <summary>Прокат одежды: <c>/uslugi/prokat-tovarov/odezhda/</c>.</summary>
        public OlxExternalCategory ClothingRental { get; } = new("business-and-services/goods-rental/clothing-rental");

        /// <summary>Прокат электроники: <c>/uslugi/prokat-tovarov/elektronika/</c>.</summary>
        public OlxExternalCategory ElectronicsRental { get; } = new("business-and-services/goods-rental/electronics-rental");

        /// <summary>Прокат товаров для мероприятий: <c>/uslugi/prokat-tovarov/tovary-dlya-meropriyatiy/</c>.</summary>
        public OlxExternalCategory EventGoodsRental { get; } = new("business-and-services/goods-rental/event-goods-rental");

        /// <summary>Прокат прочих товаров: <c>/uslugi/prokat-tovarov/drugoe/</c>.</summary>
        public OlxExternalCategory OtherGoodsRental { get; } = new("business-and-services/goods-rental/other-goods-rental");
    }

    /// <summary>Строительство / ремонт / отделка: <c>/uslugi/stroitelstvo-otdelka-remont/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesConstructionRepairFinishingNode : OlxExternalCategory
    {
        internal BusinessAndServicesConstructionRepairFinishingNode()
            : base("business-and-services/construction-repair-finishing")
        {
        }

        /// <summary>Cтроительные услуги: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/</c>.</summary>
        public BusinessAndServicesConstructionRepairFinishingConstructionServicesNode ConstructionServices { get; } = new();

        /// <summary>Архитектура / дизайн: <c>/uslugi/stroitelstvo-otdelka-remont/dizayn-arhitektura/</c>.</summary>
        public OlxExternalCategory ArchitectureDesign { get; } = new("business-and-services/construction-repair-finishing/architecture-design");

        /// <summary>Отделка / ремонт: <c>/uslugi/stroitelstvo-otdelka-remont/otdelka-remont/</c>.</summary>
        public OlxExternalCategory FinishingRenovation { get; } = new("business-and-services/construction-repair-finishing/finishing-renovation");

        /// <summary>Изготовление / монтаж окон, дверей, балконов: <c>/uslugi/stroitelstvo-otdelka-remont/okna-dveri-balkony/</c>.</summary>
        public OlxExternalCategory WindowsDoorsBalconiesInstall { get; } = new("business-and-services/construction-repair-finishing/windows-doors-balconies-install");

        /// <summary>Сантехника / коммуникации / отопление: <c>/uslugi/stroitelstvo-otdelka-remont/santehnika-kommunikatsii/</c>.</summary>
        public OlxExternalCategory PlumbingUtilitiesHeating { get; } = new("business-and-services/construction-repair-finishing/plumbing-utilities-heating");

        /// <summary>Вентиляция / кондиционирование: <c>/uslugi/stroitelstvo-otdelka-remont/ventilyatsiya-konditsionirovanie/</c>.</summary>
        public OlxExternalCategory VentilationAirConditioning { get; } = new("business-and-services/construction-repair-finishing/ventilation-air-conditioning");

        /// <summary>Электрика / электромонтаж: <c>/uslugi/stroitelstvo-otdelka-remont/elektrika/</c>.</summary>
        public OlxExternalCategory ElectricalInstallation { get; } = new("business-and-services/construction-repair-finishing/electrical-installation");

        /// <summary>Готовые конструкции: <c>/uslugi/stroitelstvo-otdelka-remont/gotovye-konstruktsii/</c>.</summary>
        public OlxExternalCategory ReadyStructures { get; } = new("business-and-services/construction-repair-finishing/ready-structures");

        /// <summary>Другие услуги строительства и ремонта: <c>/uslugi/stroitelstvo-otdelka-remont/drugoe/</c>.</summary>
        public OlxExternalCategory OtherConstructionRepairServices { get; } = new("business-and-services/construction-repair-finishing/other-construction-repair-services");
    }

    /// <summary>Cтроительные услуги: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesConstructionRepairFinishingConstructionServicesNode : OlxExternalCategory
    {
        internal BusinessAndServicesConstructionRepairFinishingConstructionServicesNode()
            : base("business-and-services/construction-repair-finishing/construction-services")
        {
        }

        /// <summary>Строительство под ключ: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/pod-klyuch/</c>.</summary>
        public OlxExternalCategory TurnkeyConstruction { get; } = new("business-and-services/construction-repair-finishing/construction-services/turnkey-construction");

        /// <summary>Стяжка пола: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/styazhka-pola/</c>.</summary>
        public OlxExternalCategory FloorScreed { get; } = new("business-and-services/construction-repair-finishing/construction-services/floor-screed");

        /// <summary>Сварочные работы: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/svarochnye-raboty/</c>.</summary>
        public OlxExternalCategory WeldingWorks { get; } = new("business-and-services/construction-repair-finishing/construction-services/welding-works");

        /// <summary>Земляные работы: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/zemlyanye-raboty/</c>.</summary>
        public OlxExternalCategory Earthworks { get; } = new("business-and-services/construction-repair-finishing/construction-services/earthworks");

        /// <summary>Кровельные работы: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/krovelnye-raboty/</c>.</summary>
        public OlxExternalCategory Roofing { get; } = new("business-and-services/construction-repair-finishing/construction-services/roofing");

        /// <summary>Алмазное бурение / резка: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/almaznoe-burenie-rezka/</c>.</summary>
        public OlxExternalCategory DiamondDrillingCutting { get; } = new("business-and-services/construction-repair-finishing/construction-services/diamond-drilling-cutting");

        /// <summary>Фундаментные работы: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/fundamentnye-raboty/</c>.</summary>
        public OlxExternalCategory FoundationWorks { get; } = new("business-and-services/construction-repair-finishing/construction-services/foundation-works");

        /// <summary>Асфальтирование: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/asfaltirovanie/</c>.</summary>
        public OlxExternalCategory Asphalting { get; } = new("business-and-services/construction-repair-finishing/construction-services/asphalting");

        /// <summary>Кладочные работы: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/kladochnye-raboty/</c>.</summary>
        public OlxExternalCategory Masonry { get; } = new("business-and-services/construction-repair-finishing/construction-services/masonry");

        /// <summary>Другие строительные услуги: <c>/uslugi/stroitelstvo-otdelka-remont/stroitelnye-uslugi/drugoe_1/</c>.</summary>
        public OlxExternalCategory OtherConstructionServices { get; } = new("business-and-services/construction-repair-finishing/construction-services/other-construction-services");
    }

    /// <summary>Деловые услуги / маркетинг: <c>/uslugi/delovye-uslugi/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesBusinessServicesMarketingNode : OlxExternalCategory
    {
        internal BusinessAndServicesBusinessServicesMarketingNode()
            : base("business-and-services/business-services-marketing")
        {
        }

        /// <summary>Создание сайтов / автоматизация: <c>/uslugi/delovye-uslugi/sozdanie-saytov-avtomatizatsiya/</c>.</summary>
        public OlxExternalCategory WebsitesAutomation { get; } = new("business-and-services/business-services-marketing/websites-automation");

        /// <summary>Полиграфия / дизайн / печать: <c>/uslugi/delovye-uslugi/poligrafiya-dizayn-pechat/</c>.</summary>
        public OlxExternalCategory PrintingDesign { get; } = new("business-and-services/business-services-marketing/printing-design");

        /// <summary>Наружная реклама / вывески: <c>/uslugi/delovye-uslugi/naruzhnaya-reklama-vyveski/</c>.</summary>
        public OlxExternalCategory OutdoorAdvertisingSigns { get; } = new("business-and-services/business-services-marketing/outdoor-advertising-signs");

        /// <summary>Маркетинговые услуги: <c>/uslugi/delovye-uslugi/marketing/</c>.</summary>
        public OlxExternalCategory MarketingServices { get; } = new("business-and-services/business-services-marketing/marketing-services");

        /// <summary>Другие деловые услуги: <c>/uslugi/delovye-uslugi/drugoe/</c>.</summary>
        public OlxExternalCategory OtherBusinessServices { get; } = new("business-and-services/business-services-marketing/other-business-services");
    }

    /// <summary>Образование / курсы / репетиторство / спорт: <c>/uslugi/obrazovanie/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesEducationCoursesTutoringSportNode : OlxExternalCategory
    {
        internal BusinessAndServicesEducationCoursesTutoringSportNode()
            : base("business-and-services/education-courses-tutoring-sport")
        {
        }

        /// <summary>Языковые курсы: <c>/uslugi/obrazovanie/yazykovye-kursy/</c>.</summary>
        public OlxExternalCategory LanguageCourses { get; } = new("business-and-services/education-courses-tutoring-sport/language-courses");

        /// <summary>Репетиторы: <c>/uslugi/obrazovanie/repetitory/</c>.</summary>
        public OlxExternalCategory Tutors { get; } = new("business-and-services/education-courses-tutoring-sport/tutors");

        /// <summary>IT курсы: <c>/uslugi/obrazovanie/it-kursy/</c>.</summary>
        public OlxExternalCategory ItCourses { get; } = new("business-and-services/education-courses-tutoring-sport/it-courses");

        /// <summary>Уроки музыки: <c>/uslugi/obrazovanie/uroki-muzyki/</c>.</summary>
        public OlxExternalCategory MusicLessons { get; } = new("business-and-services/education-courses-tutoring-sport/music-lessons");

        /// <summary>Спортивные секции / танцы: <c>/uslugi/obrazovanie/sportivnye-sektsii-tantsy/</c>.</summary>
        public OlxExternalCategory SportsClassesDance { get; } = new("business-and-services/education-courses-tutoring-sport/sports-classes-dance");

        /// <summary>Автошколы / автоинструкторы: <c>/uslugi/obrazovanie/avtoshkoly-avtoinstruktory/</c>.</summary>
        public OlxExternalCategory DrivingSchoolsInstructors { get; } = new("business-and-services/education-courses-tutoring-sport/driving-schools-instructors");

        /// <summary>Другие услуги образования: <c>/uslugi/obrazovanie/drugoe/</c>.</summary>
        public OlxExternalCategory OtherEducationServices { get; } = new("business-and-services/education-courses-tutoring-sport/other-education-services");
    }

    /// <summary>Организация мероприятий / фото / видео: <c>/uslugi/razvlechenie-foto-video/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesEventsPhotoVideoNode : OlxExternalCategory
    {
        internal BusinessAndServicesEventsPhotoVideoNode()
            : base("business-and-services/events-photo-video")
        {
        }

        /// <summary>Организация мероприятий: <c>/uslugi/razvlechenie-foto-video/organizatsiya-meropriyatiy/</c>.</summary>
        public OlxExternalCategory EventOrganization { get; } = new("business-and-services/events-photo-video/event-organization");

        /// <summary>Фото / видео услуги: <c>/uslugi/razvlechenie-foto-video/foto-video/</c>.</summary>
        public OlxExternalCategory PhotoVideoServices { get; } = new("business-and-services/events-photo-video/photo-video-services");

        /// <summary>Кулинарные услуги: <c>/uslugi/razvlechenie-foto-video/kulinarnye-uslugi/</c>.</summary>
        public OlxExternalCategory CookingServices { get; } = new("business-and-services/events-photo-video/cooking-services");

        /// <summary>Другие услуги для мероприятий: <c>/uslugi/razvlechenie-foto-video/drugoe/</c>.</summary>
        public OlxExternalCategory OtherEventServices { get; } = new("business-and-services/events-photo-video/other-event-services");
    }

    /// <summary>Туризм: <c>/uslugi/turizm/</c>, with its child categories.</summary>
    public sealed class BusinessAndServicesTourismNode : OlxExternalCategory
    {
        internal BusinessAndServicesTourismNode()
            : base("business-and-services/tourism")
        {
        }

        /// <summary>Горящий туры / Тур пакет: <c>/uslugi/turizm/goryashchiy-tury-pakety/</c>.</summary>
        public OlxExternalCategory LastMinuteToursPackages { get; } = new("business-and-services/tourism/last-minute-tours-packages");

        /// <summary>Внутренний туризм: <c>/uslugi/turizm/vnutrenniy-turizm/</c>.</summary>
        public OlxExternalCategory DomesticTourism { get; } = new("business-and-services/tourism/domestic-tourism");

        /// <summary>Оформление виз / иммиграция: <c>/uslugi/turizm/vizy-immigratsiya/</c>.</summary>
        public OlxExternalCategory VisaImmigrationServices { get; } = new("business-and-services/tourism/visa-immigration-services");

        /// <summary>Гиды / экскурсоводы: <c>/uslugi/turizm/gidy-ekskursovody/</c>.</summary>
        public OlxExternalCategory TourGuides { get; } = new("business-and-services/tourism/tour-guides");

        /// <summary>Паломничество: <c>/uslugi/turizm/palomnichestvo/</c>.</summary>
        public OlxExternalCategory Pilgrimage { get; } = new("business-and-services/tourism/pilgrimage");

        /// <summary>Другое: <c>/uslugi/turizm/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("business-and-services/tourism/other");
    }

    /// <summary>Детский мир: <c>/detskiy-mir/</c>, with its child categories.</summary>
    public sealed class KidsWorldNode : OlxExternalCategory
    {
        internal KidsWorldNode()
            : base("kids-world")
        {
        }

        /// <summary>Детская одежда: <c>/detskiy-mir/detskaya-odezhda/</c>.</summary>
        public KidsWorldKidsClothingNode KidsClothing { get; } = new();

        /// <summary>Детская обувь: <c>/detskiy-mir/detskaya-obuv/</c>.</summary>
        public KidsWorldKidsShoesNode KidsShoes { get; } = new();

        /// <summary>Детские коляски: <c>/detskiy-mir/detskie-kolyaski/</c>.</summary>
        public KidsWorldStrollersNode Strollers { get; } = new();

        /// <summary>Детские автокресла: <c>/detskiy-mir/detskie-avtokresla/</c>.</summary>
        public OlxExternalCategory CarSeats { get; } = new("kids-world/car-seats");

        /// <summary>Детская мебель: <c>/detskiy-mir/detskaya-mebel/</c>.</summary>
        public KidsWorldKidsFurnitureNode KidsFurniture { get; } = new();

        /// <summary>Игрушки: <c>/detskiy-mir/igrushki/</c>.</summary>
        public KidsWorldToysNode Toys { get; } = new();

        /// <summary>Детский транспорт: <c>/detskiy-mir/detskiy-transport/</c>.</summary>
        public KidsWorldKidsTransportNode KidsTransport { get; } = new();

        /// <summary>Кормление: <c>/detskiy-mir/kormlenie/</c>.</summary>
        public KidsWorldFeedingNode Feeding { get; } = new();

        /// <summary>Товары для школьников: <c>/detskiy-mir/tovary-dlya-shkolnikov/</c>.</summary>
        public KidsWorldSchoolSuppliesNode SchoolSupplies { get; } = new();

        /// <summary>Прочие детские товары: <c>/detskiy-mir/prochie-detskie-tovary/</c>.</summary>
        public OlxExternalCategory OtherKidsGoods { get; } = new("kids-world/other-kids-goods");
    }

    /// <summary>Детская одежда: <c>/detskiy-mir/detskaya-odezhda/</c>, with its child categories.</summary>
    public sealed class KidsWorldKidsClothingNode : OlxExternalCategory
    {
        internal KidsWorldKidsClothingNode()
            : base("kids-world/kids-clothing")
        {
        }

        /// <summary>Одежда для мальчиков: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/</c>.</summary>
        public KidsWorldKidsClothingBoysClothingNode BoysClothing { get; } = new();

        /// <summary>Одежда для девочек: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/</c>.</summary>
        public KidsWorldKidsClothingGirlsClothingNode GirlsClothing { get; } = new();

        /// <summary>Одежда для новорожденных: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/</c>.</summary>
        public KidsWorldKidsClothingNewbornClothingNode NewbornClothing { get; } = new();
    }

    /// <summary>Одежда для мальчиков: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/</c>, with its child categories.</summary>
    public sealed class KidsWorldKidsClothingBoysClothingNode : OlxExternalCategory
    {
        internal KidsWorldKidsClothingBoysClothingNode()
            : base("kids-world/kids-clothing/boys-clothing")
        {
        }

        /// <summary>Верхняя одежда: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/outerwear/</c>.</summary>
        public OlxExternalCategory Outerwear { get; } = new("kids-world/kids-clothing/boys-clothing/outerwear");

        /// <summary>Брюки и шорты: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/trousers_and_shorts/</c>.</summary>
        public OlxExternalCategory TrousersAndShorts { get; } = new("kids-world/kids-clothing/boys-clothing/trousers-and-shorts");

        /// <summary>Комбинезоны: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/jumpsuit/</c>.</summary>
        public OlxExternalCategory Jumpsuits { get; } = new("kids-world/kids-clothing/boys-clothing/jumpsuits");

        /// <summary>Свитеры и толстовки: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/sweaters_and_hoodies/</c>.</summary>
        public OlxExternalCategory SweatersHoodies { get; } = new("kids-world/kids-clothing/boys-clothing/sweaters-hoodies");

        /// <summary>Футболки и майки: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/t-shirts/</c>.</summary>
        public OlxExternalCategory TShirtsTankTops { get; } = new("kids-world/kids-clothing/boys-clothing/t-shirts-tank-tops");

        /// <summary>Рубашки: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/shirts/</c>.</summary>
        public OlxExternalCategory Shirts { get; } = new("kids-world/kids-clothing/boys-clothing/shirts");

        /// <summary>Пиджаки и костюмы: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/jackets_and_suits/</c>.</summary>
        public OlxExternalCategory BlazersSuits { get; } = new("kids-world/kids-clothing/boys-clothing/blazers-suits");

        /// <summary>Белье и домашняя одежда: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/linen_and_home_clothes/</c>.</summary>
        public OlxExternalCategory UnderwearLoungewear { get; } = new("kids-world/kids-clothing/boys-clothing/underwear-loungewear");

        /// <summary>Пляжная одежда: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/beachwear/</c>.</summary>
        public OlxExternalCategory Beachwear { get; } = new("kids-world/kids-clothing/boys-clothing/beachwear");

        /// <summary>Аксессуары: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/accessories/</c>.</summary>
        public OlxExternalCategory Accessories { get; } = new("kids-world/kids-clothing/boys-clothing/accessories");

        /// <summary>Другое: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-malchikov/other/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/kids-clothing/boys-clothing/other");
    }

    /// <summary>Одежда для девочек: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/</c>, with its child categories.</summary>
    public sealed class KidsWorldKidsClothingGirlsClothingNode : OlxExternalCategory
    {
        internal KidsWorldKidsClothingGirlsClothingNode()
            : base("kids-world/kids-clothing/girls-clothing")
        {
        }

        /// <summary>Верхняя одежда: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/outerwear_kids_girls/</c>.</summary>
        public OlxExternalCategory Outerwear { get; } = new("kids-world/kids-clothing/girls-clothing/outerwear");

        /// <summary>Платья и юбки: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/dresses_and_trousers_kids_girls/</c>.</summary>
        public OlxExternalCategory DressesSkirts { get; } = new("kids-world/kids-clothing/girls-clothing/dresses-skirts");

        /// <summary>Брюки и шорты: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/trousers_and_shortskids_girls/</c>.</summary>
        public OlxExternalCategory TrousersAndShorts { get; } = new("kids-world/kids-clothing/girls-clothing/trousers-and-shorts");

        /// <summary>Комбинезоны: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/jumpsuit_kids_girls/</c>.</summary>
        public OlxExternalCategory Jumpsuits { get; } = new("kids-world/kids-clothing/girls-clothing/jumpsuits");

        /// <summary>Свитеры и толстовки: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/sweaters_and_hoodies_kids_girls/</c>.</summary>
        public OlxExternalCategory SweatersHoodies { get; } = new("kids-world/kids-clothing/girls-clothing/sweaters-hoodies");

        /// <summary>Футболки и топы: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/t-shirts_kids_girls/</c>.</summary>
        public OlxExternalCategory TShirtsTops { get; } = new("kids-world/kids-clothing/girls-clothing/t-shirts-tops");

        /// <summary>Блузки и рубашки: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/blouses_and_shirts_kids_girls/</c>.</summary>
        public OlxExternalCategory BlousesShirts { get; } = new("kids-world/kids-clothing/girls-clothing/blouses-shirts");

        /// <summary>Пиджаки и костюмы: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/jackets_and_suits_kids_girls/</c>.</summary>
        public OlxExternalCategory BlazersSuits { get; } = new("kids-world/kids-clothing/girls-clothing/blazers-suits");

        /// <summary>Бельё и домашняя одежда: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/underwear_and_home_clothes_kids_girls/</c>.</summary>
        public OlxExternalCategory UnderwearAndLoungewear { get; } = new("kids-world/kids-clothing/girls-clothing/underwear-and-loungewear");

        /// <summary>Пляжная одежда: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/beachwear_kids_girls/</c>.</summary>
        public OlxExternalCategory Beachwear { get; } = new("kids-world/kids-clothing/girls-clothing/beachwear");

        /// <summary>Аксессуары: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/accessories_kids_girls/</c>.</summary>
        public OlxExternalCategory Accessories { get; } = new("kids-world/kids-clothing/girls-clothing/accessories");

        /// <summary>Другое: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-devochek/other_kids_girls/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/kids-clothing/girls-clothing/other");
    }

    /// <summary>Одежда для новорожденных: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/</c>, with its child categories.</summary>
    public sealed class KidsWorldKidsClothingNewbornClothingNode : OlxExternalCategory
    {
        internal KidsWorldKidsClothingNewbornClothingNode()
            : base("kids-world/kids-clothing/newborn-clothing")
        {
        }

        /// <summary>Комбинезоны: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/jumpsuit_kids_newborns/</c>.</summary>
        public OlxExternalCategory Jumpsuits { get; } = new("kids-world/kids-clothing/newborn-clothing/jumpsuits");

        /// <summary>Комплекты: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/sets_kids_newborns/</c>.</summary>
        public OlxExternalCategory Sets { get; } = new("kids-world/kids-clothing/newborn-clothing/sets");

        /// <summary>Слипы и боди: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/slips_and_bodysuits/</c>.</summary>
        public OlxExternalCategory SleepsuitsBodysuits { get; } = new("kids-world/kids-clothing/newborn-clothing/sleepsuits-bodysuits");

        /// <summary>Верхняя одежда: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/outerwear_kids_newborns/</c>.</summary>
        public OlxExternalCategory Outerwear { get; } = new("kids-world/kids-clothing/newborn-clothing/outerwear");

        /// <summary>Конверт на выписку: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/envelope_kids_newborns/</c>.</summary>
        public OlxExternalCategory NewbornSwaddleEnvelopes { get; } = new("kids-world/kids-clothing/newborn-clothing/newborn-swaddle-envelopes");

        /// <summary>Аксессуары: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/accessories_kids_newborns/</c>.</summary>
        public OlxExternalCategory Accessories { get; } = new("kids-world/kids-clothing/newborn-clothing/accessories");

        /// <summary>Сапоги: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/boots_kids_newborns/</c>.</summary>
        public OlxExternalCategory HighBoots { get; } = new("kids-world/kids-clothing/newborn-clothing/high-boots");

        /// <summary>Другое: <c>/detskiy-mir/detskaya-odezhda/odezhda-dlya-novorozhdennyh/other_kids_newborns/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/kids-clothing/newborn-clothing/other");
    }

    /// <summary>Детская обувь: <c>/detskiy-mir/detskaya-obuv/</c>, with its child categories.</summary>
    public sealed class KidsWorldKidsShoesNode : OlxExternalCategory
    {
        internal KidsWorldKidsShoesNode()
            : base("kids-world/kids-shoes")
        {
        }

        /// <summary>Обувь для девочек: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/</c>.</summary>
        public KidsWorldKidsShoesGirlsShoesNode GirlsShoes { get; } = new();

        /// <summary>Обувь для мальчиков: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/</c>.</summary>
        public KidsWorldKidsShoesBoysShoesNode BoysShoes { get; } = new();

        /// <summary>Обувь для малышей: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/</c>.</summary>
        public KidsWorldKidsShoesBabyShoesNode BabyShoes { get; } = new();
    }

    /// <summary>Обувь для девочек: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/</c>, with its child categories.</summary>
    public sealed class KidsWorldKidsShoesGirlsShoesNode : OlxExternalCategory
    {
        internal KidsWorldKidsShoesGirlsShoesNode()
            : base("kids-world/kids-shoes/girls-shoes")
        {
        }

        /// <summary>Кроссовки и кеды: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sneakers_kids_girls/</c>.</summary>
        public OlxExternalCategory Sneakers { get; } = new("kids-world/kids-shoes/girls-shoes/sneakers");

        /// <summary>Сапоги и ботинки: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/boots_kids_girls/</c>.</summary>
        public OlxExternalCategory BootsAndAnkleBoots { get; } = new("kids-world/kids-shoes/girls-shoes/boots-and-ankle-boots");

        /// <summary>Туфли и босоножки: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/shoes_kids_girls/</c>.</summary>
        public OlxExternalCategory ShoesAndSandals { get; } = new("kids-world/kids-shoes/girls-shoes/shoes-and-sandals");

        /// <summary>Сандалии и сланцы: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sandals_kids_girls/</c>.</summary>
        public OlxExternalCategory SandalsFlipFlops { get; } = new("kids-world/kids-shoes/girls-shoes/sandals-flip-flops");

        /// <summary>Спортивная обувь: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/sport_shoes_kids_girls/</c>.</summary>
        public OlxExternalCategory SportsShoes { get; } = new("kids-world/kids-shoes/girls-shoes/sports-shoes");

        /// <summary>Домашняя обувь: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/home_shoes_kids_girls/</c>.</summary>
        public OlxExternalCategory HomeFootwear { get; } = new("kids-world/kids-shoes/girls-shoes/home-footwear");

        /// <summary>Другое: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-devochek/other_shoes_kids_girls/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/kids-shoes/girls-shoes/other");
    }

    /// <summary>Обувь для мальчиков: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/</c>, with its child categories.</summary>
    public sealed class KidsWorldKidsShoesBoysShoesNode : OlxExternalCategory
    {
        internal KidsWorldKidsShoesBoysShoesNode()
            : base("kids-world/kids-shoes/boys-shoes")
        {
        }

        /// <summary>Сапоги: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/boots_kids_boys/</c>.</summary>
        public OlxExternalCategory HighBoots { get; } = new("kids-world/kids-shoes/boys-shoes/high-boots");

        /// <summary>Ботинки и туфли: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/shoes_kids_boys/</c>.</summary>
        public OlxExternalCategory ShoesAndBoots { get; } = new("kids-world/kids-shoes/boys-shoes/shoes-and-boots");

        /// <summary>Кроссовки и кеды: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sneakers_kids_boys/</c>.</summary>
        public OlxExternalCategory Sneakers { get; } = new("kids-world/kids-shoes/boys-shoes/sneakers");

        /// <summary>Сандалии и сланцы: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sandals_kids_boys/</c>.</summary>
        public OlxExternalCategory SandalsFlipFlops { get; } = new("kids-world/kids-shoes/boys-shoes/sandals-flip-flops");

        /// <summary>Спортивная обувь: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/sport_shoes_kids_boys/</c>.</summary>
        public OlxExternalCategory SportsShoes { get; } = new("kids-world/kids-shoes/boys-shoes/sports-shoes");

        /// <summary>Домашняя обувь: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/home_shoes_kids_boys/</c>.</summary>
        public OlxExternalCategory HomeFootwear { get; } = new("kids-world/kids-shoes/boys-shoes/home-footwear");

        /// <summary>Другое: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malchikov/other_shoes_kids_boys/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/kids-shoes/boys-shoes/other");
    }

    /// <summary>Обувь для малышей: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/</c>, with its child categories.</summary>
    public sealed class KidsWorldKidsShoesBabyShoesNode : OlxExternalCategory
    {
        internal KidsWorldKidsShoesBabyShoesNode()
            : base("kids-world/kids-shoes/baby-shoes")
        {
        }

        /// <summary>Сапоги: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/boots_kids_baby/</c>.</summary>
        public OlxExternalCategory HighBoots { get; } = new("kids-world/kids-shoes/baby-shoes/high-boots");

        /// <summary>Ботинки: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/shoes_kids_baby/</c>.</summary>
        public OlxExternalCategory Boots { get; } = new("kids-world/kids-shoes/baby-shoes/boots");

        /// <summary>Сандалии и сланцы: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/sandals_kids_baby/</c>.</summary>
        public OlxExternalCategory SandalsFlipFlops { get; } = new("kids-world/kids-shoes/baby-shoes/sandals-flip-flops");

        /// <summary>Кроссовки и кеды для малышей: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/sneakers_kids_baby_shoes/</c>.</summary>
        public OlxExternalCategory BabySneakers { get; } = new("kids-world/kids-shoes/baby-shoes/baby-sneakers");

        /// <summary>Пинетки: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/pinets_kids_baby/</c>.</summary>
        public OlxExternalCategory BabyBooties { get; } = new("kids-world/kids-shoes/baby-shoes/baby-booties");

        /// <summary>Другое: <c>/detskiy-mir/detskaya-obuv/obuv-dlya-malyshey/others_kids_baby_shoes/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/kids-shoes/baby-shoes/other");
    }

    /// <summary>Детские коляски: <c>/detskiy-mir/detskie-kolyaski/</c>, with its child categories.</summary>
    public sealed class KidsWorldStrollersNode : OlxExternalCategory
    {
        internal KidsWorldStrollersNode()
            : base("kids-world/strollers")
        {
        }

        /// <summary>Обычные коляски: <c>/detskiy-mir/detskie-kolyaski/simple_strollers/</c>.</summary>
        public OlxExternalCategory RegularStrollers { get; } = new("kids-world/strollers/regular-strollers");

        /// <summary>Коляски-трансформеры: <c>/detskiy-mir/detskie-kolyaski/transformer_strollers/</c>.</summary>
        public OlxExternalCategory ConvertibleStrollers { get; } = new("kids-world/strollers/convertible-strollers");

        /// <summary>Коляски-люльки: <c>/detskiy-mir/detskie-kolyaski/basinnet_strollers/</c>.</summary>
        public OlxExternalCategory PramStrollers { get; } = new("kids-world/strollers/pram-strollers");

        /// <summary>Коляски для двойни: <c>/detskiy-mir/detskie-kolyaski/twin_strollers/</c>.</summary>
        public OlxExternalCategory TwinStrollers { get; } = new("kids-world/strollers/twin-strollers");

        /// <summary>Аксессуары и комплектующие: <c>/detskiy-mir/detskie-kolyaski/accessories_strollers/</c>.</summary>
        public OlxExternalCategory AccessoriesAndComponents { get; } = new("kids-world/strollers/accessories-and-components");
    }

    /// <summary>Детская мебель: <c>/detskiy-mir/detskaya-mebel/</c>, with its child categories.</summary>
    public sealed class KidsWorldKidsFurnitureNode : OlxExternalCategory
    {
        internal KidsWorldKidsFurnitureNode()
            : base("kids-world/kids-furniture")
        {
        }

        /// <summary>Манежи для детей: <c>/detskiy-mir/detskaya-mebel/manej_kids_furniture/</c>.</summary>
        public OlxExternalCategory Playpens { get; } = new("kids-world/kids-furniture/playpens");

        /// <summary>Детские кровати и колыбели: <c>/detskiy-mir/detskaya-mebel/cradles_kids_furniture/</c>.</summary>
        public OlxExternalCategory CribsCradles { get; } = new("kids-world/kids-furniture/cribs-cradles");

        /// <summary>Детские столы и стулья: <c>/detskiy-mir/detskaya-mebel/seats_chairs_kids_furniture/</c>.</summary>
        public OlxExternalCategory KidsTablesChairs { get; } = new("kids-world/kids-furniture/kids-tables-chairs");

        /// <summary>Детские гарнитуры: <c>/detskiy-mir/detskaya-mebel/headsets_kids_furniture/</c>.</summary>
        public OlxExternalCategory KidsHeadsets { get; } = new("kids-world/kids-furniture/kids-headsets");

        /// <summary>Комплекты детской мебели: <c>/detskiy-mir/detskaya-mebel/complect_kids_furniture/</c>.</summary>
        public OlxExternalCategory KidsFurnitureSets { get; } = new("kids-world/kids-furniture/kids-furniture-sets");

        /// <summary>Детские матрасы: <c>/detskiy-mir/detskaya-mebel/mattress_kids_furniture/</c>.</summary>
        public OlxExternalCategory KidsMattresses { get; } = new("kids-world/kids-furniture/kids-mattresses");

        /// <summary>Детские шезлонги: <c>/detskiy-mir/detskaya-mebel/lounge_kids_furniture/</c>.</summary>
        public OlxExternalCategory BabyBouncers { get; } = new("kids-world/kids-furniture/baby-bouncers");

        /// <summary>Детские шкафы: <c>/detskiy-mir/detskaya-mebel/closets_kids_furniture/</c>.</summary>
        public OlxExternalCategory KidsWardrobes { get; } = new("kids-world/kids-furniture/kids-wardrobes");

        /// <summary>Детские кресла: <c>/detskiy-mir/detskaya-mebel/seats_kids_furniture/</c>.</summary>
        public OlxExternalCategory KidsChairs { get; } = new("kids-world/kids-furniture/kids-chairs");

        /// <summary>Детские комоды: <c>/detskiy-mir/detskaya-mebel/dressers_kids_furniture/</c>.</summary>
        public OlxExternalCategory KidsDressers { get; } = new("kids-world/kids-furniture/kids-dressers");

        /// <summary>Бортики на кровать: <c>/detskiy-mir/detskaya-mebel/bumpers_kids_furniture/</c>.</summary>
        public OlxExternalCategory CribBumpers { get; } = new("kids-world/kids-furniture/crib-bumpers");

        /// <summary>Другое: <c>/detskiy-mir/detskaya-mebel/others_kids_furniture/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/kids-furniture/other");
    }

    /// <summary>Игрушки: <c>/detskiy-mir/igrushki/</c>, with its child categories.</summary>
    public sealed class KidsWorldToysNode : OlxExternalCategory
    {
        internal KidsWorldToysNode()
            : base("kids-world/toys")
        {
        }

        /// <summary>Конструкторы: <c>/detskiy-mir/igrushki/constructors_toys/</c>.</summary>
        public OlxExternalCategory ConstructionToys { get; } = new("kids-world/toys/construction-toys");

        /// <summary>Куклы и аксессуары: <c>/detskiy-mir/igrushki/barbie_accessories_toys/</c>.</summary>
        public OlxExternalCategory DollsAccessories { get; } = new("kids-world/toys/dolls-accessories");

        /// <summary>Погремушки и прорезыватели: <c>/detskiy-mir/igrushki/rattles_toys/</c>.</summary>
        public OlxExternalCategory RattlesTeethers { get; } = new("kids-world/toys/rattles-teethers");

        /// <summary>Мягкие игрушки: <c>/detskiy-mir/igrushki/soft_toys/</c>.</summary>
        public OlxExternalCategory PlushToys { get; } = new("kids-world/toys/plush-toys");

        /// <summary>Машинки и техника: <c>/detskiy-mir/igrushki/cars_toys/</c>.</summary>
        public OlxExternalCategory ToyCarsVehicles { get; } = new("kids-world/toys/toy-cars-vehicles");

        /// <summary>Товары для творчества: <c>/detskiy-mir/igrushki/creator_toys/</c>.</summary>
        public OlxExternalCategory CraftSupplies { get; } = new("kids-world/toys/craft-supplies");

        /// <summary>Игрушечное оружие: <c>/detskiy-mir/igrushki/weapons_toys/</c>.</summary>
        public OlxExternalCategory ToyWeapons { get; } = new("kids-world/toys/toy-weapons");

        /// <summary>Игрушки для малышей (развивающие): <c>/detskiy-mir/igrushki/developing_toys/</c>.</summary>
        public OlxExternalCategory BabyToysEducational { get; } = new("kids-world/toys/baby-toys-educational");

        /// <summary>Пазлы и головоломки: <c>/detskiy-mir/igrushki/puzzles_toys/</c>.</summary>
        public OlxExternalCategory Puzzles { get; } = new("kids-world/toys/puzzles");

        /// <summary>Настольные игры: <c>/detskiy-mir/igrushki/table_toys/</c>.</summary>
        public OlxExternalCategory BoardGames { get; } = new("kids-world/toys/board-games");

        /// <summary>Игровые фигурки: <c>/detskiy-mir/igrushki/figures_toys/</c>.</summary>
        public OlxExternalCategory ActionFigures { get; } = new("kids-world/toys/action-figures");

        /// <summary>Роботы и трансформеры: <c>/detskiy-mir/igrushki/robots_toys/</c>.</summary>
        public OlxExternalCategory RobotsTransformers { get; } = new("kids-world/toys/robots-transformers");

        /// <summary>Другое: <c>/detskiy-mir/igrushki/others_toys/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/toys/other");
    }

    /// <summary>Детский транспорт: <c>/detskiy-mir/detskiy-transport/</c>, with its child categories.</summary>
    public sealed class KidsWorldKidsTransportNode : OlxExternalCategory
    {
        internal KidsWorldKidsTransportNode()
            : base("kids-world/kids-transport")
        {
        }

        /// <summary>Детские самокаты: <c>/detskiy-mir/detskiy-transport/scooters_children/</c>.</summary>
        public OlxExternalCategory KidsScooters { get; } = new("kids-world/kids-transport/kids-scooters");

        /// <summary>Детские велосипеды и беговелы: <c>/detskiy-mir/detskiy-transport/bicycles_children/</c>.</summary>
        public OlxExternalCategory KidsBikesBalanceBikes { get; } = new("kids-world/kids-transport/kids-bikes-balance-bikes");

        /// <summary>Детские электромобили: <c>/detskiy-mir/detskiy-transport/electro_children/</c>.</summary>
        public OlxExternalCategory KidsElectricCars { get; } = new("kids-world/kids-transport/kids-electric-cars");

        /// <summary>Детские ролики: <c>/detskiy-mir/detskiy-transport/rollers_children/</c>.</summary>
        public OlxExternalCategory KidsRollerSkates { get; } = new("kids-world/kids-transport/kids-roller-skates");

        /// <summary>Детские ходунки: <c>/detskiy-mir/detskiy-transport/walkers_children/</c>.</summary>
        public OlxExternalCategory BabyWalkers { get; } = new("kids-world/kids-transport/baby-walkers");

        /// <summary>Запчасти и аксессуары: <c>/detskiy-mir/detskiy-transport/parts_children/</c>.</summary>
        public OlxExternalCategory PartsAndAccessories { get; } = new("kids-world/kids-transport/parts-and-accessories");

        /// <summary>Другое: <c>/detskiy-mir/detskiy-transport/others_children_transport/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/kids-transport/other");
    }

    /// <summary>Кормление: <c>/detskiy-mir/kormlenie/</c>, with its child categories.</summary>
    public sealed class KidsWorldFeedingNode : OlxExternalCategory
    {
        internal KidsWorldFeedingNode()
            : base("kids-world/feeding")
        {
        }

        /// <summary>Детское питание: <c>/detskiy-mir/kormlenie/baby_food/</c>.</summary>
        public OlxExternalCategory BabyFood { get; } = new("kids-world/feeding/baby-food");

        /// <summary>Детские витамины: <c>/detskiy-mir/kormlenie/kids_vitamins/</c>.</summary>
        public OlxExternalCategory KidsVitamins { get; } = new("kids-world/feeding/kids-vitamins");

        /// <summary>Молокоотсосы: <c>/detskiy-mir/kormlenie/breast_pumps/</c>.</summary>
        public OlxExternalCategory BreastPumps { get; } = new("kids-world/feeding/breast-pumps");

        /// <summary>Детские бутылочки и соски: <c>/detskiy-mir/kormlenie/baby_bottles_and_nipples/</c>.</summary>
        public OlxExternalCategory BabyBottlesPacifiers { get; } = new("kids-world/feeding/baby-bottles-pacifiers");

        /// <summary>Подогреватель для бутылочек и стерилизатор: <c>/detskiy-mir/kormlenie/bottle_warmer_sterilizer/</c>.</summary>
        public OlxExternalCategory BottleWarmersSterilizers { get; } = new("kids-world/feeding/bottle-warmers-sterilizers");

        /// <summary>Детская посуда: <c>/detskiy-mir/kormlenie/kids_tableware/</c>.</summary>
        public OlxExternalCategory KidsTableware { get; } = new("kids-world/feeding/kids-tableware");

        /// <summary>Другое: <c>/detskiy-mir/kormlenie/others_children_feeding/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/feeding/other");
    }

    /// <summary>Товары для школьников: <c>/detskiy-mir/tovary-dlya-shkolnikov/</c>, with its child categories.</summary>
    public sealed class KidsWorldSchoolSuppliesNode : OlxExternalCategory
    {
        internal KidsWorldSchoolSuppliesNode()
            : base("kids-world/school-supplies")
        {
        }

        /// <summary>Школьные рюкзаки: <c>/detskiy-mir/tovary-dlya-shkolnikov/school_backpacks/</c>.</summary>
        public OlxExternalCategory SchoolBackpacks { get; } = new("kids-world/school-supplies/school-backpacks");

        /// <summary>Школьная канцелярия: <c>/detskiy-mir/tovary-dlya-shkolnikov/school_stationery/</c>.</summary>
        public OlxExternalCategory SchoolStationery { get; } = new("kids-world/school-supplies/school-stationery");

        /// <summary>Товары для рисования: <c>/detskiy-mir/tovary-dlya-shkolnikov/drawing_supplies/</c>.</summary>
        public OlxExternalCategory DrawingSupplies { get; } = new("kids-world/school-supplies/drawing-supplies");

        /// <summary>Школьные учебники и учебные пособия: <c>/detskiy-mir/tovary-dlya-shkolnikov/school_textbooks_and_study_guides/</c>.</summary>
        public OlxExternalCategory SchoolTextbooks { get; } = new("kids-world/school-supplies/school-textbooks");

        /// <summary>Другое: <c>/detskiy-mir/tovary-dlya-shkolnikov/others_goods_for_school/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("kids-world/school-supplies/other");
    }

    /// <summary>Животные: <c>/zhivotnye/</c>, with its child categories.</summary>
    public sealed class AnimalsNode : OlxExternalCategory
    {
        internal AnimalsNode()
            : base("animals")
        {
        }

        /// <summary>Собаки: <c>/zhivotnye/sobaki/</c>.</summary>
        public OlxExternalCategory Dogs { get; } = new("animals/dogs");

        /// <summary>Кошки: <c>/zhivotnye/koshki/</c>.</summary>
        public OlxExternalCategory Cats { get; } = new("animals/cats");

        /// <summary>Аквариумистика: <c>/zhivotnye/akvariumnye-rybki/</c>.</summary>
        public OlxExternalCategory Aquaristics { get; } = new("animals/aquaristics");

        /// <summary>Птицы: <c>/zhivotnye/ptitsy/</c>.</summary>
        public OlxExternalCategory Birds { get; } = new("animals/birds");

        /// <summary>Грызуны: <c>/zhivotnye/gryzuny/</c>.</summary>
        public OlxExternalCategory Rodents { get; } = new("animals/rodents");

        /// <summary>Сельхоз животные: <c>/zhivotnye/selskohozyaystvennye-zhivotnye/</c>.</summary>
        public OlxExternalCategory FarmAnimals { get; } = new("animals/farm-animals");

        /// <summary>Зоотовары: <c>/zhivotnye/tovary-dlya-zhivotnyh/</c>.</summary>
        public AnimalsPetSuppliesNode PetSupplies { get; } = new();

        /// <summary>Вязка: <c>/zhivotnye/vyazka/</c>.</summary>
        public OlxExternalCategory Breeding { get; } = new("animals/breeding");

        /// <summary>Бюро находок: <c>/zhivotnye/byuro-nahodok/</c>.</summary>
        public OlxExternalCategory LostAndFound { get; } = new("animals/lost-and-found");

        /// <summary>Другие животные: <c>/zhivotnye/drugie-zhivotnye/</c>.</summary>
        public OlxExternalCategory OtherAnimals { get; } = new("animals/other-animals");

        /// <summary>Животные даром: <c>/zhivotnye/zhivotnye-darom/</c>.</summary>
        public OlxExternalCategory FreeAnimals { get; } = new("animals/free-animals");
    }

    /// <summary>Зоотовары: <c>/zhivotnye/tovary-dlya-zhivotnyh/</c>, with its child categories.</summary>
    public sealed class AnimalsPetSuppliesNode : OlxExternalCategory
    {
        internal AnimalsPetSuppliesNode()
            : base("animals/pet-supplies")
        {
        }

        /// <summary>Корм для животных: <c>/zhivotnye/tovary-dlya-zhivotnyh/pet_food/</c>.</summary>
        public OlxExternalCategory PetFood { get; } = new("animals/pet-supplies/pet-food");

        /// <summary>Переноски для животных: <c>/zhivotnye/tovary-dlya-zhivotnyh/pet_carriers/</c>.</summary>
        public OlxExternalCategory PetCarriers { get; } = new("animals/pet-supplies/pet-carriers");

        /// <summary>Домик для животных: <c>/zhivotnye/tovary-dlya-zhivotnyh/pet_house/</c>.</summary>
        public OlxExternalCategory PetHouses { get; } = new("animals/pet-supplies/pet-houses");

        /// <summary>Одежда для животных: <c>/zhivotnye/tovary-dlya-zhivotnyh/pet_clothing/</c>.</summary>
        public OlxExternalCategory PetClothing { get; } = new("animals/pet-supplies/pet-clothing");

        /// <summary>Другое: <c>/zhivotnye/tovary-dlya-zhivotnyh/pet_others/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("animals/pet-supplies/other");
    }

    /// <summary>Работа: <c>/rabota/</c>, with its child categories.</summary>
    public sealed class JobsNode : OlxExternalCategory
    {
        internal JobsNode()
            : base("jobs")
        {
        }

        /// <summary>Розничная торговля / Продажи: <c>/rabota/roznichnaya-torgovlya-prodazhi/</c>.</summary>
        public JobsRetailSalesNode RetailSales { get; } = new();

        /// <summary>Транспорт / логистика / склад: <c>/rabota/transport-logistika/</c>.</summary>
        public JobsTransportLogisticsWarehouseNode TransportLogisticsWarehouse { get; } = new();

        /// <summary>Строительство: <c>/rabota/stroitelstvo/</c>.</summary>
        public JobsConstructionNode Construction { get; } = new();

        /// <summary>Бары / рестораны: <c>/rabota/bary-restorany-razvlecheniya/</c>.</summary>
        public JobsBarsRestaurantsNode BarsRestaurants { get; } = new();

        /// <summary>Юриспруденция / бухгалтерия / финансы: <c>/rabota/yurisprudentsiya-i-buhgalteriya/</c>.</summary>
        public OlxExternalCategory LawAccountingFinance { get; } = new("jobs/law-accounting-finance");

        /// <summary>Охрана / безопасность: <c>/rabota/ohrana-bezopasnost/</c>.</summary>
        public OlxExternalCategory Security { get; } = new("jobs/security");

        /// <summary>Домашний персонал: <c>/rabota/domashniy-personal/</c>.</summary>
        public JobsDomesticStaffNode DomesticStaff { get; } = new();

        /// <summary>Красота / фитнес / спорт: <c>/rabota/krasota-fitnes-sport/</c>.</summary>
        public JobsBeautyFitnessSportNode BeautyFitnessSport { get; } = new();

        /// <summary>Туризм / гостиницы / развлечения: <c>/rabota/turizm-otdyh-razvlecheniya/</c>.</summary>
        public JobsTourismHotelsEntertainmentNode TourismHotelsEntertainment { get; } = new();

        /// <summary>Образование: <c>/rabota/obrazovanie/</c>.</summary>
        public JobsEducationNode Education { get; } = new();

        /// <summary>Культура / искусство: <c>/rabota/kultura-iskusstvo/</c>.</summary>
        public OlxExternalCategory CultureArt { get; } = new("jobs/culture-art");

        /// <summary>Медицина / фармация: <c>/rabota/meditsina-farmatsiya/</c>.</summary>
        public JobsMedicinePharmacyNode MedicinePharmacy { get; } = new();

        /// <summary>ИТ / телеком / компьютеры: <c>/rabota/it-telekom-kompyutery/</c>.</summary>
        public JobsItTelecomComputersNode ItTelecomComputers { get; } = new();

        /// <summary>Недвижимость: <c>/rabota/nedvizhimost/</c>.</summary>
        public OlxExternalCategory RealEstate { get; } = new("jobs/real-estate");

        /// <summary>Маркетинг / реклама / дизайн: <c>/rabota/marketing-reklama-dizayn/</c>.</summary>
        public JobsMarketingAdvertisingDesignNode MarketingAdvertisingDesign { get; } = new();

        /// <summary>Производство / энергетика: <c>/rabota/proizvodstvo-energetika/</c>.</summary>
        public JobsManufacturingEnergyNode ManufacturingEnergy { get; } = new();

        /// <summary>Менеджмент / Управление персоналом / HR / офис: <c>/rabota/cekretariat-aho/</c>.</summary>
        public OlxExternalCategory ManagementHrOffice { get; } = new("jobs/management-hr-office");

        /// <summary>Автосервис: <c>/rabota/avtoservis/</c>.</summary>
        public OlxExternalCategory CarService { get; } = new("jobs/car-service");

        /// <summary>Сервис / быт / клининг: <c>/rabota/servis-i-byt/</c>.</summary>
        public OlxExternalCategory ServiceHouseholdCleaning { get; } = new("jobs/service-household-cleaning");

        /// <summary>Другие сферы занятий: <c>/rabota/drugie-sfery-zanyatiy/</c>.</summary>
        public OlxExternalCategory OtherFields { get; } = new("jobs/other-fields");

        /// <summary>Частичная занятость: <c>/rabota/chastichnaya-zanyatost/</c>.</summary>
        public OlxExternalCategory PartTimeWork { get; } = new("jobs/part-time-work");
    }

    /// <summary>Розничная торговля / Продажи: <c>/rabota/roznichnaya-torgovlya-prodazhi/</c>, with its child categories.</summary>
    public sealed class JobsRetailSalesNode : OlxExternalCategory
    {
        internal JobsRetailSalesNode()
            : base("jobs/retail-sales")
        {
        }

        /// <summary>Оператор / менеджер по продажам: <c>/rabota/roznichnaya-torgovlya-prodazhi/operator-menedzher-prodazh/</c>.</summary>
        public OlxExternalCategory SalesOperatorManager { get; } = new("jobs/retail-sales/sales-operator-manager");

        /// <summary>Продавец-консультант: <c>/rabota/roznichnaya-torgovlya-prodazhi/prodavec-konsultant/</c>.</summary>
        public OlxExternalCategory SalesConsultant { get; } = new("jobs/retail-sales/sales-consultant");

        /// <summary>Кассир: <c>/rabota/roznichnaya-torgovlya-prodazhi/kassir/</c>.</summary>
        public OlxExternalCategory Cashier { get; } = new("jobs/retail-sales/cashier");

        /// <summary>Торговый представитель: <c>/rabota/roznichnaya-torgovlya-prodazhi/torgoviy-predstavitel/</c>.</summary>
        public OlxExternalCategory SalesRepresentative { get; } = new("jobs/retail-sales/sales-representative");

        /// <summary>Менеджер магазина / супервайзер: <c>/rabota/roznichnaya-torgovlya-prodazhi/menedzher-supervayzer/</c>.</summary>
        public OlxExternalCategory StoreManagerSupervisor { get; } = new("jobs/retail-sales/store-manager-supervisor");

        /// <summary>Другое: <c>/rabota/roznichnaya-torgovlya-prodazhi/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/retail-sales/other");
    }

    /// <summary>Транспорт / логистика / склад: <c>/rabota/transport-logistika/</c>, with its child categories.</summary>
    public sealed class JobsTransportLogisticsWarehouseNode : OlxExternalCategory
    {
        internal JobsTransportLogisticsWarehouseNode()
            : base("jobs/transport-logistics-warehouse")
        {
        }

        /// <summary>Водитель: <c>/rabota/transport-logistika/voditel/</c>.</summary>
        public OlxExternalCategory Driver { get; } = new("jobs/transport-logistics-warehouse/driver");

        /// <summary>Курьер: <c>/rabota/transport-logistika/kurer/</c>.</summary>
        public OlxExternalCategory Courier { get; } = new("jobs/transport-logistics-warehouse/courier");

        /// <summary>Таксист: <c>/rabota/transport-logistika/taksist/</c>.</summary>
        public OlxExternalCategory TaxiDriver { get; } = new("jobs/transport-logistics-warehouse/taxi-driver");

        /// <summary>Экспедитор: <c>/rabota/transport-logistika/ekspeditor/</c>.</summary>
        public OlxExternalCategory FreightForwarder { get; } = new("jobs/transport-logistics-warehouse/freight-forwarder");

        /// <summary>Диспетчер / логист: <c>/rabota/transport-logistika/dispetcher/</c>.</summary>
        public OlxExternalCategory DispatcherLogistician { get; } = new("jobs/transport-logistics-warehouse/dispatcher-logistician");

        /// <summary>Другое: <c>/rabota/transport-logistika/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/transport-logistics-warehouse/other");
    }

    /// <summary>Строительство: <c>/rabota/stroitelstvo/</c>, with its child categories.</summary>
    public sealed class JobsConstructionNode : OlxExternalCategory
    {
        internal JobsConstructionNode()
            : base("jobs/construction")
        {
        }

        /// <summary>Сантехник: <c>/rabota/stroitelstvo/santekhnik/</c>.</summary>
        public OlxExternalCategory Plumber { get; } = new("jobs/construction/plumber");

        /// <summary>Маляр-штукатур: <c>/rabota/stroitelstvo/malyar-shtukatur/</c>.</summary>
        public OlxExternalCategory PainterPlasterer { get; } = new("jobs/construction/painter-plasterer");

        /// <summary>Электрик: <c>/rabota/stroitelstvo/elektrik/</c>.</summary>
        public OlxExternalCategory Electrician { get; } = new("jobs/construction/electrician");

        /// <summary>Сварщик: <c>/rabota/stroitelstvo/svarshchik/</c>.</summary>
        public OlxExternalCategory Welder { get; } = new("jobs/construction/welder");

        /// <summary>Разнорабочий / подсобник: <c>/rabota/stroitelstvo/raznorabochiy-podsobnik/</c>.</summary>
        public OlxExternalCategory LaborerHelper { get; } = new("jobs/construction/laborer-helper");

        /// <summary>Инженер: <c>/rabota/stroitelstvo/inzhener/</c>.</summary>
        public OlxExternalCategory Engineer { get; } = new("jobs/construction/engineer");

        /// <summary>Другое: <c>/rabota/stroitelstvo/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/construction/other");
    }

    /// <summary>Бары / рестораны: <c>/rabota/bary-restorany-razvlecheniya/</c>, with its child categories.</summary>
    public sealed class JobsBarsRestaurantsNode : OlxExternalCategory
    {
        internal JobsBarsRestaurantsNode()
            : base("jobs/bars-restaurants")
        {
        }

        /// <summary>Шеф-повар / повар: <c>/rabota/bary-restorany-razvlecheniya/povar/</c>.</summary>
        public OlxExternalCategory ChefCook { get; } = new("jobs/bars-restaurants/chef-cook");

        /// <summary>Официант: <c>/rabota/bary-restorany-razvlecheniya/oficiant/</c>.</summary>
        public OlxExternalCategory Waiter { get; } = new("jobs/bars-restaurants/waiter");

        /// <summary>Бармен / бариста: <c>/rabota/bary-restorany-razvlecheniya/barmen-barista/</c>.</summary>
        public OlxExternalCategory BartenderBarista { get; } = new("jobs/bars-restaurants/bartender-barista");

        /// <summary>Шашлычник / мангальщик / фаст фуд: <c>/rabota/bary-restorany-razvlecheniya/shashlychnik-mangalshchik-fast-fud/</c>.</summary>
        public OlxExternalCategory GrillCookFastFood { get; } = new("jobs/bars-restaurants/grill-cook-fast-food");

        /// <summary>Уборщица / посудомойщица: <c>/rabota/bary-restorany-razvlecheniya/uborshchica/</c>.</summary>
        public OlxExternalCategory CleanerDishwasher { get; } = new("jobs/bars-restaurants/cleaner-dishwasher");

        /// <summary>Пекарь / кондитер: <c>/rabota/bary-restorany-razvlecheniya/pekar-konditer/</c>.</summary>
        public OlxExternalCategory BakerPastryChef { get; } = new("jobs/bars-restaurants/baker-pastry-chef");

        /// <summary>Администратор / менеджер: <c>/rabota/bary-restorany-razvlecheniya/administrator-restorana/</c>.</summary>
        public OlxExternalCategory AdministratorManager { get; } = new("jobs/bars-restaurants/administrator-manager");

        /// <summary>Кассир: <c>/rabota/bary-restorany-razvlecheniya/kassir/</c>.</summary>
        public OlxExternalCategory Cashier { get; } = new("jobs/bars-restaurants/cashier");

        /// <summary>Другое: <c>/rabota/bary-restorany-razvlecheniya/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/bars-restaurants/other");
    }

    /// <summary>Домашний персонал: <c>/rabota/domashniy-personal/</c>, with its child categories.</summary>
    public sealed class JobsDomesticStaffNode : OlxExternalCategory
    {
        internal JobsDomesticStaffNode()
            : base("jobs/domestic-staff")
        {
        }

        /// <summary>Няня / сиделка: <c>/rabota/domashniy-personal/nyanya/</c>.</summary>
        public OlxExternalCategory NannyCaregiver { get; } = new("jobs/domestic-staff/nanny-caregiver");

        /// <summary>Домработница: <c>/rabota/domashniy-personal/domrabotnica/</c>.</summary>
        public OlxExternalCategory Housekeeper { get; } = new("jobs/domestic-staff/housekeeper");

        /// <summary>Другое: <c>/rabota/domashniy-personal/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/domestic-staff/other");
    }

    /// <summary>Красота / фитнес / спорт: <c>/rabota/krasota-fitnes-sport/</c>, with its child categories.</summary>
    public sealed class JobsBeautyFitnessSportNode : OlxExternalCategory
    {
        internal JobsBeautyFitnessSportNode()
            : base("jobs/beauty-fitness-sport")
        {
        }

        /// <summary>Мастер маникюра и педикюра: <c>/rabota/krasota-fitnes-sport/master-manikyura-pedikyura/</c>.</summary>
        public OlxExternalCategory ManicurePedicureMaster { get; } = new("jobs/beauty-fitness-sport/manicure-pedicure-master");

        /// <summary>Парикмахер: <c>/rabota/krasota-fitnes-sport/parikmakher/</c>.</summary>
        public OlxExternalCategory Hairdresser { get; } = new("jobs/beauty-fitness-sport/hairdresser");

        /// <summary>Лешмейкер / бровист: <c>/rabota/krasota-fitnes-sport/leshmeyker-brovist/</c>.</summary>
        public OlxExternalCategory LashBrowArtist { get; } = new("jobs/beauty-fitness-sport/lash-brow-artist");

        /// <summary>Стилист: <c>/rabota/krasota-fitnes-sport/stilist/</c>.</summary>
        public OlxExternalCategory Stylist { get; } = new("jobs/beauty-fitness-sport/stylist");

        /// <summary>Администратор: <c>/rabota/krasota-fitnes-sport/administrator/</c>.</summary>
        public OlxExternalCategory Administrator { get; } = new("jobs/beauty-fitness-sport/administrator");

        /// <summary>Косметолог: <c>/rabota/krasota-fitnes-sport/kosmetolog/</c>.</summary>
        public OlxExternalCategory Cosmetologist { get; } = new("jobs/beauty-fitness-sport/cosmetologist");

        /// <summary>Тренер / массажист: <c>/rabota/krasota-fitnes-sport/trener-massazhist/</c>.</summary>
        public OlxExternalCategory TrainerMasseur { get; } = new("jobs/beauty-fitness-sport/trainer-masseur");

        /// <summary>Другое: <c>/rabota/krasota-fitnes-sport/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/beauty-fitness-sport/other");
    }

    /// <summary>Туризм / гостиницы / развлечения: <c>/rabota/turizm-otdyh-razvlecheniya/</c>, with its child categories.</summary>
    public sealed class JobsTourismHotelsEntertainmentNode : OlxExternalCategory
    {
        internal JobsTourismHotelsEntertainmentNode()
            : base("jobs/tourism-hotels-entertainment")
        {
        }

        /// <summary>Горничная: <c>/rabota/turizm-otdyh-razvlecheniya/gornichnaya/</c>.</summary>
        public OlxExternalCategory Housemaid { get; } = new("jobs/tourism-hotels-entertainment/housemaid");

        /// <summary>Туроператор / менеджер по туризму: <c>/rabota/turizm-otdyh-razvlecheniya/turoperator/</c>.</summary>
        public OlxExternalCategory TourOperatorManager { get; } = new("jobs/tourism-hotels-entertainment/tour-operator-manager");

        /// <summary>Администратор: <c>/rabota/turizm-otdyh-razvlecheniya/administrator/</c>.</summary>
        public OlxExternalCategory Administrator { get; } = new("jobs/tourism-hotels-entertainment/administrator");

        /// <summary>Другое: <c>/rabota/turizm-otdyh-razvlecheniya/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/tourism-hotels-entertainment/other");
    }

    /// <summary>Образование: <c>/rabota/obrazovanie/</c>, with its child categories.</summary>
    public sealed class JobsEducationNode : OlxExternalCategory
    {
        internal JobsEducationNode()
            : base("jobs/education")
        {
        }

        /// <summary>Преподаватель / учитель / педагог: <c>/rabota/obrazovanie/prepodavatel-uchitel-pedagog/</c>.</summary>
        public OlxExternalCategory Teacher { get; } = new("jobs/education/teacher");

        /// <summary>Воспитатель детского сада: <c>/rabota/obrazovanie/vospitatel-detskogo-sada/</c>.</summary>
        public OlxExternalCategory KindergartenTeacher { get; } = new("jobs/education/kindergarten-teacher");

        /// <summary>Репетитор: <c>/rabota/obrazovanie/repetitor/</c>.</summary>
        public OlxExternalCategory Tutor { get; } = new("jobs/education/tutor");

        /// <summary>Администратор: <c>/rabota/obrazovanie/administrator/</c>.</summary>
        public OlxExternalCategory Administrator { get; } = new("jobs/education/administrator");

        /// <summary>Другое: <c>/rabota/obrazovanie/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/education/other");
    }

    /// <summary>Медицина / фармация: <c>/rabota/meditsina-farmatsiya/</c>, with its child categories.</summary>
    public sealed class JobsMedicinePharmacyNode : OlxExternalCategory
    {
        internal JobsMedicinePharmacyNode()
            : base("jobs/medicine-pharmacy")
        {
        }

        /// <summary>Медсестра / медбрат: <c>/rabota/meditsina-farmatsiya/medsestra-medbrat/</c>.</summary>
        public OlxExternalCategory Nurse { get; } = new("jobs/medicine-pharmacy/nurse");

        /// <summary>Фармацевт: <c>/rabota/meditsina-farmatsiya/farmacevt/</c>.</summary>
        public OlxExternalCategory Pharmacist { get; } = new("jobs/medicine-pharmacy/pharmacist");

        /// <summary>Врач: <c>/rabota/meditsina-farmatsiya/vrach/</c>.</summary>
        public OlxExternalCategory Doctor { get; } = new("jobs/medicine-pharmacy/doctor");

        /// <summary>Стоматолог: <c>/rabota/meditsina-farmatsiya/stomatolog/</c>.</summary>
        public OlxExternalCategory Dentist { get; } = new("jobs/medicine-pharmacy/dentist");

        /// <summary>Санитарка: <c>/rabota/meditsina-farmatsiya/sanitarka/</c>.</summary>
        public OlxExternalCategory Orderly { get; } = new("jobs/medicine-pharmacy/orderly");

        /// <summary>Другое: <c>/rabota/meditsina-farmatsiya/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/medicine-pharmacy/other");
    }

    /// <summary>ИТ / телеком / компьютеры: <c>/rabota/it-telekom-kompyutery/</c>, with its child categories.</summary>
    public sealed class JobsItTelecomComputersNode : OlxExternalCategory
    {
        internal JobsItTelecomComputersNode()
            : base("jobs/it-telecom-computers")
        {
        }

        /// <summary>Оператор колл центра: <c>/rabota/it-telekom-kompyutery/operator/</c>.</summary>
        public OlxExternalCategory CallCenterOperator { get; } = new("jobs/it-telecom-computers/call-center-operator");

        /// <summary>Программист / разработчик: <c>/rabota/it-telekom-kompyutery/programmist-razrabotchik/</c>.</summary>
        public OlxExternalCategory ProgrammerDeveloper { get; } = new("jobs/it-telecom-computers/programmer-developer");

        /// <summary>Дизайнер: <c>/rabota/it-telekom-kompyutery/dizayner/</c>.</summary>
        public OlxExternalCategory Designer { get; } = new("jobs/it-telecom-computers/designer");

        /// <summary>Другое: <c>/rabota/it-telekom-kompyutery/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/it-telecom-computers/other");
    }

    /// <summary>Маркетинг / реклама / дизайн: <c>/rabota/marketing-reklama-dizayn/</c>, with its child categories.</summary>
    public sealed class JobsMarketingAdvertisingDesignNode : OlxExternalCategory
    {
        internal JobsMarketingAdvertisingDesignNode()
            : base("jobs/marketing-advertising-design")
        {
        }

        /// <summary>SMM / контент-менеджер / таргетолог: <c>/rabota/marketing-reklama-dizayn/smm-targetolog-kontent/</c>.</summary>
        public OlxExternalCategory SmmContentManagerTargeting { get; } = new("jobs/marketing-advertising-design/smm-content-manager-targeting");

        /// <summary>Дизайнер / видеомонтажер: <c>/rabota/marketing-reklama-dizayn/dizayner-videomontazher/</c>.</summary>
        public OlxExternalCategory DesignerVideoEditor { get; } = new("jobs/marketing-advertising-design/designer-video-editor");

        /// <summary>Мобилограф: <c>/rabota/marketing-reklama-dizayn/mobilograf/</c>.</summary>
        public OlxExternalCategory MobileVideographer { get; } = new("jobs/marketing-advertising-design/mobile-videographer");

        /// <summary>Маркетолог: <c>/rabota/marketing-reklama-dizayn/marketolog/</c>.</summary>
        public OlxExternalCategory Marketer { get; } = new("jobs/marketing-advertising-design/marketer");

        /// <summary>Другое: <c>/rabota/marketing-reklama-dizayn/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/marketing-advertising-design/other");
    }

    /// <summary>Производство / энергетика: <c>/rabota/proizvodstvo-energetika/</c>, with its child categories.</summary>
    public sealed class JobsManufacturingEnergyNode : OlxExternalCategory
    {
        internal JobsManufacturingEnergyNode()
            : base("jobs/manufacturing-energy")
        {
        }

        /// <summary>Энергетик: <c>/rabota/proizvodstvo-energetika/energetik/</c>.</summary>
        public OlxExternalCategory PowerEngineer { get; } = new("jobs/manufacturing-energy/power-engineer");

        /// <summary>Токарь: <c>/rabota/proizvodstvo-energetika/tokar/</c>.</summary>
        public OlxExternalCategory Turner { get; } = new("jobs/manufacturing-energy/turner");

        /// <summary>Мастер по мебели / дереву: <c>/rabota/proizvodstvo-energetika/master-mebeli/</c>.</summary>
        public OlxExternalCategory FurnitureWoodworkMaster { get; } = new("jobs/manufacturing-energy/furniture-woodwork-master");

        /// <summary>Швея / портной / закройщик: <c>/rabota/proizvodstvo-energetika/shveya-portnoy/</c>.</summary>
        public OlxExternalCategory SeamstressTailorCutter { get; } = new("jobs/manufacturing-energy/seamstress-tailor-cutter");

        /// <summary>Разнорабочий: <c>/rabota/proizvodstvo-energetika/raznorabochiy/</c>.</summary>
        public OlxExternalCategory Laborer { get; } = new("jobs/manufacturing-energy/laborer");

        /// <summary>Конструктор / технолог: <c>/rabota/proizvodstvo-energetika/konstruktor-tekhnolog/</c>.</summary>
        public OlxExternalCategory DesignerTechnologist { get; } = new("jobs/manufacturing-energy/designer-technologist");

        /// <summary>Маляр: <c>/rabota/proizvodstvo-energetika/malyar/</c>.</summary>
        public OlxExternalCategory Painter { get; } = new("jobs/manufacturing-energy/painter");

        /// <summary>Слесарь: <c>/rabota/proizvodstvo-energetika/slesar/</c>.</summary>
        public OlxExternalCategory Locksmith { get; } = new("jobs/manufacturing-energy/locksmith");

        /// <summary>Сборщик: <c>/rabota/proizvodstvo-energetika/sborshchik/</c>.</summary>
        public OlxExternalCategory Assembler { get; } = new("jobs/manufacturing-energy/assembler");

        /// <summary>Механик: <c>/rabota/proizvodstvo-energetika/mekhanik/</c>.</summary>
        public OlxExternalCategory Mechanic { get; } = new("jobs/manufacturing-energy/mechanic");

        /// <summary>Сварщик: <c>/rabota/proizvodstvo-energetika/svarshchik/</c>.</summary>
        public OlxExternalCategory Welder { get; } = new("jobs/manufacturing-energy/welder");

        /// <summary>Другое: <c>/rabota/proizvodstvo-energetika/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("jobs/manufacturing-energy/other");
    }

    /// <summary>Мода и стиль: <c>/moda-i-stil/</c>, with its child categories.</summary>
    public sealed class FashionAndStyleNode : OlxExternalCategory
    {
        internal FashionAndStyleNode()
            : base("fashion-and-style")
        {
        }

        /// <summary>Одежда/обувь: <c>/moda-i-stil/odezhda/</c>.</summary>
        public FashionAndStyleClothingFootwearNode ClothingFootwear { get; } = new();

        /// <summary>Для свадьбы: <c>/moda-i-stil/dlya-svadby/</c>.</summary>
        public FashionAndStyleForWeddingsNode ForWeddings { get; } = new();

        /// <summary>Мода разное: <c>/moda-i-stil/moda-raznoe/</c>.</summary>
        public OlxExternalCategory FashionMisc { get; } = new("fashion-and-style/fashion-misc");

        /// <summary>Наручные часы: <c>/moda-i-stil/naruchnye-chasy/</c>.</summary>
        public OlxExternalCategory Wristwatches { get; } = new("fashion-and-style/wristwatches");

        /// <summary>Аксессуары: <c>/moda-i-stil/aksessuary/</c>.</summary>
        public FashionAndStyleAccessoriesNode Accessories { get; } = new();

        /// <summary>Подарки: <c>/moda-i-stil/podarki/</c>.</summary>
        public OlxExternalCategory Gifts { get; } = new("fashion-and-style/gifts");

        /// <summary>Красота / здоровье: <c>/moda-i-stil/krasota-zdorove/</c>.</summary>
        public FashionAndStyleBeautyHealthNode BeautyHealth { get; } = new();
    }

    /// <summary>Одежда/обувь: <c>/moda-i-stil/odezhda/</c>, with its child categories.</summary>
    public sealed class FashionAndStyleClothingFootwearNode : OlxExternalCategory
    {
        internal FashionAndStyleClothingFootwearNode()
            : base("fashion-and-style/clothing-footwear")
        {
        }

        /// <summary>Женская одежда: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/</c>.</summary>
        public FashionAndStyleClothingFootwearWomensClothingNode WomensClothing { get; } = new();

        /// <summary>Женское белье, купальники: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/</c>.</summary>
        public FashionAndStyleClothingFootwearWomensLingerieSwimwearNode WomensLingerieSwimwear { get; } = new();

        /// <summary>Женская обувь: <c>/moda-i-stil/odezhda/zhenskaya-obuv/</c>.</summary>
        public OlxExternalCategory WomensShoes { get; } = new("fashion-and-style/clothing-footwear/womens-shoes");

        /// <summary>Одежда для беременных: <c>/moda-i-stil/odezhda/odezhda-dlya-beremennyh/</c>.</summary>
        public OlxExternalCategory MaternityClothing { get; } = new("fashion-and-style/clothing-footwear/maternity-clothing");

        /// <summary>Мужская одежда: <c>/moda-i-stil/odezhda/muzhskaya-odezhda/</c>.</summary>
        public OlxExternalCategory MensClothing { get; } = new("fashion-and-style/clothing-footwear/mens-clothing");

        /// <summary>Мужское белье: <c>/moda-i-stil/odezhda/muzhskoe-bele/</c>.</summary>
        public OlxExternalCategory MensUnderwear { get; } = new("fashion-and-style/clothing-footwear/mens-underwear");

        /// <summary>Мужская обувь: <c>/moda-i-stil/odezhda/muzhskaya-obuv/</c>.</summary>
        public OlxExternalCategory MensShoes { get; } = new("fashion-and-style/clothing-footwear/mens-shoes");

        /// <summary>Головные уборы: <c>/moda-i-stil/odezhda/golovnye-ubory/</c>.</summary>
        public OlxExternalCategory Headwear { get; } = new("fashion-and-style/clothing-footwear/headwear");
    }

    /// <summary>Женская одежда: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/</c>, with its child categories.</summary>
    public sealed class FashionAndStyleClothingFootwearWomensClothingNode : OlxExternalCategory
    {
        internal FashionAndStyleClothingFootwearWomensClothingNode()
            : base("fashion-and-style/clothing-footwear/womens-clothing")
        {
        }

        /// <summary>Платья: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_dresses/</c>.</summary>
        public OlxExternalCategory Dresses { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/dresses");

        /// <summary>Боди: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_bodysuits/</c>.</summary>
        public OlxExternalCategory Bodysuits { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/bodysuits");

        /// <summary>Майки и футболки: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_tops_and_tshirts/</c>.</summary>
        public OlxExternalCategory TankTopsTShirts { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/tank-tops-t-shirts");

        /// <summary>Блузы и рубашки: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_blouses_and_shirts/</c>.</summary>
        public OlxExternalCategory BlousesAndShirts { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/blouses-and-shirts");

        /// <summary>Свитеры, кардиганы, худи: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_sweaters_cardigans_and_hoodies/</c>.</summary>
        public OlxExternalCategory SweatersCardigansHoodies { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/sweaters-cardigans-hoodies");

        /// <summary>Юбки: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_skirts/</c>.</summary>
        public OlxExternalCategory Skirts { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/skirts");

        /// <summary>Верхняя одежда: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_outerwear/</c>.</summary>
        public OlxExternalCategory Outerwear { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/outerwear");

        /// <summary>Шорты: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_shorts/</c>.</summary>
        public OlxExternalCategory Shorts { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/shorts");

        /// <summary>Джинсы: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_jeans/</c>.</summary>
        public OlxExternalCategory Jeans { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/jeans");

        /// <summary>Брюки: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_pants/</c>.</summary>
        public OlxExternalCategory Trousers { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/trousers");

        /// <summary>Комбинезоны: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_jumpsuits/</c>.</summary>
        public OlxExternalCategory Jumpsuits { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/jumpsuits");

        /// <summary>Костюмы: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_suits/</c>.</summary>
        public OlxExternalCategory Suits { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/suits");

        /// <summary>Пиджаки и жакеты: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_blazers_and_jackets/</c>.</summary>
        public OlxExternalCategory BlazersJackets { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/blazers-jackets");

        /// <summary>Одежда для дома: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_loungewear/</c>.</summary>
        public OlxExternalCategory HomeClothing { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/home-clothing");

        /// <summary>Спортивная одежда: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_sportswear/</c>.</summary>
        public OlxExternalCategory Sportswear { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/sportswear");

        /// <summary>Женская национальная одежда: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_traditional_clothing/</c>.</summary>
        public OlxExternalCategory WomensNationalClothing { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/womens-national-clothing");

        /// <summary>Мусульманская одежда для женщин: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_muslim_clothing/</c>.</summary>
        public OlxExternalCategory WomensMuslimClothing { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/womens-muslim-clothing");

        /// <summary>Другое: <c>/moda-i-stil/odezhda/zhenskaya-odezhda/women_other/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("fashion-and-style/clothing-footwear/womens-clothing/other");
    }

    /// <summary>Женское белье, купальники: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/</c>, with its child categories.</summary>
    public sealed class FashionAndStyleClothingFootwearWomensLingerieSwimwearNode : OlxExternalCategory
    {
        internal FashionAndStyleClothingFootwearWomensLingerieSwimwearNode()
            : base("fashion-and-style/clothing-footwear/womens-lingerie-swimwear")
        {
        }

        /// <summary>Пляжные платья и туники: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_beach_dresses_and_tunics/</c>.</summary>
        public OlxExternalCategory BeachDressesTunics { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/beach-dresses-tunics");

        /// <summary>Пляжные парео и накидки: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_pareos_and_cover_ups/</c>.</summary>
        public OlxExternalCategory BeachSarongsCoverups { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/beach-sarongs-coverups");

        /// <summary>Купальники: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_swimwear/</c>.</summary>
        public OlxExternalCategory Swimsuits { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/swimsuits");

        /// <summary>Трусы: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_panties/</c>.</summary>
        public OlxExternalCategory Underpants { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/underpants");

        /// <summary>Бюстгальтеры: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_bras/</c>.</summary>
        public OlxExternalCategory Bras { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/bras");

        /// <summary>Комплекты нижнего белья: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_lingerie_sets/</c>.</summary>
        public OlxExternalCategory LingerieSets { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/lingerie-sets");

        /// <summary>Корректирующее белье: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_shapewear/</c>.</summary>
        public OlxExternalCategory Shapewear { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/shapewear");

        /// <summary>Корректирующие корсеты: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_shaping_corsets/</c>.</summary>
        public OlxExternalCategory CorrectiveCorsets { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/corrective-corsets");

        /// <summary>Корсеты: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_corsets/</c>.</summary>
        public OlxExternalCategory Corsets { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/corsets");

        /// <summary>Носки / колготки / чулки: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_socks_tights_and_stockings/</c>.</summary>
        public OlxExternalCategory SocksTightsStockings { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/socks-tights-stockings");

        /// <summary>Другое: <c>/moda-i-stil/odezhda/zhenskoe-bele-kupalniki/women_other_underwear/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("fashion-and-style/clothing-footwear/womens-lingerie-swimwear/other");
    }

    /// <summary>Для свадьбы: <c>/moda-i-stil/dlya-svadby/</c>, with its child categories.</summary>
    public sealed class FashionAndStyleForWeddingsNode : OlxExternalCategory
    {
        internal FashionAndStyleForWeddingsNode()
            : base("fashion-and-style/for-weddings")
        {
        }

        /// <summary>Свадебные аксессуары: <c>/moda-i-stil/dlya-svadby/svadebnye-aksessuary/</c>.</summary>
        public OlxExternalCategory WeddingAccessories { get; } = new("fashion-and-style/for-weddings/wedding-accessories");

        /// <summary>Свадебные платья: <c>/moda-i-stil/dlya-svadby/svadebnye-platya/</c>.</summary>
        public OlxExternalCategory WeddingDresses { get; } = new("fashion-and-style/for-weddings/wedding-dresses");
    }

    /// <summary>Аксессуары: <c>/moda-i-stil/aksessuary/</c>, with its child categories.</summary>
    public sealed class FashionAndStyleAccessoriesNode : OlxExternalCategory
    {
        internal FashionAndStyleAccessoriesNode()
            : base("fashion-and-style/accessories")
        {
        }

        /// <summary>Ювелирные изделия: <c>/moda-i-stil/aksessuary/yuvelirnye-izdeliya/</c>.</summary>
        public OlxExternalCategory Jewelry { get; } = new("fashion-and-style/accessories/jewelry");

        /// <summary>Сумки: <c>/moda-i-stil/aksessuary/sumki/</c>.</summary>
        public OlxExternalCategory Bags { get; } = new("fashion-and-style/accessories/bags");

        /// <summary>Бижутерия: <c>/moda-i-stil/aksessuary/bizhuteriya/</c>.</summary>
        public OlxExternalCategory CostumeJewelry { get; } = new("fashion-and-style/accessories/costume-jewelry");

        /// <summary>Другие аксессуары: <c>/moda-i-stil/aksessuary/drugie-aksessuary/</c>.</summary>
        public OlxExternalCategory OtherAccessories { get; } = new("fashion-and-style/accessories/other-accessories");
    }

    /// <summary>Красота / здоровье: <c>/moda-i-stil/krasota-zdorove/</c>, with its child categories.</summary>
    public sealed class FashionAndStyleBeautyHealthNode : OlxExternalCategory
    {
        internal FashionAndStyleBeautyHealthNode()
            : base("fashion-and-style/beauty-health")
        {
        }

        /// <summary>Косметика: <c>/moda-i-stil/krasota-zdorove/kosmetika/</c>.</summary>
        public OlxExternalCategory Cosmetics { get; } = new("fashion-and-style/beauty-health/cosmetics");

        /// <summary>Парфюмерия: <c>/moda-i-stil/krasota-zdorove/parfyumeriya/</c>.</summary>
        public OlxExternalCategory Perfume { get; } = new("fashion-and-style/beauty-health/perfume");

        /// <summary>БАДы: <c>/moda-i-stil/krasota-zdorove/dietary_supplements/</c>.</summary>
        public OlxExternalCategory DietarySupplements { get; } = new("fashion-and-style/beauty-health/dietary-supplements");

        /// <summary>Средства по уходу: <c>/moda-i-stil/krasota-zdorove/sredstva-po-uhodu/</c>.</summary>
        public OlxExternalCategory CareProducts { get; } = new("fashion-and-style/beauty-health/care-products");

        /// <summary>Товары для инвалидов: <c>/moda-i-stil/krasota-zdorove/tovary-dlya-invalidov/</c>.</summary>
        public OlxExternalCategory DisabilityAids { get; } = new("fashion-and-style/beauty-health/disability-aids");

        /// <summary>Прочие товары для красоты и здоровья: <c>/moda-i-stil/krasota-zdorove/prochie-tovary-dlya-krasoty-i-zdorovya/</c>.</summary>
        public OlxExternalCategory OtherBeautyHealthGoods { get; } = new("fashion-and-style/beauty-health/other-beauty-health-goods");
    }

    /// <summary>Хобби, отдых и спорт: <c>/hobbi-otdyh-i-sport/</c>, with its child categories.</summary>
    public sealed class HobbiesLeisureSportNode : OlxExternalCategory
    {
        internal HobbiesLeisureSportNode()
            : base("hobbies-leisure-sport")
        {
        }

        /// <summary>Антиквариат / коллекции: <c>/hobbi-otdyh-i-sport/antikvariat-kollektsii/</c>.</summary>
        public HobbiesLeisureSportAntiquesCollectionsNode AntiquesCollections { get; } = new();

        /// <summary>Музыкальные инструменты: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/</c>.</summary>
        public HobbiesLeisureSportMusicalInstrumentsNode MusicalInstruments { get; } = new();

        /// <summary>Спорт / отдых: <c>/hobbi-otdyh-i-sport/sport-otdyh/</c>.</summary>
        public HobbiesLeisureSportSportLeisureNode SportLeisure { get; } = new();

        /// <summary>Книги / журналы: <c>/hobbi-otdyh-i-sport/knigi-zhurnaly/</c>.</summary>
        public OlxExternalCategory BooksMagazines { get; } = new("hobbies-leisure-sport/books-magazines");

        /// <summary>CD / DVD / пластинки / кассеты: <c>/hobbi-otdyh-i-sport/cd-dvd-plastinki/</c>.</summary>
        public OlxExternalCategory CdDvdVinylCassettes { get; } = new("hobbies-leisure-sport/cd-dvd-vinyl-cassettes");

        /// <summary>Билеты: <c>/hobbi-otdyh-i-sport/bilety/</c>.</summary>
        public OlxExternalCategory Tickets { get; } = new("hobbies-leisure-sport/tickets");

        /// <summary>Другое: <c>/hobbi-otdyh-i-sport/drugoe/</c>.</summary>
        public OlxExternalCategory Other { get; } = new("hobbies-leisure-sport/other");
    }

    /// <summary>Антиквариат / коллекции: <c>/hobbi-otdyh-i-sport/antikvariat-kollektsii/</c>, with its child categories.</summary>
    public sealed class HobbiesLeisureSportAntiquesCollectionsNode : OlxExternalCategory
    {
        internal HobbiesLeisureSportAntiquesCollectionsNode()
            : base("hobbies-leisure-sport/antiques-collections")
        {
        }

        /// <summary>Антикварная мебель: <c>/hobbi-otdyh-i-sport/antikvariat-kollektsii/antikvarnaya-mebel/</c>.</summary>
        public OlxExternalCategory AntiqueFurniture { get; } = new("hobbies-leisure-sport/antiques-collections/antique-furniture");

        /// <summary>Букинистика: <c>/hobbi-otdyh-i-sport/antikvariat-kollektsii/bukinistika/</c>.</summary>
        public OlxExternalCategory SecondHandBooks { get; } = new("hobbies-leisure-sport/antiques-collections/second-hand-books");

        /// <summary>Живопись: <c>/hobbi-otdyh-i-sport/antikvariat-kollektsii/zhivopis/</c>.</summary>
        public OlxExternalCategory Paintings { get; } = new("hobbies-leisure-sport/antiques-collections/paintings");

        /// <summary>Предметы искусства: <c>/hobbi-otdyh-i-sport/antikvariat-kollektsii/predmety-iskusstva/</c>.</summary>
        public OlxExternalCategory ArtObjects { get; } = new("hobbies-leisure-sport/antiques-collections/art-objects");

        /// <summary>Коллекционирование: <c>/hobbi-otdyh-i-sport/antikvariat-kollektsii/kollektsionirovanie/</c>.</summary>
        public OlxExternalCategory Collecting { get; } = new("hobbies-leisure-sport/antiques-collections/collecting");

        /// <summary>Поделки / рукоделие: <c>/hobbi-otdyh-i-sport/antikvariat-kollektsii/podelki-rukodelie/</c>.</summary>
        public OlxExternalCategory CraftsHandiwork { get; } = new("hobbies-leisure-sport/antiques-collections/crafts-handiwork");
    }

    /// <summary>Музыкальные инструменты: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/</c>, with its child categories.</summary>
    public sealed class HobbiesLeisureSportMusicalInstrumentsNode : OlxExternalCategory
    {
        internal HobbiesLeisureSportMusicalInstrumentsNode()
            : base("hobbies-leisure-sport/musical-instruments")
        {
        }

        /// <summary>Прочее: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/prochee/</c>.</summary>
        public OlxExternalCategory Misc { get; } = new("hobbies-leisure-sport/musical-instruments/misc");

        /// <summary>Гитары: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/gitary/</c>.</summary>
        public OlxExternalCategory Guitars { get; } = new("hobbies-leisure-sport/musical-instruments/guitars");

        /// <summary>Пианино / фортепиано / рояли: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/pianino-fortepiano-royali/</c>.</summary>
        public OlxExternalCategory Pianos { get; } = new("hobbies-leisure-sport/musical-instruments/pianos");

        /// <summary>Скрипки: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/skripki/</c>.</summary>
        public OlxExternalCategory Violins { get; } = new("hobbies-leisure-sport/musical-instruments/violins");

        /// <summary>Духовые инструменты: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/duhovye-instrumenty/</c>.</summary>
        public OlxExternalCategory WindInstruments { get; } = new("hobbies-leisure-sport/musical-instruments/wind-instruments");

        /// <summary>Комбоусилители: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/kombousiliteli/</c>.</summary>
        public OlxExternalCategory ComboAmplifiers { get; } = new("hobbies-leisure-sport/musical-instruments/combo-amplifiers");

        /// <summary>Синтезаторы: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/sintezatory/</c>.</summary>
        public OlxExternalCategory Synthesizers { get; } = new("hobbies-leisure-sport/musical-instruments/synthesizers");

        /// <summary>Ударные инструменты: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/udarnye-instrumenty/</c>.</summary>
        public OlxExternalCategory PercussionInstruments { get; } = new("hobbies-leisure-sport/musical-instruments/percussion-instruments");

        /// <summary>Студийное оборудование: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/studiynoe-oborudovanie/</c>.</summary>
        public OlxExternalCategory StudioEquipment { get; } = new("hobbies-leisure-sport/musical-instruments/studio-equipment");

        /// <summary>Аксессуары для музыкальных инструментов: <c>/hobbi-otdyh-i-sport/muzykalnye-instrumenty/aksessuary-dlya-muzykalnyh-instrumentov/</c>.</summary>
        public OlxExternalCategory MusicalInstrumentAccessories { get; } = new("hobbies-leisure-sport/musical-instruments/musical-instrument-accessories");
    }

    /// <summary>Спорт / отдых: <c>/hobbi-otdyh-i-sport/sport-otdyh/</c>, with its child categories.</summary>
    public sealed class HobbiesLeisureSportSportLeisureNode : OlxExternalCategory
    {
        internal HobbiesLeisureSportSportLeisureNode()
            : base("hobbies-leisure-sport/sport-leisure")
        {
        }

        /// <summary>Вело: <c>/hobbi-otdyh-i-sport/sport-otdyh/velo/</c>.</summary>
        public OlxExternalCategory Bicycles { get; } = new("hobbies-leisure-sport/sport-leisure/bicycles");

        /// <summary>Лыжи / сноуборды: <c>/hobbi-otdyh-i-sport/sport-otdyh/lyzhi-snoubordy/</c>.</summary>
        public OlxExternalCategory SkisSnowboards { get; } = new("hobbies-leisure-sport/sport-leisure/skis-snowboards");

        /// <summary>Коньки: <c>/hobbi-otdyh-i-sport/sport-otdyh/konki/</c>.</summary>
        public OlxExternalCategory IceSkates { get; } = new("hobbies-leisure-sport/sport-leisure/ice-skates");

        /// <summary>Роликовые коньки: <c>/hobbi-otdyh-i-sport/sport-otdyh/rolikovye-konki/</c>.</summary>
        public OlxExternalCategory RollerSkates { get; } = new("hobbies-leisure-sport/sport-leisure/roller-skates");

        /// <summary>Атлетика / фитнес: <c>/hobbi-otdyh-i-sport/sport-otdyh/atletika-fitnes/</c>.</summary>
        public OlxExternalCategory AthleticsFitness { get; } = new("hobbies-leisure-sport/sport-leisure/athletics-fitness");

        /// <summary>Радиоуправляемые модели: <c>/hobbi-otdyh-i-sport/sport-otdyh/radioupravlyaemye-modeli/</c>.</summary>
        public OlxExternalCategory RcModels { get; } = new("hobbies-leisure-sport/sport-leisure/rc-models");

        /// <summary>Спортивное питание: <c>/hobbi-otdyh-i-sport/sport-otdyh/sportivnoe-pitanie/</c>.</summary>
        public OlxExternalCategory SportsNutrition { get; } = new("hobbies-leisure-sport/sport-leisure/sports-nutrition");

        /// <summary>Товары для туризма: <c>/hobbi-otdyh-i-sport/sport-otdyh/tovari-dlya-turizma/</c>.</summary>
        public OlxExternalCategory CampingGear { get; } = new("hobbies-leisure-sport/sport-leisure/camping-gear");

        /// <summary>Охота / рыбалка: <c>/hobbi-otdyh-i-sport/sport-otdyh/ohota-rybalka/</c>.</summary>
        public OlxExternalCategory HuntingFishing { get; } = new("hobbies-leisure-sport/sport-leisure/hunting-fishing");

        /// <summary>Игры с ракеткой: <c>/hobbi-otdyh-i-sport/sport-otdyh/igry-s-raketkoy/</c>.</summary>
        public OlxExternalCategory RacketSports { get; } = new("hobbies-leisure-sport/sport-leisure/racket-sports");

        /// <summary>Водные виды спорта: <c>/hobbi-otdyh-i-sport/sport-otdyh/vodnye-vidy-sporta/</c>.</summary>
        public OlxExternalCategory WaterSports { get; } = new("hobbies-leisure-sport/sport-leisure/water-sports");

        /// <summary>Футбол: <c>/hobbi-otdyh-i-sport/sport-otdyh/futbol/</c>.</summary>
        public OlxExternalCategory Football { get; } = new("hobbies-leisure-sport/sport-leisure/football");

        /// <summary>Единоборства / бокс: <c>/hobbi-otdyh-i-sport/sport-otdyh/edinoborstva-boks/</c>.</summary>
        public OlxExternalCategory MartialArtsBoxing { get; } = new("hobbies-leisure-sport/sport-leisure/martial-arts-boxing");

        /// <summary>Настольные игры: <c>/hobbi-otdyh-i-sport/sport-otdyh/nastolnye-igry/</c>.</summary>
        public OlxExternalCategory BoardGames { get; } = new("hobbies-leisure-sport/sport-leisure/board-games");

        /// <summary>Прочие виды спорта: <c>/hobbi-otdyh-i-sport/sport-otdyh/prochie-vidy-sporta/</c>.</summary>
        public OlxExternalCategory OtherSports { get; } = new("hobbies-leisure-sport/sport-leisure/other-sports");
    }
}
