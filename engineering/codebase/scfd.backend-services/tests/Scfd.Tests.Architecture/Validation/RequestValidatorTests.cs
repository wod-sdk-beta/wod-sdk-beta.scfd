using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Scfd.Tests.Architecture.Naming;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;

namespace Scfd.Tests.Architecture.Validation;

/// <summary>A request with a body has a validator, the validator runs, and it runs at the right moment.</summary>
/// <remarks>Described in <c>packages/Abstractions/Errors/validation.md</c>.</remarks>
public sealed class RequestValidatorTests
{
    private static readonly string Root = SolutionAssemblies.SolutionFolder();

    private static readonly IReadOnlyList<Type> Types = [.. SolutionAssemblies.Read().SelectMany(assembly => assembly.GetTypes())];

    /// <summary>The type each concrete validator of the solution validates.</summary>
    private static readonly ILookup<Type, Type> Validators = Types.Where(type => !type.IsAbstract)
        .Select(type => (Validator: type, Validated: Validated(type))).Where(pair => pair.Validated is not null)
        .ToLookup(pair => pair.Validated!, pair => pair.Validator);

    private static readonly IReadOnlyList<Type> Bodies =
    [
        .. Types.Where(type => typeof(ControllerBase).IsAssignableFrom(type))
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .SelectMany(method => method.GetParameters())
            .Where(parameter => parameter.GetCustomAttribute<FromBodyAttribute>() is not null)
            .Select(parameter => parameter.ParameterType).Distinct(),
    ];

    [Fact]
    public void BodyTypes_ShouldHaveAValidator_UnlessTheyHoldOnlyFlags()
    {
        Assert.True(Bodies.Count > 20, $"only {Bodies.Count} request bodies were found");

        // The body reader refuses a flag of another type, so a validator would have no rule to hold.
        var missing = Bodies.Where(type => !Validators.Contains(type) && type.GetProperties().Any(property => property.PropertyType != typeof(bool)))
            .Select(type => $"{type} is a request body without a validator: add {type.Name}Validator (validation.md).")
            .ToList();

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void BodyValidators_ShouldBeRun_ByAHandlerABrokerOrACommandValidator()
    {
        string[] folders = ["packages/Module", "packages/Hosting", "service", "sources"];
        var code = string.Join('\n', folders.SelectMany(folder => Directory.EnumerateFiles(Path.Combine(Root, folder), "*.cs", SearchOption.AllDirectories))
            .Where(file => !file.Contains("/obj/", StringComparison.Ordinal) && !file.Contains("/bin/", StringComparison.Ordinal))
            .Select(File.ReadAllText));
        var idle = Bodies.Where(Validators.Contains)
            // The validator is asked for by its contract, or built where no container is at hand.
            .Where(body => !Regex.IsMatch(code, $@"\bIValidator<{body.Name}>") && !Validators[body].Any(validator => code.Contains($"new {validator.Name}(", StringComparison.Ordinal)))
            .Select(body => $"nothing runs the validator of {body.Name}: check it in the broker, after the target is found (validation.md).")
            .ToList();

        Assert.True(idle.Count == 0, string.Join(Environment.NewLine, idle));
    }

    [Fact]
    public void MessageValidators_ShouldValidateNoMessageWithATarget_BecauseTheyRunBeforeItIsFound()
    {
        var early = Validators.Select(group => group.Key).Where(IsMessage)
            .SelectMany(message => message.GetProperties().Where(property => property.PropertyType == typeof(Guid) && property.Name.EndsWith("Id", StringComparison.Ordinal))
                .Select(property => $"{message.Name}.{property.Name} names a target: validate the body in the broker instead (validation.md)."))
            .ToList();

        Assert.True(early.Count == 0, string.Join(Environment.NewLine, early));
    }

    private static bool IsMessage(Type type)
    {
        return type.GetInterfaces().Any(contract => contract.IsGenericType
            && (contract.GetGenericTypeDefinition() == typeof(ICommand<>) || contract.GetGenericTypeDefinition() == typeof(IQuery<>)));
    }

    private static Type? Validated(Type type)
    {
        return type.GetInterfaces()
            .FirstOrDefault(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(FluentValidation.IValidator<>))
            ?.GetGenericArguments()[0];
    }
}
