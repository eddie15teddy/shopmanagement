namespace ShopManagement.Controllers;

using Microsoft.AspNetCore.Mvc;
using ShopManagement.DTOs;
using ShopManagement.Services;

[ApiController]
public class WorkOrdersController : ControllerBase
{
    private readonly VehiclesService _vehiclesService;
    private readonly WorkOrdersService _workOrdersService;

    public WorkOrdersController(VehiclesService vehiclesService, WorkOrdersService workOrdersService)
    {
        _vehiclesService = vehiclesService;
        _workOrdersService = workOrdersService;
    }

    [HttpGet("api/vehicles/{vehicleId}/work_orders")]
    public async Task<IActionResult> Get(int vehicleId)
    {
        var workOrderDtos = await _workOrdersService.GetWorkOrdersAsync(vehicleId);
        if (workOrderDtos == null)
            return NotFound($"Vehicle with ID {vehicleId} does not exist");
        else
            return Ok(workOrderDtos);
    }

    [HttpPost("api/vehicles/{vehicleId}/work_orders")]
    public async Task<IActionResult> Post(int vehicleId, CreateWorkOrderDto dto)
    {
        var responseDto = await _workOrdersService.CreateWorkOrderAsync(vehicleId, dto);

        if (responseDto == null)
            return NotFound($"Vehicle with ID {vehicleId} does not exist");
        else
            return Ok(responseDto);
    }

    [HttpDelete("api/work_orders/{work_order_id}")]
    public async Task<IActionResult> Delete(int work_order_id)
    {
        var result = await _workOrdersService.DeleteWorkOrder(work_order_id);
        if (result)
            return NoContent();
        else
            return NotFound($"Work order with  ID {work_order_id} does not exist");
    }

    [HttpPut("api/work_orders/{work_order_id}")]
    public async Task<IActionResult> Put(int work_order_id, UpdateWorkOrderDto dto)
    {
        var result = await _workOrdersService.UpdateWorkOrder(work_order_id, dto);

        if (result == null)
            return NotFound($"Work order with  ID {work_order_id} does not exist");
        else
            return Ok(result);
    }

    [HttpGet("api/work_orders/{work_order_id}/invoice")]
    public async Task<IActionResult> GetInvoice(int work_order_id, [FromQuery] bool estimate)
    {
        try
        {
            var invoiceBytes = await _workOrdersService.GenerateInvoice(work_order_id, estimate);

            if (invoiceBytes == null)
                return NotFound($"Work order with ID {work_order_id} was not found.");

            return File(invoiceBytes, "application/pdf", "invoice.pdf");
        }
        catch (InvalidOperationException e)
        {
            return StatusCode(500, e.Message);
        }
    }

    [HttpPut("api/work_orders/{work_order_id}/invoice")]
    public async Task<IActionResult> UpdateInvoiceData(int work_order_id, UpdateInvoiceDataDto dto)
    {
        var result = await _workOrdersService.UpdateInvoiceData(work_order_id, dto);

        if (result == null)
            return NotFound($"Work order with ID {work_order_id} does not exist");
        else
            return Ok(result); 
    }

}