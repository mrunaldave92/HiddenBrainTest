using Microsoft.AspNetCore.Mvc;
using PropertyShowing.Application.Bookings;
using PropertyShowing.Domain.Enums;

namespace PropertyShowing.Api.Controllers;

[ApiController]
[Route("slots/{slotId:guid}/bookings")]
public sealed class BookingsController(BookingService bookings) : ControllerBase
{
    [HttpPost(Name = "CreateBooking")]
    public async Task<IActionResult> Create(
        Guid slotId,
        [FromBody] CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bookings.CreateAsync(slotId, request.RenterEmail, request.PartySize, cancellationToken);
        return result.Status switch
        {
            BookingRequestStatus.Created => StatusCode(StatusCodes.Status201Created, result.Booking),
            BookingRequestStatus.InvalidInput => Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid booking request"),
            BookingRequestStatus.SlotNotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "Slot not found"),
            BookingRequestStatus.CapacityExceeded or BookingRequestStatus.DuplicateActiveBooking =>
                Problem(statusCode: StatusCodes.Status409Conflict, title: "Booking conflict"),
            BookingRequestStatus.StorageUnavailable =>
                Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage temporarily unavailable"),
            _ => throw new InvalidOperationException("Unsupported booking request result.")
        };
    }

    [HttpPost("/bookings/{bookingId:guid}/transitions", Name = "TransitionBooking")]
    public async Task<IActionResult> Transition(
        Guid bookingId,
        [FromBody] TransitionBookingRequest request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<BookingStatus>(request.TargetStatus, ignoreCase: true, out var targetStatus)
            || Enum.GetName(targetStatus) is not { } name
            || !string.Equals(name, request.TargetStatus.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid transition request");
        }

        var result = await bookings.TransitionAsync(
            bookingId,
            targetStatus,
            request.Actor,
            request.Reason,
            cancellationToken);
        return result switch
        {
            TransitionRequestStatus.Applied => Ok(new { bookingId, status = targetStatus.ToString() }),
            TransitionRequestStatus.InvalidInput => Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid transition request"),
            TransitionRequestStatus.BookingNotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "Booking not found"),
            TransitionRequestStatus.Conflict => Problem(statusCode: StatusCodes.Status409Conflict, title: "Transition conflict"),
            TransitionRequestStatus.StorageUnavailable => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage temporarily unavailable"),
            _ => throw new InvalidOperationException("Unsupported transition request result.")
        };
    }

    [HttpGet("/bookings/{bookingId:guid}/history", Name = "GetBookingHistory")]
    public async Task<IActionResult> GetHistory(Guid bookingId, CancellationToken cancellationToken)
    {
        var history = await bookings.GetHistoryAsync(bookingId, cancellationToken);
        return history is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "Booking not found")
            : Ok(history);
    }
}

public sealed record CreateBookingRequest(string? RenterEmail, int PartySize);

public sealed record TransitionBookingRequest(string TargetStatus, string? Actor, string? Reason);
