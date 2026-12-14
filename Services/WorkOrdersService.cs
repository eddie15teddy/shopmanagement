using Microsoft.EntityFrameworkCore;
using PDF_Reader;
using QuestPDF.Fluent;
using ShopManagement.Data;
using ShopManagement.DTOs;
using ShopManagement.Models;

namespace ShopManagement.Services;

public class WorkOrdersService
{
    private readonly AppDbContext _db;

    public WorkOrdersService(AppDbContext db)
    {
        _db = db;
    }

    // Returns null if vehicle does not exits, List of WorkOrderDto if vehicle exits.
    // List may be empty
    public async Task<List<WorkOrderDto>?> GetWorkOrdersAsync(int vehicleId)
    {
        // Check if this vehicle exists
        var vehicle = await _db.Vehicles.FirstOrDefaultAsync(item => item.VehicleId == vehicleId);
        if (vehicle == null)
            return null;

        // Get a list of WorkOrders with matching VehicleIds
        var workOrders = await _db.WorkOrders.Where(item => item.VehicleId == vehicleId).OrderDescending().ToListAsync();

        // Create and return a list of WorkOrderDtos
        var workOrderDtos = new List<WorkOrderDto>();
        foreach (var item in workOrders)
        {
            var cur = await GetWorkOrderAsync(item.WorkOrderId);
            if (cur != null)
                workOrderDtos.Add(cur);
        }
        ;

        return workOrderDtos;
    }

    // Returns null if vehicle with passed ID does not exist
    public async Task<WorkOrderDto?> CreateWorkOrderAsync(int vehicleId, CreateWorkOrderDto dto)
    {

        var vehicle = await _db.Vehicles.Where(v => v.VehicleId == vehicleId).FirstOrDefaultAsync();
        if (vehicle == null)
            return null;

        var newWorkOrder = new WorkOrder
        {
            VehicleId = vehicleId,
            Date = dto.Date,
            TaxRate = 0, // A work order is not tax free by default
        };

        _db.WorkOrders.Add(newWorkOrder);

        await TouchCustomerAndVehicle(vehicle.VehicleId);
        await _db.SaveChangesAsync();

        return new WorkOrderDto
        {
            WorkOrderId = newWorkOrder.WorkOrderId,
            VehicleId = newWorkOrder.VehicleId,
            Date = newWorkOrder.Date,
            Notes = newWorkOrder.Notes,
            TaxFree = false // A work order is not tax free by default
        };
    }

    private async Task<WorkOrderDto?> GetWorkOrderAsync(int workOrderId)
    {
        // Get the work order with the ID
        var workOrder = await _db.WorkOrders.Where(item => item.WorkOrderId == workOrderId).FirstOrDefaultAsync();

        if (workOrder == null)
            return null;

        // Get list of labour lines
        var labour = await _db.WorkOrderLines.Where(item => item.WorkOrderId == workOrderId && item.Type == "labour")
            .Select(item => new WorkOrderLineDto
            {
                Name = item.Name,
                Cost = item.Cost
            }).ToListAsync();

        // Get list of parts lines
        var parts = await _db.WorkOrderLines.Where(item => item.WorkOrderId == workOrderId && item.Type == "part")
            .Select(item => new WorkOrderLineDto
            {
                Name = item.Name,
                Cost = item.Cost
            }).ToListAsync();

        // Get list of payment lines
        var payments = await _db.WorkOrderLines.Where(item => item.WorkOrderId == workOrderId && item.Type == "payment")
            .Select(item => new WorkOrderLineDto
            {
                Name = item.Name,
                Cost = item.Cost
            }).ToListAsync();

        // Calculate totals
        var labourTotal = labour.Sum(item => item.Cost);
        var partsTotal = parts.Sum(item => item.Cost);
        var paymentsTotal = payments.Sum(item => item.Cost);
        var subTotal = labourTotal + partsTotal;
        var tax = Math.Round(subTotal * workOrder.TaxRate, 2);
        var taxFree = workOrder.TaxRate == 0m;
        var grandTotal = subTotal + tax;
        var amountDue = grandTotal - paymentsTotal;

        // Return results
        return new WorkOrderDto
        {
            WorkOrderId = workOrder.WorkOrderId,
            VehicleId = workOrder.VehicleId,
            Date = workOrder.Date,
            Notes = workOrder.Notes,
            InvoiceNotes = workOrder.InvoiceNotes ?? "",
            InvoiceDate = workOrder.InvoiceDate,
            TaxFree = taxFree,

            LabourTotal = labourTotal,
            PartsTotal = partsTotal,
            PaymentsTotal = paymentsTotal,
            Subtotal = subTotal,
            TaxAmount = tax,
            GrandTotal = grandTotal,
            AmountDue = amountDue,

            Labour = [.. labour],
            Parts = [.. parts],
            Payments = [.. payments]
        };
    }

