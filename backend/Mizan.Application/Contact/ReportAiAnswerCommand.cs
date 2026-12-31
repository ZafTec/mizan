using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;

namespace Mizan.Application.Contact;

/// <summary>
/// Sends one answer of the assistant, from the person's own conversation, to the contact inbox
/// (docs/AI.md#reporting-an-answer). The words come from the stored answer, never from the caller. The inbox
/// message takes the answer's id, so an answer is reported once however often this is sent.
/// </summary>
public record ReportAiAnswerCommand(Guid MessageId, string? Reason) : IRequest, IRedactedAudit
{
    /// <summary>The audit row records which answer was reported, not what the person said about it.</summary>
    public object AuditDetails => new { MessageId, ReasonLength = Reason?.Length ?? 0 };
}

public class ReportAiAnswerCommandValidator : AbstractValidator<ReportAiAnswerCommand>
{
    public const int ReasonMax = 500;

    public ReportAiAnswerCommandValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(ReasonMax);
    }
}

public class ReportAiAnswerCommandHandler : IRequestHandler<ReportAiAnswerCommand>
{
    public const string Subject = "Reported answer of the assistant";

    private readonly IMizanDbContext _context;
    private readonly IEmailQueue _emails;
    private readonly ICurrentUserService _currentUser;
    private readonly IAppUrls _urls;

    public ReportAiAnswerCommandHandler(
        IMizanDbContext context, IEmailQueue emails, ICurrentUserService currentUser, IAppUrls urls)
    {
        _context = context;
        _emails = emails;
        _currentUser = currentUser;
        _urls = urls;
    }

    public async Task Handle(ReportAiAnswerCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var answer = await _context.AiChatMessages.AsNoTracking()
            .Where(m => m.Id == request.MessageId && m.Role == AiChatRole.Assistant && m.Thread!.UserId == userId)
            .Select(m => new { m.Content, m.CreatedAt, m.Thread!.User.Name, m.Thread.User.Email })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new EntityNotFoundException("Answer", request.MessageId);
        if (await IsReportedAsync(request.MessageId, cancellationToken)) return;

        var reason = string.IsNullOrWhiteSpace(request.Reason) ? "No reason given." : request.Reason.Trim();
        var submission = new ContactSubmission
        {
            Id = request.MessageId,
            Name = Cut(string.IsNullOrWhiteSpace(answer.Name) ? answer.Email : answer.Name, ContactSubmission.NameMax),
            Email = answer.Email,
            Subject = Subject,
            Message = Cut($"{reason}\n\nThe answer, from {answer.CreatedAt:yyyy-MM-dd HH:mm} UTC:\n\n{answer.Content}", ContactSubmission.MessageMax),
            UserId = userId,
            // Reports are limited by the answers there are, not by the contact form's count for one address.
            IpHash = string.Empty,
            CreatedAt = DateTime.UtcNow,
        };
        await ContactInbox.AddAsync(_context, _emails, _urls, submission, cancellationToken);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The same report, sent twice at once: the other one is in the inbox.
            if (!await IsReportedAsync(request.MessageId, cancellationToken)) throw;
        }
    }

    private Task<bool> IsReportedAsync(Guid messageId, CancellationToken cancellationToken) =>
        _context.ContactSubmissions.AsNoTracking().AnyAsync(c => c.Id == messageId, cancellationToken);

    /// <summary>At most <paramref name="max"/> characters, without half of an emoji at the end.</summary>
    private static string Cut(string text, int max) =>
        text.Length <= max ? text : text[..(char.IsHighSurrogate(text[max - 1]) ? max - 1 : max)];
}
