# ApiOperations/

The typed operations behind the HTTP API: a command or query per HTTP operation, and its handler. Hosting's
controllers map the wire parameters and their caller to these messages and send them through core's mediator
(`ISender`); `HostConfiguration` registers the handlers and validators from this assembly.

| Implements | Over |
|---|---|
| mediator `ICommandHandler` / `IQueryHandler`s, one handler class per resource (`TenantsRequestHandler`, `ContentSourcesRequestHandler`, `RunsRequestHandler`, …) | the contract's brokers (`IRegistrationBroker`, run, post, delivery, subject, catalog and overview brokers, post search); no table and no SQL of its own |

- One folder per area, with the `Commands/` and `Queries/` it needs. `Registration`, `Runs`, `Posts`, `Delivery`,
  `Subjects`, `Sources` and `Search` keep their handlers here in `Handlers/`, `Console` and `Status` in
  `QueryHandlers/`. `Processing` holds only its messages; its handler is `ProcessingRequestHandler` in the host's
  Infrastructure layer (`service/Scfd.Infrastructure/Processing/Handlers/`).
- A handler that acts on a tenant checks the resolved `Caller` against it (an operator acts on any; another tenant
  reads as not found) and turns the broker's `Result` into an `AppResult` (`Results/`).
- `Registration/ContentSourceCapabilitiesResolver` returns an authorized source's capabilities with the adapter precedence
  run planning uses, without a source request.
- `PipelinesRequestHandler` flags a scope URL that names a port other than its scheme's default which the stored scope does
  not already name for the same scheme and host.
- `Scfd.RealEstate.Api` registers only the `Search/` handlers (`Hosting/Configurations/HostConfiguration.RealEstate.cs`).

Pointers: the brokers these call, `engineering/architecture/contract.md`; the registry broker,
`../Registration/registration.md`.
