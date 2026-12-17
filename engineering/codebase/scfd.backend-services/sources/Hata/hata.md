# HATA

The HATA adapter reads [long-term apartment rentals in Tashkent](https://hata.uz/listings/rent/flats/tashkent). It follows the next page advertised in the catalog and saves each listing under the numeric ad ID in its public URL. Code declares the `hata.uz` site source, and its search chooses the Tashkent apartment rentals section (`marketplace setup --profile listings`). Requests use the source's robots policy and a minimum five-second interval.

The reader uses the listing's structured facts, full displayed description, characteristics and image URLs. It verifies the rental category and city before saving a detail page. HATA's displayed update date stays out of the post publication timestamp. The detail reader leaves account roles unknown when the publisher provides no role evidence.

The marketplace provisioner looks the source up by key among the sources the host's sync accepted, and refuses when the host loads no package for it; every source names its publisher ([source catalog](../../../../development/source-catalog.md)). No API call creates or moves a source.
