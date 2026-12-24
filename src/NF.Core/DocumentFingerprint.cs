using System.Security.Cryptography;

namespace NF.Core;

/// <summary>Identifica bytes iguais, não identidade fiscal. Lê da posição atual até o fim.</summary>
public static class DocumentFingerprint
{
    public static string Sha256(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant();
    }
}
