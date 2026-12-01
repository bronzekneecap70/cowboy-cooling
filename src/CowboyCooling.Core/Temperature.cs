namespace CowboyCooling.Core;

public enum TempUnit { Celsius, Fahrenheit }

public static class Temperature
{
    public static double ToFahrenheit(double celsius) => celsius * 9.0 / 5.0 + 32.0;

    /// <summary>Text for a card, for example "72 °C" or "162 °F". Whole degrees only.</summary>
    /// <summary>"72 °C". The space is a no-break space and a word joiner holds ° and C together, so a value never wraps in two.</summary>
    public static string Format(double celsius, TempUnit unit) => unit == TempUnit.Fahrenheit
        ? $"{Math.Round(ToFahrenheit(celsius), MidpointRounding.AwayFromZero):0} °⁠F"
        : $"{Math.Round(celsius, MidpointRounding.AwayFromZero):0} °⁠C";
}
