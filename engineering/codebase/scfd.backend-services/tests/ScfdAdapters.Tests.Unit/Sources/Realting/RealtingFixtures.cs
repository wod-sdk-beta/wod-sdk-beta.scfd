using System.Text;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace ScfdAdapters.Tests.Unit.Sources.Realting;

/// <summary>Synthetic pages shaped like realting.uz markup of 2026-11-27; all names and numbers are invented.</summary>
internal static class RealtingFixtures
{
    internal const string SaleAd = "https://realting.uz/property/1001";
    internal const string RentAd = "https://realting.uz/property-to-rent/2002";

    internal static FetchedDocument Page(
        string url,
        string html,
        string? requestUrl = null)
    {
        return new()
        {
            RequestUrl = new Uri(requestUrl ?? url), FinalUrl = new Uri(url), Body = Encoding.UTF8.GetBytes(html),
            StatusCode = 200, ContentType = "text/html; charset=UTF-8", FetchedAtUtc = new DateTimeOffset(2026, 11, 27, 19, 0, 0, TimeSpan.Zero),
        };
    }

    internal const string SaleCatalogPage = """
        <html lang="ru"><body><main>
        <div class="objects-list"><div class="row with-mb">
          <div class="col" data-index="0"><div class="d-flex teaser-tile teaser-priority" data-id="11">
            <a class="flex-grow-1" href="https://realting.uz/property/11"><div class="desc"><div class="teaser-title fs-base">Квартира 2 комнаты</div></div></a>
            <a href="https://telegram.me/fixture_agency?text=hello">Написать в Telegram</a>
          </div></div>
          <div class="col" data-index="1"><div class="teaser-tile" data-id="11"><a href="/property/11">Same flat again</a></div></div>
          <div class="col" data-index="2"><div class="teaser-tile" data-id="12">
            <a href="https://realting.uz/property/12"><div class="teaser-title">Дом 5 комнат</div></a></div></div>
          <div class="col" data-index="3"><div class="teaser-tile" data-id="13"><a href="https://realting.uz/property-to-rent/13">A rental card</a></div></div>
          <div class="col" data-index="4"><div class="teaser-tile" data-id="14"><a href="https://example.org/property/14">Another site</a></div></div>
        </div></div>
        <a href="https://realting.uz/property/99">Outside the card list</a>
        <div class="pagination">
          <div class="pager"><a class="btn btn-primary btn-lg" href="/tashkent?page=2" data-page="2">Показать следующие 30 объектов</a></div>
          <div class="pages">
            <a class="active" href="javascript:void(0)" data-page="1">1</a>
            <a href="/tashkent/property-to-rent?page=2">Rentals, page 2</a>
            <a href="/tashkent?page=3" data-page="3">3</a>
            <a class="next" href="/tashkent?page=2" data-page="2">next</a>
          </div>
        </div>
        </main></body></html>
        """;

    internal const string RentCatalogSecondPage = """
        <html lang="ru"><body><main>
        <div class="objects-list"><div class="row">
          <div class="col"><div class="teaser-tile" data-id="21"><a href="https://realting.uz/property-to-rent/21"><div class="teaser-title">Офис 120 м²</div></a></div></div>
        </div></div>
        <div class="pagination"><div class="pages">
          <a class="prev" href="/tashkent/property-to-rent" data-page="0"></a>
          <a href="/tashkent/property-to-rent" data-page="0">1</a>
          <a class="active" href="javascript:void(0)" data-page="2">2</a>
          <a href="/tashkent/property-to-rent?page=3" data-page="3">3</a>
          <a class="next" href="/tashkent/property-to-rent?page=3" data-page="3"></a>
        </div></div>
        </main></body></html>
        """;

    internal const string RentCatalogLastPage = """
        <html lang="ru"><body><main>
        <div class="objects-list"><div class="row">
          <div class="col"><div class="teaser-tile" data-id="31"><a href="https://realting.uz/property-to-rent/31"><div class="teaser-title">Склад</div></a></div></div>
        </div></div>
        <div class="pagination"><div class="pages">
          <a class="prev" href="/tashkent/property-to-rent?page=137" data-page="137"></a>
          <a href="/tashkent/property-to-rent?page=137" data-page="137">137</a>
          <a class="active" href="javascript:void(0)" data-page="138">138</a>
        </div></div>
        </main></body></html>
        """;

