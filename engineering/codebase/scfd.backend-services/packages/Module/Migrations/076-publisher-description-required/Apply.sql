-- lint-allow: expand-only a cut-over with no external users: the release that runs it declares a description on every publisher
-- lint-allow: constraint-not-valid the table is small, and the check reads each publisher once
-- 076-publisher-description-required: a publisher always says what it is (decided 2026-12-06; docs:
-- packages/Module/Migrations/migrations.md § Schema).
--
--   - scfd.post_publishers.description is NOT NULL, and ck_post_publishers_description is replaced, not added to: it was
--     "description IS NULL OR btrim(description) <> ''" and is now "btrim(description) <> ''"
--   - a publisher with no description takes the one its declaration in code states, by key: the Ocharo registry's
--     publishers (sources/Module/Ocharo/ocharo-event-sources.json) and the marketplace sites
--     (sources/Module/Marketplace/MarketplaceProfile.cs). The list below is those descriptions as of this migration, and the
--     migration runs before the host declares publishers at startup
--   - scfd.publisher_description_fills first records each publisher it fills (id, key, old_value, which is NULL): that is
--     all the rollback restores
--   - a publisher with no description and a key no declaration names stops the migration with its key; it never gets a
--     placeholder or its name
--   - only a publisher with no description is filled and recorded, so a rerun finds nothing left to do and keeps the records

CREATE TABLE IF NOT EXISTS scfd.publisher_description_fills (
    id        uuid        NOT NULL,
    key       varchar(64) NOT NULL,
    old_value text        NULL,
    CONSTRAINT pk_publisher_description_fills PRIMARY KEY (id),
    CONSTRAINT ck_publisher_description_fills_old_value CHECK (old_value IS NULL)
);

CREATE TEMP TABLE publisher_declared_descriptions (
    key         varchar(64)   NOT NULL PRIMARY KEY,
    description varchar(1000) NOT NULL
) ON COMMIT DROP;

