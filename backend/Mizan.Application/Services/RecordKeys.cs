using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain;
using Mizan.Domain.Entities;

namespace Mizan.Application.Services;

/// <inheritdoc />
public sealed class RecordKeys(IMizanDbContext db) : IRecordKeys
{
    private static readonly Dictionary<Type, Func<IMizanDbContext, object>> Sets = new()
    {
        [typeof(Recipe)] = d => d.Recipes,
        [typeof(Food)] = d => d.Foods,
        [typeof(MealPlan)] = d => d.MealPlans,
        [typeof(ShoppingList)] = d => d.ShoppingLists,
        [typeof(User)] = d => d.Users,
        [typeof(Household)] = d => d.Households,
        [typeof(Achievement)] = d => d.Achievements,
        [typeof(NotificationSchedule)] = d => d.NotificationSchedules,
        [typeof(AiChatThread)] = d => d.AiChatThreads,
        [typeof(EmailMessage)] = d => d.EmailMessages,
        [typeof(ContactSubmission)] = d => d.ContactSubmissions,
    };

    public async Task<Guid> IdAsync<T>(string key, CancellationToken cancellationToken = default) where T : class, ISlugged =>
        await FindIdAsync<T>(key, cancellationToken) ?? throw new EntityNotFoundException(typeof(T).Name, key);

    public async Task<Guid?> FindIdAsync<T>(string key, CancellationToken cancellationToken = default) where T : class, ISlugged
    {
        if (Guid.TryParse(key, out var id)) return id;

        var slug = Slugs.NormalizeKey(key);
        if (slug.Length == 0) return null;

        var set = (IQueryable<T>)Sets[typeof(T)](db);
        return await set.IgnoreQueryFilters().Where(e => e.Slug == slug).Select(e => (Guid?)e.Id).FirstOrDefaultAsync(cancellationToken);
    }
}
