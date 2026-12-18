using Asp.Versioning.ApiExplorer;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace InventoryApi.Api.Common;

// Generates one Swagger document per discovered API version (v1, v2, ...) instead of a single
// document mixing every version's endpoints together.
public class ConfigureSwaggerOptions(IApiVersionDescriptionProvider versionDescriptionProvider)
    : IConfigureOptions<Swashbuckle.AspNetCore.SwaggerGen.SwaggerGenOptions>
{
    public void Configure(Swashbuckle.AspNetCore.SwaggerGen.SwaggerGenOptions options)
    {
        foreach (var description in versionDescriptionProvider.ApiVersionDescriptions)
        {
            options.SwaggerDoc(description.GroupName, new OpenApiInfo
            {
                Title = "Inventory API",
                Version = description.ApiVersion.ToString(),
                Description = description.IsDeprecated ? "This API version is deprecated." : null,
            });
        }
    }
}
