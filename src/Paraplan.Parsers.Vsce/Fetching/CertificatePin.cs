using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Paraplan.Parsers.Vsce.Fetching;

/// <summary>
/// Trusts the schedule server by its key. The server is reached by IP address with a self-signed certificate
/// (CN «Schedule Control Software», issued by «VGKE») that expired in January 2025, so no check by a certificate
/// authority can pass; the college's own bot turned checks off altogether. Pinning the key keeps the API key from
/// going to anyone else, and survives a renewal as long as the key stays the same.
/// </summary>
public sealed class CertificatePin(string expected = CertificatePin.Key)
{
    /// <summary>Base64 SHA-256 of the server's SubjectPublicKeyInfo, as of December 2026.</summary>
    /// <remarks>
    /// To read it again: <c>openssl s_client -connect 178.124.219.74:32500 &lt;/dev/null | openssl x509 -pubkey -noout
    /// | openssl pkey -pubin -outform der | openssl dgst -sha256 -binary | base64</c>.
    /// </remarks>
    public const string Key = "wsoy2yi2O7ViH0TMuSnOLX4bf81silRxNMRyTqdBkYk=";

    /// <summary>The key of the last certificate refused, or null when none was.</summary>
    public string? Refused { get; private set; }

    /// <summary>A handler for <see cref="Http.Create"/> that checks the server's certificate against the pin.</summary>
    public SocketsHttpHandler CreateHandler() => new()
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        SslOptions = new SslClientAuthenticationOptions
        {
            RemoteCertificateValidationCallback = (_, certificate, _, errors) => Accepts(certificate, errors),
        },
    };

    /// <summary>A certificate that passes the usual checks, or one with the pinned key whatever its other faults.</summary>
    public bool Accepts(X509Certificate? certificate, SslPolicyErrors errors)
    {
        if (errors == SslPolicyErrors.None)
            return true;

        if (certificate is null)
            return false;

        using var x509 = X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
        var key = KeyOf(x509);
        if (key == expected)
            return true;

        Refused = key;
        return false;
    }

    /// <summary>Base64 SHA-256 of the certificate's SubjectPublicKeyInfo.</summary>
    public static string KeyOf(X509Certificate2 certificate) =>
        Convert.ToBase64String(SHA256.HashData(certificate.PublicKey.ExportSubjectPublicKeyInfo()));
}
