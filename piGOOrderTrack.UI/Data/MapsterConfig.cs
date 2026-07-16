using Mapster;
using piGOOrderTrack.UI.Models.Entities;
using piGOOrderTrack.UI.Models.ViewModels;

namespace piGOOrderTrack.UI.Data;

/// <summary>
/// Id policy for Mapster: on every DTO/ViewModel → Entity direction the PK is
/// EXPLICITLY ignored, so a mapped Id can never overwrite (or zero out) the
/// database-generated IDENTITY value. Entity → DTO (read) direction maps Id freely.
/// Call <see cref="Register"/> once at startup.
/// </summary>
public static class MapsterConfig
{
    public static void Register()
    {
        TypeAdapterConfig<CategoryFormViewModel, Category>.NewConfig().Ignore(dest => dest.Id);
        TypeAdapterConfig<ProductFormViewModel, Product>.NewConfig().Ignore(dest => dest.Id);
        TypeAdapterConfig<RegionFormViewModel, Region>.NewConfig().Ignore(dest => dest.Id);
        TypeAdapterConfig<TableFormViewModel, Table>.NewConfig().Ignore(dest => dest.Id);
        TypeAdapterConfig<PaymentMethodFormViewModel, PaymentMethod>.NewConfig().Ignore(dest => dest.Id);
        TypeAdapterConfig<CreateTableOnPlanDto, Table>.NewConfig().Ignore(dest => dest.Id);
        TypeAdapterConfig<CreateRegionDto, Region>.NewConfig().Ignore(dest => dest.Id);
        TypeAdapterConfig<DraftItemDto, OrderItem>.NewConfig().Ignore(dest => dest.Id);
        TypeAdapterConfig<AddPaymentDraftDto, Payment>.NewConfig().Ignore(dest => dest.Id);
        TypeAdapterConfig<PaymentAllocationDto, PaymentAllocation>.NewConfig().Ignore(dest => dest.Id);
    }
}
