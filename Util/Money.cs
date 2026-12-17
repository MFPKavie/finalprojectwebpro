using System.Globalization;

namespace PassItOn.Util;

public static class Money
{
    public const int Max = 20_000_000;

    // Indonesian grouping (20.000.000) without depending on the server's installed cultures
    private static readonly NumberFormatInfo Rupiah = new() { NumberGroupSeparator = ".", NumberGroupSizes = [3] };

    public static string Number(int amount) => amount.ToString("#,0", Rupiah);

    public static string Rp(int amount) => "Rp " + Number(amount);

    public static string Price(int amount) => amount == 0 ? "FREE" : Rp(amount);
}
