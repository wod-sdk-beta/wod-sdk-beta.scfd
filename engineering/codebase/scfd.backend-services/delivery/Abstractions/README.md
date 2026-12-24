# WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions

The Delivery contract: the feed-delivery and querying side of SCFD, the family after Sources and Collection. It references
nothing yet and holds no SCFD engine type; a Delivery package may reference only the SDK and the earlier families.

| Namespace | Holds |
|---|---|
| `Posts.Constants` | `PostQueryConstants` — `DefaultPostsLimit` and `MaxPostsLimit`, the page size a source's post list returns by default and at most; `MaxPostImages`, the image URLs a listed post carries (a listing carries all); `OverviewDays`, the UTC days a post overview counts new posts over |

Sources do not define how much a query returns: the limits belong to the query, so they live here and not in the content source
constants.

```bash
dotnet add package WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions --prerelease
```
