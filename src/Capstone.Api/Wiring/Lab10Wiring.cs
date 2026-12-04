using Capstone.Core.Models;
using Capstone.Core.Storage;
using Capstone.Core.Wiring;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SharpQuest.Contracts;

namespace Capstone.Api.Wiring;

public sealed class Lab10Wiring : ILab10Wiring
{
    private readonly Lab02Wiring _lab02 = new();
    private readonly Lab04Wiring _lab04 = new();

    public IReadOnlyList<Type> KindTypes => _lab04.KindTypes;

    public IItemStore CreateStore() => _lab02.CreateStore();

    public IItem CreateSample(int seed) => _lab02.CreateSample(seed);

    public IItem CreateOfKind(int kindIndex, int seed) => _lab04.CreateOfKind(kindIndex, seed);

    public IItemMapper CreateMapper() => _lab02.CreateMapper();

    public void AddServices(IServiceCollection services) => services.AddCatalogue();

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => endpoints.MapCatalogue();
}