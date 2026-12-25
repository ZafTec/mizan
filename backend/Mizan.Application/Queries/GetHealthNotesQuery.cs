using MediatR;
using Mizan.Application.Exceptions;
using Mizan.Domain.Guidance;

namespace Mizan.Application.Queries;

/// <summary>The cited notes on general health questions, on one topic or all of them. They hold nothing about the caller.</summary>
public sealed record GetHealthNotesQuery(string? Topic = null) : IRequest<IReadOnlyList<HealthNote>>;

public sealed class GetHealthNotesQueryHandler : IRequestHandler<GetHealthNotesQuery, IReadOnlyList<HealthNote>>
{
    public Task<IReadOnlyList<HealthNote>> Handle(GetHealthNotesQuery request, CancellationToken cancellationToken)
    {
        var notes = HealthNotes.On(request.Topic);
        return notes.Count > 0
            ? Task.FromResult(notes)
            : throw new DomainValidationException($"There are no notes on '{request.Topic}'. The topics are {string.Join(", ", HealthNotes.Topics)}.");
    }
}
