using SoapCore;
using System.ServiceModel.Channels;
using VirtualIntegrator.OpcServer;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<INvSource, NullNvSource>();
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
