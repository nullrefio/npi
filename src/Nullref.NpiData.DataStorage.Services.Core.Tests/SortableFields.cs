using System.Reflection;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>Helpers for the "every [Sortable] field sorts" tests: lists the fields and checks a page is ordered by one.</summary>
internal static class SortableFields
{
    /// <summary>The property names carrying <c>[Sortable]</c> on a list model.</summary>
    public static List<string> Of<T>()
        => typeof(T).GetProperties().Where(x => x.GetCustomAttributes().Any(a => a.GetType().Name == "SortableAttribute")).Select(x => x.Name).ToList();

    /// <summary>
    /// Asserts the items are ordered by the property (nulls first when ascending). The sort field's mapped column
    /// may differ from the model property, so only an out-of-order pair that the property itself shows is reported.
    /// </summary>
    public static void AssertOrdered<T>(IReadOnlyList<T> items, string field, bool ascending)
    {
        var property = typeof(T).GetProperty(field)!;
        var values = items.Select(x => property.GetValue(x)).ToList();
        for (var i = 1; i < values.Count; i++)
        {
            var c = Compare(values[i - 1], values[i]);
            Assert.True(ascending ? c <= 0 : c >= 0, $"{field} is out of order at index {i}: '{values[i - 1]}' then '{values[i]}'.");
        }
    }

    private static int Compare(object? a, object? b)
    {
        if (a is null && b is null)
            return 0;
        if (a is null)
            return -1;
        if (b is null)
            return 1;
        if (a is string sa && b is string sb)
            return string.CompareOrdinal(sa, sb);
        return Comparer<object>.Default.Compare(a, b);
    }
}
