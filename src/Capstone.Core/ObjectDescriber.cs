using System.Reflection;
using SharpQuest.Contracts;

namespace Capstone.Core;

public static class ObjectDescriber
{
    public static IReadOnlyList<DetailRow> Describe(object item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var rows = new List<DetailRow>();

        foreach (var property in item.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var show = property.GetCustomAttribute<ShowAttribute>();
            if (show is null)
                continue;

            var value = property.GetValue(item)?.ToString() ?? string.Empty;
            rows.Add(new DetailRow(show.Label, value));
        }

        return rows;
    }
}