    internal const string EmptyCatalogPage = """
        <html lang="ru"><body><main><div class="objects-list"><div class="row"></div></div></main></body></html>
        """;

    /// <summary>A sale ad: the JSON-LD graph, a price history, both parameter blocks and the publisher card.</summary>
    internal const string SaleDetail = """
        <html lang="ru"><head>
        <meta property="og:url" content="https://realting.uz/property/1001">
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"Organization","name":"Site operator","url":"https://realting.uz/property/1001","address":{"@type":"PostalAddress","addressLocality":"Tashkent"}}</script>
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"BreadcrumbList","itemListElement":[{"@type":"ListItem","position":1,"item":{"@id":"https://realting.uz","name":"Realting.uz"}},{"@type":"ListItem","position":2,"item":{"@id":"https://realting.uz/property","name":"Жилая"}},{"@type":"ListItem","position":3,"item":{"name":"Квартира 3 комнаты 70 м²"}}]}</script>
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"WebPage","mainSubject":{"@id":"property1"},"about":{"@type":"Thing","name":"Apartment"}}</script>
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"Apartment","@id":"property1","name":"Квартира 3 комнаты 70 м² Ташкент, Узбекистан","description":"Short JSON-LD summary<br>\nsecond line","image":"https://static2.realting.com/uploads/images/aa1/one.webp","numberOfRooms":3,"numberOfBedrooms":2,"numberOfFullBathrooms":null,"yearBuilt":2015,"floorLevel":"int","floorSize":{"@type":"QuantitativeValue","value":70,"unitCode":"MTK"},"address":{"@type":"PostalAddress","addressCountry":"UZ","addressLocality":"tashkent","streetAddress":"Fixture street, 7"},"latitude":41.31,"longitude":69.28}</script>
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"Product","@id":"property1","offers":{"@id":"offer"}}</script>
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"Offer","@id":"offer","price":104499,"priceCurrency":"USD","offeredBy":{"@id":"realtor1"}}</script>
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"RealEstateAgent","@id":"realtor1","name":"Fixture Realty","url":"https://realting.uz/agencies/fixture-realty"}</script>
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"RealEstateListing","@id":"property1"}</script>
        </head><body>
        <main class="wrapper">
        <div class="newb-object pt-xl" data-id="1001"><div class="container">
          <ol class="navigation"><li><a href="https://realting.uz">Realting.uz</a></li><li><a href="https://realting.uz/property">Жилая</a></li><li class="active">Квартира</li></ol>
          <div class="row align-items-center newb-top">
            <div class="col-md"><h1 class="h4 color-black mb-10">
              Квартира 3 комнаты 70 м² </h1><div class="address">Узбекистан, Ташкент</div></div>
            <div class="col col-md-auto"><div class="price last-mb-0">
              <div class="d-flex align-items-center"><div class="price-item" data-price-UZS="1,25 млрд сум" data-price-USD="$104 500" data-price-EUR="€95 262" data-price-RUB="8,58 млн ₽">
                $104 500 </div></div>
              <div class="d-flex align-items-center"><div class="price-item color-gray fw-base fs-medium" data-price-UZS="17,91 млн сум/м²" data-price-USD="$1 493/м²">
                $1 493/м² </div></div>
              <div class="dropdown fs-tiny mb-6">
                <a class="dropdown-toggle bb-dashed" role="button" id="priceHistory" data-toggle="dropdown">История цены </a>
                <div class="dropdown-menu overflow-auto" aria-labelledby="priceHistory">
                  <div class="d-flex align-items-center p-10"><div class="color-dark fw-base flex-grow-1 mr-sm"> 27.11.2026 </div>
                    <div class="d-flex align-items-center"><div class="price-item" data-price-UZS="1,25 млрд сум" data-price-USD="$104 500"> $104 500 </div></div></div>
                  <div class="d-flex align-items-center p-10"><div class="color-dark fw-base flex-grow-1 mr-sm"> 25.11.2026 </div>
                    <div class="d-flex align-items-center"><div class="price-item" data-price-UZS="1,26 млрд сум" data-price-USD="$104 623"> $104 623 </div></div></div>
                </div>
              </div>
            </div></div>
          </div>
          <div class="row with-mb"><div class="col-lg-8"><div class="newb-object-left mb-xl">
            <div class="top-info"><div class="image newb-gallery">
              <span class="icon-priority" data-toggle="tooltip" title="Premium"><span>Premium</span></span>
              <div id="newbGallery" hidden>
                <div data-src="https://static2.realting.com/uploads/images/aa1/one.webp" class="newb-gallery-item"><meta itemprop="contentUrl" content="https://static2.realting.com/uploads/images/aa1/one.webp"></div>
                <div data-src="https://static2.realting.com/uploads/images/aa2/two.webp" class="newb-gallery-item"></div>
                <div data-src="https://static2.realting.com/uploads/images/aa1/one.webp" class="newb-gallery-item"></div>
                <div data-src="https://example.org/elsewhere.webp" class="newb-gallery-item"></div>
              </div>
            </div></div>
            <div class="lh-inherit color-dark"><div class="row"><div class="col-auto"><div class="d-flex">
              <span>ID:</span><a class="copy_id" data-id="1001"><span class="ml-4">1001</span></a></div></div>
              <div class="col-auto"><div class="d-flex"><div>In CRM: CRM-77</div></div></div></div></div>
            <section id="blockAddress" class="anchor-section"><h2 class="h-large mb-24">Местонахождение</h2>
              <div class="tags-block"><div class="tags-block-title"><a data-scroll="#blockMap">Показать на карте</a></div>
              <div class="tags-block-content"><ul class="row">
                <li><div class="lh-small"><div class="fs-small color-dark">Страна</div><div>Узбекистан</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Город</div><div>Ташкент</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Район</div><div>Юнусабадский район</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Адрес</div><div>Fixture street, 7</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Метро</div><div>Fixture station (~ 1000 м)</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Ориентир</div><div>Fixture landmark</div></div></li>
              </ul></div></div>
            </section>
            <section id="blockDescription" class="anchor-section">
              <div class="mb-10"><h2 class="h-large mb-0">Описание</h2></div>
              <div class="description"><div class="readmore word-break" data-more="Узнать больше">
            ПРОДАЁТСЯ КВАРТИРА<br>
        <br>
        • Комнат: 3<br>
        • Этаж: 2<br>
        <p>С мебелью и <strong>техникой</strong>.</p>
              </div></div>
            </section>
            <section id="blockParams" class="anchor-section"><h2 class="h-large mb-24">Характеристики объекта</h2><div class="last-mb-0">
              <section class="tags-block"><h3 class="tags-block-title"> Параметры квартиры </h3><div class="tags-block-content"><ul class="row">
                <li><img src="https://static2.realting.com/2020/images/svg-icons/param-price.svg" alt="Цена за м²"><div class="lh-small"><div class="fs-small color-dark">Цена за м²</div><div>
                  <div class="d-flex align-items-center"><div class="price-item" data-price-USD="$1 493/м²"> $1 493/м² </div></div></div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Этаж</div><div>2</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Количество комнат</div><div>3</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Количество ванных</div><div>1</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Общая площадь</div><div>70 м²</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Жилая площадь</div><div>48,5 м²</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Ремонт</div><div>Евроремонт</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Балкон</div></div></li>
              </ul></div></section>
              <section class="tags-block"><h3 class="tags-block-title"> Параметры здания </h3><div class="tags-block-content"><ul class="row">
                <li><div class="lh-small"><div class="fs-small color-dark">Количество этажей</div><div>4</div></div></li>
                <li><div class="lh-small"><div class="fs-small color-dark">Ремонт</div><div>Требуется</div></div></li>
              </ul></div></section>
            </div></section>
          </div></div>
          <div class="col-lg-4"><div class="newb-object-right mb-xl"><div class="inner-contacts-block"><div class="contacts">
            <div class="company-info mb-sm"><div class="company-info-desc"><div class="color-dark">Агентство</div>
              <div class="d-flex align-items-center"><a href="https://realting.uz/agencies/fixture-realty" class="company-title">Fixture Realty </a></div></div></div>
            <div class="company-info mb-sm"><div class="company-info-desc"><div class="color-dark">Языки общения</div><div class="company-title">Русский, Oʻzbekcha</div></div></div>
          </div></div></div></div>
          </div>
        </div></div>
        <div class="similar"><div class="price"><div class="price-item" data-price-USD="$1">$1</div></div></div>
        </main>
        <script>
          var ga_id = '1001'; var ga_city = 'Tashkent';
          window.dataLayer.push({ "event": "view_item", "event_type": "select_item", "ecommerce": { "items": [ { "item_id": "1001", "item_name": "Fixture {flat}", "price": 104499, "currency": "USD", "affiliation": "fixture-realty", "location_id": "4242", "item_category": "sale\/apartment", "item_category2": "3", "quantity": 1, "index": 1 } ] } });
        </script>
        </body></html>
        """;

