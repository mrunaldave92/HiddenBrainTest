using Microsoft.EntityFrameworkCore;
using PropertyShowing.Application.Persistence;
using PropertyShowing.Domain.Entities;
using PropertyShowing.Infrastructure.Persistence;

namespace PropertyShowing.Infrastructure.Repositories;

public sealed class SlotRepository(BookingDbContext context) : ISlotRepository
{
    public async Task AddAsync(ShowingSlot slot, CancellationToken cancellationToken)
    {
        context.ShowingSlots.Add(slot);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ShowingSlot>> ListAsync(
        Guid? propertyId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = context.ShowingSlots.AsNoTracking();
        if (propertyId is not null)
        {
            query = query.Where(x => x.PropertyId == propertyId.Value);
        }

        if (from is not null)
        {
            query = query.Where(x => x.StartsAtUtc >= from.Value.UtcDateTime);
        }

        if (to is not null)
        {
            query = query.Where(x => x.StartsAtUtc < to.Value.UtcDateTime);
        }

        return await query.OrderBy(x => x.StartsAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }
}
