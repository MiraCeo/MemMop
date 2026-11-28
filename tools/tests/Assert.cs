// Written against xunit's shape on purpose: the tests read the way they will read the day the real
// package is used. What stands in for it here is a runner with no dependencies, because a hosted runner
// installs packages happily while this one refuses to load a test adapter at all - and a test suite that
// cannot run where the work happens is a test suite nobody runs.

namespace Xunit;

/// <summary>Marks a method as one test.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class FactAttribute : Attribute
{
}

/// <summary>The assertion surface the tests use.</summary>
public static class Assert
{
    /// <summary>Thrown when an assertion fails.</summary>
    public sealed class AssertionException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AssertionException"/> class.
        /// </summary>
        /// <param name="message">What was expected and what happened.</param>
        public AssertionException(string message)
            : base(message)
        {
        }
    }

    /// <summary>Fails when the two values differ.</summary>
    /// <param name="expected">The value that was wanted.</param>
    /// <param name="actual">The value that was produced.</param>
    public static void Equal(object? expected, object? actual)
    {
        if (Match(expected, actual))
            return;

        throw new AssertionException($"expected {Show(expected)}, got {Show(actual)}");
    }

    /// <summary>Fails when the condition is false.</summary>
    /// <param name="condition">The condition.</param>
    public static void True(bool condition)
    {
        if (!condition)
            throw new AssertionException("expected true, got false");
    }

    /// <summary>Fails when the condition is false, naming the rule it was checking.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="message">What the condition means, for the failure output.</param>
    public static void True(bool condition, string message)
    {
        if (!condition)
            throw new AssertionException(message);
    }

    /// <summary>Fails when the condition is true.</summary>
    /// <param name="condition">The condition.</param>
    public static void False(bool condition)
    {
        if (condition)
            throw new AssertionException("expected false, got true");
    }

    /// <summary>Fails when the value is not null.</summary>
    /// <param name="value">The value.</param>
    public static void Null(object? value)
    {
        if (value != null)
            throw new AssertionException($"expected null, got {Show(value)}");
    }

    /// <summary>Fails when the text does not contain the expected piece.</summary>
    /// <param name="expected">The piece.</param>
    /// <param name="actual">The text.</param>
    public static void Contains(string expected, string actual)
    {
        if (actual == null || !actual.Contains(expected))
            throw new AssertionException($"expected text containing {Show(expected)}, got {Show(actual)}");
    }

    /// <summary>Fails when the text does not start with the expected piece.</summary>
    /// <param name="expected">The piece.</param>
    /// <param name="actual">The text.</param>
    public static void StartsWith(string expected, string actual)
    {
        if (actual == null || !actual.StartsWith(expected, StringComparison.Ordinal))
            throw new AssertionException($"expected text starting with {Show(expected)}, got {Show(actual)}");
    }

    /// <summary>Fails when the text does not end with the expected piece.</summary>
    /// <param name="expected">The piece.</param>
    /// <param name="actual">The text.</param>
    public static void EndsWith(string expected, string actual)
    {
        if (actual == null || !actual.EndsWith(expected, StringComparison.Ordinal))
            throw new AssertionException($"expected text ending with {Show(expected)}, got {Show(actual)}");
    }

    /// <summary>Fails when the sequence holds anything.</summary>
    /// <param name="items">The sequence.</param>
    public static void Empty(System.Collections.IEnumerable items)
    {
        var count = Count(items);

        if (count != 0)
            throw new AssertionException($"expected nothing, got {count} item(s)");
    }

    /// <summary>Fails unless the sequence holds exactly one item.</summary>
    /// <param name="items">The sequence.</param>
    public static void Single(System.Collections.IEnumerable items)
    {
        var count = Count(items);

        if (count != 1)
            throw new AssertionException($"expected exactly one item, got {count}");
    }

    /// <summary>Fails unless the action throws the expected exception.</summary>
    /// <typeparam name="T">The exception type.</typeparam>
    /// <param name="action">The action.</param>
    public static void Throws<T>(Action action)
        where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }
        catch (Exception exception)
        {
            throw new AssertionException($"expected {typeof(T).Name}, got {exception.GetType().Name}: {exception.Message}");
        }

        throw new AssertionException($"expected {typeof(T).Name}, nothing was thrown");
    }

    /// <summary>Fails unless the action throws the expected exception.</summary>
    /// <typeparam name="T">The exception type.</typeparam>
    /// <param name="action">The action, as an expression.</param>
    public static void Throws<T>(Func<object> action)
        where T : Exception => Throws<T>(() => { _ = action(); });

    private static int Count(System.Collections.IEnumerable items)
    {
        var count = 0;

        foreach (var _ in items)
            count++;

        return count;
    }

    private static bool Match(object? expected, object? actual)
    {
        if (expected is null || actual is null)
            return expected is null && actual is null;

        // two readings of the same count are equal even when one is an int and the other a long
        if (IsNumber(expected) && IsNumber(actual))
            return Convert.ToDecimal(expected) == Convert.ToDecimal(actual);

        if (expected is string || actual is string)
            return expected.Equals(actual);

        if (expected is System.Collections.IEnumerable left && actual is System.Collections.IEnumerable right)
        {
            var a = left.GetEnumerator();
            var b = right.GetEnumerator();

            while (true)
            {
                var movedA = a.MoveNext();
                var movedB = b.MoveNext();

                if (movedA != movedB)
                    return false;

                if (!movedA)
                    return true;

                if (!Match(a.Current, b.Current))
                    return false;
            }
        }

        return expected.Equals(actual);
    }

    private static bool IsNumber(object value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

    private static string Show(object? value)
    {
        if (value is null)
            return "null";

        if (value is string text)
            return "\"" + text + "\"";

        if (value is System.Collections.IEnumerable items && value is not string)
        {
            var parts = new List<string>();

            foreach (var item in items)
                parts.Add(Show(item));

            return "[" + string.Join(", ", parts) + "]";
        }

        return value.ToString() ?? "null";
    }
}
