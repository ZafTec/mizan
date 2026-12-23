using System.ComponentModel;
using System.Text.Json;
using Mizan.Contracts.Admin;
using Mizan.Mcp.Server.Services;
using ModelContextProtocol.Server;

namespace Mizan.Mcp.Server.Tools;

/// <summary>
/// The admin surface, as tools.
///
/// Everything here is behind the admin API key. The rule for what belongs is
/// the same one the console follows: operational access, not super-user access
/// over personal data (docs/AI.md#consent). So an admin can end a
/// trainer-client relationship but not edit which axes the client shares, and
/// can read the audit log but not write to it.
/// </summary>
[McpServerToolType]
public sealed class AdminTools
{
    private readonly IBackendApiClient _api;

    public AdminTools(IBackendApiClient api) => _api = api;

    // ---- Moderation -------------------------------------------------------

    [McpServerTool(Name = "admin_get_social_analytics", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Feed, follow and report counts.")]
    public Task<string> SocialAnalytics(CancellationToken ct = default) =>
        _api.GetAsync("/api/admin/social/analytics", ct);

    [McpServerTool(Name = "admin_list_content_reports", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Reported feed content awaiting a decision.")]
    public Task<string> Reports(string status = "Open", int page = 1, CancellationToken ct = default) =>
        _api.GetAsync($"/api/admin/social/reports?status={Uri.EscapeDataString(status)}&page={page}", ct);

    [McpServerTool(Name = "admin_resolve_content_report", Destructive = true)]
    [Description("Admin only. action is dismiss or delete.")]
    public Task<string> ResolveReport(string id, string action, string? note = null, CancellationToken ct = default) =>
        _api.PostAsync($"/api/admin/social/reports/{ToolArguments.ParseId(id, "id")}/resolve", new { action, note }, ct);

    [McpServerTool(Name = "admin_promote_exercise", Destructive = true)]
    [Description("Admin only. Promotes a user exercise into the global catalog.")]
    public Task<string> PromoteExercise(string id, CancellationToken ct = default) =>
        _api.PostAsync($"/api/Exercises/{ToolArguments.ParseId(id, "id")}/promote", null, ct);

    [McpServerTool(Name = "admin_save_builtin_workout_template")]
    [Description("Admin only. Create or update a built-in template using the full JSON contract.")]
    public Task<string> SaveTemplate(string body, string? id = null, CancellationToken ct = default) =>
        id is null
            ? _api.PostAsync("/api/WorkoutTemplates", JsonSerializer.Deserialize<object>(body), ct)
            : _api.PutAsync($"/api/WorkoutTemplates/{ToolArguments.ParseId(id, "id")}", JsonSerializer.Deserialize<object>(body)!, ct);

    // ---- Audit log --------------------------------------------------------

    [McpServerTool(Name = "admin_list_audit_logs", ReadOnly = true, Idempotent = true)]
    [Description(
        "Admin only. Filterable audit log. All filters are optional: action and entityType "
        + "narrow by kind, entityId and search find a specific record or actor, from/to are "
        + "inclusive YYYY-MM-DD bounds.")]
    public Task<string> AuditLogs(
        string? action = null,
        string? entityType = null,
        string? entityId = null,
        string? search = null,
        [Description("Inclusive lower bound, YYYY-MM-DD")] string? from = null,
        [Description("Inclusive upper bound, YYYY-MM-DD")] string? to = null,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        var query = new QueryString()
            .Add("action", action)
            .Add("entityType", entityType)
            .Add("entityId", entityId)
            .Add("search", search)
            .Add("from", ToolArguments.ParseOptionalDate(from, "from")?.ToString("yyyy-MM-dd"))
            .Add("to", ToolArguments.ParseOptionalDate(to, "to")?.ToString("yyyy-MM-dd"))
            .Add("page", page)
            .Add("pageSize", pageSize);

        return _api.GetAsync($"/api/AuditLogs{query}", ct);
    }

    [McpServerTool(Name = "admin_get_audit_log_facets", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. The distinct actions and entity types present in the log, for filtering.")]
    public Task<string> AuditFacets(CancellationToken ct = default) =>
        _api.GetAsync("/api/AuditLogs/facets", ct);

    // ---- Users ------------------------------------------------------------

    [McpServerTool(Name = "admin_list_users", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Accounts, with optional search, role and banned filters.")]
    public Task<string> ListUsers(
        string? search = null,
        [Description("user, trainer or admin")] string? role = null,
        bool? banned = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var query = new QueryString()
            .Add("search", search)
            .Add("role", role)
            .Add("banned", banned?.ToString().ToLowerInvariant())
            .Add("page", page)
            .Add("pageSize", pageSize);

        return _api.GetAsync($"/api/admin/users{query}", ct);
    }

    [McpServerTool(Name = "admin_get_user", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. One account with its sessions and status.")]
    public Task<string> GetUser(string id, CancellationToken ct = default) =>
        _api.GetAsync($"/api/admin/users/{ToolArguments.ParseId(id, "id")}", ct);

    [McpServerTool(Name = "admin_update_user", Destructive = true)]
    [Description(
        "Admin only. Partial update - only what you pass changes. role is user, trainer or "
        + "admin. Set banned true with a reason to ban, false to lift it. banExpires is an "
        + "optional ISO 8601 timestamp; omit it for an indefinite ban.")]
    public Task<string> UpdateUser(
        string id,
        string? role = null,
        bool? banned = null,
        string? banReason = null,
        string? banExpires = null,
        bool? emailVerified = null,
        CancellationToken ct = default) =>
        _api.PatchAsync(
            $"/api/admin/users/{ToolArguments.ParseId(id, "id")}",
            new
            {
                role,
                banned,
                banReason,
                banExpires = ToolArguments.ParseOptionalTimestamp(banExpires, "banExpires"),
                emailVerified,
                // Deliberately not exposed. Setting someone's password from a
                // tool call is the kind of thing that wants a human, a browser
                // and a second look (docs/AI.md#consent).
                newPassword = (string?)null,
            },
            ct);

    [McpServerTool(Name = "admin_revoke_user_sessions", Destructive = true)]
    [Description("Admin only. Signs an account out everywhere on its next request.")]
    public Task<string> RevokeSessions(string id, CancellationToken ct = default) =>
        _api.DeleteAsync($"/api/admin/users/{ToolArguments.ParseId(id, "id")}/sessions", ct);

    [McpServerTool(Name = "admin_list_sessions", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Active sign-ins across the system.")]
    public Task<string> ListSessions(bool activeOnly = true, int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        _api.GetAsync(
            $"/api/admin/sessions{new QueryString().Add("activeOnly", activeOnly.ToString().ToLowerInvariant()).Add("page", page).Add("pageSize", pageSize)}",
            ct);

    // ---- Trainer relationships -------------------------------------------

    [McpServerTool(Name = "admin_list_relationships", ReadOnly = true, Idempotent = true)]
    [Description(
        "Admin only. Trainer-client links with the per-axis grants the client gave. "
        + "search matches either side's name or email.")]
    public Task<string> ListRelationships(
        string? search = null,
        [Description("pending, active, paused or ended")] string? status = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var query = new QueryString()
            .Add("search", search)
            .Add("status", status)
            .Add("page", page)
            .Add("pageSize", pageSize);

        return _api.GetAsync($"/api/Admin/Relationships{query}", ct);
    }

    [McpServerTool(Name = "admin_end_relationship", Destructive = true)]
    [Description(
        "Admin only. Ends a trainer-client relationship, revoking the trainer's access. "
        + "There is deliberately no tool to edit the grants themselves - those belong to the client.")]
    public Task<string> EndRelationship(string id, string? reason = null, CancellationToken ct = default) =>
        _api.PostAsync($"/api/Admin/Relationships/{ToolArguments.ParseId(id, "id")}/end", new { reason }, ct);

    // ---- Background jobs --------------------------------------------------

    [McpServerTool(Name = "admin_list_jobs", ReadOnly = true, Idempotent = true)]
    [Description(
        "Admin only. The background queue. type is email or eval-run; status is Pending, "
        + "Running, Succeeded, Failed or DeadLettered. Dead-lettered rows are the ones worth "
        + "looking at: each is something a user asked for that never happened.")]
    public Task<string> ListJobs(
        string? type = null,
        [Description("Pending, Running, Succeeded, Failed or DeadLettered")] string? status = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var query = new QueryString()
            .Add("type", type)
            .Add("status", status)
            .Add("page", page)
            .Add("pageSize", pageSize);

        return _api.GetAsync($"/api/Admin/Jobs{query}", ct);
    }

    [McpServerTool(Name = "admin_get_job_stats", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Queue depth by status, and the job types present.")]
    public Task<string> JobStats(CancellationToken ct = default) =>
        _api.GetAsync("/api/Admin/Jobs/stats", ct);

    [McpServerTool(Name = "admin_retry_job")]
    [Description(
        "Admin only. Requeues a failed or dead-lettered job and resets its attempt count. "
        + "Retry after fixing the cause, not instead of finding it.")]
    public Task<string> RetryJob(string id, CancellationToken ct = default) =>
        _api.PostAsync($"/api/Admin/Jobs/{ToolArguments.ParseId(id, "id")}/retry", null, ct);

    [McpServerTool(Name = "admin_delete_job", Destructive = true)]
    [Description("Admin only. Discards a dead-lettered or succeeded job. Pending work cannot be deleted.")]
    public Task<string> DeleteJob(string id, CancellationToken ct = default) =>
        _api.DeleteAsync($"/api/Admin/Jobs/{ToolArguments.ParseId(id, "id")}", ct);

    // ---- Mail, contact, health and support notes ------------------------

    [McpServerTool(Name = "admin_list_mail", ReadOnly = true, Idempotent = true)]
    [Description(
        "Admin only. The email log: every email the system queued, newest first, with its status "
        + "(Queued, Sent or Failed), attempts and last error. The body is never stored. kind is a dotted "
        + "name such as auth.verify, admin.announcement or contact.reply; search matches the recipient; "
        + "from/to are inclusive YYYY-MM-DD bounds.")]
    public Task<string> ListMail(
        [Description("Queued, Sent or Failed")] string? status = null,
        string? kind = null,
        string? search = null,
        [Description("Inclusive lower bound, YYYY-MM-DD")] string? from = null,
        [Description("Inclusive upper bound, YYYY-MM-DD")] string? to = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var query = new QueryString()
            .Add("status", status)
            .Add("kind", kind)
            .Add("search", search)
            .Add("from", ToolArguments.ParseOptionalDate(from, "from")?.ToString("yyyy-MM-dd"))
            .Add("to", ToolArguments.ParseOptionalDate(to, "to")?.ToString("yyyy-MM-dd"))
            .Add("page", page)
            .Add("pageSize", pageSize);

        return _api.GetAsync($"/api/admin/mail{query}", ct);
    }

    [McpServerTool(Name = "admin_retry_mail")]
    [Description(
        "Admin only. Queues an email that did not go out once more. Refused for one that was sent, "
        + "one already queued, and one whose job was deleted with its body.")]
    public Task<string> RetryMail(string id, CancellationToken ct = default) =>
        _api.PostAsync($"/api/admin/mail/{ToolArguments.ParseId(id, "id")}/retry", null, ct);

    [McpServerTool(Name = "admin_send_announcement", Destructive = true)]
    [Description(
        "Admin only. Emails an announcement, one message per recipient. audience is all, pro, free, "
        + "household:{id} or user:{id}; unconfirmed addresses and suspended accounts are left out. "
        + "Pass the same announcementId to retry without sending anyone a second copy. An announcement "
        + "to all is limited to one an hour. Returns how many were queued.")]
    public Task<string> SendAnnouncement(
        string subject,
        [Description("Plain text. Blank lines separate paragraphs.")] string body,
        string audience,
        string? announcementId = null,
        CancellationToken ct = default) =>
        _api.PostAsync(
            "/api/admin/mail/announcements",
            new SendAnnouncementRequest(subject, body, audience, ToolArguments.ParseOptionalId(announcementId, "announcementId")),
            ct);

    [McpServerTool(Name = "admin_list_contact", ReadOnly = true, Idempotent = true)]
    [Description(
        "Admin only. Messages sent through the public contact form, newest first. status is New or "
        + "Handled; search matches name, address, subject or message.")]
    public Task<string> ListContact(
        [Description("New or Handled")] string? status = null,
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var query = new QueryString()
            .Add("status", status)
            .Add("search", search)
            .Add("page", page)
            .Add("pageSize", pageSize);

        return _api.GetAsync($"/api/admin/contact{query}", ct);
    }

    [McpServerTool(Name = "admin_reply_contact", Destructive = true)]
    [Description(
        "Admin only. Emails a reply to the person who sent a contact message, from the site's sender "
        + "address, and marks the message handled. One reply per message.")]
    public Task<string> ReplyContact(string id, [Description("Plain text")] string body, CancellationToken ct = default) =>
        _api.PostAsync($"/api/admin/contact/{ToolArguments.ParseId(id, "id")}/reply", new ContactReplyRequest(body), ct);

    [McpServerTool(Name = "admin_mark_contact_handled")]
    [Description("Admin only. Marks a contact message handled without replying.")]
    public Task<string> MarkContactHandled(string id, CancellationToken ct = default) =>
        _api.PostAsync($"/api/admin/contact/{ToolArguments.ParseId(id, "id")}/handled", null, ct);

    [McpServerTool(Name = "admin_get_system_health", ReadOnly = true, Idempotent = true)]
    [Description(
        "Admin only. One line per service: database, redis, outbox, email, ai, telegram, push, prices "
        + "and storage, each ok, degraded, down or notConfigured with a detail line. notConfigured means "
        + "there is nothing set up to measure. Cached for 30 seconds.")]
    public Task<string> SystemHealth(CancellationToken ct = default) =>
        _api.GetAsync("/api/admin/overview/health", ct);

    [McpServerTool(Name = "admin_list_support_notes", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Administrators' notes on a user or a household, newest first. subjectType is User or Household.")]
    public Task<string> ListSupportNotes(
        [Description("User or Household")] string subjectType, string subjectId, CancellationToken ct = default) =>
        _api.GetAsync(
            $"/api/admin/support-notes{new QueryString().Add("subjectType", subjectType).Add("subjectId", ToolArguments.ParseId(subjectId, "subjectId").ToString())}",
            ct);

    [McpServerTool(Name = "admin_add_support_note")]
    [Description("Admin only. Adds a note on a user or a household for other administrators. Never shown to the subject.")]
    public Task<string> AddSupportNote(
        [Description("User or Household")] string subjectType, string subjectId, string body, CancellationToken ct = default) =>
        _api.PostAsync(
            "/api/admin/support-notes",
            new CreateSupportNoteRequest(subjectType, ToolArguments.ParseId(subjectId, "subjectId"), body),
            ct);

    [McpServerTool(Name = "admin_update_support_note", Idempotent = true)]
    [Description("Admin only. Rewrites a support note.")]
    public Task<string> UpdateSupportNote([Description("Support note UUID")] string id, string body, CancellationToken ct = default) =>
        _api.PutAsync($"/api/admin/support-notes/{ToolArguments.ParseId(id, "id")}", new UpdateSupportNoteRequest(body), ct);

    [McpServerTool(Name = "admin_delete_support_note", Destructive = true)]
    [Description("Admin only. Deletes a support note.")]
    public Task<string> DeleteSupportNote([Description("Support note UUID")] string id, CancellationToken ct = default) =>
        _api.DeleteAsync($"/api/admin/support-notes/{ToolArguments.ParseId(id, "id")}", ct);

    // ---- Overview, one session, one message ---------------------------------

    [McpServerTool(Name = "admin_list_needs", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Everything that waits for an administrator: what broke, what waits and what is not set up, each with a title, "
        + "what it means, how many, the page that fixes it and the admin action (id and arguments) to run. Start here.")]
    public Task<string> Needs(CancellationToken ct = default) => _api.GetAsync("/api/admin/needs", ct);

    [McpServerTool(Name = "admin_dismiss_need", Idempotent = true)]
    [Description("Admin only. Sets a failure from admin_list_needs aside until it happens again. Only one with failedAt can be.")]
    public Task<string> DismissNeed([Description("The need's key")] string needKey, CancellationToken ct = default) =>
        _api.PostAsync("/api/admin/needs/dismiss", new DismissAdminNeedRequest(needKey), ct);

    [McpServerTool(Name = "admin_get_overview", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. The figures on the admin console's front page.")]
    public Task<string> Overview(CancellationToken ct = default) => _api.GetAsync("/api/admin/overview", ct);

    [McpServerTool(Name = "admin_revoke_session", Destructive = true)]
    [Description("Admin only. Ends one sign-in from admin_list_sessions. admin_revoke_user_sessions ends all of an account's.")]
    public Task<string> RevokeSession([Description("Session UUID")] string sessionId, CancellationToken ct = default) =>
        _api.DeleteAsync($"/api/admin/sessions/{ToolArguments.ParseId(sessionId, "sessionId")}", ct);

    [McpServerTool(Name = "admin_get_contact", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. One contact form message.")]
    public Task<string> GetContact([Description("Contact message UUID")] string id, CancellationToken ct = default) =>
        _api.GetAsync($"/api/admin/contact/{ToolArguments.ParseId(id, "id")}", ct);

    [McpServerTool(Name = "admin_get_mail", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. One outgoing email and its delivery status.")]
    public Task<string> GetMail([Description("Email message UUID")] string id, CancellationToken ct = default) =>
        _api.GetAsync($"/api/admin/mail/{ToolArguments.ParseId(id, "id")}", ct);

    [McpServerTool(Name = "admin_get_mail_stats", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Outgoing email counts by status.")]
    public Task<string> MailStats(CancellationToken ct = default) => _api.GetAsync("/api/admin/mail/stats", ct);

    // ---- Households -------------------------------------------------------

    [McpServerTool(Name = "admin_list_households", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. Every household, searchable by name.")]
    public Task<string> ListHouseholds(string? search = null, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        _api.GetAsync($"/api/Households/admin/all?page={page}&pageSize={pageSize}" + (string.IsNullOrWhiteSpace(search) ? "" : $"&search={Uri.EscapeDataString(search)}"), ct);

    [McpServerTool(Name = "admin_get_household", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. One household and its members.")]
    public Task<string> GetHousehold([Description("Household UUID")] string id, CancellationToken ct = default) =>
        _api.GetAsync($"/api/Households/admin/{ToolArguments.ParseId(id, "id")}", ct);

    [McpServerTool(Name = "admin_remove_household_member", Destructive = true)]
    [Description("Admin only. Removes a member from a household.")]
    public Task<string> RemoveHouseholdMember(
        [Description("Household UUID")] string id, [Description("Member's user UUID")] string userId, CancellationToken ct = default) =>
        _api.DeleteAsync($"/api/Households/admin/{ToolArguments.ParseId(id, "id")}/members/{ToolArguments.ParseId(userId, "userId")}", ct);

    [McpServerTool(Name = "admin_delete_household", Destructive = true)]
    [Description("Admin only. Deletes a household. Permanent: confirm with the administrator first.")]
    public Task<string> DeleteHousehold([Description("Household UUID")] string id, CancellationToken ct = default) =>
        _api.DeleteAsync($"/api/Households/admin/{ToolArguments.ParseId(id, "id")}", ct);

    // ---- Prompt console ---------------------------------------------------

    [McpServerTool(Name = "admin_list_ai_prompts", ReadOnly = true, Idempotent = true)]
    [Description("Admin only. The assistant's prompts and which version of each is live.")]
    public Task<string> ListPrompts(CancellationToken ct = default) =>
        _api.GetAsync("/api/Admin/Ai/Prompts", ct);

    [McpServerTool(Name = "admin_get_ai_prompt", ReadOnly = true, Idempotent = true)]
    [Description(
        "Admin only. One prompt: its hard constraints, its version history, and the "
        + "built-in default. The hard constraints are code and cannot be edited from here "
        + "or anywhere else - a draft only supplies the soft half.")]
    public Task<string> GetPrompt(string key, CancellationToken ct = default) =>
        _api.GetAsync($"/api/Admin/Ai/Prompts/{Uri.EscapeDataString(key)}", ct);

    [McpServerTool(Name = "admin_create_ai_prompt_draft")]
    [Description(
        "Admin only. Branches a new draft. Omit body and softPolicy to start from whatever "
        + "is live, or from the built-in default when nothing is published.")]
    public Task<string> CreateDraft(
        string key,
        string? body = null,
        [Description("JSON object of soft guardrails")] string? softPolicy = null,
        string? notes = null,
        CancellationToken ct = default) =>
        _api.PostAsync(
            $"/api/Admin/Ai/Prompts/{Uri.EscapeDataString(key)}/drafts",
            new { body, softPolicy, notes },
            ct);

    [McpServerTool(Name = "admin_update_ai_prompt_draft")]
    [Description(
        "Admin only. Rewrites a draft. Saving discards whatever the old text proved, so the "
        + "suite has to be run again before it can be published.")]
    public Task<string> UpdateDraft(
        string id,
        string body,
        [Description("JSON object of soft guardrails")] string softPolicy = "{}",
        string? notes = null,
        CancellationToken ct = default) =>
        _api.PutAsync(
            $"/api/Admin/Ai/Prompts/versions/{ToolArguments.ParseId(id, "id")}",
            new { body, softPolicy, notes },
            ct);

    [McpServerTool(Name = "admin_run_ai_prompt_evals")]
    [Description(
        "Admin only. Queues the eval suite against a draft and returns a job id. The suite "
        + "is twenty-odd provider calls and runs in the background - poll "
        + "admin_get_ai_prompt_evals for results.")]
    public Task<string> RunEvals(string id, CancellationToken ct = default) =>
        _api.PostAsync($"/api/Admin/Ai/Prompts/versions/{ToolArguments.ParseId(id, "id")}/evals", null, ct);

    [McpServerTool(Name = "admin_get_ai_prompt_evals", ReadOnly = true, Idempotent = true)]
    [Description(
        "Admin only. The eval matrix for a version: every case, its outcome, the cost, and "
        + "whether the draft is publishable. runStatus says whether a suite is still going - "
        + "results below it are from the previous run until it finishes.")]
    public Task<string> GetEvals(string id, CancellationToken ct = default) =>
        _api.GetAsync($"/api/Admin/Ai/Prompts/versions/{ToolArguments.ParseId(id, "id")}/evals", ct);

    [McpServerTool(Name = "admin_publish_ai_prompt_version", Destructive = true)]
    [Description(
        "Admin only. Makes a version live, archiving whatever it replaces. Publishing an "
        + "archived version is the rollback. Refused while the adversarial cases are unbeaten - "
        + "that gate is in the handler, not only in the console.")]
    public Task<string> PublishVersion(string id, CancellationToken ct = default) =>
        _api.PostAsync($"/api/Admin/Ai/Prompts/versions/{ToolArguments.ParseId(id, "id")}/publish", null, ct);

    // ---- Runtime settings -------------------------------------------------

    [McpServerTool(Name = "admin_list_settings", ReadOnly = true, Idempotent = true)]
    [Description(
        "Admin only. The runtime settings (SMTP, AI provider and limits, Telegram bot service, push, "
        + "Paddle) with each current value and its source: database, configuration or unset. A secret "
        + "shows only hasValue, never its value.")]
    public Task<string> ListSettings(CancellationToken ct = default) =>
        _api.GetAsync("/api/admin/settings", ct);

    [McpServerTool(Name = "admin_set_setting", Destructive = true)]
    [Description(
        "Admin only. Sets one runtime setting, such as Smtp.Host or Ai.Free.DailyRequests, overriding "
        + "configuration from the next use. The value is checked against the catalog (port range, URL "
        + "shape and so on). Booleans are true or false.")]
    public Task<string> SetSetting(
        [Description("A key from admin_list_settings, such as Smtp.Port")] string key,
        string value,
        CancellationToken ct = default) =>
        _api.PutAsync($"/api/admin/settings/{Uri.EscapeDataString(key)}", new SetRuntimeSettingRequest(value), ct);

    [McpServerTool(Name = "admin_clear_setting", Destructive = true)]
    [Description("Admin only. Removes a runtime setting's database value so configuration applies again.")]
    public Task<string> ClearSetting(string key, CancellationToken ct = default) =>
        _api.DeleteAsync($"/api/admin/settings/{Uri.EscapeDataString(key)}", ct);

    [McpServerTool(Name = "admin_rotate_end_user_key", Destructive = true)]
    [Description(
        "Admin only. Makes a new key for the end-user tokens Mizan signs and starts signing with it. "
        + "The current key stays published as the previous one until its tokens expire. Returns key ids only.")]
    public Task<string> RotateEndUserKey(CancellationToken ct = default) =>
        _api.PostAsync("/api/admin/settings/end-user-key/rotate", null, ct);

    [McpServerTool(Name = "admin_test_smtp")]
    [Description(
        "Admin only. Queues a test email to your own address with the SMTP settings as they stand, "
        + "and returns the outbox job id; admin_list_jobs shows whether it was delivered.")]
    public Task<string> TestSmtp(CancellationToken ct = default) =>
        _api.PostAsync("/api/admin/settings/smtp/test", null, ct);

    [McpServerTool(Name = "admin_get_global_ai_usage", ReadOnly = true, Idempotent = true)]
    [Description(
        "Admin only. Today's provider spend against the global ceilings, by feature. "
        + "This is the number to look at before anyone raises the Ai.GlobalDailyTokens setting.")]
    public Task<string> GlobalAiUsage(CancellationToken ct = default) =>
        _api.GetAsync("/api/Ai/usage/global", ct);
}
