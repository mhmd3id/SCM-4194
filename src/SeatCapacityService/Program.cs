using Microsoft.AspNetCore.Server.Kestrel.Core;
using SeatCapacityService.Grpc;
using SeatCapacityService.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    var port = builder.Configuration.GetValue<int?>("Server:GrpcPort") ?? 5002;
    options.ListenAnyIP(port, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddSingleton<InMemoryCapacityStore>();
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<SeatCapacityGrpcService>();
app.MapGet("/healthz", () => Results.Ok(new { status = "ok", service = "SeatCapacityService-4194" }));
app.Run();
