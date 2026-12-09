using Azure.Core;
using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Agents.AI.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.AI;
using SupportAgent.Core;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string projectEndpoint = builder.Configuration["FOUNDRY_PROJECT_ENDPOINT"] 
                        ?? throw new InvalidOperationException("FOUNDRY_PROJECT_ENDPOINT is required.");
string modelDeployment = builder.Configuration["AZURE_AI_MODEL_DEPLOYMENT_NAME"]
                        ?? throw new InvalidOperationException("AZURE_AI_MODEL_DEPLOYMENT_NAME is required.");

if(!Uri.TryCreate(projectEndpoint, UriKind.Absolute, out Uri? endPointUri) || endPointUri.Scheme != Uri.UriSchemeHttps)
{
    throw new InvalidOperationException("FOUNDRY_PROJECT_ENDPOINT is not a valid URI.");
}   

TokenCredential modelCredential = builder.Environment.IsDevelopment()
    ? new AzureCliCredential()
    : new ManagedIdentityCredential();


var hostedAgent = builder.AddAIAgent("EnterpriseSupportAgent", (_, _) =>
    new AIProjectClient(
        endPointUri,
        modelCredential)
        .AsAIAgent(
                model: modelDeployment,
                name: "EnterpriseSupportAgent",
                instructions: SupportInstructions.System,
                tools: [
                    AIFunctionFactory.Create(
                       SupportCatalog.GetTicketStatus
                    )
                ]));
builder.AddOpenAIResponses();

string tenantId = builder.Configuration["Auth:TenantId"]
                ?? throw new InvalidOperationException("Auth:TenantId is required.");
string audience = builder.Configuration["Auth:Audience"]
                ?? throw new InvalidOperationException("Auth:Audience is required.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = $"https://login.microsoftonline.com/{tenantId}/v2.0";
        options.Audience = audience;
        options.MapInboundClaims = false;
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("SupportAgentAccess", policy =>
    {
        policy.RequireAuthenticatedUser();
        //policy.RequireAssertion(context =>
       // {
        //    string scopes = context.User.FindFirst("scp")?.Value ?? "";
        //    return scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("SupportAgent.Invoke");
       // }
      //  );
    });
builder.Services.AddHttpContextAccessor();
builder.Services.UseClaimsBasedAgentIsolation(new() { ClaimType = "sub" });

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 64 * 1024; 
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("agent-per-caller",
        context => RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst("sub")?.Value ?? "unauthenticated",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});
builder.Services.AddProblemDetails();

builder.Services.AddHealthChecks()
    .AddCheck("agent-configuration", () => HealthCheckResult.Healthy(), tags: ["ready"]);

WebApplication app = builder.Build();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate= _ => false })
    .AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") })
    .AllowAnonymous();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapOpenAIResponses(hostedAgent)
    .RequireAuthorization("SupportAgentAccess")
    .RequireRateLimiting("agent-per-caller");
app.Logger.LogInformation("Enterprise Support Agent host configured.");
app.Run();

app.Lifetime.ApplicationStopping.Register(() =>
{
    app.Logger.LogInformation("Enterprise Support Agent host is stopping.");
});