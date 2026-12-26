using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>The CMS Medical Equipment Suppliers directory (DMEPOS suppliers accepting Medicare). It has no NPI, so it is a lookup of its own, not part of a provider's record.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class MedicalEquipmentSupplierController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "equipment-supplier";

    internal const string CategoryPath = "category";

    /// <summary>CMS's supplier id: digits only.</summary>
    internal const string SupplierIdPath = "{id:regex(^[[0-9]]{{1,12}}$)}";

    [SwaggerOperation(Summary = "Searches equipment suppliers by name or city, optionally by state, ZIP code and kinds of equipment")]
    [HttpGet]
    public async Task<ActionResult<PaginatedResponseModel<MedicalEquipmentSupplierListModel>>> Get([Required, FromQuery] MedicalEquipmentSupplierListQueryModel query)
        => Ok(await _mediator.Send(new GetMedicalEquipmentSupplierQuery(query)));

    [SwaggerOperation(Summary = "Lists the kinds of equipment and supplies in the directory with the number of locations that carry each")]
    [HttpGet(CategoryPath)]
    public async Task<ActionResult<ListItemsModel<MedicalEquipmentSupplierCategoryCountModel>>> GetCategory()
        => Ok(await _mediator.Send(new GetCategoriesMedicalEquipmentSupplierQuery()));

    [SwaggerOperation(Summary = "Gets one equipment supplier location by its CMS id, with every kind of equipment it lists")]
    [HttpGet(SupplierIdPath)]
    public async Task<ActionResult<MedicalEquipmentSupplierModel>> GetSupplier([Required, FromRoute] string id)
        => Ok(await _mediator.Send(new FindMedicalEquipmentSupplierQuery(id)));
}
