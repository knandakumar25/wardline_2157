using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Wardline;

/// <summary>The request the game sends to the join code service, checked against a listener on this computer.</summary>
[GdUnit4.TestSuite]
public class JoinCodesTests
{
    /// <summary>The access key in WARDLINE_ONLINE_KEY goes with the request, in the header the service checks.</summary>
    [GdUnit4.TestCase]
    public async Task SendsTheAccessKey()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        string url = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}/";
        probe.Stop();
        using var listener = new HttpListener();
        listener.Prefixes.Add(url);
        listener.Start();
        string before = System.Environment.GetEnvironmentVariable("WARDLINE_ONLINE_KEY");
        System.Environment.SetEnvironmentVariable("WARDLINE_ONLINE_KEY", "test-key\n");
        try
        {
            Task<(GamePlace Place, string Error)> asked = JoinCodes.Join(url, "ABC234");
            HttpListenerContext request = await listener.GetContextAsync();
            string sent = request.Request.Headers["x-wardline-key"];
            request.Response.StatusCode = 403;
            request.Response.Close(System.Text.Encoding.UTF8.GetBytes("{\"error\":\"Not allowed.\"}"), true);
            (GamePlace place, string error) = await asked;
            Assert.That(sent, Is.EqualTo("test-key"));
            Assert.That(place, Is.Null);
            Assert.That(error, Is.EqualTo("Not allowed."));
        }
        finally
        {
            System.Environment.SetEnvironmentVariable("WARDLINE_ONLINE_KEY", before);
        }
    }
}
