using System.Text.Json;
using System.Text.Json.Serialization;
using Capstone.Core;
using Microsoft.AspNetCore.Http.HttpResults;
using SharpQuest.Contracts;

namespace Capstone.Api;

public static class CatalogueApi
{
    public static IServiceCollection AddCatalogue(this IServiceCollection services)
    {
        services.AddSingleton<IItemStore, MusicLibraryStore>();
        services.AddSingleton<IItemMapper, MusicLibraryMap>();
        services.ConfigureHttpJsonOptions(options => 
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });
        return services;    
    }

    public static IEndpointRouteBuilder MapCatalogue(this IEndpointRouteBuilder app)
    {
        var items = app.MapGroup("/items");
        items.MapGet("", List);
        items.MapGet("/{id}", GetOne);

        var changes = items.MapGroup("")
            .AddEndpointFilter(ApiKey.Require);

        changes.MapPost("", Add);
        changes.MapDelete("/{id}", Remove);

        return app;
    }

    private static Ok<List<JsonElement>> List(IItemStore store, IItemMapper mapper)
    {
        var items = store.All()
            .Select(item => JsonSerializer.Deserialize<JsonElement>(mapper.ToJson(item)))
            .ToList();

        return TypedResults.Ok(items);
    }

    private static IResult GetOne(string id, IItemStore store, IItemMapper mapper)
    {
        var item = store.FindById(id);
        if (item is null)
            return TypedResults.NotFound();

        var element = JsonSerializer.Deserialize<JsonElement>(mapper.ToJson(item));
        return TypedResults.Ok(element);
    }

    private static async Task<IResult> Add(
        HttpRequest request,
        IItemStore store,
        IItemMapper mapper)
    {
        string rawJson;
        try
        {
            using var reader = new StreamReader(request.Body);
            rawJson = await reader.ReadToEndAsync();
        }
        catch (IOException)
        {
            return TypedResults.BadRequest("Unable to read request body.");
        }

        if (string.IsNullOrWhiteSpace(rawJson))
            return TypedResults.BadRequest("Request body cannot be empty.");

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return TypedResults.BadRequest("JSON body must be an object.");
        }
        catch (JsonException)
        {
            return TypedResults.BadRequest("Invalid JSON format.");
        }

        IItem? item;
        try
        {
            item = mapper.FromJson(rawJson);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException or JsonException)
        {
            return TypedResults.BadRequest(ex.Message);
        }

        if (item is null || string.IsNullOrWhiteSpace(item.Id))
            return TypedResults.BadRequest("Invalid or missing item Id.");

        if (store.FindById(item.Id) is not null)
            return TypedResults.Conflict($"An item with id '{item.Id}' already exists.");

        try
        {
            store.Add(item);
        }
        catch (ArgumentException ex)
        {
            return TypedResults.Conflict(ex.Message);
        }

        var element = JsonSerializer.Deserialize<JsonElement>(mapper.ToJson(item));
        return TypedResults.Created($"/items/{item.Id}", element);
    }

    private static Results<NoContent, NotFound> Remove(string id, IItemStore store)
    {
        return store.Remove(id)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }
}

public static class ApiKey
{
    private const string HeaderName = "X-Api-Key";
    private const string ConfigKey = "Capstone:ApiKey";

    public static ValueTask<object?> Require(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var configuredKey = context.HttpContext.RequestServices
            .GetService<IConfiguration>()?[ConfigKey];

        if (string.IsNullOrEmpty(configuredKey))
            return ValueTask.FromResult<object?>(Results.Unauthorized());

        if (!context.HttpContext.Request.Headers.TryGetValue(HeaderName, out var providedValues))
            return ValueTask.FromResult<object?>(Results.Unauthorized());

        var providedKey = providedValues.ToString();
        if (string.IsNullOrEmpty(providedKey) || !string.Equals(configuredKey, providedKey, StringComparison.Ordinal))
            return ValueTask.FromResult<object?>(Results.Unauthorized());

        return next(context);
    }
}