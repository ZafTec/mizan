namespace Mizan.Contracts;

/// <summary>
/// The web page that shows a slugged record, as the path before its slug (<c>/recipes/</c>). A tool reply adds the
/// record's full address as <c>webUrl</c>, built from the app's public origin (#317), so a model can link the
/// person to the page instead of naming an id.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = true)]
public sealed class WebPageAttribute(string path) : Attribute
{
    /// <summary>Recipes, opened at <c>/recipes/{slug}</c>.</summary>
    public const string Recipe = "/recipes/";

    /// <summary>Foods, opened at <c>/ingredients/{slug}</c>.</summary>
    public const string Food = "/ingredients/";

    /// <summary>Meal plans, opened at <c>/meal-plan/{slug}</c>.</summary>
    public const string MealPlan = "/meal-plan/";

    /// <summary>Shopping lists, opened at <c>/shopping-lists/{slug}</c>.</summary>
    public const string ShoppingList = "/shopping-lists/";

    public string Path { get; } = path;
}
