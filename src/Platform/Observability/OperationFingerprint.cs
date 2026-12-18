using System.Security.Cryptography;
using System.Text;

namespace Modularis.MCP.Observability;

public static class OperationFingerprint
{
    public static string Sha256(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value ?? string.Empty));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static int Utf8ByteCount(string value) => Encoding.UTF8.GetByteCount(value ?? string.Empty);
}
