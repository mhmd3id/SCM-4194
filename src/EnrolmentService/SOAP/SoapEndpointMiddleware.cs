using System.Text;
using System.Xml.Linq;
using Grpc.Core;
using SeatCapacityService.Grpc;

namespace EnrolmentService.SOAP;

public sealed class SoapEndpointMiddleware
{
    private const string Ns = "http://scm-4194.local/training/availability";
    private const string Soap11Ns = "http://schemas.xmlsoap.org/soap/envelope/";
    private readonly RequestDelegate _next;
    private readonly IWebHostEnvironment _env;

    public SoapEndpointMiddleware(RequestDelegate next, IWebHostEnvironment env)
    {
        _next = next;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context, SeatCapacityGrpc.SeatCapacityGrpcClient grpcClient)
    {
        if (!context.Request.Path.Equals("/soap/availability", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        if (HttpMethods.IsGet(context.Request.Method) && context.Request.Query.ContainsKey("wsdl"))
        {
            var localWsdl = Path.Combine(_env.ContentRootPath, "..", "..", "contracts", "service.wsdl");
            var containerWsdl = "/contracts/service.wsdl";
            var wsdlPath = File.Exists(localWsdl) ? localWsdl : containerWsdl;

            if (!File.Exists(wsdlPath))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsync("WSDL file not found.");
                return;
            }

            context.Response.ContentType = "text/xml; charset=utf-8";
            await context.Response.SendFileAsync(wsdlPath);
            return;
        }

        if (!HttpMethods.IsPost(context.Request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            return;
        }

        using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
        var xmlBody = await reader.ReadToEndAsync();

        string? resourceId;
        try
        {
            var doc = XDocument.Parse(xmlBody);
            resourceId = doc.Descendants()
                .FirstOrDefault(e => e.Name.LocalName == "ResourceId")?
                .Value.Trim();
        }
        catch (Exception ex)
        {
            await WriteSoapFaultAsync(context, "Client", $"Invalid SOAP XML payload: {ex.Message}");
            return;
        }

        if (string.IsNullOrWhiteSpace(resourceId))
        {
            await WriteSoapFaultAsync(context, "Client", "ResourceId is required in SOAP request.");
            return;
        }

        try
        {
            var resp = await grpcClient.GetAvailabilityAsync(
                new GetAvailabilityRequest { ResourceId = resourceId.ToUpperInvariant() },
                deadline: DateTime.UtcNow.AddSeconds(5));

            if (!resp.Found)
            {
                await WriteSoapFaultAsync(context, "Client", $"Resource '{resourceId}' not found.");
                return;
            }

            var successEnvelope = new XElement(XName.Get("Envelope", Soap11Ns),
                new XElement(XName.Get("Body", Soap11Ns),
                    new XElement(XName.Get("GetResourceAvailabilityResponse", Ns),
                        new XElement(XName.Get("ResourceId", Ns), resp.ResourceId),
                        new XElement(XName.Get("InitialCapacity", Ns), resp.InitialCapacity),
                        new XElement(XName.Get("AvailableCapacity", Ns), resp.AvailableCapacity)
                    )
                )
            );

            context.Response.StatusCode = StatusCodes.Status200OK;
            context.Response.ContentType = "text/xml; charset=utf-8";
            await context.Response.WriteAsync(successEnvelope.ToString(SaveOptions.DisableFormatting));
        }
        catch (RpcException ex)
        {
            await WriteSoapFaultAsync(context, "Server", $"gRPC availability error: {ex.Status.Detail}");
        }
    }

    private static async Task WriteSoapFaultAsync(HttpContext context, string faultCode, string faultString)
    {
        var faultEnvelope = new XElement(XName.Get("Envelope", Soap11Ns),
            new XElement(XName.Get("Body", Soap11Ns),
                new XElement(XName.Get("Fault", Soap11Ns),
                    new XElement("faultcode", faultCode),
                    new XElement("faultstring", faultString)
                )
            )
        );

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "text/xml; charset=utf-8";
        await context.Response.WriteAsync(faultEnvelope.ToString(SaveOptions.DisableFormatting));
    }
}
