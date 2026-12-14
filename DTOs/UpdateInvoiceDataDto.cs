namespace ShopManagement.DTOs;

public class UpdateInvoiceDataDto
{
    public DateOnly InvoiceDate { get; set; }
    public string InvoiceNotes { get; set; } = "";
}