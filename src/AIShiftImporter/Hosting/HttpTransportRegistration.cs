using AIShiftImporter.Routing;

namespace AIShiftImporter.Hosting;

/// <summary>Registers HTTP transport dependencies.</summary>
internal static class HttpTransportRegistration
{
    internal static void AddHttpTransport(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddSingleton<IUploadReader, MultipartUploadReader>();
    }
}
