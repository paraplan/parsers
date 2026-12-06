using System.Net.Security;
using Paraplan.Parsers.Vsce.Fetching;

namespace Paraplan.Parsers.Vsce.Tests.Fetching;

public class CertificatePinTests
{
    [Fact]
    public void Trusts_the_pinned_key_whatever_else_is_wrong()
    {
        // Self-signed and expired, like the college's.
        using var certificate = SourceTests.SelfSigned();
        var pin = new CertificatePin(CertificatePin.KeyOf(certificate));

        Assert.True(pin.Accepts(certificate, SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch));
        Assert.Null(pin.Refused);
    }

    [Fact]
    public void Refuses_another_key_and_says_which()
    {
        using var certificate = SourceTests.SelfSigned();
        var pin = new CertificatePin();

        Assert.False(pin.Accepts(certificate, SslPolicyErrors.RemoteCertificateChainErrors));
        Assert.Equal(CertificatePin.KeyOf(certificate), pin.Refused);
    }

    [Fact]
    public void Trusts_a_certificate_that_passes_the_usual_checks()
    {
        using var certificate = SourceTests.SelfSigned();

        Assert.True(new CertificatePin().Accepts(certificate, SslPolicyErrors.None));
    }

    [Fact]
    public void Refuses_no_certificate() =>
        Assert.False(new CertificatePin().Accepts(null, SslPolicyErrors.RemoteCertificateNotAvailable));
}
