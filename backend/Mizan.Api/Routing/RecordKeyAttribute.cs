using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Mizan.Application.Interfaces;
using Mizan.Domain;

namespace Mizan.Api.Routing;

/// <summary>
/// Binds a route segment that names a slugged record by its slug or its id to the record's id (#317), through
/// the same <see cref="IRecordKeys"/> lookup the read routes use. A write route takes
/// <c>[RecordKey&lt;Recipe&gt;] Guid id</c> under the template <c>{id}</c>, so <c>PUT /api/Recipes/shiro-wat</c>
/// and <c>PUT /api/Recipes/{id}</c> reach the same record, and the handler still receives an id. An unknown slug
/// answers 404. Finding the id grants nothing: the handler checks who may act on the record, as it does for an id.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class RecordKeyAttribute<T> : ModelBinderAttribute, IRecordKeyParameter where T : class, ISlugged
{
    public RecordKeyAttribute() : base(typeof(RecordKeyBinder<T>))
    {
        BindingSource = BindingSource.Path;
    }

    public Type RecordType => typeof(T);
}

/// <summary>Marks a parameter bound by <see cref="RecordKeyAttribute{T}"/>, for the OpenAPI document.</summary>
public interface IRecordKeyParameter
{
    Type RecordType { get; }
}

/// <summary>Resolves the route value with <see cref="IRecordKeys.IdAsync{T}"/>; an unknown slug throws the not-found error.</summary>
public sealed class RecordKeyBinder<T>(IRecordKeys keys) : IModelBinder where T : class, ISlugged
{
    public async Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var key = bindingContext.ValueProvider.GetValue(bindingContext.ModelName).FirstValue;
        if (string.IsNullOrWhiteSpace(key))
        {
            bindingContext.Result = ModelBindingResult.Failed();
            return;
        }

        var id = await keys.IdAsync<T>(key, bindingContext.HttpContext.RequestAborted);
        bindingContext.Result = ModelBindingResult.Success(id);
    }
}
