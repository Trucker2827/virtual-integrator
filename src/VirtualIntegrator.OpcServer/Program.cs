using SoapCore;
using System.ServiceModel.Channels;
using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Lon.OpenLdv;
using VirtualIntegrator.OpcServer;

var builder = WebApplication.CreateBuilder(args);

// On Windows + VI_LON_DEVICE=LON1 (or similar) we wire OpcServer to a real
// OpenLdv-backed INvSource; everywhere else we fall back to NullNvSource so
// the server still boots and returns Quality=Bad with a clear reason.
var lonDevice = Environment.GetEnvironmentVariable("VI_LON_DEVICE");
if (OperatingSystem.IsWindows() && !string.IsNullOrWhiteSpace(lonDevice))
{
    try
    {
        var channel = OpenLdvChannel.Open(lonDevice);
        builder.Services.AddSingleton<ILonChannel>(channel);
        builder.Services.AddSingleton<INvSource>(new OpenLdvNvSource(channel));
    }
    catch (OpenLdvException ex)
    {
        Console.Error.WriteLine($"VI_LON_DEVICE={lonDevice}: {ex.Message} — falling back to NullNvSource");
        builder.Services.AddSingleton<INvSource, NullNvSource>();
    }
    catch (DllNotFoundException)
    {
        Console.Error.WriteLine("OpenLDV.dll not found — falling back to NullNvSource");
        builder.Services.AddSingleton<INvSource, NullNvSource>();
    }
}
else
{
    builder.Services.AddSingleton<INvSource, NullNvSource>();
}

builder.Services.AddSingleton<SubscriptionStore>();
builder.Services.AddSingleton<IOpcXmlDaService, OpcXmlDaService>();
builder.Services.AddSoapCore();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "Virtual Integrator OPC XML-DA",
    endpoint = "/opc",
    status = "/status",
}));

app.MapGet("/status", (IOpcXmlDaService svc) => Results.Ok(svc.GetStatus(null, null)));

((IApplicationBuilder)app).UseSoapEndpoint<IOpcXmlDaService>("/opc", new SoapEncoderOptions
{
    MessageVersion = MessageVersion.Soap11,
}, SoapSerializer.DataContractSerializer);

app.Run();
