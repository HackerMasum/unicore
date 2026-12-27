namespace UniCore.App.Views.Examinations;

internal static class ExamNumber
{
    public static decimal Read(string? input)
    {
        var text=(input ?? "").Trim();
        if (text.Length > 32 ||
            !System.Text.RegularExpressions.Regex.IsMatch(text, @"\A[0-9]+(?:\.[0-9]{1,2})?\z") ||
            !decimal.TryParse(text, System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
            throw new System.ArgumentException("Enter a non-negative number using a dot and up to two decimal places, for example 3.50.");
        return value;
    }
}