INSERT INTO publisher_declared_descriptions (key, description) VALUES
    ('hunarmand', 'Uzbek artisan association and festival organizer; publishes national artisan festivals, exhibitions and application calls such as Atlas Bayrami and Gilamlar Jilosi.'),
    ('teplo', 'Teplo Store, an organizer of local-brand markets and festivals in Tashkent and Samarqand; its Market and Fest channels announce their own editions.'),
    ('uz_tourism', 'Uzbekistan''s Tourism Committee and national tourism portal; publishes official festival dates, Uzbek Gift announcements and national heritage programmes.'),
    ('afisha', 'Afisha Uzbekistan, a media guide to events in Tashkent and Uzbekistan with dated coverage of runway shows, art markets and ceramics.'),
    ('anons', 'ANONS Uzbekistan, an events directory for Tashkent and Uzbekistan listing short-notice fairs, mall markets and workshops.'),
    ('caex', 'CAEx Uzbekistan, a Tashkent exhibition venue and organizer of its own consumer fairs such as Baraka Friday.'),
    ('uzexpocentre', 'Uzexpocentre, a Tashkent exhibition venue that publishes exhibition dates and pavilions, including runway and apparel trade shows.'),
    ('iteca_uz', 'Iteca Uzbekistan, a trade fair organizer whose calendar covers TITF, TextileExpo and CAITME.'),
    ('art_time', 'Art Time, the Tashkent organizer of Art Bazaar and other recurring designer and craft markets.'),
    ('vfw_tashkent', 'Visa Fashion Week Tashkent, the organizer of the Tashkent runway week; publishes first-hand runway notices.'),
    ('human_house', 'Human House, a Tashkent gallery whose programme includes textile shows, workshops and designer calls.'),
    ('bmca_uz', 'BMCA Uzbekistan apparel cluster, the Tashkent organizer of Texworld and Apparel Sourcing, with separate buyer, exhibitor and competition routes.'),
    ('tft_expo', 'Tashkent Fashion and Textile Expo, a Tashkent apparel trade fair for exhibitors, sourcing and brand participation.'),
    ('catexpo', 'CatExpo and Central Asia Fashion, an Almaty garment wholesale exhibition with vendor opportunities across Central Asia.'),
    ('acdf', 'The Art and Culture Development Foundation''s cultural programme network in Uzbekistan, with the fund''s programmes, CCA exhibitions and the Bukhara Biennial.'),
    ('art_station', 'Art Station, an organizer of regional artisan labs and open calls in Samarqand, Fergana and Bukhara.'),
    ('arts_academy', 'The Academy of Arts of Uzbekistan, an institution that publishes exhibitions, applied art calls and Art Vernissage.'),
    ('idem', 'Idem, a Tashkent aggregator of public exhibition and festival lists drawn from feeds such as CAEx and iTicket.'),
    ('iticket', 'iTicket Uzbekistan, a ticketing service for cultural events in Tashkent and Samarqand, with admission and prices.'),
    ('showgo', 'ShowGo, an Uzbekistan ticketing service with runway ticket coverage such as Fashion Show Line.'),
    ('fergana_region', 'The Fergana Valley''s regional government and tourism office; announces regional festivals, atlas and adras notices, and artisan and textile events.'),
    ('khorezm_region', 'The Khorezm regional government and tourism office for Khiva and Urgench; publishes the official Khiva festival calendar and craft programme announcements.'),
    ('bukhara_region', 'The Bukhara regional government and tourism office; publishes regional gold embroidery, crafts, tourism and trade fair notices.'),
    ('samarkand_region', 'The Samarqand regional government; publishes regional cultural plans and embroidery festival leads.'),
    ('namangan_region', 'The Namangan regional government and festival programme; publishes official regional festival dates and fashion or artisan subprogrammes.'),
    ('andijan_region', 'The Andijan regional government, covering Andijan and Shahrixon; publishes regional handicraft and skullcap exhibition notices.'),
    ('margilan_city', 'The Margilan city government; publishes city-level updates on atlas, adras and craft initiatives.'),
    ('kokand_city', 'The Kokand city government; publishes host-city notices for the international handicrafts festival and local programme changes.'),
    ('samarkand_city', 'The Samarqand city government; publishes local city-day and venue programmes, separate from the province feed.'),
    ('bukhara_city', 'The Bukhara city government; publishes city announcements that complement regional festival and venue notices.'),
    ('qashqadaryo_region', 'The Qashqadaryo regional government and tourism office; publishes regional tourism posts on Shahrisabz embroidery and festival programmes.'),
    ('shahrisabz_city', 'The Shahrisabz city government; publishes city-level festival announcements, separate from the Shahrisabz district office.'),
    ('nurota_district', 'The Nurota district government, watched for local suzani and embroidery events.'),
    ('navoi_tourism', 'The Navoiy regional tourism office; publishes original regional tourism announcements and cultural programme notices.'),
    ('chust_district', 'The Chust district government, watched for skullcap fairs and craft events.'),
    ('tashkent_city', 'Tashkent city tourism and municipal channels; publish public tourism announcements for the capital, with municipal notices as a separate source.'),
    ('min_culture', 'The Uzbekistan Ministry of Culture; publishes cultural festival and museum announcements.'),
    ('women_family', 'The Committee on Family and Women of Uzbekistan; the primary producer of some national embroidery and women''s craft calls.'),
    ('youth_affairs', 'The Youth Affairs Agency of Uzbekistan; publishes youth designer competitions and programme announcements.'),
    ('light_industry', 'The Light Industry Development Agency of Uzbekistan; publishes textile industry news and regional apparel manufacturing programmes.'),
    ('uzcharm', 'Uzcharmsanoat, an Uzbek industry body for leather goods, footwear and apparel; publishes exhibitions relevant to sourcing.'),
    ('vostock_textile', 'Vostock textile forum, a Tashkent and online organizer of a textile forum and webinars.'),
    ('ttysi', 'The Tashkent Institute of Textile and Light Industry; publishes textile education and designer calls.'),
    ('atakent', 'Atakent Expo, an Almaty exhibition venue whose calendar covers the CAF and other apparel fairs.'),
    ('mrdi', 'The Kamoliddin Behzod National Institute in Tashkent; publishes applied arts and design student calls.'),
    ('sdtu', 'Samarqand State Technical University; hosts the Samarkand Style programme and related local fashion events.'),
    ('unesco_tashkent', 'The UNESCO office in Tashkent; publishes craft safeguarding and artisan initiatives and open calls for skills and heritage.'),
    ('turksoy', 'TURKSOY, an institution for Turkic culture across Central Asia; publishes Turkic cultural programmes and traditional costume events.'),
    ('goethe_uz', 'Goethe-Institut Uzbekistan, the German cultural institute in Tashkent; publishes cultural calls and exhibitions, including craft and design collaborators.'),
    ('tashkent_design_week', 'Tashkent Design Week, the Tashkent organizer of the annual design week programme.'),
    ('ticketon', 'Freedom Ticketon, a ticketing service for Uzbekistan and Kazakhstan with a separate catalogue for each; covers fashion festival tickets.'),
    ('gtickets', 'Get Tickets, an Uzbekistan ticketing service with city listings for Samarqand, Bukhara, Fergana and Andijan.'),
    ('visituzbek', 'Visit Uzbek events, a countrywide events and exhibitions listing for Uzbekistan, separate from the official Uzbekistan Travel portal.'),
    ('hd_magazine', 'HD Magazine, an Uzbek magazine with dated cultural coverage and designer market guides.'),
    ('elle_uz', 'ELLE Uzbekistan, the Uzbekistan edition of the fashion magazine; reports on runway shows and designer competitions.'),
    ('park_in_mall', 'Park in Mall, a Tashkent shopping mall and the venue of Park in Mall Market.'),
    ('eventflow', 'EVENTFLOW, a multi-city organizer and registration platform for events in Uzbekistan.'),
    ('twig', 'Tashkent Women''s International Publisher, the Tashkent organizer of the holiday bazaar family, with an official public channel.'),
    ('compass_mall', 'Compass Mall, a Tashkent shopping mall that announces handmade fairs and venue events.'),
    ('kfw', 'Kazakhstan Fashion Week network, the organizer of runway weeks in Almaty and Astana, including the OPEN WAY programme.'),
    ('vfw_almaty', 'Visa Fashion Week Almaty, the Almaty fashion week edition, a separate publisher from the other Visa Fashion Week cities.'),
    ('biexpo', 'BiExpo, a Bishkek organizer of the Bishkek Fashion and Textile fair; publishes dates and exhibitor notices.'),
    ('tfw_dushanbe', 'Tajikistan Fashion Week and Fashion Publisher TZ, the Dushanbe organizer of Tajik runway weeks, with its own regional runway news.'),
    ('central_asia_textile_expo', 'Central Asia Textile Expo, an Astana organizer of a regional B2B textile sourcing fair with a scheduled exhibitor programme.'),
    ('wcc', 'World Crafts Council International, a craft network for Central Asia; a first-party source for the Kokand craft festival.'),
    ('kultura_uz', 'Kultura Uzbekistan, an Uzbek media outlet covering craft and gallery announcements, including Keramistan.'),
    ('gazeta_uz', 'Gazeta Uzbekistan, an Uzbek news outlet with occasional original cultural reporting.'),
    ('uzdaily', 'UzDaily, an Uzbek news outlet reporting on the textile industry and expos.'),
    ('uza', 'UzA, the Uzbek national news agency; publishes regional festival recaps and official programme announcements.'),
    ('kabar', 'Kabar, the Kyrgyz news agency; covers creative industries, clothing and craft events.'),
    ('spot', 'Spot Uzbekistan, an Uzbek media outlet with a dedicated business events page.'),
    ('yuz', 'An Uzbek media outlet covering regional festivals and national programmes.'),
    ('dunyo', 'Dunyo, an Uzbek news agency covering trade exhibitions and cultural programmes with international participation.'),
    ('golden_pages', 'Golden Pages Uzbekistan, a directory with an annual list of exhibitions in Uzbekistan.'),
    ('10times', '10times, an exhibition directory with long-tail expo listings for Uzbekistan and Central Asia.'),
    ('advantour', 'Advantour, a directory with a festivals guide for Uzbekistan.'),
    ('visit_tashkent_guide', 'VisitTashkent, a visitor-facing events guide for Tashkent with craft leads.'),
    ('biletim', 'Biletim, a Tashkent ticketing service and festival ticket partner, including Milliy Festival.'),
    ('olbilet', 'Olbilet, a Tashkent ticketing service with a public festival category.'),
    ('ticketgo', 'TicketGo, an Uzbek ticketing service with an event storefront.'),
    ('sxodim', 'Sxodim, a regional events guide for Kazakhstan and Kyrgyzstan with Almaty culture and craft market listings.'),
    ('namangan_today', 'Namangan Today, a local Namangan media outlet whose opening reports can reveal craft sections.'),
    ('glamour_avenue', 'Glamour Avenue, a Tashkent store and organizer of occasional fashion presentations; its store and social accounts are one operator.'),
    ('tashkent_city_mall', 'Tashkent City Mall, a Tashkent venue that hosts mall exhibitions and markets.'),
    ('cultural_heritage_agency', 'The Uzbekistan Cultural Heritage Agency; publishes museum and craft notices, including the State Museum of Applied Arts programme.'),
    ('guz_partners', 'German-Uzbekistan Textile Business Partnership, an industry programme in Uzbekistan and Fergana that recorded clothing design seminars.'),
    ('ufw', 'Uzbekistan Fashion Week, the Tashkent organizer of the fashion week, with a link hub and edition coverage.'),
    ('osiyo_ramzi', 'Osiyo Ramzi, a Tashkent organizer of the historical Tashkent Fashion Week, National Dress and youth competitions.'),
    ('lex_uz', 'LexUZ, the Uzbek policy and legal register; publishes festival plans and eligibility law.'),
    ('aral_school', 'Aral School, an education programme in Nukus, Karakalpakstan, with artisan and material research cohort calls.'),
    ('ichkari', 'ICHKARI, a Tashkent museum with historical dress exhibitions.'),
    ('history_museum', 'The State Museum of History of Uzbekistan in Tashkent; hosts exhibition notices, including fashion-related programming.'),
    ('emkp', 'Endangered Material Knowledge Programme, an online research programme with grant and online-session calls for textile craft documentation.'),
    ('expo_position', 'Expo Position Uzbekistan, a Tashkent organizer of KinderExpo and other mixed trade events.'),
    ('un_uzbekistan', 'The United Nations in Uzbekistan; publishes institutional programme announcements.'),
    ('bonum_factum', 'Bonum Factum Gallery, a Tashkent gallery that publishes independent art calls.'),
    ('uz_chamber', 'The Uzbekistan Chamber of Commerce and Industry, an industry body; publishes delegation and trade fair leads.'),
    ('eventgo', 'EventGO, a public multi-organizer events catalogue and registration platform for Uzbekistan.'),
    ('tamyr', 'Tamyr Art Lab and BulBul residency, an organizer of a regional textile residency in the Bishkek region.'),
    ('qaztourism', 'QazTourism, the official Kazakhstan tourism publisher; publishes events and regional craft programme leads.'),
    ('podium_uz', 'Podium Tashkent, a shopping mall in Uzbekistan with recurring fashion shows.'),
    ('tashkentdesignweek_uz', 'Tashkent Design Week''s own site, with the annual design week programme and news.'),
    ('jewelryfair_uz', 'Global Jewelry Fair, a recurring jewelry fair in Uzbekistan with edition and exhibitor pages.'),
    ('anhor_uz', 'Anhor.uz, an independent Uzbek news site with a culture section.'),
    ('art_blog_uz', 'Art-blog.uz, an Uzbek art and culture blog with recurring posts.'),
    ('myticket_uz', 'MyTicket.uz, an Uzbek ticketing site.'),
    ('proart_uz', 'ProART, an Uzbek event agency for concerts, festivals and exhibitions, with a news feed.'),
    ('98mag_kz', '98mag, a Kazakh culture, style and city magazine.'),
    ('elle_com_kz', 'ELLE Kazakhstan, the Kazakhstan edition of the fashion magazine.'),
    ('esquire_kz', 'Esquire Kazakhstan, a Kazakh lifestyle and fashion magazine.'),
    ('weproject_media', 'weproject, a Kazakh media outlet with an Almaty events guide and fashion news.'),
    ('bishkekft_com', 'Bishkek Fashion Textile, a recurring fashion and textile fair in Bishkek, Kyrgyzstan.'),
    ('ticketon_tj', 'Ticketon Tajikistan, a Tajik ticketing site.'),
    ('mffrussia_com', 'Moscow Fashion Fair, a Russian fashion festival.'),
    ('cis_fashion_ru', 'CIS Fashion, a recurring Russian fashion trade show with news.'),
    ('designoutlook_ru', 'Design-Perspective, a Russian annual young-designers contest with news.'),
    ('riamoda_ru', 'RIA Moda, a Russian fashion news agency.'),
    ('exponet_ru', 'Exponet, a Russian fair directory with fashion and country listings.'),
    ('styleofeurasia_com', 'Style of Eurasia, a Kazakh Eurasian style and fashion media outlet.'),
    ('aydatuda_tg', 'Aydatuda, a Telegram events channel for Uzbekistan.'),
    ('proartworld_tg', 'ProArt World, a Telegram art channel for Uzbekistan.'),
    ('sandiq_uz', 'SANDIQ concept store, a Tashkent concept store of local clothing and accessory brands.'),
    ('zanmakon', 'ZANMAKON cultural hub, a Tashkent hub with a women''s museum, gallery, coffee shop and a shop of clothing, ceramics, jewelry, art and gifts.'),
    ('cca_tashkent', 'CCA Tashkent, the Centre for Contemporary Arts, the first permanent contemporary art centre in Uzbekistan, led by the Art and Culture Development Foundation.'),
    ('gorod24_tashkent', 'Gorod 24 Tashkent, a Tashkent city account whose posts announce new places and facilities.'),
    ('olx_uz', 'OLX Uzbekistan, a classifieds marketplace whose public category and search listings the source reads.'),
    ('joymee_uz', 'Joymee, a marketplace whose public listing API the source reads.'),
    ('realting_uz', 'Realting, a real estate site with public Tashkent sale and long-term rental catalogs.'),
    ('realt24_uz', 'Realt24, a real estate site with public Tashkent apartment rent and sale catalogs.'),
    ('salomuy_uz', 'SalomUy, a real estate site with a public Tashkent resale apartment catalog.'),
    ('immo_uz', 'Immo, a real estate site with public Tashkent apartment sale and new-build complex catalogs.'),
    ('etagi_tashkent', 'Etagi, a real estate agency site with public Tashkent apartment sale and rent catalogs.'),
    ('hata_uz', 'HATA, a real estate site with a public Tashkent long-term apartment rental catalog.'),
    ('uybor_uz', 'Uybor, a real estate site whose public Tashkent apartment rent and sale listing API the source reads.'),
    ('birbir_uz', 'BirBir, a classifieds marketplace whose listings arrive by restricted import and by direct collection.'),
    ('domtut_uz', 'Domtut, a rental listings site whose rentals arrive by import.');