    /// <summary>A live-style rental ad: no property JSON-LD, an Offer in microdata, a map marker script.</summary>
    internal const string RentDetail = """
        <html lang="ru"><head>
        <meta property="og:url" content="https://realting.uz/property-to-rent/2002">
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"BreadcrumbList","itemListElement":[{"@type":"ListItem","position":1,"item":{"@id":"https://realting.uz","name":"Realting.uz"}},{"@type":"ListItem","position":2,"item":{"@id":"https://realting.uz/property-to-rent","name":"Долгосрочная аренда"}}]}</script>
        </head><body>
        <main class="wrapper">
        <div itemprop="offers" itemscope itemtype="https://schema.org/Offer"><meta itemprop="price" content="1800.00"><meta itemprop="priceCurrency" content="USD"></div>
        <div class="newb-object pt-xl" data-id="2002"><div class="container">
          <ol class="navigation"><li><a href="https://realting.uz">Realting.uz</a></li><li><a href="https://realting.uz/property-to-rent">Долгосрочная аренда</a></li></ol>
          <div class="row newb-top">
            <div class="col-md"><h1 class="h4">Офис в аренду</h1><div class="address">Узбекистан, Ташкент</div></div>
            <div class="col col-md-auto"><div class="price"><div class="d-flex align-items-center">
              <div class="price-item mr-6" data-price-UZS="21,59 млн сум" data-price-USD="$1 800"> $1 800 </div>
              <span class="fs-medium fw-base"> в месяц </span></div></div></div>
          </div>
          <div class="row"><div class="col-lg-8"><div class="newb-object-left">
            <section id="blockAddress"><h2>Местонахождение</h2><div class="tags-block"><ul>
              <li><div class="lh-small"><div class="fs-small color-dark">Город</div><div>Ташкент</div></div></li>
            </ul></div></section>
            <section id="blockDescription"><div class="description"><div class="readmore"><p>Офис на первом этаже.</p></div></div></section>
            <section id="blockParams"><section class="tags-block"><h3 class="tags-block-title">Параметры объекта</h3><ul>
              <li><div class="lh-small"><div class="fs-small color-dark">Общая площадь</div><div>1 200 м²</div></div></li>
              <li><div class="lh-small"><div class="fs-small color-dark">Этаж</div><div>1</div></div></li>
            </ul></section></section>
          </div></div></div>
        </div></div>
        </main>
        <script>document.addEventListener('DOMContentLoaded', async function() { let yandexMap = new YandexMap('map'); await yandexMap.initPromise; yandexMap.singleMarker(['69.287680000', '41.281140000']); });</script>
        <script>window.dataLayer.push({ "event": "view_item", "ecommerce": { "items": [ { "item_id": "2002", "price": 1800, "currency": "USD", "location_id": "77", "item_category": "long-term-rental\/office", "index": 1 } ] } });</script>
        </body></html>
        """;
}
