# Post publishers

`PostgresPostPublisherRepository` owns declaration and lookup on `scfd.post_publishers`. The registration broker
validates the supplied spec before writing. PostgreSQL arbitrates concurrent declarations with the unique key
and case-insensitive name indexes. A repeat returns the stored publisher, with a matching key taking precedence.
`GetOrCreateAsync` handles either conflict. Host sync will use the owning registry's key for updates.

Ocharo and marketplace supply publisher specs to the in-process declaration interface. The API serves
`PostPublisherModel` through `GET api/post-publishers`, including the optional `logoFileId` reference to Files.
The current publisher insert omits `logoFileId`. Host sync will assign the logo through the Files integration.

See [the publisher concept and registration flow](../../../../../development/source-catalog.md#publisher-registration-today)
for the current wiring and the publisher ownership and logo designs.