-- Migration 050 derived these legacy keys from the publishers' names when no source carried a catalog key.
INSERT INTO publisher_declared_descriptions (key, description)
SELECT alias.legacy_key, declared.description
FROM (VALUES ('birbir', 'birbir_uz'), ('hata', 'hata_uz'), ('joymee', 'joymee_uz'), ('olx', 'olx_uz'))
    AS alias(legacy_key, registry_key)
JOIN publisher_declared_descriptions declared ON declared.key = alias.registry_key
JOIN scfd.post_publishers publisher ON publisher.key = alias.legacy_key AND lower(publisher.name) = alias.legacy_key;

DO $$
DECLARE
    undeclared text;
BEGIN
    SELECT string_agg(publisher.key, ', ' ORDER BY publisher.key) INTO undeclared
    FROM scfd.post_publishers publisher
    WHERE publisher.description IS NULL
      AND NOT EXISTS (SELECT 1 FROM publisher_declared_descriptions declared WHERE declared.key = publisher.key);

    IF undeclared IS NOT NULL THEN
        RAISE EXCEPTION '076-publisher-description-required stops: no description is declared for the publisher key(s) %', undeclared
            USING HINT = 'Declare a description for the publisher in code, or write one on the row, then apply again.';
    END IF;
END
$$;

INSERT INTO scfd.publisher_description_fills (id, key, old_value)
SELECT id, key, NULL
FROM scfd.post_publishers
WHERE description IS NULL
ON CONFLICT (id) DO NOTHING;

UPDATE scfd.post_publishers publisher
SET description = declared.description, updated_at = now()
FROM publisher_declared_descriptions declared
WHERE declared.key = publisher.key AND publisher.description IS NULL;

ALTER TABLE scfd.post_publishers
    DROP CONSTRAINT IF EXISTS ck_post_publishers_description,
    ALTER COLUMN description SET NOT NULL;
ALTER TABLE scfd.post_publishers
    ADD CONSTRAINT ck_post_publishers_description CHECK (btrim(description) <> '');
