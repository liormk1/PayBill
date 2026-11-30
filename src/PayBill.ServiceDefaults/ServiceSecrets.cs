using System.Security.Cryptography;
using System.Text;

namespace PayBill.ServiceDefaults;

public static class ServiceSecrets
{
    public static bool Matches(string? value, string? expected) =>
        !string.IsNullOrEmpty(value) && !string.IsNullOrEmpty(expected) &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(value), Encoding.UTF8.GetBytes(expected));
}
