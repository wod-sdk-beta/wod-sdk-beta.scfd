# WoD.Sdk.Beta.Be.Scfd.Validation

The input rules of the SCFD contract's request types, one FluentValidation validator per type. The module and the test kit's
fakes run the same rules, so a request is refused with the same field, code and operands in every form.

- `{Area}/Validators/`: the validators, registered by the module's `AddScfd`
- `{Area}/Extensions/`: a rule set two validators share
- `IPipelineCapabilities`, `IDeliveryCapabilities`: what the rules ask about the host that will run the request, answered by the module and by the fakes

How to add or move a rule: [request validation](../Abstractions/Errors/validation.md).
