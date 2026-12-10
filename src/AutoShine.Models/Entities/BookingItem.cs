using AutoShine.Models.Common;

namespace AutoShine.Models.Entities;

/// <summary>A part chosen for a custom service, with its price at booking time.</summary>
public class BookingItem : BaseEntity
{
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;

    public int InventoryItemId { get; set; }
    public InventoryItem InventoryItem { get; set; } = null!;

    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
