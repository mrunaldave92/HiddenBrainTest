using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using PropertyShowing.Application.Slots;

namespace PropertyShowing.Api.Controllers;

[ApiController]
[Route("slots")]
public sealed partial class SlotsController(SlotService slots) : ControllerBase
{
    [HttpPost(Name = "CreateSlot")]
    public async Task<IActionResult> Create([FromBody] CreateSlotRequest request, CancellationToken cancellationToken)
    {
        if (!TryParseOffset(request.StartsAt, out var startsAt))
        {
            return InvalidRequest("startsAt must include Z or an explicit UTC offset.");
        }

        var slot = await slots.CreateAsync(
            request.PropertyId,
            startsAt,
            request.DurationMinutes,
            request.Capacity,
            cancellationToken);
        return slot is null
            ? InvalidRequest("Slot values are invalid.")
            : StatusCode(StatusCodes.Status201Created, slot);
    }

    [HttpGet(Name = "ListSlots")]
    public async Task<IActionResult> List(
        [FromQuery] Guid? propertyId,
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100 || (long)(page - 1) * pageSize > int.MaxValue
            || (from is not null && !TryParseOffset(from, out _))
            || (to is not null && !TryParseOffset(to, out _)))
        {
            return InvalidRequest("Pagination and timestamps are invalid.");
        }

        DateTimeOffset? fromValue = from is null ? null : ParseOffset(from);
        DateTimeOffset? toValue = to is null ? null : ParseOffset(to);
        if (fromValue is not null && toValue is not null && fromValue >= toValue)
        {
            return InvalidRequest("from must be earlier than to.");
        }

        var results = await slots.ListAsync(propertyId, fromValue, toValue, page, pageSize, cancellationToken);
        return Ok(results);
    }

    private ObjectResult InvalidRequest(string detail) =>
        Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid request", detail: detail);

    private static DateTimeOffset ParseOffset(string value)
    {
        TryParseOffset(value, out var parsed);
        return parsed;
    }

    private static bool TryParseOffset(string? value, out DateTimeOffset result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(value)
            || !OffsetSuffixRegex().IsMatch(value)
            || !DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
        {
            return false;
        }

        result = result.ToUniversalTime();
        return true;
    }

    [GeneratedRegex("(?:Z|[+-]\\d{2}:\\d{2})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OffsetSuffixRegex();
}

public sealed record CreateSlotRequest(Guid PropertyId, string StartsAt, int DurationMinutes, int Capacity);
