using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;

namespace ScfdSources.Tests.E2E;

/// <summary>Ties a test database to the application that runs over it.</summary>
internal static class DatabaseOwningHost
{
    /// <summary>Builds the application so that disposing it also drops the database it owns, if any.</summary>
    /// <param name="builder">The application's builder; a database registered in its services is owned too.</param>
    /// <param name="database">The database the application owns, or null.</param>
    internal static WebApplication BuildOwning(this WebApplicationBuilder builder, TestDatabase? database)
    {
        if (database is not null)
            builder.Services.AddSingleton(_ => database);
        var app = builder.Build();
        // A container disposes only what it resolved, last first: resolved here, the database goes after its users.
        app.Services.GetService<TestDatabase>();

        return app;
    }
}
