using OrderEvents.Api.Data;
using OrderEvents.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace OrderEvents.Api.Processors;

// All three consumers react to the same event independently, concurrently, and in any order -
// each one runs in its own DbContext (a fresh scope per message). That means a naive FindAsync
// here would return THIS context's locally-tracked copy of the order - which only reflects the
// field this particular processor just changed, not what the other two consumers already
// committed in their own, separate contexts. Reading AsNoTracking forces a real query against
// current database state instead of trusting a stale in-memory copy.
public class OrderCompletionChecker(AppDbContext db)
{
    public async Task CheckAsync(int orderId)
    {
        var current = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId);
        if (current is null || current.Status == OrderStatus.Failed)
        {
            return;
        }

        if (current.InventoryStatus == ProcessingStatus.Done
            && current.NotificationStatus == ProcessingStatus.Done
            && current.PaymentStatus == ProcessingStatus.Done)
        {
            // Only Status is ever assigned here, so EF's per-property dirty-checking only ever
            // includes Status in the generated UPDATE - it doesn't matter that this tracked
            // instance's other fields (Inventory/Notification/PaymentStatus) might still be
            // stale from when this context first loaded the row; they're never touched.
            var tracked = await db.Orders.FindAsync(orderId);
            if (tracked is not null && tracked.Status != OrderStatus.Failed)
            {
                tracked.Status = OrderStatus.Completed;
                await db.SaveChangesAsync();
            }
        }
    }
}
