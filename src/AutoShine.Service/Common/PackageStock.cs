using AutoShine.Models.Entities;

namespace AutoShine.Service.Common;

public static class PackageStock
{
    /// <summary>True when current stock of every linked item covers one service. Requires PackageItems.InventoryItem loaded.</summary>
    public static bool IsInStock(Package package) =>
        package.PackageItems.All(pi => pi.InventoryItem != null && pi.InventoryItem.CurrentStock >= pi.QuantityRequired);
}
