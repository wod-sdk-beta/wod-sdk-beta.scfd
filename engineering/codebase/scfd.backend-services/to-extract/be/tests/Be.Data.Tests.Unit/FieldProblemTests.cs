using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Web.ErrorMapping;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Factories;

namespace Be.Data.Tests.Unit;

/// <summary>Pins the one shape of field errors: an array of path, code and message, with camelCase paths.</summary>
public sealed class FieldProblemTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("PostPresets", "postPresets")]
    [InlineData("Schedules[0].Window.OpensAt", "schedules[0].window.opensAt")]
    [InlineData("dateFilter", "dateFilter")]
    [InlineData("URL", "url")]
    [InlineData("Steps[Has.Dot].MaxUsd", "steps[Has.Dot].maxUsd")]
    [InlineData("[2].Name", "[2].name")]
    public void Create_ShouldWriteThePathInCamelCase_WhenAValidatorNamesAMember(string property, string expected)
    {
        using var services = Services();
        var error = ValidationError.From([new FieldError { Property = property, Code = "NotEmptyValidator", Message = "Fill it in." }]);

        var problem = services.GetRequiredService<IAppErrorProblemDetailsFactory>().Create(error, new DefaultHttpContext { RequestServices = services });

        Errors(problem).Should().Equal((expected, "NotEmptyValidator", "Fill it in."));
    }

    [Fact]
    public void Create_ShouldPutTheSentencesIntoTheDetailAndAWordsKeyIntoTheParams_WhenFieldsFail()
    {
        using var services = Services();
        var word = new ErrorText("tea.green", "green tea");
        var error = ValidationError.From(
        [
            new FieldError { Property = "Kind", Code = "tea.kind", Message = "No green tea.", Params = new Dictionary<string, object> { ["Kind"] = word, ["Max"] = 3 } },
            new FieldError { Property = "Cups", Code = "tea.cups", Message = "Fill it in." },
            new FieldError { Property = "Size", Code = "tea.cups", Message = "Fill it in." },
        ]);

        var problem = services.GetRequiredService<IAppErrorProblemDetailsFactory>().Create(error, new DefaultHttpContext { RequestServices = services });

        problem.Detail.Should().Be("No green tea. Fill it in.");
        ((IReadOnlyList<FieldError>)problem.Extensions["errors"]!)[0].Params.Should().Equal(new Dictionary<string, object> { ["Kind"] = "tea.green", ["Max"] = 3 });
    }

    [Fact]
    public void ProblemExtensionsMetadata_ShouldBeTheNameThePublishedFactoryReads()
    {
        ErrorText.ProblemExtensionsMetadata.Should().Be(AppErrorProblemDetailsFactory.ExtensionsMetadataKey);
    }

    [Fact]
    public void Binding_ShouldNameTheQueryValue_WhenItIsMissingOrCannotBeRead()
    {
        Answer(state =>
        {
            state.SetModelValue("pageSize", "abc", "abc");
            state.AddModelError("pageSize", "The value 'abc' is not valid.");
            state.SetModelValue("tenantId", null, null);
            state.AddModelError("tenantId", "The tenantId field is required.");
        }).Should().Equal(
            ("pageSize", "request.value_invalid", "The value 'abc' is not valid."),
            ("tenantId", "request.value_missing", "The tenantId field is required."));
    }

    [Fact]
    public void Binding_ShouldNameTheBodyMemberOnce_WhenTheJsonCannotBeRead()
    {
        Answer(state =>
        {
            state.AddModelError("update", "The update field is required.");
            state.AddModelError("$.Schedules[0].every", "The JSON value could not be converted.");
        }).Should().Equal(("schedules[0].every", "request.value_invalid", "The JSON value could not be converted."));
    }

    [Fact]
    public void Binding_ShouldNameTheWholeBodyOnce_WhenItIsAbsent()
    {
        Answer(state =>
        {
            state.AddModelError(string.Empty, "A non-empty request body is required.");
            state.AddModelError("update", "The update field is required.");
        }).Should().Equal((string.Empty, "request.value_missing", "A non-empty request body is required."));
    }

    [Fact]
    public void Binding_ShouldUseTheTextsOwnWords_WhenTheFrameworkGivesNone()
    {
        Answer(state => state.TryAddModelException("$", new JsonException("internal detail")))
            .Should().Equal((string.Empty, "request.value_invalid", RequestErrorTexts.ValueInvalid.Text));
    }

    private static List<(string, string, string)> Answer(Action<ModelStateDictionary> fail)
    {
        using var services = Services();
        var action = new ActionDescriptor
        {
            Parameters =
            [
                new ParameterDescriptor { Name = "update", BindingInfo = new BindingInfo { BindingSource = BindingSource.Body } },
                new ParameterDescriptor { Name = "size", BindingInfo = new BindingInfo { BindingSource = BindingSource.Query, BinderModelName = "pageSize" } },
                new ParameterDescriptor { Name = "tenantId", BindingInfo = new BindingInfo { BindingSource = BindingSource.Query } },
            ],
        };
        var context = new ActionContext(new DefaultHttpContext { RequestServices = services }, new RouteData(), action);
        fail(context.ModelState);

        var result = services.GetRequiredService<IOptions<ApiBehaviorOptions>>().Value.InvalidModelStateResponseFactory(context).Should().BeOfType<ObjectResult>().Subject;

        result.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        return Errors(result.Value.Should().BeOfType<ProblemDetails>().Subject);
    }

    private static List<(string, string, string)> Errors(ProblemDetails problem)
    {
        return ((FieldError[])problem.Extensions["errors"]!).Select(error => (error.Property, error.Code, error.Message)).ToList();
    }

    private static ServiceProvider Services()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddErrorHttpStatusMapping();
        services.AddFieldProblems();
        services.AddControllers();

        return services.BuildServiceProvider();
    }
}
