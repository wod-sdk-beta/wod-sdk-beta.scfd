/** Defines the JSON path of an extracted field, as the evidence and the flags name it. */
export const ExtractionFieldKey = {
  /** Refers to the name. */
  Name: 'name',
  /** Refers to the original name. */
  OriginalName: 'name.original',
  /** Refers to the occurrence list, indexed by `[n]`. */
  Occurrences: 'occurrences',
  /** Refers to the place. */
  Place: 'place',
  /** Refers to the event format. */
  Format: 'formatType',
  /** Refers to how the event is entered. */
  Access: 'accessType',
  /** Refers to the price list, indexed by `[n]`. */
  Prices: 'prices',
  /** Refers to when registration opens. */
  RegistrationOpens: 'registration.opens',
  /** Refers to when registration closes. */
  RegistrationDeadline: 'registration.deadline',
  /** Refers to the event status. */
  Status: 'status',
  /** Refers to the event languages. */
  Languages: 'languages',
  /** Refers to what a listing offers. */
  OfferType: 'offerType',
  /** Refers to the property type. */
  PropertyType: 'propertyType',
  /** Refers to the advertised use of a space. */
  SpaceUse: 'space.useType',
  /** Refers to the commercial type of a space. */
  SpaceCommercialType: 'space.commercialType',
  /** Refers to the level of a space. */
  SpaceLevel: 'space.level',
  /** Refers to the listing price. */
  Price: 'price',
  /** Refers to the room count. */
  Rooms: 'item.rooms',
  /** Refers to the area in square meters. */
  AreaM2: 'item.areaM2',
  /** Refers to the listing location. */
  Location: 'location',
  /** Refers to the rental terms, each beneath it by name. */
  RentalTerms: 'rentalTerms',
} as const;

export type ExtractionFieldKey = (typeof ExtractionFieldKey)[keyof typeof ExtractionFieldKey];