    public async Task<bool> DeleteWorkOrder(int workOrderId)
    {
        int rowsDeleted = await _db.WorkOrders.Where(item => item.WorkOrderId == workOrderId).ExecuteDeleteAsync();

        if (rowsDeleted > 0)
            return true;
        else
            return false;
    }

    public async Task<WorkOrderDto?> UpdateWorkOrder(int workOrderId, UpdateWorkOrderDto dto)
    {
        // Get work order with passed ID
        var workOrder = await _db.WorkOrders.FirstOrDefaultAsync(item => item.WorkOrderId == workOrderId);

        if (workOrder == null)
            return null;

        // Makes the entire transaction atomic, preventing case where old lines are removed,
        // but new ones fail to be inserted
        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            // Delete all work order lines for this work order
            await _db.WorkOrderLines.Where(item => item.WorkOrderId == workOrderId).ExecuteDeleteAsync();

            // Update work order and add work order lines
            workOrder.Date = dto.Date;
            workOrder.Notes = dto.Notes;
            workOrder.TaxRate = GetTaxRate(dto.TaxFree);

            var lines = new List<WorkOrderLine>();
            foreach (var labour in dto.Labour)
            {
                lines.Add(new WorkOrderLine
                {
                    Type = "labour",
                    Name = labour.Name,
                    Cost = labour.Cost,
                    WorkOrderId = workOrderId,
                });
            }

            foreach (var part in dto.Parts)
            {
                lines.Add(new WorkOrderLine
                {
                    Type = "part",
                    Name = part.Name,
                    Cost = part.Cost,
                    WorkOrderId = workOrderId,
                });
            }

            foreach (var payment in dto.Payments)
            {
                lines.Add(new WorkOrderLine
                {
                    Type = "payment",
                    Name = payment.Name,
                    Cost = payment.Cost,
                    WorkOrderId = workOrderId,
                });
            }

            await _db.WorkOrderLines.AddRangeAsync(lines);

            await TouchCustomerAndVehicle(workOrder.VehicleId);

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        // Get new work order from the database through the api
        var updatedWorkOrder = await GetWorkOrderAsync(workOrderId);

        return updatedWorkOrder;

    }

    public async Task<WorkOrderDto?> UpdateInvoiceData(int workOrderId, UpdateInvoiceDataDto dto)
    {
        var workOrder = await _db.WorkOrders.Where(item => item.WorkOrderId == workOrderId).FirstOrDefaultAsync();

        if (workOrder == null) return null;

        workOrder.InvoiceDate = dto.InvoiceDate;
        workOrder.InvoiceNotes = dto.InvoiceNotes;

        await TouchCustomerAndVehicle(workOrder.VehicleId);
        await _db.SaveChangesAsync();

        var updatedWorkOrder = await GetWorkOrderAsync(workOrderId);
        return updatedWorkOrder;
    }

    public async Task<byte[]?> GenerateInvoice(int workOrderId, bool estimate)
    {
        // Get Work Order
        var workOrder = await GetWorkOrderAsync(workOrderId);
        if (workOrder == null)
            return null;

        // Get Vehicle
        var vehicle = await _db.Vehicles.Where(item => item.VehicleId == workOrder.VehicleId).FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("The database data is inconsistent");

        // Get Customer
        var customer = await _db.Customers.Where(item => item.PhoneNumber == vehicle.CustomerPhoneNumber).FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("The database data is inconsistent");

        // Put Work Order, Vehicle and Customer together
        var invoiceDataDto = new InvoiceDataDto(customer, vehicle, workOrder, estimate);

        // Get File and bytes
        var pdfDoc = new InvoiceDocument(invoiceDataDto);
        var invoiceFile = pdfDoc.GeneratePdf();
        return invoiceFile;
    }

    private static decimal GetTaxRate(bool taxFree)
    {
        decimal taxRate = 0.12m;
        return taxFree ? 0m : taxRate;
    }

    private async Task TouchCustomerAndVehicle(int vehicleId)
    {
        var vehicle = await _db.Vehicles.FindAsync(vehicleId);
        if (vehicle == null) return;

        var now = DateTime.UtcNow;

        vehicle.LastEdit = now;

        var customer = new Customer
        {
            PhoneNumber = vehicle.CustomerPhoneNumber,
            LastEdit = now,
        };
        _db.Customers.Attach(customer);
        _db.Entry(customer).Property(c => c.LastEdit).IsModified = true;
    }
}