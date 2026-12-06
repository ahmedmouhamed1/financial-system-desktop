using System.Diagnostics;
using System.Reflection;

namespace FinanceApp.TestRunner;

/// <summary>
/// In-process xUnit runner.
///
/// The installed Visual Studio test host cannot start on this machine: it aborts while attaching to its
/// parent process (Win32Exception 5) and hangs on trivial projects, both confined and unconfined. Test
/// discovery here therefore uses reflection over the same xUnit attributes, without the external vstest
/// process. The test code, assertions (FluentAssertions) and attributes are unchanged, so the suites stay
/// standard xUnit suites that any normal machine can still run with "dotnet test".
///
/// Usage: dotnet run --project tests/FinanceApp.TestRunner [-- filter]
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        var filter = args.FirstOrDefault();
        var assemblies = new[]
        {
            typeof(FinanceApp.UnitTests.Domain.ScheduleBuilderTests).Assembly,
            typeof(FinanceApp.IntegrationTests.ApiSmokeTests).Assembly,
        };

        var passed = 0;
        var failed = 0;
        var failures = new List<string>();
        var stopwatch = Stopwatch.StartNew();

        foreach (var assembly in assemblies)
        {
            foreach (var type in DiscoverTypes(assembly, filter))
            {
                object? instance = null;
                try
                {
                    instance = Activator.CreateInstance(type);
                }
                catch (Exception ex)
                {
                    failed++;
                    failures.Add($"{type.FullName} (constructor): {Describe(ex)}");
                    continue;
                }

                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    var fact = method.GetCustomAttribute<Xunit.FactAttribute>();
                    var theory = method.GetCustomAttribute<Xunit.TheoryAttribute>();
                    if (fact is null && theory is null)
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(method.Name) || method.GetParameters().Length > 0 && theory is null)
                    {
                        continue;
                    }

                    object?[][] cases = theory is null
                        ? [Array.Empty<object?>()]
                        : method.GetCustomAttributes<Xunit.InlineDataAttribute>()
                            .SelectMany(d => d.GetData(method))
                            .ToArray();

                    if (theory is not null && cases.Length == 0)
                    {
                        continue;
                    }

                    foreach (var caseArguments in cases)
                    {
                        object?[] arguments;
                        try
                        {
                            arguments = ConvertArguments(method, caseArguments);
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            failures.Add($"{type.FullName}.{method.Name}: argument conversion failed - {ex.Message}");
                            continue;
                        }

                        var label = types(caseArguments) is { Length: > 0 } rendered
                            ? $"{type.FullName}.{method.Name}({rendered})"
                            : $"{type.FullName}.{method.Name}";

                        try
                        {
                            var result = method.Invoke(instance, arguments);
                            if (result is Task task)
                            {
                                task.GetAwaiter().GetResult();
                            }
                            else if (result is ValueTask valueTask)
                            {
                                valueTask.AsTask().GetAwaiter().GetResult();
                            }

                            passed++;
                            Console.WriteLine($"  PASS  {label}");
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            failures.Add($"{label}: {Describe(ex)}");
                            Console.WriteLine($"  FAIL  {label}");
                        }
                    }
                }
            }
        }

        stopwatch.Stop();

        if (failures.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("Failures:");
            foreach (var failure in failures)
            {
                Console.WriteLine("  - " + failure);
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Total: {passed + failed}  Passed: {passed}  Failed: {failed}  ({stopwatch.Elapsed.TotalSeconds:0.0}s)");

        return failed == 0 && passed > 0 ? 0 : 1;

        static string? types(object?[] values) =>
            values.Length == 0 ? null : string.Join(", ", values.Select(v => v?.ToString() ?? "null"));

        static string Describe(Exception exception)
        {
            var actual = exception is TargetInvocationException { InnerException: { } inner } ? inner : exception;
            return actual.Message;
        }
    }

    private static object?[] ConvertArguments(MethodInfo method, object?[] raw)
    {
        var parameters = method.GetParameters();
        var converted = new object?[raw.Length];

        for (var i = 0; i < raw.Length && i < parameters.Length; i++)
        {
            converted[i] = ConvertArgument(raw[i], parameters[i].ParameterType);
        }

        return converted;
    }

    /// <summary>xUnit converts InlineData literals to the parameter type before invoking; mirror that here.</summary>
    private static object? ConvertArgument(object? value, Type target)
    {
        if (value is null)
        {
            return null;
        }

        var underlying = Nullable.GetUnderlyingType(target) ?? target;
        if (underlying.IsInstanceOfType(value))
        {
            return value;
        }

        if (underlying.IsEnum)
        {
            return value is string name ? Enum.Parse(underlying, name, ignoreCase: true) : Enum.ToObject(underlying, value);
        }

        if (underlying == typeof(DateOnly) && value is string dateText)
        {
            return DateOnly.Parse(dateText, System.Globalization.CultureInfo.InvariantCulture);
        }

        return Convert.ChangeType(value, underlying, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static IEnumerable<Type> DiscoverTypes(Assembly assembly, string? filter)
    {
        Type[] all;
        try
        {
            all = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            all = ex.Types.Where(t => t is not null).Cast<Type>().ToArray();
        }

        return all
            .Where(t => t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition)
            .Where(t => filter is null || (t.FullName ?? string.Empty).Contains(filter, StringComparison.OrdinalIgnoreCase))
            .Where(t => t.GetConstructor(Type.EmptyTypes) is not null)
            .Where(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Any(m => m.GetCustomAttribute<Xunit.FactAttribute>() is not null
                          || m.GetCustomAttribute<Xunit.TheoryAttribute>() is not null))
            .OrderBy(t => t.FullName, StringComparer.Ordinal);
    }
}
