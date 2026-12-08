using PropertyShowing.Application.Persistence;
using PropertyShowing.Domain.Entities;

namespace PropertyShowing.Application.Slots;

public sealed class SlotService(ISlotRepository repository, TimeProvider timeProvider)
{
    public async Task<SlotView?> CreateAsync(
        Guid propertyId,
        DateTimeOffset startsAt,
        int durationMinutes,
        int capacity,
        CancellationToken cancellationToken)
    {
        ShowingSlot slot;
        try
        {
            slot = ShowingSlot.Create(propertyId, startsAt, durationMinutes, capacity, timeProvider.GetUtcNow());
        }
        catch (ArgumentException)
        {
            return null;
        }

        await repository.AddAsync(slot, cancellationToken);
        return ToView(slot);
    }

    public async Task<IReadOnlyList<SlotView>> ListAsync(
        Guid? propertyId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var results = await repository.ListAsync(propertyId, from, to, page, pageSize, cancellationToken);
        return results.Select(ToView).ToArray();
    }

    private static SlotView ToView(ShowingSlot slot) => new(
        slot.Id,
        slot.PropertyId,
        new DateTimeOffset(DateTime.SpecifyKind(slot.StartsAtUtc, DateTimeKind.Utc)),
        slot.DurationMinutes,
        slot.Capacity,
        slot.SeatsBooked,
        slot.SeatsRemaining);
}
