# WoD.Sdk.Beta.Be.Ore.Testing.ToExtract

The ORE test kit: the URL checks a package runs on the addresses it declares. It references nothing. It is not packed yet:
a project library the ECA test kit reads until it is extracted. Lead doc: [ore.md](../../ore.md).

| Namespace | Holds |
|---|---|
| `Urls` | `UrlChecks.FailureOf` -- the first failure of a declared address, else null |

## The URL rules

`UrlChecks.FailureOf(url, subject, maxLength, requireDnsHost)` names the address by `subject` in every message and checks,
in this order:

1. present
2. absolute, with the `http` or `https` scheme
3. no user information: credentials never belong in a stored address
4. with `requireDnsHost`, a DNS host name (`Uri.HostNameType` is `Dns`): an IPv4 or IPv6 literal fails, and so does a
   host .NET reads as `Basic`, such as `-host.example`; a web address takes it, a platform address has its own shape
5. no fragment
6. written exactly as its absolute form: a lowercase scheme and host, a root path, no default port, no unescaped character
7. its absolute form within `maxLength` characters
