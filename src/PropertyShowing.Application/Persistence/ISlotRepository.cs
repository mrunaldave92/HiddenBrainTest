using PropertyShowing.Domain.Entities;

namespace PropertyShowing.Application.Persistence;

public interface ISlotRepository
{
    Task AddAsync(ShowingSlot slot, CancellationToken cancellationToken);

    Task<IReadOnlyList<ShowingSlot>> ListAsync(
        Guid? propertyId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}
