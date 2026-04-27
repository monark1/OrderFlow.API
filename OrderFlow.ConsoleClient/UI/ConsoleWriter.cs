namespace OrderFlow.ConsoleClient.UI;

// All console display logic lives here.
// Neither CustomerFlow nor SellerFlow print directly —
// they call these methods. One place to change colors/formatting.
public static class ConsoleWriter
{
    public static void WriteHeader(string title)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("  ══════════════════════════════════════════════");
        Console.WriteLine($"  {title}");
        Console.WriteLine("  ══════════════════════════════════════════════");
        Console.ResetColor();
        Console.WriteLine();
    }

    public static void WriteSuccess(string msg)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"\n  ✔ {msg}");
        Console.ResetColor();
    }

    public static void WriteError(string msg)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\n  ✘ {msg}");
        Console.ResetColor();
    }

    public static void WriteInfo(string msg)
    {
        Console.ForegroundColor = ConsoleColor.DarkCyan;
        Console.WriteLine($"  {msg}");
        Console.ResetColor();
    }

    public static void WriteWarning(string msg)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"  ⚠ {msg}");
        Console.ResetColor();
    }

    public static void Pause()
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.Write("\n  Press any key to continue...");
        Console.ResetColor();
        Console.ReadKey();
    }

    // ── Input helpers — shared by both flows ──────────────────────────────

    public static int ReadInt(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);
            if (int.TryParse(Console.ReadLine(), out int v) && v >= min && v <= max)
                return v;
            WriteError($"Enter a number between {min} and {max}.");
        }
    }

    public static int ReadIntInRange(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);
            if (int.TryParse(Console.ReadLine(), out int v) && v >= min && v <= max)
                return v;
            WriteError($"Enter a valid number ({min} – {max}).");
        }
    }

    public static int ReadIntWithDefault(string label, int current)
    {
        Console.Write($"  {label} [{current}]: ");
        var input = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(input)) return current;
        return int.TryParse(input, out int v) ? v : current;
    }

    public static string ReadRequired(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            var value = Console.ReadLine()?.Trim();
            if (!string.IsNullOrWhiteSpace(value)) return value;
            WriteError("This field is required.");
        }
    }

    public static string? ReadOptional(string prompt)
    {
        Console.Write(prompt);
        var value = Console.ReadLine()?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public static string ReadStringWithDefault(string label, string current)
    {
        Console.Write($"  {label} [{current}]: ");
        var input = Console.ReadLine()?.Trim();
        return string.IsNullOrWhiteSpace(input) ? current : input;
    }

    public static decimal ReadDecimal(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            if (decimal.TryParse(Console.ReadLine(), out decimal v) && v > 0)
                return v;
            WriteError("Enter a valid price (e.g. 1500.00).");
        }
    }

    public static decimal ReadDecimalWithDefault(string label, decimal current)
    {
        Console.Write($"  {label} [{current:N2}]: ");
        var input = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(input)) return current;
        return decimal.TryParse(input, out decimal v) ? v : current;
    }
}