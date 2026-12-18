using System.Reflection;
using SharpQuest.Contracts;

namespace Capstone.Core;

public static class CheckRunner
{
    public static IReadOnlyList<CheckResult> Run(Type fixture, Type marker)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(marker);

        if (!typeof(Attribute).IsAssignableFrom(marker))
            throw new ArgumentException($"Marker type '{marker.FullName}' must derive from System.Attribute.", nameof(marker));

        var results = new List<CheckResult>();
        var skipProperty = marker.GetProperty("Skip", BindingFlags.Public | BindingFlags.Instance);

        foreach (var method in fixture.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            var attribute = method.GetCustomAttribute(marker, inherit: true);
            if (attribute is null)
                continue;

            var skipReason = skipProperty?.GetValue(attribute) as string;
            if (!string.IsNullOrEmpty(skipReason))
            {
                results.Add(new CheckResult(fixture.Name, method.Name, CheckOutcome.Skipped, skipReason));
                continue;
            }

            if (method.GetParameters().Length > 0)
            {
                results.Add(new CheckResult(fixture.Name, method.Name, CheckOutcome.Failed, "Check methods cannot declare parameters."));
                continue;
            }

            try
            {
                object? instance = null;
                if (!method.IsStatic)
                {
                    instance = Activator.CreateInstance(fixture);
                }

                var returned = method.Invoke(instance, null);
                if (returned is Task task)
                {
                    task.GetAwaiter().GetResult();
                }

                results.Add(new CheckResult(fixture.Name, method.Name, CheckOutcome.Passed, null));
            }
            catch (Exception ex)
            {
                var actual = Unwrap(ex);
                results.Add(new CheckResult(fixture.Name, method.Name, CheckOutcome.Failed, actual.Message));
            }
        }

        return results;
    }

    public static IReadOnlyList<CheckResult> RunAll(Assembly assembly, Type marker)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(marker);

        if (!typeof(Attribute).IsAssignableFrom(marker))
            throw new ArgumentException($"Marker type '{marker.FullName}' must derive from System.Attribute.", nameof(marker));

        var results = new List<CheckResult>();

        foreach (var type in assembly.GetTypes())
        {
            if (!type.IsClass || type.IsAbstract)
                continue;

            var hasChecks = type
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                .Any(m => m.IsDefined(marker, inherit: true));

            if (hasChecks)
            {
                results.AddRange(Run(type, marker));
            }
        }

        return results;
    }

    private static Exception Unwrap(Exception ex)
    {
        while (ex is TargetInvocationException { InnerException: { } inner })
        {
            ex = inner;
        }
        return ex;
    }
}
